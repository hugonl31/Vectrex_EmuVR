// VectrexStereo - the look.txt settings (AbsLook), the glossy moulded ABS look, the core's look_core.txt and the black parts (BlackLook).
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// AbsLook gives the CAD console's glossy surfaces a moulded black ABS look: the frame walls (VectrexStereo/CaseABS, set by CaseLook) and the
// glossy zones of the case plastic (Vectrex/CasePlastic, ...Words, ...Words2: _AbsRough .. _AbsBase act on the glossy zones; the matte zones
// ignore them). UserData\VectrexStereo\look.txt is read again about once a second when it changes. The ABS keys:
//   absrough (0.06)  the blur, perceptual roughness        abswave (0.3)  the waviness, RMS tilt in degrees
//   absl1 (60) / absl2 (20)  its two wavelengths, mm        absmix (0.5)   the second's weight
//   absf0 (0.045)    reflectance straight on                absbase (0.15) the black's grey (sRGB)
using System; using System.Collections.Generic; using System.Globalization; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class AbsLook {
    // Other look.txt keys and their defaults (the fields below; a key taken out of look.txt goes back to its default):
    //   blackalb / blackf0 / blackrough  the CAD console's black parts (BlackLook): black velvet, sRGB 8, F0 0.01, roughness 1
    //   plugfix      1 = the two-sided DE-9 plugs in our ports; 0 = EmuVR's own
    //   hood         1 = the frame hood occludes the phosphor sheen's room reflection; 0 = off
    //   shade        1 = the bezel shades the phosphor (the sheen and EmuVR's diffuse) from each shadow-casting light; 0 = off
    //   simple       1 = none of our own glass / phosphor lighting (no sheen, shade, glass highlight layer or edge mask), the glass on
    //                EmuVR's ReflectiveGlass layer
    //   glassmode    0 = our glass, 1 = EmuVR's glass layer, 2 = the stock-TV way;  refr  the edge refraction 0..1 (0 = no edge layer)
    //   liveprobe (1 / 0), probesec, proberes  the live reflection probe;  distres  the distance cube size (512 px);
    //                edgeaa  the soft silhouette edge;  bgres  the background colour cube size
    //   labelwear    the wear gain of the VORSICHT sticker and the model plate (9.5)
    //   reflsync     1 = all six distance-cube faces every frame, so the reflection stays in step with a moving object (about +0.65 ms
    //                a frame); 0 = one face a frame
    //   liverefl     1 = our live reflection in the glass, every frame; 0 = EmuVR's stock static room reflection (default)
    //   hold, holdtau (s)  a held console moves like a heavy one;  holdglobal, holdmin, holdmax, holdcapkg  every held object is
    //                smoothed by its mass
    //   peelaa       the peel is kept down to peelaa screen px per cell: full at >= peelaa, flat at <= half of it
    //   peelbake     Vectrex_EMU's baked peel strength: 1 = its values, 0 = off (default 2)
    //   casewear, casewearglossy, glasswear, ctlwear, ctlwearglossy, cartwear, cartdensity  the wear strengths (VectrexWear.cs)
    //   cartsmooth   the cart plastic's smoothness (0 = the UGC's own 0.35);  cartwhite  the light scratches' albedo lift
    //   reflocc      the SH visibility bake on the probe term (0 = off);  refllobe  1 = GGX band factors per mesh (0 = the mirror);
    //   reflt0 / reflt1  vis = saturate((f - t0) / (t1 - t0));  spotspec  our pixels' specular at full shadow strength (0 = Unity's
    //                deferred light shader) - see VectrexReflOcc.cs
    //   ctlpolish    the controller's hand-rest polish (0 = none);  ctlsnap  the controller snaps into the console bay on release (0 = off)
    //   plugseat     the seat of the plugged controller plug in our ports (0 = the UGC's own)
    //   ctlautoplug  1 = a CAD console taken from the UGC list gets its controller stored in the bay and plugged into port 1 (host only,
    //                never on room loads); 0 = off
    //   cableroute   1 = the controller cable is laid along the shortest route that misses every body (VectrexCableRoute.cs);
    //                0 = EmuVR's own pathfinder
    //   cabledensity the cable's Obi particles per length x this; 1 = EmuVR's 70 per metre (14 mm apart)
    //   vrlift (4), trailbright (0.5)  passed to the Vectrex core through look_core.txt (see CorePush);  imagertrail, overlaylum  see below
    public static float blackAlb = 8f, blackF0 = 0.01f, blackRough = 1f, plugFix = 1f, hood = 1f, shade = 1f, simple = 1f, glassMode = 0f, refr = 0f, liveProbe = 1f, probeSec = 0f, probeRes = 512f, distRes = 512f, edgeAA = 1f, bgRes = 512f, labelGain = 9.5f, reflSync = 1f, liveRefl = 0f, noPush = 1f, noPushDbg = 0f, simpleGrey = 1.0f, hold = 1f, holdTau = 0.045f, livePar = 1f, holdLog = 0f, peelAA = 0.75f, peelBake = 2f, holdGlobal = 1f, holdMin = 0.005f, holdMax = 0.050f, holdCapKg = 10f, liveBg = 1f, wear = 3f, wearGlossy = 1.5f, wearGlass = 0.5f, wearSwap = 0f, cartWear = 6f, ctlWear = 4f, ctlWearGlossy = 2f, cartDensity = 2.5f, cartSmooth = 0.42f, cartWhite = 0f   /* cartsmooth 0.42: the UGC's 0.35 x 1.2, slightly glossier */, reflOcc = 1f, reflLobe = 0f, spotSpec = 1f, reflT0 = 0f, reflT1 = 1f, ctlPolish = 1f, ctlSnap = 1f, plugSeat = 1f, cableSmooth = 3f, cableBend = 0f, ctlAutoPlug = 1f, vrLift = 4f /* look.txt vrlift, default 4 */, trailBright = TrailBrightDefault, imagerTrail = ImagerTrailDefault, imagerGlow = ImagerGlowDefault, imagerTrailLen = ImagerTrailLenDefault, motorSpinDown = MotorSpinDownDefault, imagerStart = -1f, overlayLum = OverlayLumDefault, spinUpDark = 1f, cableRoute = 1f /* the cable router */, cableDensity = 1f /* EmuVR's particle spacing */;
    public static int Version { get { return version; } }
    public static void Poll() { float t = Time.unscaledTime; if (t < nextPoll) return; nextPoll = t + 1f; Read(); }
    static float nextPoll;
    public static float rough = 0.06f, wave = 0.3f, l1 = 60f, l2 = 20f, mix = 0.5f, f0 = 0.045f, baseGrey = 0.15f;
#if !NO_WALLMIRROR
    public static float wallMirror = 1f, wallBlur = 1.0f, wallWave = 1.0f;   // the blurred wavy mirror on the walls, on by default: look.txt wallmirror=0 switches it off, wallblur (mm) / wallwave (x) tune it
#endif
    const string FILE = "UserData/VectrexStereo/look.txt";
    static DateTime stamp = DateTime.MinValue; static float next, nextScan; static int version, logs;
    static readonly Dictionary<int, int> setAt = new Dictionary<int, int>();
    public static string Describe() { return string.Format(CultureInfo.InvariantCulture, "rough {0}, wave {1} deg, l1 {2} / l2 {3} mm, mix {4}, F0 {5}, base {6}", rough, wave, l1, l2, mix, f0, baseGrey)
#if !NO_WALLMIRROR
        + string.Format(CultureInfo.InvariantCulture, "; T881 wall mirror {0}, blur {1} mm, waves x {2}", wallMirror, wallBlur, wallWave)
#endif
        + string.Format(CultureInfo.InvariantCulture, "; black parts albedo sRGB {0}, F0 {1}, roughness {2}; plugs two-sided {3}", blackAlb, blackF0, blackRough, plugFix); }
    static void Read() {
        try {
            if (!pushed) CorePush();   // the core's defaults also when there is no look.txt
            if (!System.IO.File.Exists(FILE)) return; var s = System.IO.File.GetLastWriteTimeUtc(FILE); if (s == stamp) return; stamp = s;
            Motor.level = 1f; vrLift = 4f; trailBright = TrailBrightDefault; imagerTrail = ImagerTrailDefault; imagerGlow = ImagerGlowDefault; imagerTrailLen = ImagerTrailLenDefault; motorSpinDown = MotorSpinDownDefault; imagerStart = -1f; overlayLum = OverlayLumDefault; spinUpDark = 1f; cableRoute = 1f; cableDensity = 1f;   /* vrlift default 4 */   // a key taken out of look.txt goes back to its default
            foreach (var raw in System.IO.File.ReadAllLines(FILE)) {
                var line = raw.Trim(); if (line.Length == 0 || line[0] == '#') continue;
                foreach (var kv in line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries)) {
                    int e = kv.IndexOf('='); float v; if (e < 0 || !float.TryParse(kv.Substring(e + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) continue;
                    switch (kv.Substring(0, e).ToLowerInvariant()) {
                        case "vrlift": vrLift = v; break; case "trailbright": trailBright = v; break; case "imagertrail": imagerTrail = v; break; case "imagerglow": imagerGlow = v; break; case "imagertraillen": imagerTrailLen = v; break; case "motorspindown": motorSpinDown = v; break; case "imagerstart": imagerStart = v; break; case "overlaylum": overlayLum = v; break; case "spinupdark": spinUpDark = v; break; case "cableroute": cableRoute = v; break; case "cabledensity": cableDensity = v; break;
                        case "absrough": rough = v; break; case "abswave": wave = v; break; case "absl1": l1 = v; break; case "absl2": l2 = v; break;
                        case "absmix": mix = v; break; case "absf0": f0 = v; break; case "absbase": baseGrey = v; break; case "edgeior": PhosphorEdge.IOR = v; break;
                        case "plugfix": plugFix = v; break; case "hood": hood = v; break; case "shade": shade = v; break; case "simple": simple = v; break; case "glassmode": glassMode = v; break; case "refr": refr = v; break; case "liveprobe": liveProbe = v; break; case "hold": hold = v; break; case "livepar": livePar = v; break; case "holdlog": holdLog = v; break; case "peelbake": peelBake = v; break; case "peelaa": peelAA = v; break; case "holdtau": holdTau = v; break; case "holdglobal": holdGlobal = v; break; case "holdmin": holdMin = v; break; case "holdmax": holdMax = v; break; case "holdcapkg": holdCapKg = v; break; case "livebg": liveBg = v; break; case "casewear": wear = v; break; case "casewearglossy": wearGlossy = v; break; case "glasswear": wearGlass = v; break; case "casewearswap": wearSwap = v; break; case "cartwear": cartWear = v; break; case "cartdensity": cartDensity = v; break; case "cartsmooth": cartSmooth = v; break; case "reflocc": reflOcc = v; break; case "refllobe": reflLobe = v; break; case "reflt0": reflT0 = v; break; case "reflt1": reflT1 = v; break; case "ctlpolish": ctlPolish = v; break; case "ctlsnap": ctlSnap = v; break; case "ctlautoplug": ctlAutoPlug = v; break; case "plugseat": plugSeat = v; break; case "cablesmooth": cableSmooth = v; break; case "cablebend": cableBend = v; break; case "spotspec": spotSpec = v; break; case "cartwhite": cartWhite = v; break; case "ctlwear": ctlWear = v; break; case "ctlwearglossy": ctlWearGlossy = v; break;   /* not "wear": that key is the overlay's scratch wear (Overlays.Look) */ case "probesec": probeSec = v; break; case "proberes": probeRes = v; break; case "distres": distRes = v; break; case "edgeaa": edgeAA = v; break; case "bgres": bgRes = v; break; case "labelwear": labelGain = v; break; case "reflsync": reflSync = v; break; case "liverefl": liveRefl = v; break; case "nopush": noPush = v; break; case "nopushdbg": noPushDbg = v; break; case "simplegrey": simpleGrey = v; break; case "motor": Motor.level = v; break; case "blackalb": blackAlb = v; break; case "blackf0": blackF0 = v; break; case "blackrough": blackRough = v; break;
#if !NO_WALLMIRROR
                        case "wallmirror": wallMirror = v; break; case "wallblur": wallBlur = v; break; case "wallwave": wallWave = v; break;
#endif
                    }
                }
            }
            version++; MelonLogger.Msg("glossy ABS: " + Describe()); CorePush();
        } catch (Exception e) { if (logs++ < 3) MelonLogger.Msg("glossy ABS: cannot read " + FILE + " - " + e.Message); }
    }
    // The Vectrex core (Vectrex_EMU) reads vrlift / trailbright from a look file, else from its RetroArch options. It takes the look file from the
    // environment variable VECTREX_LOOK_TXT when that is set, and RetroArch, started by EmuVR, inherits EmuVR's environment: the mod writes
    // UserData/VectrexStereo/look_core.txt with the two keys (look.txt's values when it has them, else the defaults 4 / 0.5) and points
    // VECTREX_LOOK_TXT at it before any game starts. look.txt itself is never written; the core re-reads the file when its time or size
    // changes (about once a second).
    // look.txt imagerglow / imagertrail / imagertraillen: the 3D Imager picture's glow, trail brightness and trail length - written into
    // look_core.txt too; the core (build 0.42) applies them in 3D Imager games only (an older core ignores them). Checked by CoreTick every 0.25 s.
    public const float ImagerTrailDefault = 0.2f;
    public const float ImagerGlowDefault = 0f, ImagerTrailLenDefault = 0.15f;
    public const float TrailBrightDefault = 0.5f;   // (at vrlift 4 the lift brightens the trail too; 0.5 looks right there)
    public const float MotorSpinDownDefault = 12f;   // look.txt motorspindown: seconds the 3D Imager's disc takes to coast to a stop after the game stops (a flywheel) (VectrexMotor.cs); imagerstart (default -1): the standing disc's angle (VectrexImagerStart.cs)
    // look.txt overlaylum 0..1: how much of a white line's luminance an overlay's coloured film keeps where the picture behind it is lit
    // (VectrexStereo/Sheet's _LumKeep; 0 = the plain film). Set on every sheet material by Overlays.
    public const float OverlayLumDefault = 1f;
    static float nextCore;   // imagerTrail / overlayLum are declared with the other keys above
    public static void CoreTick() { if (Time.unscaledTime < nextCore) return; nextCore = Time.unscaledTime + 0.25f; CorePush(); }
    static bool pushed; static string coreLook;
    static void CorePush() {
        try {
            var path = System.IO.Path.GetFullPath("UserData/VectrexStereo/look_core.txt");
            float tb = trailBright;   // the same in 3D Imager games: their trail is cleaned in the picture pass (VectrexImagerClean.cs)
            var text = "# VectrexStereo (v2w8f): the Vectrex core's vrlift / trailbright - look.txt's values when it has them, else the defaults. Written by the mod; the core reads this file (VECTREX_LOOK_TXT). Edit look.txt, not this file.\r\n"
                + "vrlift=" + vrLift.ToString("R", CultureInfo.InvariantCulture) + " trailbright=" + tb.ToString("R", CultureInfo.InvariantCulture)
                + " imagerglow=" + imagerGlow.ToString("R", CultureInfo.InvariantCulture) + " imagertrail=" + imagerTrail.ToString("R", CultureInfo.InvariantCulture)
                + " imagertraillen=" + imagerTrailLen.ToString("R", CultureInfo.InvariantCulture) + "\r\n";
            if (text != coreLook) { if (!System.IO.File.Exists(path) || System.IO.File.ReadAllText(path) != text) System.IO.File.WriteAllText(path, text); coreLook = text; MelonLogger.Msg("core look: vrlift " + vrLift.ToString("0.##", CultureInfo.InvariantCulture) + ", trailbright " + trailBright.ToString("0.##", CultureInfo.InvariantCulture) + ", 3D Imager glow " + imagerGlow.ToString("0.###", CultureInfo.InvariantCulture) + " trail " + imagerTrail.ToString("0.###", CultureInfo.InvariantCulture) + " length " + imagerTrailLen.ToString("0.###", CultureInfo.InvariantCulture) + " -> " + path); }
            if (!pushed) { System.Environment.SetEnvironmentVariable("VECTREX_LOOK_TXT", path); pushed = true; MelonLogger.Msg("core look: VECTREX_LOOK_TXT = " + System.Environment.GetEnvironmentVariable("VECTREX_LOOK_TXT") + " (the core reads it; RetroArch inherits EmuVR's environment)"); }
        } catch (Exception e) { if (logs++ < 3) MelonLogger.Msg("core look: " + e.Message); pushed = true; }
    }
    // the walls' CaseABS material
    public static void Set(Material m, bool wall) {
        if (m == null) return;
        m.SetFloat("_Roughness", rough); m.SetFloat("_WaveDeg", wave); m.SetFloat("_WaveL1", l1); m.SetFloat("_WaveL2", l2); m.SetFloat("_WaveMix", mix); m.SetFloat("_F0", f0); m.SetFloat("_Base", baseGrey);
#if !NO_WALLMIRROR
        m.SetFloat("_Mirror", wallMirror); m.SetFloat("_MirBlur", wallBlur); m.SetFloat("_MirWave", wallWave);
#else
        m.SetFloat("_Mirror", 0f);
#endif
    }
    // the case plastic's glossy zones on the CAD consoles - every second, and again when look.txt changes
    public static void Tick(IEnumerable<MonoBehaviour> consoles) {
        float t = Time.unscaledTime; if (t < next) return; next = t + 1f; Read();
        bool scan = t >= nextScan; if (scan) nextScan = t + 5f;
        int n = 0;
        foreach (var sc in consoles) {
            if (sc == null || !Sheet.IsCad(sc.transform)) continue;
            foreach (var r in sc.transform.root.GetComponentsInChildren<Renderer>(true)) {
                foreach (var m in r.sharedMaterials) {
                    if (m == null || m.shader == null || !m.shader.name.StartsWith("Vectrex/CasePlastic") || !m.HasProperty("_AbsRough")) continue;
                    int id = m.GetInstanceID(), at; if (setAt.TryGetValue(id, out at) && at == version) continue;
                    m.SetFloat("_AbsRough", rough); m.SetFloat("_AbsWave", wave); m.SetFloat("_AbsL1", l1); m.SetFloat("_AbsL2", l2); m.SetFloat("_AbsMix", mix); m.SetFloat("_AbsF0", f0); m.SetFloat("_AbsBase", baseGrey);
                    setAt[id] = version; n++;
                }
            }
        }
        if (n > 0 && logs++ < 20) MelonLogger.Msg("glossy ABS: values set on " + n + " case material(s) - " + Describe());
    }
}
// BlackLook: the CAD console's black parts - case_black (the hole bottoms, the vent and slot floors, the disc behind the knob) and
// tube_surround (the void around the tube's glass) - go from the UGC's unlit black to VectrexStereo/CaseBlack: lit, opaque, two-sided,
// casting and receiving shadows; look.txt blackalb (sRGB 0..40), blackf0 (0..0.04), blackrough (0..1).
public static class BlackLook {
    static Shader sh; static bool tried; static Material mat; static int setV = -1, logs; static float nextScan;
    static readonly HashSet<int> done = new HashSet<int>(); static readonly List<Material> ugcMats = new List<Material>(); static float lin = 0.00243f;
    static readonly List<Renderer> insides = new List<Renderer>(); static readonly Dictionary<Renderer, Renderer> plugOf = new Dictionary<Renderer, Renderer>(); static Material insideMat; static bool insideLooked; static int fixes;
    // The DE-9 plug EmuVR shows in our ports (the plugged controller's ctl_de9_plug and its materials) is open at its cable exit and its +x
    // steps face inwards, so the view went past it into the case. A two-sided copy is built from PlugData and swapped in, same 3 submeshes.
    static Mesh two; static bool twoTried; static float nextPlug; static int plugLogs; static readonly Dictionary<int, Mesh> origOf = new Dictionary<int, Mesh>();
    static Mesh TwoSided() {   // ctl_de9_plug from PlugData, with every triangle added again reversed and its normals flipped, in the same submesh
        if (two != null || twoTried) return two; twoTried = true;
        try {
            byte[] raw; using (var gz = new System.IO.Compression.GZipStream(new System.IO.MemoryStream(Convert.FromBase64String(PlugData.GZ)), System.IO.Compression.CompressionMode.Decompress)) using (var ms = new System.IO.MemoryStream()) { var buf = new byte[65536]; int n; while ((n = gz.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n); raw = ms.ToArray(); }
            var br = new System.IO.BinaryReader(new System.IO.MemoryStream(raw)); var mg = new string(br.ReadChars(4)); if (mg != "VXP1") throw new Exception("not VXP1");
            int nv = br.ReadInt32(), ns = br.ReadInt32(), hasUV = br.ReadInt32(), hasTg = br.ReadInt32();
            var V = new Vector3[nv * 2]; var N = new Vector3[nv * 2];
            for (int i = 0; i < nv; i++) { V[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()); V[i + nv] = V[i]; }
            for (int i = 0; i < nv; i++) { N[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()); N[i + nv] = -N[i]; }
            Vector2[] UV = null; if (hasUV != 0) { UV = new Vector2[nv * 2]; for (int i = 0; i < nv; i++) { UV[i] = new Vector2(br.ReadSingle(), br.ReadSingle()); UV[i + nv] = UV[i]; } }
            Vector4[] TG = null; if (hasTg != 0) { TG = new Vector4[nv * 2]; for (int i = 0; i < nv; i++) { TG[i] = new Vector4(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle()); TG[i + nv] = new Vector4(-TG[i].x, -TG[i].y, -TG[i].z, TG[i].w); } }
            var m = new Mesh { name = "ctl_de9_plug_2s" }; m.vertices = V; m.normals = N; if (UV != null) m.uv = UV; if (TG != null) m.tangents = TG; m.subMeshCount = ns; int tris = 0;
            for (int k = 0; k < ns; k++) { int c = br.ReadInt32(); var T = new int[c * 2]; for (int q = 0; q < c; q++) T[q] = br.ReadInt32(); for (int q = 0; q < c; q += 3) { T[c + q] = T[q] + nv; T[c + q + 1] = T[q + 2] + nv; T[c + q + 2] = T[q + 1] + nv; } m.SetTriangles(T, k); tris += c / 3; }
            m.RecalculateBounds(); two = m; MelonLogger.Msg("plugs: the two-sided ctl_de9_plug made - " + nv + " -> " + nv * 2 + " v, " + tris + " -> " + tris * 2 + " t, " + ns + " submeshes");
        } catch (Exception e) { MelonLogger.Error("plugs: " + e.Message); two = null; }
        return two;
    }
    // Swaps the two-sided copy in for EmuVR's ctl_de9_plug in our ports, every half second: same 3 submeshes and vertex order, EmuVR's
    // materials kept, the UGC's own plug unchanged. plugfix=0 puts EmuVR's mesh back.
    static void Plugs(IEnumerable<MonoBehaviour> consoles) {
        float t = Time.unscaledTime; if (t < nextPlug) return; nextPlug = t + 0.5f;
        foreach (var sc in consoles) {
            if (sc == null || !Sheet.IsCad(sc.transform)) continue; var root = sc.transform.root;
            for (int c = 0; c < root.childCount; c++) {
                var port = root.GetChild(c); if (!port.name.StartsWith("Controller Port")) continue;
                foreach (var mf in port.GetComponentsInChildren<MeshFilter>(true)) {
                    var m = mf.sharedMesh; if (m == null) continue;
                    if (AbsLook.plugFix < 0.5f) { Mesh orig; if (m.name == "ctl_de9_plug_2s" && origOf.TryGetValue(mf.GetInstanceID(), out orig) && orig != null) { mf.sharedMesh = orig; if (plugLogs++ < 12) MelonLogger.Msg("plugs: " + port.name + "/" + mf.name + " - back to EmuVR's ctl_de9_plug (plugfix=0)"); } continue; }
                    if (m.name != "ctl_de9_plug") continue; var tw = TwoSided(); if (tw == null || m.vertexCount * 2 != tw.vertexCount || m.subMeshCount != tw.subMeshCount) continue;
                    origOf[mf.GetInstanceID()] = m; mf.sharedMesh = tw; if (plugLogs++ < 12) MelonLogger.Msg("plugs: " + root.name + "/" + port.name + "/" + mf.name + " - ctl_de9_plug -> its two-sided copy (active " + mf.gameObject.activeInHierarchy + ")");
                }
            }
        }
    }
    static void Insides() {   // every tick: each plug's inside keeps the black inside material on every submesh
        if (insides.Count == 0) return;
        if (insideMat == null && !insideLooked) {
            insideLooked = true;
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>()) if (m != null && m.name == "ctl_de9_plug_inside" && m.shader != null && m.shader.name == "Vectrex/CaseBlack") { insideMat = m; break; }
            if (insideMat == null && sh != null) { insideMat = new Material(sh) { name = "vectrex_plug_inside" }; insideMat.SetFloat("_Cull", 1f); }
            if (insideMat != null) { ugcMats.Add(insideMat); Apply(insideMat); MelonLogger.Msg("black parts: the plugs' inside material - " + insideMat.name + " / " + insideMat.shader.name + ", cull " + insideMat.GetFloat("_Cull")); }
        }
        if (insideMat == null) return;
        foreach (var r in insides) {
            if (r == null) continue;
            Renderer src; if (!plugOf.TryGetValue(r, out src) || src == null) { src = null; var par = r.transform.parent; string bn = r.name.Substring(0, r.name.Length - "_inside".Length);
                if (par != null) for (int c = 0; c < par.childCount; c++) { var ch = par.GetChild(c); if (ch.name == bn) { src = ch.GetComponent<Renderer>(); break; } } plugOf[r] = src; }
            bool show = src != null && src.enabled && src.gameObject.activeInHierarchy;   // the inside shows only while EmuVR shows the plug, where the plug is
            if (src != null) { var a = r.transform; var b = src.transform; if (a.localPosition != b.localPosition || a.localRotation != b.localRotation || a.localScale != b.localScale) { a.localPosition = b.localPosition; a.localRotation = b.localRotation; a.localScale = b.localScale; } }
            if (r.enabled != show) { r.enabled = show; if (fixes++ < 8) MelonLogger.Msg("black parts: " + (r.transform.parent != null ? r.transform.parent.name : "?") + "/" + r.name + " " + (show ? "on - the plug is in" : "off - no plug")); }
            int n = 1;   // one submesh: the UGC's own single-submesh copy of the plug
            var cur = r.sharedMaterials; bool ok = cur.Length == n; if (ok) foreach (var m in cur) if (m != insideMat) { ok = false; break; }
            if (ok) continue; var arr = new Material[n]; for (int i = 0; i < n; i++) arr[i] = insideMat; r.sharedMaterials = arr;
            if (fixes++ < 8) MelonLogger.Msg("black parts: " + (r.transform.parent != null ? r.transform.parent.name : "?") + "/" + r.name + " - its material was " + (cur.Length > 0 && cur[0] != null ? cur[0].name : "none") + " (EmuVR's plug), set back to the black inside x " + n);
        }
    }
    static void Apply(Material m) { if (m == null) return; m.SetFloat("_Alb", lin); m.SetFloat("_F0", Mathf.Clamp(AbsLook.blackF0, 0f, 0.08f)); m.SetFloat("_Rough", Mathf.Clamp01(AbsLook.blackRough)); }
    public static void Tick(IEnumerable<MonoBehaviour> consoles) {
        try {
            AbsLook.Poll();
            if (sh == null && !tried) { tried = true; var b = EyeHalf.Bundle(); if (b != null) sh = b.LoadAsset<Shader>("Assets/Shader/VectrexCaseBlack.shader"); MelonLogger.Msg("black parts: shader " + (sh != null ? sh.name + ", supported " + sh.isSupported : "not in the bundle")); }
            if (sh == null) return;
            if (mat == null) mat = new Material(sh) { name = "vectrex_case_black" };
            if (setV != AbsLook.Version) {
                setV = AbsLook.Version; float a = Mathf.Clamp(AbsLook.blackAlb, 0f, 255f) / 255f; a = a <= 0.04045f ? a / 12.92f : Mathf.Pow((a + 0.055f) / 1.055f, 2.4f);
                lin = a; Apply(mat); foreach (var um in ugcMats) Apply(um);
                if (logs++ < 10) MelonLogger.Msg("black parts: albedo sRGB " + AbsLook.blackAlb + " (linear " + a.ToString("0.#####") + "), F0 " + AbsLook.blackF0 + ", roughness " + AbsLook.blackRough);
            }
            Insides(); Plugs(consoles);
            float t = Time.unscaledTime; if (t < nextScan) return; nextScan = t + 2f;
            foreach (var sc in consoles) {
                if (sc == null || !Sheet.IsCad(sc.transform)) continue;
                foreach (var r in sc.transform.root.GetComponentsInChildren<MeshRenderer>(true)) {
                    if (r.name.EndsWith("_inside") && !done.Contains(r.GetInstanceID())) {   // the plugs' insides: EmuVR sets the materials of everything under a plug when a controller connects, so they are kept black here
                        var m0 = r.sharedMaterial; if (insideMat == null && m0 != null && m0.shader != null && m0.shader.name == "Vectrex/CaseBlack") { insideMat = m0; ugcMats.Add(m0); Apply(m0); }
                        insides.Add(r); done.Add(r.GetInstanceID()); MelonLogger.Msg("black parts: " + r.name + " on " + sc.transform.root.name + " - the plug's inside, its material now " + (m0 != null && m0.shader != null ? m0.name + " / " + m0.shader.name : "none")); continue; }
                    if (!(r.name == "case_black" || r.name == "tube_surround" || r.name == "tube_trap") || done.Contains(r.GetInstanceID())) continue;
                    var own = r.sharedMaterial;   // the UGC's own Vectrex/CaseBlack (compiled into the console) is tuned in place; anything else, e.g. an older UGC's built-in Unlit/Color, is replaced by the bundle's
                    if (own != null && own.shader != null && (own.shader.name == "Vectrex/CaseBlack" || own.shader.name == "Vectrex/CaseBlackRO")) { ugcMats.Add(own); Apply(own); }   /* or its reflection-occlusion copy (VectrexReflOcc.cs) */ else r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided; r.receiveShadows = true;
                    r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes;
                    done.Add(r.GetInstanceID()); MelonLogger.Msg("black parts: " + r.name + " on " + sc.transform.root.name + " - lit black (" + r.sharedMaterial.shader.name + ", supported " + r.sharedMaterial.shader.isSupported + "), both sides, shadows");
                }
            }
        } catch (Exception e) { if (logs++ < 12) MelonLogger.Error("black parts: " + e); }
    }
}
}
