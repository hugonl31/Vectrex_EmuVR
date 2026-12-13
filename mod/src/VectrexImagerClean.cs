// VectrexStereo - the 3D Imager picture's standing-disc look (while the goggles' disc stands: one eye, one colour - VectrexImagerStart.cs).
// The glow and trail keys (imagerglow / imagertrail / imagertraillen) are applied by the Vectrex core itself (build 0.42, which keeps the
// lit light and the afterglow apart); the cleaning pass described below is kept in the code but off (Needed is false).
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// The core's side-by-side picture already carries the halo (its phosphor glow) and the afterglow; the core's look keys cannot remove them
// (trailbright is clamped to 0.25 - 6, the glow and the afterglow length are core options read at start). Here, on the picture the screen shows:
// the shader Hidden/VectrexStereo/ImagerClean (vectrexstereo.bundle) keeps the line cores whole, takes as halo only what the lines lit now can
// make (near them, no brighter than their halo: x imagerglow) and as trail all the rest (old copies of the lines and of their halos: x
// imagertrail, faded out below a knee from imagertraillen - the older trail is the fainter one: a shorter trail). "Core" is against the
// brightest light of its colour nearby (a local peak at 1/64 size, floored low so a dim line in a dim neighbourhood still counts): the core
// draws one eye dimmer than the other, and the dim eye keeps its lines. All three at 1 (and the knee at 0): the picture unchanged, and the
// pass is skipped. 2D games: never touched.
using System; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class ImagerClean {
    static Material mat; static bool tried; static RenderTexture outRT, a, b, m1, m2, m3, m4, stillRT; static int doneFrame = -1; static Texture doneSrc; static int logs;
    public static bool Needed { get { return false; } }   // (the keys go to the core instead - VectrexAbs.cs CorePush)
    static bool Load() {
        if (mat != null) return true; if (tried) return false; tried = true;
        try { var bun = EyeHalf.Bundle(); var sh = bun != null ? bun.LoadAsset<Shader>("Assets/Shader/VectrexImagerClean.shader") : null;
              if (sh == null || !sh.isSupported) { MelonLogger.Msg("imager clean: no shader in the bundle - the 3D Imager picture as the core draws it"); return false; }
              mat = new Material(sh) { name = "vectrex_imager_clean" }; MelonLogger.Msg("imager clean: on for 3D Imager games (look.txt imagerglow / imagertrail / imagertraillen)"); return true; }
        catch (Exception e) { MelonLogger.Msg("imager clean: " + e.Message); return false; }
    }
    static RenderTexture Fit(RenderTexture rt, int w, int h, string name) {
        if (rt != null && rt.width == w && rt.height == h) return rt; if (rt != null) { rt.Release(); UnityEngine.Object.Destroy(rt); }
        var r = new RenderTexture(w, h, 0, RenderTextureFormat.ARGB32) { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; r.Create(); return r;
    }
    // the picture to show: the cleaned copy in a 3D Imager game with any of the three keys below 1, else the core's own
    // while the disc stands, first the standing disc's look (VectrexImagerStart.cs), then the cleaning
    static Texture shown;
    public static Texture Show(Texture src) {
        if (src == null) return src; var orig = src; int eye; Color col; bool still = ImagerStart.Standing(out eye, out col), clean = Needed;
        if (!still && !clean || !Load()) return src;
        if (doneFrame == Time.frameCount && doneSrc == orig) return shown;   // (one pass a frame, whatever reads it)
        try {
            int w = src.width, h = src.height, qw = Mathf.Max(8, w / 4), qh = Mathf.Max(8, h / 4);
            if (still) {   // the light the core drew, into the standing disc's eye and colour; the other eye black
                stillRT = Fit(stillRT, w, h, "vectrex_imager_still"); mat.SetFloat("_StillEye", eye); mat.SetColor("_StillCol", col);
                Graphics.Blit(src, stillRT, mat, 5); src = stillRT;
                if (!clean) { doneFrame = Time.frameCount; doneSrc = orig; shown = stillRT; return stillRT; }
            }
            outRT = Fit(outRT, w, h, "vectrex_imager_clean_out"); a = Fit(a, qw, qh, "vectrex_imager_clean_a"); b = Fit(b, qw, qh, "vectrex_imager_clean_b");
            m1 = Fit(m1, qw, qh, "vectrex_imager_clean_m1"); m2 = Fit(m2, Mathf.Max(4, qw / 4), Mathf.Max(4, qh / 4), "vectrex_imager_clean_m2");
            m3 = Fit(m3, Mathf.Max(2, qw / 16), Mathf.Max(2, qh / 16), "vectrex_imager_clean_m3"); m4 = Fit(m4, m3.width, m3.height, "vectrex_imager_clean_m4");
            Graphics.Blit(src, m1, mat, 3); Graphics.Blit(m1, m2, mat, 3); Graphics.Blit(m2, m3, mat, 3); Graphics.Blit(m3, m4, mat, 4);   // the local peak (1/64 size, spread 3 x 3)
            mat.SetTexture("_Peak", m4); Graphics.Blit(src, a, mat, 0);                        // the core light, 4 x 4 max down
            mat.SetVector("_Dir", new Vector4(1, 0, 0, 0)); Graphics.Blit(a, b, mat, 1);       // the halo's reach across
            mat.SetVector("_Dir", new Vector4(0, 1, 0, 0)); Graphics.Blit(b, a, mat, 1);       // and down
            mat.SetTexture("_Base", a); // (the keys are brightness as seen: EmuVR works in linear light, so the factors go in as x^2.2 - imagerglow 0.5 = the halo at half its seen brightness)
            mat.SetFloat("_Glow", Mathf.Pow(Mathf.Clamp01(AbsLook.imagerGlow), 2.2f)); mat.SetFloat("_Trail", Mathf.Pow(Mathf.Clamp01(AbsLook.imagerTrail), 2.2f));
            mat.SetFloat("_Knee", (1f - Mathf.Clamp01(AbsLook.imagerTrailLen)) * 0.6f);         // (length 1: no cut; 0: light below 0.6 of the local peak fades out)
            Graphics.Blit(src, outRT, mat, 2);
            doneFrame = Time.frameCount; doneSrc = orig; shown = outRT;
            if (logs++ < 2) MelonLogger.Msg("imager clean: " + w + " x " + h + " - glow " + AbsLook.imagerGlow.ToString("0.###") + ", trail " + AbsLook.imagerTrail.ToString("0.###") + ", length " + AbsLook.imagerTrailLen.ToString("0.###"));
            return outRT;
        } catch (Exception e) { if (logs++ < 5) MelonLogger.Msg("imager clean: " + e.Message); return src; }
    }
}
}
