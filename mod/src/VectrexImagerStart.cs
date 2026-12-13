// VectrexStereo - the 3D Imager seen through a standing disc: where the disc stopped decides each eye's colour.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// Before the game starts the motor (the BIOS intro, the game's title) the disc stands, and each eye looks through whatever part of it is
// in front: the disc is half black, half filters, and the eyes are half a turn apart - so one eye sees black and the other one colour.
// The core (imager.c, im_color) always starts its disc at angle 0 - the right eye through the blue filter, the left eye black. Here, on our
// side-by-side picture, while the disc stands (Motor.ImagerOn, the core's disc below SpinUp's 0.3 turns/s): the light the core drew
// (either eye, any colour: the largest channel of the pixel and of its place in the other eye half - with a standing disc only one eye
// has light, and the core gives every channel the line's same light before its filter mask) goes into the eye and colour of the mod's
// own disc angle; the other eye is black. The colour sectors are the core's, per game (imager.c im_init, chosen by the cartridge's
// title as libretro_vx.c game_env does): each half turn blue from 0, then the second filter from a1, the third from a2 (a2b in the
// second half); 3D Mine Storm: blue, red, green - the others blue, green, red. The first half turn is the right eye's, the second the
// left eye's (libretro_vx.c: rgb bit 3 = the left eye). The angle is the eye's centre: no split at a sector's edge.
// The angle: look.txt imagerstart - below 0 (default -1): a console's first power-on in a session at random, then where its disc came to
// rest after the last spin-down (VectrexMotor.cs: StopTurn) or, if the motor never ran, where it stood; 0..1: always that angle (0 = the
// core's own look). Consoles are told apart by their object, or after a room load by their name and place (within 0.25 m). Not kept
// across EmuVR restarts. The spin-up (dark) and the running game (full colour) are not changed. Switched on while the disc still coasts
// from the last run, the angle is where that coast will stop (Motor.RestAhead - the angle Stopped() then sets). One log line per power-on
// with the angle, the eye and the colour, and per change what the eye layer shows and on which path (VR or not) - Shown().
using System; using System.Collections.Generic; using System.IO; using System.Reflection; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class ImagerStart {
    class Disc { public string name; public float a1, a2, a2b; public bool mine; }
    static readonly Disc Mine = new Disc { name = "3D Mine Storm", a1 = 0.1692f, a2 = 0.2086f, a2b = 0.2086f, mine = true };
    static readonly Disc Narrow = new Disc { name = "Narrow Escape", a1 = 0.1631f, a2 = 0.3396f, a2b = 0.3591f };
    static readonly Disc Coaster = new Disc { name = "Crazy Coaster (thirds)", a1 = 0.1631f, a2 = 0.3305f, a2b = 0.3305f };
    class Rest { public int id; public string name; public Vector3 pos; public float angle; }
    static readonly List<Rest> rests = new List<Rest>(); static Rest cur; static Disc disc; static Component curSc; static bool resolved; static int logs;
    static readonly System.Random rng = new System.Random();
    public static int PowerOns; static int seenPower = -1, seenLogs, seenFrames; static string seenKind;
    public static float Angle { get { return cur != null ? cur.angle : 0f; } }
    // which eye (0 left, 1 right) and filter (rgb) a standing disc at angle p shows, for this game's disc
    public static void Look(float p, out int eye, out Color col, out string what) {
        var d = disc ?? Coaster; p -= Mathf.Floor(p); bool half = p >= 0.5f; float f = p - (half ? 0.5f : 0f);
        int c = f < d.a1 ? 4 : f < (half ? d.a2b : d.a2) ? (d.mine ? 1 : 2) : (d.mine ? 2 : 1);
        eye = half ? 0 : 1; col = new Color((c & 1) != 0 ? 1 : 0, (c & 2) != 0 ? 1 : 0, (c & 4) != 0 ? 1 : 0, 1);
        what = (eye == 0 ? "left" : "right") + " eye " + (c == 4 ? "blue" : c == 2 ? "green" : "red") + ", " + (eye == 0 ? "right" : "left") + " eye black";
    }
    static Rest Find(Component sc) {
        var root = sc.transform.root; int id = root.GetInstanceID();
        foreach (var r in rests) if (r.id == id) return r;
        foreach (var r in rests) if (r.name == root.name && Vector3.Distance(r.pos, root.position) < 0.25f) { r.id = id; return r; }   // (the same console after a room load)
        return null;
    }
    // a new 3D picture on a console (it was switched on): its disc's angle for this power-on
    public static void PowerOn(Component sc) {
        if (sc == null) return; curSc = sc; resolved = false; disc = null; var root = sc.transform.root;
        var r = Find(sc); string why;
        if (AbsLook.imagerStart >= 0f) { if (r == null) { r = new Rest(); rests.Add(r); } r.angle = AbsLook.imagerStart - Mathf.Floor(AbsLook.imagerStart); why = "look.txt imagerstart"; }
        else if (r != null && r == cur && Motor.Coasting) { r.angle = Motor.RestAhead; why = "its disc still coasting from the last run: where that coast will stop"; }
        else if (r != null) why = "where it stood after its last run";
        else { r = new Rest { angle = (float) rng.NextDouble() }; rests.Add(r); why = "first power-on this session: at random"; }
        r.id = root.GetInstanceID(); r.name = root.name; r.pos = root.position; cur = r; PowerOns++;
        if (logs++ < 40) MelonLogger.Msg("imager start: power-on " + PowerOns + " - " + root.name + " switched on - its disc stands at " + r.angle.ToString("0.000") + " of a turn (" + why + ")");
    }
    // the disc came to rest after a spin-down (VectrexMotor.cs): kept for that console's next power-on
    public static void Stopped(float turn) {
        if (cur == null) return; cur.angle = turn - Mathf.Floor(turn); if (curSc != null) cur.pos = curSc.transform.root.position;
        if (logs++ < 40) MelonLogger.Msg("imager start: " + cur.name + "'s disc came to rest at " + cur.angle.ToString("0.000") + " of a turn - its next power-on starts there");
    }
    static FieldInfo fPath;
    static Disc DiscOf(Component sc) {   // (as libretro_vx.c game_env: the cartridge's title in its first 64 bytes; else by the file's name)
        string path = null;
        try {
            var gs = Overlays.tGameSystem != null ? sc.GetComponentInParent(Overlays.tGameSystem) : null;
            if (fPath == null && Overlays.tGameSystem != null) fPath = Overlays.tGameSystem.GetField("gamePath", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            path = gs != null && fPath != null ? fPath.GetValue(gs) as string : null;
            if (!string.IsNullOrEmpty(path) && File.Exists(path)) {
                var h = new byte[64]; using (var fs = File.OpenRead(path)) fs.Read(h, 0, 64); var s = System.Text.Encoding.ASCII.GetString(h);
                if (s.Contains("3D MINE")) return Mine; if (s.Contains("NARROW")) return Narrow;
                if (s.Contains("CRAZY COASTER") || s.Contains("ROCKET SLEDGE") || s.Contains("IMAGER TEST")) return Coaster;
            }
        } catch (Exception e) { if (logs++ < 40) MelonLogger.Msg("imager start: the game's title not read - " + e.Message); }
        var n = (path ?? "").ToLowerInvariant(); return n.Contains("mine") && n.Contains("3d") ? Mine : n.Contains("coaster") ? Coaster : Narrow;
    }
    // while the disc stands: which eye and colour the picture goes to (false: the disc turns, or no 3D Imager game)
    public static bool Standing(out int eye, out Color col) {
        eye = 1; col = Color.blue;
        if (!Motor.ImagerOn || Motor.Speed > SpinUp.SpeedOn || cur == null || curSc == null) return false;
        if (!resolved) { resolved = true; disc = DiscOf(curSc); string w; Look(cur.angle, out eye, out col, out w);
            if (logs++ < 40) MelonLogger.Msg("imager start: power-on " + PowerOns + " - " + disc.name + "'s disc at " + cur.angle.ToString("0.000") + " of a turn - " + w + " (the standing disc's pass, ImagerClean pass 5, into the eye layer)"); }
        string what; Look(cur.angle, out eye, out col, out what); return true;
    }
    // the eye layer's picture this frame (VectrexStereo.cs EyeHalf.LateUpdate): logged at a power-on's first frame and when it changes
    public static void Shown(string screen, Texture shown, Texture core) {
        if (PowerOns != seenPower) { seenPower = PowerOns; seenLogs = 0; seenKind = null; seenFrames = 0; }
        seenFrames++; string kind;
        if (shown != null && shown != core && shown.name == "vectrex_imager_still" && cur != null) { int e; Color c; string w; Look(cur.angle, out e, out c, out w); kind = "the standing disc's picture: " + w; }
        else kind = !Motor.ImagerOn ? "the core's picture as drawn - no 3D Imager line from the core yet" : Motor.Speed > SpinUp.SpeedOn ? "the core's picture as drawn - its disc turning" : "the core's picture as drawn";
        if (kind == seenKind || seenLogs >= 6) return; seenKind = kind; seenLogs++;
        string xr; try { xr = UnityEngine.XR.XRSettings.enabled ? "VR on (" + UnityEngine.XR.XRSettings.loadedDeviceName + ", " + UnityEngine.XR.XRSettings.stereoRenderingMode + ") - each eye its half (VectrexStereo/Screen, unity_StereoEyeIndex)" : "VR off - the desktop camera"; } catch (Exception x) { xr = "VR state unknown (" + x.Message + ")"; }
        MelonLogger.Msg("imager start: power-on " + PowerOns + ", eye layer frame " + seenFrames + " on " + screen + ": " + kind + "; " + xr);
    }
}
}
