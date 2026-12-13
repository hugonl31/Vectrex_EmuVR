// VectrexStereo - keeps the 3D Imager picture dark in both eyes while the colour wheel spins up.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// On real hardware the GCE 3D Imager games draw nothing while the disc spins up: the screen stays dark until the game sees the
// index pulse at speed, and the first picture after that is in full colour. Only the BIOS intro, drawn before the motor starts,
// is ever seen through a standing disc (one eye black, the other tinted).
// The Vectrex_EMU core (VR side-by-side mode) keeps each eye's lines until that eye receives new ones and redraws both every
// refresh, so while the game draws nothing the BIOS intro's last lines stay lit at full strength in the eye that saw them.
// This class corrects that on the mod's side-by-side picture only (EyeHalf, 3D Imager games):
//  - before the motor starts (motor speed 0, the BIOS intro): the picture is shown as the core draws it;
//  - once the motor starts: the picture fades out like phosphor (about 80 ms) and stays dark;
//  - the game counts as drawing when light appears where the held frame had none. The core's frame is sampled as a 16 x 16
//    average every 0.1 s, split into the two eye halves and three colour channels; a half / channel that was dark (< 0.01 in
//    every cell) when the motor started and now has a cell > 0.03 means the game drew. A standing disc leaves the held frame
//    in one eye and one colour, while the game draws through every sector into both eyes. The picture is then shown at once
//    and from then on as the core draws it. After 45 s without that it is shown anyway, as a safety net. Without the intro
//    both halves start dark and the game's first frame lights them.
//  - the disc stopping again (speed 0, e.g. a reset), the game ending, or a new 3D picture (SpinUp.Reset) starts this over.
//  - only a disc seen standing spins up: if the core pauses for a moment (a hitch over 0.6 s stops its sheet, so Motor.ImagerOn
//    drops) and then runs on at full speed, that is not a spin-up and the picture stays shown. If the motor starts with no eye
//    half / channel dark, there is nothing to wait for and the picture is shown at once.
// look.txt: spinupdark 0 turns this off (the picture is always shown as the core draws it).
using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class SpinUp {
    static int state; static bool still = true; static float t0, nextSample, fade = 1f, lastFrameT = -1f; static int lastFrame = -1; static bool[] dark; static RenderTexture small; static Texture2D read; static int logs;
    public const float SpeedOn = 0.3f; const float Decay = 0.08f, Cap = 45f, DarkMax = 0.01f, Lit = 0.03f;
    static Color[] Sample(Texture tex) {
        if (tex == null) return null;
        if (small == null) { small = new RenderTexture(16, 16, 0, RenderTextureFormat.ARGB32) { name = "vectrex_spinup_probe", filterMode = FilterMode.Bilinear }; read = new Texture2D(16, 16, TextureFormat.RGBA32, false); }
        var tmp = RenderTexture.GetTemporary(128, 128, 0, RenderTextureFormat.ARGB32); Graphics.Blit(tex, tmp); Graphics.Blit(tmp, small); RenderTexture.ReleaseTemporary(tmp);
        var was = RenderTexture.active; RenderTexture.active = small; read.ReadPixels(new Rect(0, 0, 16, 16), 0, 0, false); read.Apply(false); RenderTexture.active = was; return read.GetPixels();
    }
    // Largest value per eye half (columns 0-7 / 8-15 of the 16) and colour channel, indexed [half * 3 + channel].
    static float[] Max6(Color[] px) { var m = new float[6]; if (px == null) return m; for (int i = 0; i < px.Length; i++) { int h = (i % 16) < 8 ? 0 : 3; var c = px[i]; m[h] = Mathf.Max(m[h], c.r); m[h + 1] = Mathf.Max(m[h + 1], c.g); m[h + 2] = Mathf.Max(m[h + 2], c.b); } return m; }
    static string S6(float[] m) { return "left (" + m[0].ToString("0.000") + ", " + m[1].ToString("0.000") + ", " + m[2].ToString("0.000") + "), right (" + m[3].ToString("0.000") + ", " + m[4].ToString("0.000") + ", " + m[5].ToString("0.000") + ")"; }
    // Called when a new eye layer is created (the stereo picture just came on, e.g. the console was switched on again). The core's
    // motor state may still be from the previous session, so start over.
    public static void Reset() { if (state != 0 && logs++ < 60) MelonLogger.Msg("imager spin-up: the 3D picture (re)started - waiting for the motor"); state = 0; fade = 1f; dark = null; still = true; }
    // Brightness factor for this frame (evaluated once per frame; EyeHalf multiplies its _Gain by it).
    public static float Factor(Texture tex) {
        if (Time.frameCount == lastFrame) return fade; lastFrame = Time.frameCount; float now = Time.unscaledTime, dt = lastFrameT < 0f ? 0f : Mathf.Clamp(now - lastFrameT, 0f, 0.25f); lastFrameT = now;
        if (AbsLook.spinUpDark <= 0f || !Motor.ImagerOn) { if (state == 1) still = true; if (state != 0 && logs++ < 20) MelonLogger.Msg("imager spin-up: " + (Motor.ImagerOn ? "spinupdark 0" : "no 3D Imager game") + " - the picture as the core draws it"); state = 0; fade = 1f; return fade; }
        float sp = Motor.Speed; if (sp <= SpeedOn) still = true;
        if (state == 0 && sp > SpeedOn && !still) { state = 2; if (logs++ < 60) MelonLogger.Msg("imager spin-up: the game runs on at " + sp.ToString("0.00") + " turns/s (the disc was not seen standing: a pause of the core) - shown"); }
        else if (state == 0 && sp > SpeedOn) { state = 1; still = false; t0 = now; var m0 = Max6(Sample(tex)); dark = new bool[6]; bool any = false; for (int i = 0; i < 6; i++) { dark[i] = m0[i] < DarkMax; any |= dark[i]; } nextSample = now + 0.1f;
            if (!any) { state = 2; if (logs++ < 60) MelonLogger.Msg("imager spin-up: the motor runs (" + sp.ToString("0.00") + " turns/s) with every eye half and colour already lit (" + S6(m0) + ") - nothing to wait for, shown"); }
            else if (logs++ < 20) MelonLogger.Msg("imager spin-up: the motor started (" + sp.ToString("0.00") + " turns/s) - the picture dark until the game draws; the held frame's brightest: " + S6(m0)); }
        else if (state == 1) {
            if (now >= nextSample) { nextSample = now + 0.1f; var m = Max6(Sample(tex)); bool drew = false; for (int i = 0; i < 6; i++) if (dark[i] && m[i] > Lit) drew = true;
                if (logs < 60 && (int) ((now - t0) * 10f) % 10 == 0) { logs++; MelonLogger.Msg("imager spin-up: " + (now - t0).ToString("0.0") + " s, " + sp.ToString("0.00") + " turns/s, brightest " + S6(m)); }
                if (drew) { state = 2; if (logs++ < 60) MelonLogger.Msg("imager spin-up: the game drew (" + S6(m) + ") " + (now - t0).ToString("0.0") + " s after the motor started, at " + sp.ToString("0.00") + " turns/s - shown"); } }
            if (state == 1 && now - t0 > Cap) { state = 2; if (logs++ < 60) MelonLogger.Msg("imager spin-up: no new picture " + Cap.ToString("0") + " s after the motor started - shown anyway"); }
        }
        else if (state == 2 && sp <= SpeedOn) { state = 0; if (logs++ < 60) MelonLogger.Msg("imager spin-up: the disc stands - waiting for the motor again"); }
        fade = state == 1 ? fade * Mathf.Exp(-dt / Decay) : 1f; return fade;
    }
}
}
