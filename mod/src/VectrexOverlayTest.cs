// VectrexStereo - overlay self-test (test aid: runs only when UserData\VectrexStereo_overlaytest.txt exists, desktop mode).
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// The console with a game, an overlay from the list held loose in front of it, put on the screen through EmuVR's own attach path and
// taken off again; photos to UserData\ovtest_<n>.png and the state in the log; then EmuVR quits.
using System; using System.Collections.Generic; using System.Linq; using System.Reflection;
using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class OverlayTest {
    static float t0 = -1, tc = -1, ts; static int stage; static GameObject console; static Component ov, sock;
    static readonly List<float> dts = new List<float>();
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static MethodInfo M(Type t, string n) { return t != null ? t.GetMethod(n, F) : null; }
    static Type T(string n) { foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { var t = a.GetType(n); if (t != null) return t; } return null; }
    static string cartPath = "Games\\Vectrex\\Mine Storm II.vec", ovPath = "Games\\Vectrex Overlay\\Mine Storm II.bin";
    public static void Tick() {
        if (!System.IO.File.Exists("UserData/VectrexStereo_overlaytest.txt")) return;
        try {
            if (t0 < 0) t0 = Time.unscaledTime;
            dts.Add(Time.unscaledDeltaTime); if (dts.Count > 90) dts.RemoveAt(0);
            if (console == null) {
                foreach (var o in UnityEngine.Object.FindObjectsOfType(Overlays.tGameSystem)) { var c = o as Component; if (c != null && c.gameObject.name.Contains(Sheet.CONSOLE)) console = c.gameObject; }
                if (console == null) { if (Time.unscaledTime - t0 > 150) { MelonLogger.Error("ovtest: no Vectrex in the room"); Application.Quit(); } return; }
                tc = Time.unscaledTime; MelonLogger.Msg("ovtest: console found");
                if (System.IO.File.ReadAllText("UserData/VectrexStereo_overlaytest.txt").Contains("night")) {   // (night, the lights off)
                    var tm = T("TimeManager"); var pt = tm != null ? tm.GetProperty("Time", F) : null; if (pt != null) pt.SetValue(null, 0.0f, null);
                    var fc = T("FanController"); var inst = fc != null ? fc.GetField("Instance", F).GetValue(null) : null; var pl = fc != null ? fc.GetProperty("LightEnabled", F) : null;
                    if (inst != null && pl != null) pl.SetValue(inst, false, null);
                    MelonLogger.Msg("ovtest: night, the lights off");
                }
            }
            if (sock == null) foreach (Transform t in console.GetComponentsInChildren<Transform>(true)) if (t.name == Overlays.SOCKET) sock = t.GetComponent(Overlays.tSocket);
            float t2 = Time.unscaledTime - tc;
            if (false && Time.frameCount % 120 == 0) { var rb0 = console.GetComponent<Rigidbody>(); MelonLogger.Msg("ovtest: console at " + console.transform.position.ToString("F2") + ", kinematic " + (rb0 != null ? rb0.isKinematic.ToString() : "-") + ", parent " + (console.transform.parent != null ? console.transform.parent.name : "-") + ", active " + console.activeInHierarchy + ", camera " + (Camera.main != null ? Camera.main.transform.position.ToString("F2") : "-")); }
            var gsys = console.GetComponent(Overlays.tGameSystem);
            var pMed = Overlays.tGameSystem.GetProperty("GameMedium", F);
            if (stage == 0 && t2 > 8) {
                stage = 1;
                var cart = pMed.GetValue(gsys, null) as Component;
                MelonLogger.Msg("ovtest: console's game " + (cart != null ? Overlays.PathOf(Overlays.GameOf(cart)) : "none") + ", overlay socket " + (sock != null));
                if (cart == null) {
                    var c2 = M(Overlays.tGamesManager, "GetMedium").Invoke(null, new object[] { cartPath }) as Component;
                    if (c2 == null) { MelonLogger.Error("ovtest: no cartridge " + cartPath); stage = 99; Application.Quit(); return; }
                    Spawn(c2.gameObject);
                    M(T("NetworkPlayer"), "AttachMediumLocal").Invoke(null, new object[] { console, c2.gameObject, true });
                    MelonLogger.Msg("ovtest: " + cartPath + " put in");
                }
                var gss = console.GetComponent(T("GameSystemState"));
                bool on = gss != null && (bool) gss.GetType().GetField("isOn", F).GetValue(gss);
                if (!on) { gss.GetType().GetMethod("InternalPower", F, null, new[] { typeof(bool) }, null).Invoke(gss, new object[] { true }); MelonLogger.Msg("ovtest: switched on (the power knob's way)"); }
                var sc = console.GetComponent(T("ScreenController"));
                var fOn = sc != null ? sc.GetType().GetField("tvOn", F) : null;
                MelonLogger.Msg("ovtest: TV on " + (fOn != null ? fOn.GetValue(sc) : "?"));

            }
            if (stage == 1 && Time.frameCount % 60 == 0) { var sc2 = console.GetComponent(T("ScreenController")); var f2 = sc2 != null ? sc2.GetType().GetField("tvOn", F) : null; if (f2 != null && t2 < 20) MelonLogger.Msg("ovtest: TV on " + f2.GetValue(sc2)); }
            if (stage == 1 && t2 > 20) {   // (the game list loads a UGC's model before it hands one out: so do we)
                stage = 11;
                var pm = T("PropManager"); var prop = M(pm, "FindMedium").Invoke(null, new object[] { Overlays.MEDIA });
                MelonLogger.Msg("ovtest: the overlay's model " + (prop != null ? prop.ToString() : "none"));
                MethodInfo load = null; foreach (var mi in pm.GetMethods(F)) if (mi.Name == "Load" && mi.GetParameters().Length == 1 && prop != null && mi.GetParameters()[0].ParameterType == prop.GetType()) load = mi;
                var r = load != null ? load.Invoke(null, new object[] { prop }) : null;
                if (r is System.Collections.IEnumerator) MelonCoroutines.Start((System.Collections.IEnumerator) r);
                MelonLogger.Msg("ovtest: loading it (" + (load != null) + ", " + (r != null ? r.GetType().Name : "null") + ")");
            }
            if (stage == 11 && t2 > 28) {
                var prop = M(T("PropManager"), "FindMedium").Invoke(null, new object[] { Overlays.MEDIA });
                var pf = prop != null ? prop.GetType().GetField("prefab", F).GetValue(prop) as GameObject : null;
                if (pf == null) { if (t2 > 60) { MelonLogger.Error("ovtest: the overlay's model did not load"); stage = 99; Application.Quit(); } return; }
                MelonLogger.Msg("ovtest: the overlay's model loaded: " + pf.name);
                stage = 2; ts = t2;
                if (sock == null) { MelonLogger.Error("ovtest: no overlay socket"); stage = 99; Application.Quit(); return; }
                ov = M(Overlays.tGamesManager, "GetMedium").Invoke(null, new object[] { ovPath }) as Component;
                if (ov == null) { MelonLogger.Error("ovtest: no overlay " + ovPath + " in the list"); stage = 99; Application.Quit(); return; }
                Spawn(ov.gameObject);
                var rb = ov.GetComponent<Rigidbody>(); if (rb != null) rb.isKinematic = true;
                ov.transform.position = sock.transform.position + sock.transform.forward * 0.25f + sock.transform.right * 0.05f;
                ov.transform.rotation = sock.transform.rotation * Quaternion.Euler(10, 25, 0);
                MelonLogger.Msg("ovtest: overlay out of the list, loose in front of the screen");
            }
            // The automatic overlay follows the games; one put on by hand stays.
            if (stage == 2 && t2 - ts > 5) { stage = 30; Report("A start: automatic one on"); Shot(0, ov.transform.position, sock.transform.forward, 0.35f); Shot(4, sock.transform.position, sock.transform.forward, 0.42f); cart = CartNow(); }
            if (stage == 30 && t2 - ts > 6) { stage = 31; CartIO(false); }
            if (stage == 31 && t2 - ts > 11) { stage = 32; Report("B cart out, built-in Mine Storm: automatic one swapped (Mine Storm)"); CartIO(true); }
            if (stage == 32 && t2 - ts > 17) { stage = 33; Report("C cart in again: automatic one swapped back (Clean Sweep)"); Power(false); }
            if (stage == 33 && t2 - ts > 19) { stage = 34; Report("D switched off: stays"); Overlays.SelectWhileOff(SheetFile(), false); }
            if (stage == 34 && t2 - ts > 21) { stage = 35; Report("E SELECT while off: automatic one gone"); Overlays.SelectWhileOff(SheetFile(), false); }
            if (stage == 35 && t2 - ts > 25) { stage = 36; Report("F SELECT while off again: last game's (Clean Sweep) back"); Power(true); }
            if (stage == 36 && t2 - ts > 31) { stage = 37; Report("G switched on: stays"); SheetSays(0, -1); }
            if (stage == 37 && t2 - ts > 34) { stage = 38; Report("H SELECT (off): automatic one gone"); SheetSays(1, -1); }
            if (stage == 38 && t2 - ts > 39) { stage = 39; Report("I SELECT (on): automatic one back"); Shot(1, sock.transform.position, sock.transform.forward, 0.42f);
                var on = Overlays.Attached(sock); if (on != null) Grab(on.GetComponentInParent(Overlays.tMedium).gameObject); }
            if (stage == 39 && t2 - ts > 42) { stage = 40; Report("J pulled off by hand: none, nothing put back"); if (grabbed != null) M(T("NetworkPlayer"), "AttachMediumLocal").Invoke(null, new object[] { console, grabbed, true }); }
            if (stage == 40 && t2 - ts > 45) { stage = 41; Report("K put back by hand: manual"); CartIO(false); }
            if (stage == 41 && t2 - ts > 51) { stage = 42; Report("L cart out with a manual one: stays Clean Sweep"); CartIO(true); }
            if (stage == 42 && t2 - ts > 57) { stage = 43; Report("M cart in: stays"); SheetSays(0, -1); }
            if (stage == 43 && t2 - ts > 60) { stage = 44; Report("N SELECT with a manual one: stays"); Power(false); }
            if (stage == 44 && t2 - ts > 62) { stage = 45; Overlays.SelectWhileOff(SheetFile(), false); }
            if (stage == 45 && t2 - ts > 64) { stage = 46; Report("O SELECT while off with a manual one: stays"); Shot(3, sock.transform.position, sock.transform.forward, 0.42f); }
            // The reset knob (EmuVR's own finger gesture), then a hand that holds the overlay and walks away with it.
            if (stage == 46 && t2 - ts > 66) { stage = 47; Power(true); }
            if (stage == 47 && t2 - ts > 70) { stage = 48; if (ov != null && Overlays.Attached(sock) != ov.GetComponentInChildren(Overlays.tSocket, true)) { var rb = ov.GetComponent<Rigidbody>(); if (rb != null) rb.isKinematic = true; ov.transform.position += Vector3.up * 3f; } Shot(5, sock.transform.position, sock.transform.forward, 0.42f); ResetKnob(); }
            if (stage == 48 && t2 - ts > 72f) { stage = 49; Shot(6, sock.transform.position, sock.transform.forward, 0.42f); }
            if (stage == 49 && t2 - ts > 77) { stage = 50; var on = Overlays.Attached(sock); pullObj = on != null ? on.GetComponentInParent(Overlays.tMedium).gameObject : null;
                if (pullObj != null) { var male = pullObj.GetComponentInChildren(Overlays.tSocket, true); var mi = Overlays.tSocket.GetMethod("OnGrabbed_Message", F);
                    mi.Invoke(male, new object[] { Enum.ToObject(mi.GetParameters()[0].ParameterType, 0) });
                    if (Overlays.Attached(male) != null) mi.Invoke(male, new object[] { Enum.ToObject(mi.GetParameters()[0].ParameterType, 0) });   // (the first one eaten)
                    MelonLogger.Msg("ovtest: grabbed - on the screen still " + (Overlays.Attached(sock) != null)); pull0 = pullObj.transform.position; MelonLogger.Msg("ovtest: held, walking away"); } }
            if (stage == 50 && pullObj != null) { float f = Mathf.Clamp01((t2 - ts - 77) / 1.5f); pullObj.transform.position = pull0 + sock.transform.forward * 0.6f * f + Vector3.up * 0.1f * f; }
            if (stage == 50 && t2 - ts > 79) { stage = 51; if (pullObj != null) { var male = pullObj.GetComponentInChildren(Overlays.tSocket, true); var rel = Overlays.tSocket.GetMethod("OnReleased_Message", F);
                    var rp = rel.GetParameters(); var ra = new object[rp.Length]; for (int k = 0; k < rp.Length; k++) ra[k] = rp[k].ParameterType.IsValueType ? Activator.CreateInstance(rp[k].ParameterType) : null; rel.Invoke(male, ra);
                    MelonLogger.Msg("ovtest: let go 0.6 m away, ready collider " + ReadyNow()); } }
            if (stage == 51 && t2 - ts > 81) { stage = 52; Report("Q let go 0.6 m away: must stay off the screen"); Shot(7, pullObj != null ? pullObj.transform.position : sock.transform.position, sock.transform.forward, 0.35f); }
            // Collider fit: drops - a cartridge onto the Vectrex's upper surface, the loose overlay and the controller
            // onto what is under them; then the gap between what one sees of each and what it rests on.
            if (stage == 52 && t2 - ts > 83) { stage = 53; Drops(); }
            if (stage == 53 && t2 - ts > 87) { stage = 54; Gaps(); Shot(8, dropCart != null ? dropCart.transform.position : sock.transform.position, Vector3.ProjectOnPlane(sock.transform.forward, Vector3.up).normalized + Vector3.right * 0.3f, 0.35f); }
            if (stage == 54 && t2 - ts > 89) { stage = 99; MelonLogger.Msg("ovtest: done"); Application.Quit(); }
        } catch (Exception e) { MelonLogger.Error("ovtest: " + (e.InnerException ?? e)); stage = 99; Application.Quit(); }
    }
    static GameObject grabbed, pullObj; static Vector3 pull0; static Component dropCart; static GameObject dropCtl;
    static float TopOf(GameObject g) { float y = float.MinValue; foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) if (!r.name.StartsWith("col_")) y = Mathf.Max(y, r.bounds.max.y); return y; }
    static float BottomOf(GameObject g) { float y = float.MaxValue; foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) if (r.enabled && !r.name.Contains("plug") && !r.name.Contains("strain")) y = Mathf.Min(y, r.bounds.min.y); return y; }
    static void Free(GameObject g, Vector3 at) { var rb = g.GetComponent<Rigidbody>(); g.transform.position = at; if (rb != null) { rb.isKinematic = false; rb.useGravity = true; rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.WakeUp(); } }
    static void Drops() {
        dropCart = M(Overlays.tGamesManager, "GetMedium").Invoke(null, new object[] { cartPath }) as Component;
        if (dropCart != null) { Spawn(dropCart.gameObject); dropCart.transform.rotation = Quaternion.Euler(90, console.transform.eulerAngles.y, 0); Free(dropCart.gameObject, new Vector3(console.transform.position.x, TopOf(console) + 0.05f, console.transform.position.z) - console.transform.forward * 0.05f); }
        if (ov != null) { ov.transform.rotation = Quaternion.Euler(90, 0, 0); Free(ov.gameObject, ov.transform.position + Vector3.down * 3f + Vector3.up * 0.0f); var hit = Physics.RaycastAll(ov.transform.position, Vector3.down, 5f); }
        foreach (var t in UnityEngine.Object.FindObjectsOfType<Transform>()) if (t.name.Contains("Vectrex_Controller_Hugo") && t.parent == null) { dropCtl = t.gameObject; break; }
        if (dropCtl != null) Free(dropCtl, dropCtl.transform.position + Vector3.up * 0.04f);
        MelonLogger.Msg("ovtest: dropped - cartridge " + (dropCart != null) + ", overlay " + (ov != null) + ", controller " + (dropCtl != null));
    }
    static void Gap(string what, GameObject g) {
        if (g == null) { MelonLogger.Msg("ovtest gap " + what + ": none"); return; }
        float bottom = BottomOf(g); var c = g.GetComponentsInChildren<Collider>().Where(x => !x.isTrigger).ToArray();
        RaycastHit best = new RaycastHit(); bool any = false; var org = new Vector3(g.transform.position.x, bottom + 0.05f, g.transform.position.z);
        foreach (var h in Physics.RaycastAll(org, Vector3.down, 1f, ~0, QueryTriggerInteraction.Ignore)) { if (c.Contains(h.collider)) continue; if (!any || h.distance < best.distance) { best = h; any = true; } }
        var rb = g.GetComponent<Rigidbody>();
        MelonLogger.Msg("ovtest gap " + what + ": its lowest visible point " + (any ? ((bottom - best.point.y) * 1000).ToString("F1") + " mm above " + best.collider.transform.root.name + " (" + best.collider.name + ")" : "nothing under it")
            + ", resting " + (rb != null ? (rb.velocity.magnitude < 0.01f).ToString() : "?") + ", tilt " + Vector3.Angle(g.transform.up, Vector3.up).ToString("F0") + " deg");
    }
    static void Gaps() {
        if (dropCart != null) MelonLogger.Msg("ovtest gap cartridge on the Vectrex: its bottom " + ((BottomOf(dropCart.gameObject) - TopOf(console)) * 1000).ToString("F1") + " mm above the Vectrex's highest visible point");
        Gap("cartridge", dropCart != null ? dropCart.gameObject : null); Gap("overlay", ov != null ? ov.gameObject : null); Gap("controller", dropCtl);
    }
    static string ReadyNow() { var p = Overlays.tSocket.GetProperty("ReadyCollider", F); var v = p != null ? p.GetValue(sock, null) as UnityEngine.Object : null; return v != null ? v.name : "none"; }
    static void ResetKnob() {   // (the console's finger gestures: the one that resets, as a finger pushing it does)
        var fg = T("FingerGesture"); var fa = fg != null ? fg.GetField("actionType", F) : null; var send = fg != null ? fg.GetMethod("SendMessage", F | BindingFlags.DeclaredOnly, null, new[] { typeof(bool) }, null) : null; bool done = false;
        foreach (var c in console.GetComponentsInChildren(fg, true)) {
            var at = fa != null ? fa.GetValue(c) : null; MelonLogger.Msg("ovtest: finger gesture " + c.name + " - " + at);
            if (!done && at != null && at.ToString().ToLower().Contains("reset")) { send.Invoke(c, new object[] { true }); done = true; MelonLogger.Msg("ovtest: reset knob pushed (" + c.name + ")"); }
        }
        if (!done) MelonLogger.Msg("ovtest: no reset gesture on the console");
    }
    static string SheetFile() { return System.IO.Path.Combine(System.IO.Path.GetTempPath(), "vectrex_emu_sheet.txt"); }
    static Component CartNow() { return Overlays.tGameSystem.GetProperty("GameMedium", F).GetValue(console.GetComponent(Overlays.tGameSystem), null) as Component; }
    static void CartIO(bool inn) { if (cart == null) { MelonLogger.Msg("ovtest: no cartridge"); return; } M(T("NetworkPlayer"), "AttachMediumLocal").Invoke(null, new object[] { console, cart.gameObject, inn }); MelonLogger.Msg("ovtest: cartridge " + (inn ? "in" : "out")); }
    static GameObject Loose() { return grabbed; }
    static Component cart;
    static void Grab(GameObject medium) {   // (what EmuVR does when a hand grabs an attached medium)
        var male = medium.GetComponentInChildren(Overlays.tSocket, true);
        var mi = Overlays.tSocket.GetMethod("OnGrabbed_Message", F);
        mi.Invoke(male, new object[] { Enum.ToObject(mi.GetParameters()[0].ParameterType, 0) });
        if (Overlays.Attached(male) != null) mi.Invoke(male, new object[] { Enum.ToObject(mi.GetParameters()[0].ParameterType, 0) });   // (a stale stop-broadcast flag eats the first)
        var rel = Overlays.tSocket.GetMethod("OnReleased_Message", F);
        if (rel != null) { var rp = rel.GetParameters(); var ra = new object[rp.Length]; for (int k = 0; k < rp.Length; k++) ra[k] = rp[k].ParameterType.IsValueType ? Activator.CreateInstance(rp[k].ParameterType) : null; rel.Invoke(male, ra); }
        medium.transform.position += Vector3.up * 0.02f + sock.transform.forward * 0.3f;
        grabbed = medium; MelonLogger.Msg("ovtest: " + medium.name + " grabbed and let go");
    }
    static void SheetSel() { int n = 0; try { var a = System.IO.File.ReadAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "vectrex_emu_sheet.txt")); int k = a.IndexOf("sel "); if (k >= 0) int.TryParse(a.Substring(k + 4).Trim(), out n); } catch { } SheetSays(-1, n + 1); }
    static void Power(bool on) { var gss = console.GetComponent(T("GameSystemState")); gss.GetType().GetMethod("InternalPower", F, null, new[] { typeof(bool) }, null).Invoke(gss, new object[] { on }); MelonLogger.Msg("ovtest: switched " + (on ? "on" : "off")); }
    static void SheetSays(int st, int sel) {   // (what the core writes: line 1 "<png>|<1 / 0>", line 2 "sel <n>"; -1 = as it is)
        try { var sf = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "vectrex_emu_sheet.txt"); var all = System.IO.File.ReadAllText(sf); var t = Overlays.FirstLine(all);
              if (st < 0) int.TryParse(t.Substring(t.LastIndexOf('|') + 1).Trim(), out st);
              if (sel < 0) { int k = all.IndexOf("sel "); sel = 0; if (k >= 0) int.TryParse(all.Substring(k + 4).Trim(), out sel); }
              System.IO.File.WriteAllText(sf, t.Substring(0, t.LastIndexOf('|')) + "|" + st + "\nsel " + sel + "\n"); MelonLogger.Msg("ovtest: the core's sheet file set to shown " + st + ", sel " + sel); }
        catch (Exception e) { MelonLogger.Msg("ovtest: " + e.Message); }
    }
    static void Lights() {
        foreach (var l in UnityEngine.Object.FindObjectsOfType<Light>()) {
            float d = Vector3.Distance(l.transform.position, sock.transform.position); if (d > 1.5f) continue;
            MelonLogger.Msg("ovtest light: " + l.name + " " + l.type + " " + d.ToString("F2") + " m from the screen, range " + l.range.ToString("F2") + ", intensity " + l.intensity.ToString("F2") + ", enabled " + l.enabled + ", mode " + l.renderMode);
        }
    }
    static void Cart(string w) {
        var gsys = console.GetComponent(Overlays.tGameSystem); var cur = Overlays.tGameSystem.GetProperty("GameMedium", F).GetValue(gsys, null) as Component;
        var game = Overlays.tGameSystem.GetProperty("Game", F).GetValue(gsys, null); var ra = Overlays.tGameSystem.GetField("retroarch", F).GetValue(gsys);
        MelonLogger.Msg("ovtest game " + w + ": " + (game != null ? Overlays.PathOf(game) : "none") + ", RetroArch running " + (ra != null ? ra.GetType().GetField("isRunning", F).GetValue(ra) : "?")
            + ", gamePath '" + Overlays.tGameSystem.GetField("gamePath", F).GetValue(gsys) + "'");
        MelonLogger.Msg("ovtest cartridge " + w + ": its parent " + (cart != null && cart.transform.parent != null ? cart.transform.parent.name : "-") + ", console's game " + (cur != null ? Overlays.PathOf(Overlays.GameOf(cur)) : "none")
            + ", overlay socket holds " + (Overlays.Attached(sock) != null ? Overlays.Attached(sock).transform.root.name : "nothing"));
    }
    static void Where(string w) {
        var male = ov.GetComponentInChildren(Overlays.tSocket, true);
        MelonLogger.Msg("ovtest pos " + w + ": overlay " + ov.transform.position.ToString("F3") + " parent " + (ov.transform.parent != null ? ov.transform.parent.name : "-") + " scale " + ov.transform.lossyScale.ToString("F3")
            + ", its socket " + (male != null ? male.transform.position.ToString("F3") : "?") + ", screen socket " + sock.transform.position.ToString("F3") + " scale " + sock.transform.lossyScale.ToString("F3")
            + ", kinematic " + (ov.GetComponent<Rigidbody>() != null ? ov.GetComponent<Rigidbody>().isKinematic.ToString() : "-"));
    }
    static void Spawn(GameObject go) {
        try { var ns = T("Mirror.NetworkServer"); MethodInfo sp = null;
              if (ns != null) foreach (var mi in ns.GetMethods(F)) if (mi.Name == "Spawn" && mi.GetParameters().Length >= 1 && mi.GetParameters()[0].ParameterType == typeof(GameObject)) { sp = mi; break; }
              MelonLogger.Msg("ovtest: Mirror.NetworkServer " + (ns != null) + ", Spawn " + (sp != null ? sp.GetParameters().Length + " par" : "no"));
              if (sp != null) { var args = new object[sp.GetParameters().Length]; args[0] = go; sp.Invoke(null, args); } } catch (Exception e) { MelonLogger.Msg("ovtest: spawn " + (e.InnerException ?? e).Message); }
    }
    static void Report(string what) {
        var gsys = console.GetComponent(Overlays.tGameSystem);
        var cart = Overlays.tGameSystem.GetProperty("GameMedium", F).GetValue(gsys, null) as Component;
        float avg = 0; foreach (var d in dts) avg += d; avg /= Math.Max(1, dts.Count);
        string sheet = "", ovl = "";
        try { sheet = System.IO.File.ReadAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "vectrex_emu_sheet.txt")).Trim(); } catch { }
        try { ovl = System.IO.File.ReadAllText(Overlays.ovlFile).Trim(); } catch { }
        var look = ov != null ? ov.GetComponent<OverlayLook>() : null;
        var lab = ov != null ? ov.transform.Find("media_label") : null; var r = lab != null ? lab.GetComponent<Renderer>() : null;
        var m = r != null ? r.sharedMaterial : null;
        var zone = ov != null ? ov.transform.Find("overlay_grab_zone") : null; var lit = lab != null ? lab.Find("vectrex_sheet_lit") : null;
        if (lit != null) { var lr = lit.GetComponent<Renderer>(); UnityEngine.Rendering.SphericalHarmonicsL2 sh; LightProbes.GetInterpolatedProbe(lr.bounds.center, lr, out sh);
            var cc = new Color[1]; sh.Evaluate(new[] { lit.forward }, cc);
            MelonLogger.Msg("ovtest [" + what + "]: the print's light - probes " + cc[0].ToString("F3") + ", probe usage " + lr.lightProbeUsage + ", reflection probes " + lr.reflectionProbeUsage
                + ", ambient intensity " + RenderSettings.ambientIntensity.ToString("F2") + ", reflection intensity " + RenderSettings.reflectionIntensity.ToString("F2") + ", ambient mode " + RenderSettings.ambientMode); }
        MelonLogger.Msg("ovtest [" + what + "]: grab zone " + (zone != null && zone.gameObject.activeSelf) + ", lit twin " + (lit != null ? lit.GetComponent<Renderer>().sharedMaterial.shader.name : "none") + ", print twin " + (lab != null && lab.Find("vectrex_sheet_print") != null ? lab.Find("vectrex_sheet_print").GetComponent<Renderer>().sharedMaterial.shader.name : "none"));
        var onm = Overlays.Attached(sock) != null ? Overlays.Attached(sock).GetComponentInParent(Overlays.tMedium) : null;
        MelonLogger.Msg("ovtest [" + what + "]: ON SCREEN " + (onm != null ? Overlays.PathOf(Overlays.GameOf(onm)) : "nothing") + " | overlay in the socket " + (Overlays.Attached(sock) != null) + ", console's game " + (cart != null ? Overlays.PathOf(Overlays.GameOf(cart)) : "none")
            + ", look " + (look != null) + ", material " + (m != null ? m.shader.name + (m.HasProperty("_ScrOn") ? " scratches " + m.GetFloat("_ScrOn") + " lit " + m.GetFloat("_Lit") : "") : "?")
            + ", core's sheet '" + sheet + "', VECTREX_OVERLAY '" + ovl + "', frame " + (avg * 1000).ToString("F1") + " ms");
    }
    static void Shot(int k, Vector3 at, Vector3 fwd, float dist) {
        var go = new GameObject("VectrexOvTestCam"); var cam = go.AddComponent<Camera>();
        var rt = new RenderTexture(900, 900, 24); cam.targetTexture = rt; cam.stereoTargetEye = StereoTargetEyeMask.None; cam.nearClipPlane = 0.02f; cam.fieldOfView = 40;
        go.transform.position = at + fwd * dist; go.transform.LookAt(at, Vector3.up);
        cam.Render();
        var tex = new Texture2D(900, 900, TextureFormat.RGB24, false); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 900, 900), 0, 0); RenderTexture.active = null;
        System.IO.File.WriteAllBytes("UserData/ovtest_" + k + ".png", ImageConversion.EncodeToPNG(tex));
        UnityEngine.Object.Destroy(go); rt.Release();
        MelonLogger.Msg("ovtest: photo " + k);
    }
}
}
