// VectrexStereo - scripted test of the CAD console (test aid: runs only when UserData\VectrexCad_test.txt exists, desktop mode).
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// The test room holds the old console and the CAD console, each with a cart and two controllers. Results are logged ("cadtest:"
// lines in MelonLoader\Latest.log) and photographed to UserData\cadtest_*.png, then EmuVR quits:
//  - both consoles: pose, scale, renderer / collider bounds; the anchor and the case frame (CAD);
//  - the ports: EmuVR's GameSystem.cableSockets order (index = the player) with each socket's name, place and the controller in it;
//  - the cart: its pose against the System Socket, its colliders' penetration into the console's;
//  - powered on: RetroArch running, the picture's size (the core's crop), the screen aspect;
//  - the overlay: the sheet's and the hand-overlay socket's pose against the anchor;
//  - photos: each console from the front and its screen close up;
//  - drops: boxes over the CAD console's hood, rear (tube) cover and ledge, their rest after 4 s.
using System; using System.Collections; using System.Collections.Generic; using System.Linq; using System.Reflection;
using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class CadTest {
    const string FLAG = "UserData/VectrexCad_test.txt";
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static float t0 = -1; static int stage; static readonly List<GameObject> drops = new List<GameObject>(); static readonly List<Vector3> dropStart = new List<Vector3>();
    static Type T(string n) { foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { var t = a.GetType(n); if (t != null) return t; } return null; }
    static void L(string s) { MelonLogger.Msg("cadtest: " + s); }
    static string V(Vector3 v) { return string.Format("({0:F1}, {1:F1}, {2:F1})", v.x, v.y, v.z); }
    static List<Component> Consoles() {
        var r = new List<Component>(); if (Overlays.tGameSystem == null) return r;
        foreach (var o in UnityEngine.Object.FindObjectsOfType(Overlays.tGameSystem)) { var c = o as Component; if (c != null && Sheet.IsConsole(c.gameObject)) r.Add(c); }
        return r;
    }
    static string Tag(Component c) { return (Sheet.IsCad(c.transform) ? "CAD" : "OLD") + " " + c.gameObject.name; }
    public static void Tick() {
        if (!System.IO.File.Exists(FLAG)) return;
        try {
            if (t0 < 0) { t0 = Time.unscaledTime; L("armed - waiting for the room"); }
            float t = Time.unscaledTime - t0; var cons = Consoles();
            if (stage == 0 && t > 25) { stage = 1; Survey(cons); }
            if (stage == 2 && t > 74 && !fxDone) { fxDone = true; PostFx(cons); }
            if (handDone && t > 58 && t < 90 && t >= nextPose) { nextPose = t + 5f; PoseLog(cons, t); }   // (the overlay held - every 5 s for 30 s)
            if (handDone && t > 89 && !takeOff) { takeOff = true; foreach (var c in cons) { var sk = Overlays.SocketFor(c); var med = Overlays.MediumOn(sk); bool ok = Overlays.TestTakeOff(sk);
                    L(Tag(c) + ": overlay taken off - " + (ok ? "the socket empty" : "STILL ATTACHED") + (med != null ? ", the overlay object at " + V(InRef(c, sk, med.transform.position)) + " mm in " + RefName(c) : ""));
                    if (med != null) MelonCoroutines.Start(AfterOff(c, sk, med)); } }
            if (stage == 2 && t > 62 && !grabDone && System.IO.File.Exists("UserData/VectrexCad_grab.txt")) { grabDone = true; MelonCoroutines.Start(Grab(cons)); }
            if (stage == 2 && t > 52 && !handDone && System.IO.File.Exists("UserData/VectrexCad_manualoverlay.txt")) { handDone = true;   // (an overlay put on by hand on each console)
                foreach (var c in cons) { var sk = Overlays.SocketFor(c); string stem = Sheet.IsCad(c.transform) ? "Armor Attack" : "Scramble";
                    L(Tag(c) + ": overlay by hand - " + stem + (sk != null ? "" : " (no overlay socket!)")); if (sk != null) MelonCoroutines.Start(Overlays.TestPlaceByHand(sk, stem)); } }
            if (stage == 2 && t > 70 && handDone && !handLogged) { handLogged = true;
                foreach (var c in cons) { var cf = Chan.For(c.transform); string ov = ""; try { ov = cf != null && cf.ovl != null ? System.IO.File.ReadAllText(cf.ovl).Trim() : "?"; } catch { }
                    L(Tag(c) + ": its overlay file " + (cf != null && cf.ovl != null ? System.IO.Path.GetFileName(cf.ovl) : "?") + " = '" + ov + "' (2nd number: 1 = by hand)"); } }
            if (stage == 1 && t > 30) { stage = 2; foreach (var c in cons) if (!Running(c)) { L(Tag(c) + ": not running - switching on"); Mod.SwitchOn(c); } }
            if (stage == 2 && t > 75) { stage = 3; Picture(cons); Photos(cons); }
            if (stage == 3 && t > 80) { stage = 4; Drop(cons); }
            if (stage == 4 && t > 86) { stage = 5; Rest(cons); }
            if (stage == 5 && t > 88) { stage = 51; foreach (var c in cons) Mod.SwitchOff(c); L("switched off - the cores unload"); }   // (the cores print their timing on unload)
            if (stage == 51 && t > (takeOff ? 122 : 98)) { stage = 6; L("done"); Application.Quit(); }   // (30 s after the take-off at 89 s)
            if (t > 240 && stage < 6) { L("timeout at stage " + stage); stage = 6; Application.Quit(); }
        } catch (Exception e) { L("error at stage " + stage + ": " + e); stage = 6; Application.Quit(); }
    }
    static bool Running(Component gs) {
        var fRa = Overlays.tGameSystem.GetField("retroarch", F); var ra = fRa != null ? fRa.GetValue(gs) : null;
        var fr = ra != null ? ra.GetType().GetField("isRunning", F) : null; var v = fr != null ? fr.GetValue(ra) : null; return v is bool && (bool) v;
    }
    static bool fxDone, handDone, handLogged, grabDone, takeOff; static float nextPose;
    // The TV texture over 30 consecutive Unity frames per console (a 60 Hz card game into EmuVR: the hold cadence, tearing) -
    // UserData/cadtest_grab_<tag>_<n>.png (scaled to 480 px wide) and per frame: Unity's frame time, the picture's hash, new or held
    // (the overlay once off - where it goes in the next 3 s, how fast, and whether it overlaps the console's colliders: a push shows here)
    static IEnumerator AfterOff(Component c, Component sk, Component med) {
        // (frame by frame for the first 0.4 s - does EmuVR move it on detach (a jump) or does it fall; what its box touches)
        { var bx = med.GetComponentInChildren<BoxCollider>(); bool stopLogged = false; float tEnd = Time.unscaledTime + 0.4f; int fr = 0; Vector3 last = med.transform.position;
          while (Time.unscaledTime < tEnd && med != null) {
              var rb = med.GetComponentInParent<Rigidbody>(); string hit = "";
              if (bx != null) { var cs = Physics.OverlapBox(bx.bounds.center, bx.bounds.extents * 0.999f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Where(k => !k.transform.IsChildOf(med.transform) && k.transform.IsChildOf(c.transform)).Select(k => k.name).Distinct().Take(6).ToArray(); hit = cs.Length + (cs.Length > 0 ? " (" + string.Join(", ", cs) + ")" : ""); }
              var d = InRef(c, sk, med.transform.position);
              if (bx != null && fr <= 14) {   // (EmuVR's DetachingCollisionDisabler keeps the overlay's collisions with the console off until its trigger copy touches NO console collider for 50 ms - which console colliders does the sheet's own oriented box touch, each frame)
                  var ls = bx.transform.lossyScale; var he = Vector3.Scale(bx.size, ls) * 0.5f; var ce = bx.transform.TransformPoint(bx.center);
                  var tc = Physics.OverlapBox(ce, he, bx.transform.rotation, ~0, QueryTriggerInteraction.Ignore).Where(k => k.attachedRigidbody != null && k.attachedRigidbody.gameObject == c.gameObject && !k.transform.IsChildOf(med.transform)).ToArray();
                  L(Tag(c) + ": frame " + fr + " the sheet (" + V(Vector3.Scale(bx.size, ls) * 1000) + " mm) touches " + tc.Length + " console colliders: " + string.Join(" | ", tc.Take(10).Select(k => V(c.transform.InverseTransformPoint(k.bounds.min) * 1000) + ".." + V(c.transform.InverseTransformPoint(k.bounds.max) * 1000)).ToArray())); }
              L(Tag(c) + ": frame " + fr + " dt " + (Time.deltaTime * 1000).ToString("F1") + " ms: at " + V(d) + ", step " + ((med.transform.position - last).magnitude * 1000).ToString("F1") + " mm, rb " + (rb != null ? rb.name + " kin " + rb.isKinematic + " v " + (rb.velocity.magnitude * 1000).ToString("F0") : "none") + ", parent " + (med.transform.parent != null ? med.transform.parent.name : "-") + ", box touches " + hit);
              float stepMm = (med.transform.position - last).magnitude * 1000;
              if (bx != null && (fr == 0 || (fr > 1 && stepMm < 1.0f && !stopLogged))) { if (fr > 1) stopLogged = true;
                  var all = Physics.OverlapBox(bx.bounds.center, bx.bounds.extents * 1.02f, Quaternion.identity, ~0, QueryTriggerInteraction.Collide).Where(k => !k.transform.IsChildOf(med.transform)).ToArray();
                  L(Tag(c) + ": frame " + fr + " - the overlay (layer " + LayerMask.LayerToName(bx.gameObject.layer) + " " + bx.gameObject.layer + ") touches " + all.Length + ": " + string.Join(" | ", all.Take(14).Select(k => k.name + "/" + (k.transform.parent != null ? k.transform.parent.name : "-") + " " + k.GetType().Name + " L" + k.gameObject.layer + (k.isTrigger ? " trig" : "") + (Physics.GetIgnoreLayerCollision(bx.gameObject.layer, k.gameObject.layer) ? " LAYER-OFF" : "") + " y " + (k.bounds.min.y * 1000).ToString("F0") + ".." + (k.bounds.max.y * 1000).ToString("F0")).ToArray())); }
              last = med.transform.position; fr++; yield return new WaitForFixedUpdate(); } }
        { var mc0 = med.GetComponentsInChildren<Collider>().Where(k => k.enabled && !k.isTrigger).ToArray(); var cc0 = c.GetComponentsInChildren<Collider>().Where(k => k.enabled && !k.isTrigger && !k.transform.IsChildOf(med.transform)).ToArray();   // (by hierarchy: while attached the overlay shares the console's rigidbody)
          foreach (var a in mc0) L(Tag(c) + ": the overlay's collider " + a.GetType().Name + " '" + a.name + "' bounds " + V(c.transform.InverseTransformPoint(a.bounds.min) * 1000) + " .. " + V(c.transform.InverseTransformPoint(a.bounds.max) * 1000) + " mm (root local)");
          var hits = new List<KeyValuePair<float, string>>();
          foreach (var a in mc0) foreach (var b in cc0) { Vector3 dir; float dist; if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out dir, out dist))
              hits.Add(new KeyValuePair<float, string>(dist, "'" + b.name + "' " + (dist * 1000).ToString("F2") + " mm, push " + c.transform.InverseTransformDirection(dir).ToString("F2") + ", its bounds " + V(c.transform.InverseTransformPoint(b.bounds.min) * 1000) + " .. " + V(c.transform.InverseTransformPoint(b.bounds.max) * 1000))); }
          hits.Sort((x, y) => y.Key.CompareTo(x.Key));
          L(Tag(c) + ": at release the overlay overlaps " + hits.Count + " console colliders" + (hits.Count > 0 ? ": " + string.Join(" | ", hits.Take(6).Select(h => h.Value).ToArray()) : "")); }
        var mcols = med.GetComponentsInChildren<Collider>().Where(k => k.enabled && !k.isTrigger).ToArray(); var ccols = c.GetComponentsInChildren<Collider>().Where(k => k.enabled && !k.isTrigger && !k.transform.IsChildOf(med.transform)).ToArray();
        float tOff = Time.unscaledTime;   // (also at 10 s and 30 s - the pass is "at rest at 30 s")
        foreach (var dt in new[] { 0.2f, 1f, 3f, 10f, 30f }) {
            while (Time.unscaledTime < tOff + dt) yield return null;
            if (med == null) { L(Tag(c) + ": overlay gone"); yield break; }
            float pen = 0; foreach (var a in mcols) foreach (var b in ccols) { Vector3 dir; float dist; if (Physics.ComputePenetration(a, a.transform.position, a.transform.rotation, b, b.transform.position, b.transform.rotation, out dir, out dist) && dist > pen) pen = dist; }
            var rb = med.GetComponentInParent<Rigidbody>(); var d = InRef(c, sk, med.transform.position);
            L(Tag(c) + ": " + dt.ToString("F1") + " s after taking it off - at " + V(d) + " mm in " + RefName(c) + ", speed " + (rb != null ? (rb.velocity.magnitude * 1000).ToString("F1") : "?") + " mm/s, overlap with the console's colliders " + (pen * 1000).ToString("F2") + " mm");
        }
    }
    // (the CAD console's poses in its overlay anchor frame; the old console has no anchor - its overlay socket's own frame)
    static Transform RefT(Component c, Component sk) { var a = Sheet.Anchor(c.transform); return a != null ? a : sk.transform; }
    static string RefName(Component c) { return Sheet.Anchor(c.transform) != null ? "the anchor frame" : "the socket frame"; }
    static Vector3 InRef(Component c, Component sk, Vector3 w) { var r = RefT(c, sk); return r.InverseTransformPoint(w) * 1000 * r.lossyScale.x; }
    static void PoseLog(List<Component> cons, float t) {
        foreach (var c in cons) {
            var sk = Overlays.SocketFor(c); var med = Overlays.MediumOn(sk);
            if (med == null) { L(Tag(c) + ": t " + t.ToString("F0") + " s - no overlay on its socket"); continue; }
            var d = InRef(c, sk, med.transform.position); var rb = med.GetComponentInParent<Rigidbody>();
            L(Tag(c) + ": t " + t.ToString("F0") + " s - overlay " + med.name + " at " + V(d) + " mm in " + RefName(c) + ", " + Quaternion.Angle(med.transform.rotation, sk.transform.rotation).ToString("F3") + " deg off the socket"
              + (rb != null ? ", rigidbody kinematic " + rb.isKinematic + ", speed " + (rb.velocity.magnitude * 1000).ToString("F2") + " mm/s" : ""));
        }
    }
    static IEnumerator Grab(List<Component> cons) {
        var texs = new List<KeyValuePair<string, Texture>>();
        foreach (var c in cons) { var sc = c.GetComponent(T("ScreenController")); var tex = Mod.fTexS != null && sc != null ? Mod.fTexS.GetValue(sc) as Texture : null; if (tex != null) texs.Add(new KeyValuePair<string, Texture>(Sheet.IsCad(c.transform) ? "cad" : "old", tex)); }
        var last = new Dictionary<string, string>(); var log = new System.Text.StringBuilder();
        for (int n = 0; n < 30; n++) {
            yield return new WaitForEndOfFrame();
            foreach (var kv in texs) {
                var tex = kv.Value; int fw = 480, fh = Mathf.Max(1, tex.height * fw / tex.width); var rt = RenderTexture.GetTemporary(fw, fh, 0);
                Graphics.Blit(tex, rt); var prev = RenderTexture.active; RenderTexture.active = rt; var ft = new Texture2D(fw, fh, TextureFormat.RGB24, false);
                ft.ReadPixels(new Rect(0, 0, fw, fh), 0, 0); ft.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
                var px = ft.GetRawTextureData(); uint h = 2166136261; for (int i = 0; i < px.Length; i += 7) { h ^= px[i]; h *= 16777619; }
                string hs = h.ToString("x8"), was; bool held = last.TryGetValue(kv.Key, out was) && was == hs; last[kv.Key] = hs;
                System.IO.File.WriteAllBytes("UserData/cadtest_grab_" + kv.Key + "_" + n.ToString("00") + ".png", ImageConversion.EncodeToPNG(ft)); UnityEngine.Object.Destroy(ft);
                log.Append(kv.Key + " " + n + " dt " + (Time.unscaledDeltaTime * 1000).ToString("F2") + " ms " + hs + (held ? " held" : " NEW") + "; ");
            }
        }
        L("grab (30 Unity frames, the TV texture): " + log);
    }

    // Bloom diagnosis: where can bloom on the vectors come from - EmuVR's post-processing (Post Processing Stack v2:
    // every volume's Bloom), the cameras (HDR, their PostProcessLayer), EmuVR's own bloom setting, and each console screen's material
    // (any emission / intensity above 1 feeding the bloom). Read only; logged as "cadtest: fx ...".
    static object PV(object o, string n) { if (o == null) return null; var t = o.GetType(); var f = t.GetField(n, F); if (f != null) return f.GetValue(o); var p = t.GetProperty(n, F); return p != null ? p.GetValue(o, null) : null; }
    static string Par(object p) { var v = PV(p, "value"); var o = PV(p, "overrideState"); return (v == null ? "?" : v.ToString()) + (o is bool && !(bool) o ? " (not overridden)" : ""); }
    static void PostFx(List<Component> cons) {
        try {
            var tVol = T("UnityEngine.Rendering.PostProcessing.PostProcessVolume"); var tLay = T("UnityEngine.Rendering.PostProcessing.PostProcessLayer");
            L("fx: post-processing stack " + (tVol != null ? "found" : "NOT found"));
            if (tVol != null) foreach (var o in UnityEngine.Object.FindObjectsOfType(tVol)) {
                var v = o as Behaviour; var prof = PV(o, "profile") ?? PV(o, "sharedProfile");   // (the runtime profile - EmuVR's SetBloomIntensity writes there; the shared one is the asset)
                L("fx: volume '" + v.name + "' enabled " + v.enabled + ", active " + v.gameObject.activeInHierarchy + ", global " + PV(o, "isGlobal") + ", weight " + PV(o, "weight") + ", priority " + PV(o, "priority") + ", profile " + (prof != null ? ((UnityEngine.Object) prof).name : "none"));
                var settings = PV(prof, "settings") as IList; if (settings == null) continue;
                foreach (var st in settings) {
                    var nm = st.GetType().Name; string extra = "";
                    if (nm == "Bloom") extra = ": enabled " + Par(PV(st, "enabled")) + ", intensity " + Par(PV(st, "intensity")) + ", threshold " + Par(PV(st, "threshold")) + ", softKnee " + Par(PV(st, "softKnee")) + ", diffusion " + Par(PV(st, "diffusion")) + ", clamp " + Par(PV(st, "clamp")) + ", dirt " + Par(PV(st, "dirtIntensity"));
                    else extra = ": enabled " + Par(PV(st, "enabled"));
                    L("fx:   " + nm + " active " + PV(st, "active") + extra);
                }
            }
            foreach (var cam in Camera.allCameras) {
                var lay = tLay != null ? cam.GetComponent(tLay) as Behaviour : null;
                L("fx: camera '" + cam.name + "' HDR " + cam.allowHDR + " (rendering HDR " + cam.allowHDR + "), MSAA " + cam.allowMSAA + ", PostProcessLayer " + (lay != null ? "enabled " + lay.enabled + ", volumeLayer " + PV(lay, "volumeLayer") : "none") + ", stereo " + cam.stereoEnabled);
            }
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { if (a.GetName().Name != "Assembly-CSharp") continue;
                foreach (var ty in a.GetTypes()) foreach (var mi in ty.GetMethods(F)) if (mi.DeclaringType == ty && (mi.Name == "SetBloom" || mi.Name == "SetBloomIntensity" || mi.Name == "get_Bloom" || mi.Name == "SetDelayedBloom")) {
                    string val = ""; if (mi.Name == "get_Bloom" && mi.GetParameters().Length == 0) { try { object inst = mi.IsStatic ? null : UnityEngine.Object.FindObjectOfType(ty); val = " = " + mi.Invoke(inst, null); } catch (Exception e) { val = " (" + e.GetType().Name + ")"; } }
                    L("fx: EmuVR " + ty.FullName + "." + mi.Name + "(" + string.Join(", ", mi.GetParameters().Select(q => q.ParameterType.Name + " " + q.Name).ToArray()) + ")" + val); } }
            // (what EmuVR's bloom setting drives: GraphicSettingsManager / Settings fields; with UserData/VectrexCad_bloomoff.txt: EmuVR's own
            //  GraphicSettingsManager.SetBloomIntensity(0) before the photos - the volume's Bloom logged after)
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { if (a.GetName().Name != "Assembly-CSharp") continue;
                foreach (var tn in new[] { "GraphicSettingsManager", "Settings" }) { var ty = a.GetType(tn); if (ty == null) continue; var inst = typeof(UnityEngine.Object).IsAssignableFrom(ty) ? UnityEngine.Object.FindObjectOfType(ty) : null;
                    foreach (var fi in ty.GetFields(F)) { var nm = fi.Name.ToLowerInvariant(); if (tn == "Settings" && !nm.Contains("bloom")) continue; if (!fi.IsStatic && inst == null) continue;
                        object v; try { v = fi.GetValue(fi.IsStatic ? null : inst); } catch { continue; } var vs = v is UnityEngine.Object ? ((UnityEngine.Object) v).name + " (" + v.GetType().Name + ")" : v == null ? "null" : v.ToString();
                        L("fx: EmuVR " + tn + "." + fi.Name + " = " + vs); } }
                if (System.IO.File.Exists("UserData/VectrexCad_bloomoff.txt")) { var gs = a.GetType("GraphicSettingsManager"); var mi = gs != null ? gs.GetMethod("SetBloomIntensity", F) : null; object gi = gs != null ? UnityEngine.Object.FindObjectOfType(gs) : null; if (gi == null && gs != null) { var fi0 = gs.GetField("_instance", F); gi = fi0 != null ? fi0.GetValue(null) : null; }
                    if (mi != null && (mi.IsStatic || gi != null)) { mi.Invoke(mi.IsStatic ? null : gi, new object[] { 0f }); L("fx: EmuVR GraphicSettingsManager.SetBloomIntensity(0) called (the test's bloom-off photos)"); } } }
            if (tVol != null) foreach (var o in UnityEngine.Object.FindObjectsOfType(tVol)) { var prof = PV(o, "profile") ?? PV(o, "sharedProfile"); var settings = PV(prof, "settings") as IList; if (settings == null) continue;   // (the runtime profile - EmuVR's SetBloomIntensity writes there; the shared one is the asset)
                foreach (var st in settings) if (st.GetType().Name == "Bloom") L("fx: Bloom now: active " + PV(st, "active") + ", enabled " + Par(PV(st, "enabled")) + ", intensity " + Par(PV(st, "intensity"))); }
            foreach (var c in cons) foreach (var r in c.GetComponentsInChildren<Renderer>(true)) {
                if (r.name != "screen_mesh" && !r.name.StartsWith("screen_mesh")) continue;
                foreach (var m in r.sharedMaterials) { if (m == null) continue; var sb = new System.Text.StringBuilder();
                    var sh = m.shader;
                    foreach (var pn in new[] { "_Color", "_EmissionColor", "_Emission", "_Intensity", "_Brightness", "_Gain", "_Light", "_ScreenLight", "_Exposure", "_Bloom", "_Glow", "_Contrast", "_Saturation", "_Gamma", "_Scanlines", "_Curvature", "_Reflection", "_Smoothness", "_Glossiness", "_Metallic", "_Alpha", "_Mult", "_Boost", "_HDR", "_Lum", "_EmissionStrength", "_EmissionIntensity", "_ScreenIntensity" }) {
                        if (!m.HasProperty(pn)) continue;
                        bool isCol = pn.Contains("Color"); if (isCol) { var col = m.GetColor(pn); sb.Append(" " + pn + "=(" + col.r.ToString("0.###") + "," + col.g.ToString("0.###") + "," + col.b.ToString("0.###") + ")"); }
                        else { try { sb.Append(" " + pn + "=" + m.GetFloat(pn).ToString("0.###")); } catch { } } }
                    sb.Append(" | keywords: " + string.Join(" ", m.shaderKeywords) + " | queue " + m.renderQueue);
                    L("fx: " + Tag(c) + " screen material '" + m.name + "' shader '" + sh.name + "':" + sb); } }
        } catch (Exception e) { L("fx: error " + e); }
    }
    static void Survey(List<Component> cons) {
        L(cons.Count + " of our consoles in the room");
        var tCable = T("CableSocket"); var tPlug = T("CablePlug"); var fPlugSock = tPlug != null ? tPlug.GetField("socket", F) : null;
        var fSockets = Overlays.tGameSystem.GetField("cableSockets", F);
        foreach (var c in cons) {
            var rt = c.transform; Bounds rb = new Bounds(); bool first = true;
            foreach (var r in c.GetComponentsInChildren<MeshRenderer>(true)) { if (r.name.Contains("plug") || r.GetComponentInParent(tCable) != null) continue; if (first) { rb = r.bounds; first = false; } else rb.Encapsulate(r.bounds); }
            var cols = c.GetComponents<Collider>().Where(x => x.enabled && !x.isTrigger).ToArray(); Bounds cb = cols.Length > 0 ? cols[0].bounds : new Bounds(); foreach (var x in cols) cb.Encapsulate(x.bounds);
            L(Tag(c) + ": at " + V(rt.position * 1000) + " mm, scale " + rt.lossyScale.x.ToString("F4") + ", body " + V(rb.size * 1000) + " mm, " + cols.Length + " colliders " + V(cb.size * 1000) + " mm, running " + Running(c));
            var anc = Sheet.Anchor(rt); if (anc != null) L(Tag(c) + ": anchor at " + V(rt.InverseTransformPoint(anc.position) * 1000) + " mm (root local), forward " + rt.InverseTransformDirection(anc.forward).ToString("F3"));
            // the ports: EmuVR's own list (its index is the player), each socket's name, place, and the controller sitting in it
            var list = fSockets != null ? fSockets.GetValue(c) as IList : null;
            if (list != null) for (int i = 0; i < list.Count; i++) {
                var s = list[i] as Component; if (s == null) { L(Tag(c) + ": cableSockets[" + i + "] = null"); continue; }
                string plugged = "nothing";
                if (tPlug != null && fPlugSock != null) foreach (var o in UnityEngine.Object.FindObjectsOfType(tPlug)) { var p = o as Component; if (p != null && fPlugSock.GetValue(p) as Component == s) plugged = "plug '" + p.name + "' (" + (p.transform.IsChildOf(s.transform) ? "seated in the port" : "on its cable") + ")"; }
                var lp = rt.InverseTransformPoint(s.transform.position) * 1000 * rt.lossyScale.x;
                L(Tag(c) + ": cableSockets[" + i + "] (player " + (i + 1) + ") = '" + s.name + "' at x " + lp.x.ToString("F1") + " mm (" + (lp.x < 0 ? "the player's RIGHT" : "the player's left") + "), plugged: " + plugged);
            } else L(Tag(c) + ": no cableSockets list");
            // the cart
            var pMed = Overlays.tGameSystem.GetProperty("GameMedium", F); var med = pMed != null ? pMed.GetValue(c, null) as Component : null;
            var sock = c.GetComponentsInChildren(Overlays.tSocket, true).FirstOrDefault(x => { var fF = x.GetType().GetField("isFemale", F); return x.name != Overlays.SOCKET && x.transform.parent != null && x.transform.parent.name != Overlays.SOCKET && fF != null && (bool) fF.GetValue(x); });   // (the cart slot - not the mod's overlay socket)
            if (med == null) L(Tag(c) + ": no cartridge in");
            else {
                var ms = med.GetComponentsInChildren(Overlays.tSocket, true).FirstOrDefault();
                var off = sock != null ? med.transform.position - sock.transform.position : Vector3.zero; float along = sock != null ? Vector3.Dot(off, sock.transform.up) * 1000 : -1, across = sock != null ? Vector3.ProjectOnPlane(off, sock.transform.up).magnitude * 1000 : -1, a = sock != null ? Vector3.Angle(med.transform.forward, -sock.transform.up) : -1;
                float pen = 0; string with = "";
                foreach (var mc in med.GetComponentsInChildren<Collider>().Where(x => x.enabled && !x.isTrigger)) foreach (var cc in cols) {
                    Vector3 dir; float dist; if (Physics.ComputePenetration(mc, mc.transform.position, mc.transform.rotation, cc, cc.transform.position, cc.transform.rotation, out dir, out dist) && dist > pen) { pen = dist; with = cc.GetType().Name; } }
                L(Tag(c) + ": cartridge '" + med.name + "' - its middle " + along.ToString("F1") + " mm out of the System Socket along the slot (designed 18.4), " + across.ToString("F2") + " mm across, its length axis " + a.ToString("F1") + " deg off the slot axis, penetration into the console's colliders " + (pen * 1000).ToString("F2") + " mm " + with
                  + ", at " + V(rt.InverseTransformPoint(med.transform.position) * 1000 * rt.lossyScale.x) + " mm (root local)");
            }
        }
    }
    static void Picture(List<Component> cons) {
        foreach (var c in cons) {
            var sc = c.GetComponent(T("ScreenController")); var tex = Mod.fTexS != null && sc != null ? Mod.fTexS.GetValue(sc) as Texture : null; var asp = sc != null && sc.GetType().GetField("aspectRatio", F) != null ? sc.GetType().GetField("aspectRatio", F).GetValue(sc) : null;
            L(Tag(c) + ": running " + Running(c) + ", picture " + (tex != null ? tex.width + " x " + tex.height + " (" + ((float) tex.width / tex.height).ToString("F4") + ")" : "none") + ", screen aspect " + asp);
            if (tex != null) try {   // (the frame as the core sent it - both eyes of a 3D Imager pair - scaled to <= 1600 px wide)
                int fw = Mathf.Min(tex.width, 1600), fh = Mathf.Max(1, tex.height * fw / tex.width); var frt = RenderTexture.GetTemporary(fw, fh, 0);
                Graphics.Blit(tex, frt); var prev = RenderTexture.active; RenderTexture.active = frt; var ft = new Texture2D(fw, fh, TextureFormat.RGB24, false);
                ft.ReadPixels(new Rect(0, 0, fw, fh), 0, 0); ft.Apply(); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(frt);
                string fn = "UserData/cadtest_" + (Sheet.IsCad(c.transform) ? "cad" : "old") + "_frame.png"; System.IO.File.WriteAllBytes(fn, ImageConversion.EncodeToPNG(ft)); UnityEngine.Object.Destroy(ft);
                L(Tag(c) + ": the frame " + fn);
            } catch (Exception e) { L(Tag(c) + ": frame dump: " + e.Message); }
            foreach (var tr in c.GetComponentsInChildren<Transform>(true)) {
                if (tr.name != "VectrexOverlaySheet" && tr.name != Overlays.SOCKET) continue;
                var anc = Sheet.Anchor(c.transform); var rt = c.transform;
                string rel = anc != null ? "off the anchor " + ((tr.position - anc.position).magnitude * 1000).ToString("F2") + " mm, " + Vector3.Angle(tr.up, anc.up).ToString("F2") + " deg (up)" : "(no anchor: the old constants)";
                L(Tag(c) + ": " + tr.name + " active " + tr.gameObject.activeInHierarchy + " at " + V(rt.InverseTransformPoint(tr.position) * 1000 * rt.lossyScale.x) + " mm (root local), " + rel);
            }
        }
    }
    static void Photos(List<Component> cons) {
        var cam = new GameObject("cadtest_cam").AddComponent<Camera>(); cam.fieldOfView = 30; cam.nearClipPlane = 0.02f; cam.farClipPlane = 20;
        foreach (var c in cons) {
            var rt = c.transform; string tag = (Sheet.IsCad(rt) ? "cad" : "old");
            var mid = rt.position + rt.up * 0.19f; var fwd = rt.forward;   // (the console's front: +z)
            Snap(cam, mid + fwd * 1.1f + rt.up * 0.15f, mid, "cadtest_" + tag + "_front");
            var scr = c.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "screen_mesh");
            if (scr != null) { var b = scr.bounds; Snap(cam, b.center + fwd * 0.45f, b.center, "cadtest_" + tag + "_screen");
                Snap(cam, b.center + fwd * 0.42f + rt.right * 0.20f + rt.up * 0.05f, b.center - rt.right * 0.05f, "cadtest_" + tag + "_walls_angle"); }
            { var sk = c.GetComponentsInChildren(Overlays.tSocket, true).FirstOrDefault(x => { var fF = x.GetType().GetField("isFemale", F); return x.name != Overlays.SOCKET && fF != null && (bool) fF.GetValue(x); });   // (the cart in its slot, from the slot side and from above it)
              if (sk != null) { var sp = sk.transform.position; Snap(cam, sp - rt.right * 0.30f + rt.up * 0.06f + fwd * 0.10f, sp + rt.right * 0.02f, "cadtest_" + tag + "_cart_side"); Snap(cam, sp - rt.right * 0.06f + rt.up * 0.28f + fwd * 0.05f, sp + rt.right * 0.01f, "cadtest_" + tag + "_cart_top"); } }   // (the frame walls' reflection from the side)
        }
        UnityEngine.Object.Destroy(cam.gameObject);
    }
    static void Snap(Camera cam, Vector3 from, Vector3 at, string name) {
        cam.transform.position = from; cam.transform.LookAt(at, Vector3.up);
        var rtx = new RenderTexture(1280, 960, 24); cam.targetTexture = rtx; cam.Render(); RenderTexture.active = rtx;
        var t = new Texture2D(1280, 960, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 960), 0, 0); t.Apply(); RenderTexture.active = null; cam.targetTexture = null;
        System.IO.File.WriteAllBytes("UserData/" + name + ".png", ImageConversion.EncodeToPNG(t)); UnityEngine.Object.Destroy(rtx); L("photo UserData/" + name + ".png");
    }
    static readonly Vector3[] SPOTS = { new Vector3(0, 0.40f, -0.015f), new Vector3(0, 0.34f, -0.15f), new Vector3(0, 0.14f, 0.085f) };
    static readonly string[] SPOT_NAMES = { "hood top", "rear (tube) top", "ledge" };
    static void Drop(List<Component> cons) {
        var cad = cons.FirstOrDefault(c => Sheet.IsCad(c.transform)); if (cad == null) { L("drops: no CAD console"); return; }
        var rt = cad.transform;
        for (int i = 0; i < SPOTS.Length; i++) {
            var b = GameObject.CreatePrimitive(PrimitiveType.Cube); b.name = "cadtest_drop_" + i; b.transform.localScale = new Vector3(0.02f, 0.04f, 0.02f);
            b.transform.position = rt.TransformPoint(SPOTS[i]); b.transform.rotation = rt.rotation; var rb = b.AddComponent<Rigidbody>(); rb.mass = 0.02f;
            drops.Add(b); dropStart.Add(b.transform.position);
        }
        L("drops: 3 boxes 20 x 40 x 20 mm over the CAD console's " + string.Join(", ", SPOT_NAMES));
    }
    static void Rest(List<Component> cons) {
        var cad = cons.FirstOrDefault(c => Sheet.IsCad(c.transform)); if (cad == null) return; var rt = cad.transform;
        var cols = cad.GetComponents<Collider>().Where(x => x.enabled && !x.isTrigger).ToArray();
        for (int i = 0; i < drops.Count; i++) {
            var b = drops[i]; if (b == null) continue; var bc = b.GetComponent<Collider>(); var rb = b.GetComponent<Rigidbody>();
            float pen = 0; int touching = 0;
            foreach (var cc in cols) { Vector3 dir; float dist; if (Physics.ComputePenetration(bc, b.transform.position, b.transform.rotation, cc, cc.transform.position, cc.transform.rotation, out dir, out dist)) { touching++; pen = Mathf.Max(pen, dist); } }
            var low = rt.InverseTransformPoint(new Vector3(b.transform.position.x, bc.bounds.min.y, b.transform.position.z)) * 1000;
            L("drop " + SPOT_NAMES[i] + ": rests with its lowest point at y " + low.y.ToString("F1") + " mm (console local), slid " + ((b.transform.position - dropStart[i]) - Vector3.Project(b.transform.position - dropStart[i], Vector3.up)).magnitude.ToString("F3")
              + " m, tilt " + Vector3.Angle(b.transform.up, rt.up).ToString("F1") + " deg, speed " + rb.velocity.magnitude.ToString("F3") + ", touching " + touching + " console colliders (penetration " + (pen * 1000).ToString("F2") + " mm)"
              + (b.transform.position.y < rt.position.y + 0.02f ? " - FELL OFF" : ""));
        }
    }
}
}
