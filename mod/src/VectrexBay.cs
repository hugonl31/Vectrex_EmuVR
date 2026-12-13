// VectrexStereo - stores the controller in the console's bay, plus the controller port seats and the controller cable's shape.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// The controller snaps into the CAD console's bay recess like on the real case: its side slots sit on the bay's pegs and it
// stays flush with the side walls.
// EmuVR: HandGrabbable.GrabBegin makes the body kinematic (no gravity); GrabEnd makes it dynamic again with gravity and the
// hand's throw velocity.
// A GrabEnd postfix: when the hand lets go of the controller (ugc_Vectrex_Controller_Hugo*) with its root within SnapDist /
// SnapDeg of the stored pose in a CAD console (ugc_Vectrex_CAD_*; StoredP / StoredQ, the controller root in the console root's
// frame), the controller is pinned there: kinematic, no gravity, no velocity, and put back on that pose every fixed step and
// before every render, so it travels with the console when the console is carried. While pinned its own colliders are
// triggers (otherwise a kinematic body pushes the console, and IgnoreCollision does not hold in EmuVR); the hand can still grab
// them. A grab (GrabBegin prefix) releases it: the colliders turn solid again and EmuVR's grab takes over.
// EmuVR does not save the kinematic state, so a controller resting on the pose after a room load (slower than 0.05 m/s) is
// pinned again by the 0.5 s scan. The overlay socket, its grab box and VectrexOverlays.cs are not touched.
// look.txt: ctlsnap 0 turns this off (anything pinned is released and becomes dynamic again).
using System.Collections.Generic; using System.Reflection; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class Bay {
    // Stored pose: the controller root in the CAD console root's frame (metres). The underside lies in the bay's front plane (flush), the upper
    // side faces into the bay, the cable edge (-z) points down, x is centred on the pegs, and each slot's closed end rests on its peg.
    public static Vector3 StoredP = new Vector3(0.0000199f, 0.0534992f, 0.0775787f);   /* raised 2.8631 mm along the case's up axis so the controller's lowest point sits flush with the bottom of the side wings */ public static Quaternion StoredQ = new Quaternion(-0.7132503f, 0.0000901f, 0.0000917f, 0.7009094f); public static bool HavePose = true;
    const float SnapDist = 0.06f, SnapDeg = 40f, RestSpeed = 0.05f;
    class Pin { public Transform ctl, cad; public Rigidbody rb; }
    // No push: the bay's side hulls (colliders bay.h7 / bay.h1-h14) reach 3-4 mm inside the controller's 200 mm width, and a kinematic body (held
    // or stored) pushes the console, since IgnoreCollision does not hold in EmuVR. So the controller's own colliders are triggers while it is stored
    // AND while a hand holds it within the capture zone (SnapDist / SnapDeg of the pose), going in and coming out, and solid again once it leaves
    // the zone. Released inside the zone it is always caught, so it never falls as a trigger. A hand can still grab a trigger (through the
    // rigidbody's trigger events).
    class Trig { public List<Collider> cols; public List<bool> orig; }   // lists, so colliders EmuVR adds later can be recorded too (see TrigRefresh)
    static readonly Dictionary<int, Trig> trigs = new Dictionary<int, Trig>(); static readonly List<Transform> ctls = new List<Transform>();
    static void SetTrig(Transform ctl, bool on) {
        if (ctl == null) return; int id = ctl.GetInstanceID(); Trig tr;
        if (on) { if (trigs.ContainsKey(id)) return; tr = new Trig { cols = new List<Collider>(ctl.GetComponentsInChildren<Collider>(true)), orig = new List<bool>() }; for (int i = 0; i < tr.cols.Count; i++) { tr.orig.Add(tr.cols[i].isTrigger); tr.cols[i].isTrigger = true; } trigs[id] = tr; }
        else if (trigs.TryGetValue(id, out tr)) { for (int i = 0; i < tr.cols.Count; i++) if (tr.cols[i] != null) tr.cols[i].isTrigger = tr.orig[i]; trigs.Remove(id); }
    }
    // Late colliders: EmuVR's Cable.ResetCable (the re-plug on a room load, also used by AutoPlug) runs Cable.UnblockSockets, which adds a SOLID
    // capsule "CablePlugCollider" at each cable end (a copy of the plug's capsule, under the end's parent), starts it 0.7 x its height back,
    // slides it into the socket over 20 frames and then destroys it, to push anything out of the plug's way. At the controller's end that capsule
    // hangs off the kinematic stored controller and starts 12-25 mm inside the console, so it would kick the console on the first physics step.
    // Any collider that appears under a stored or load-held controller is therefore made a trigger too, before every physics step and every
    // render, and restored together with the rest.
    static int lateLogs;
    static void TrigRefresh(Transform ctl) {
        Trig tr; if (ctl == null || !trigs.TryGetValue(ctl.GetInstanceID(), out tr)) return;
        foreach (var c in ctl.GetComponentsInChildren<Collider>(true)) if (c != null && !c.isTrigger && !tr.cols.Contains(c)) { tr.cols.Add(c); tr.orig.Add(false); c.isTrigger = true;
            if (lateLogs++ < 12) MelonLogger.Msg("bay: " + ctl.name + " - a collider added while it is stored (" + c.name + ", EmuVR's cable unblock) made a trigger too (no push)"); }
    }
    static bool Held(Transform t) { foreach (var c in t.GetComponents<Component>()) if (c != null && fGrabbedBy != null && fGrabbedBy.DeclaringType.IsInstanceOfType(c) && fGrabbedBy.GetValue(c) as Object != null) return true; return false; }
    static readonly Dictionary<int, Pin> pins = new Dictionary<int, Pin>();
    static FieldInfo fGrabbedBy, fRb; static float next; static int logs; static bool hooked;
    public static void Init(HarmonyLib.Harmony h) {
        System.Type tg = null; foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") tg = a.GetType("HandGrabbable");
        var F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var mEnd = tg != null ? tg.GetMethod("GrabEnd", F, null, new[] { typeof(Vector3), typeof(Vector3) }, null) : null; var mBegin = tg != null ? tg.GetMethod("GrabBegin", F) : null;
        fGrabbedBy = tg != null ? tg.GetField("grabbedBy", F) : null; fRb = tg != null ? tg.GetField("rigidBody", F) : null;
        if (mEnd == null || mBegin == null || fGrabbedBy == null) { MelonLogger.Msg("bay: EmuVR's HandGrabbable.GrabBegin / GrabEnd not found - no bay snap"); return; }
        h.Patch(mEnd, postfix: new HarmonyLib.HarmonyMethod(typeof(Bay).GetMethod("EndPostfix", BindingFlags.Static | BindingFlags.NonPublic)));
        h.Patch(mBegin, prefix: new HarmonyLib.HarmonyMethod(typeof(Bay).GetMethod("BeginPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
        {   // a controller saved in the bay is caught by the room load itself (see LoadPost)
            System.Type tls = null; foreach (var a2 in System.AppDomain.CurrentDomain.GetAssemblies()) if (a2.GetName().Name == "Assembly-CSharp") tls = a2.GetType("LevelSerializer");
            var mp = tls != null ? tls.GetMethod("ProcessTempCustomLevel", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) : null;
            if (mp != null) h.Patch(mp, postfix: new HarmonyLib.HarmonyMethod(typeof(Bay).GetMethod("LoadPost", BindingFlags.Static | BindingFlags.NonPublic))); else MelonLogger.Msg("bay: LevelSerializer.ProcessTempCustomLevel not found - a stored controller is re-stored only when it rests on the pose after a room load");
        }
        Application.onBeforeRender += Hold; hooked = true;
        MelonLogger.Msg("bay: the controller snaps into a CAD console's bay on release (look.txt ctlsnap=" + AbsLook.ctlSnap.ToString("0") + "; within " + (SnapDist * 1000f).ToString("0") + " mm / " + SnapDeg.ToString("0") + " deg of the stored pose" + (HavePose ? "" : " - NO POSE YET") + ")");
    }
    static Transform CtlRoot(Component c) { for (var t = c != null ? c.transform : null; t != null; t = t.parent) if (t.name.StartsWith("ugc_Vectrex_Controller_Hugo") && (t.parent == null || !t.parent.name.StartsWith("ugc_Vectrex_Controller_Hugo"))) return t; return null; }
    static List<Transform> Consoles() { var l = new List<Transform>(); foreach (var t in Object.FindObjectsOfType<Transform>()) if (t.name.StartsWith("ugc_Vectrex_CAD_") && (t.parent == null || !t.parent.name.StartsWith("ugc_Vectrex_CAD_"))) l.Add(t); return l; }
    // the nearest console whose stored pose the controller is within reach of (distance of the roots, angle of the rotations)
    static Transform Near(Transform ctl, out float dist, out float ang) {
        Transform best = null; dist = float.MaxValue; ang = 0f;
        foreach (var cad in Consoles()) { var p = cad.TransformPoint(StoredP); var q = cad.rotation * StoredQ; float d = (ctl.position - p).magnitude, a = Quaternion.Angle(ctl.rotation, q);
            if (d <= SnapDist && a <= SnapDeg && d < dist) { best = cad; dist = d; ang = a; } }
        return best;
    }
    public static void StoreNow(Transform ctl, Transform cad, string why) { if (ctl != null && cad != null && !Pinned(ctl)) DoPin(ctl, cad, why, 0f, 0f); }   // used by AutoPlug to store the controller it creates
    public static bool StoredIn(Transform cad) { foreach (var p in pins.Values) if (p.cad == cad && p.ctl != null) return true; return false; }
    public static bool Pinned(Transform ctl) { return ctl != null && pins.ContainsKey(ctl.GetInstanceID()); }
    static void DoPin(Transform ctl, Transform cad, string why, float d, float a) {
        var rb = ctl.GetComponent<Rigidbody>(); if (rb == null) return;
        var p = new Pin { ctl = ctl, cad = cad, rb = rb }; SetTrig(ctl, true);
        rb.isKinematic = true; rb.useGravity = false; rb.velocity = Vector3.zero; rb.angularVelocity = Vector3.zero; pins[ctl.GetInstanceID()] = p; Put(p);
        if (logs++ < 40) MelonLogger.Msg("bay: " + ctl.name + " stored in " + cad.name + " (" + why + "; it was " + (d * 1000f).ToString("0.0") + " mm / " + a.ToString("0.0") + " deg off the pose)");
    }
    static void Unpin(Pin p, bool dynamic, string why) {
        { int key = 0; bool found = false; foreach (var kv in pins) if (kv.Value == p) { key = kv.Key; found = true; break; } if (found) pins.Remove(key); }   // look the entry up by value: a controller destroyed by a room load / scene reload has ctl == null, so its key cannot be taken from ctl
        if (dynamic) { SetTrig(p.ctl, false); if (p.rb != null) { p.rb.isKinematic = false; p.rb.useGravity = true; } }   // grabbed: the colliders stay triggers while the hand is in the zone (Tick decides)
        if (logs++ < 40) MelonLogger.Msg("bay: " + (p.ctl != null ? p.ctl.name : "a controller") + " out of the bay (" + why + ")");
    }
    static void Put(Pin p) { var pos = p.cad.TransformPoint(StoredP); var rot = p.cad.rotation * StoredQ; p.rb.position = pos; p.rb.rotation = rot; p.ctl.SetPositionAndRotation(pos, rot); p.rb.velocity = Vector3.zero; p.rb.angularVelocity = Vector3.zero; }
    static void EndPostfix(Component __instance) {
        try { if (AbsLook.ctlSnap <= 0f || !HavePose) return; var ctl = CtlRoot(__instance); if (ctl == null || Pinned(ctl)) return; float d, a; var cad = Near(ctl, out d, out a); if (cad != null) DoPin(ctl, cad, "let go near the bay", d, a); }
        catch (System.Exception e) { if (logs++ < 40) MelonLogger.Msg("bay: " + e.Message); }
    }
    // Room load: a controller saved in the bay is instantiated as a solid body overlapping the bay's hulls and would be pushed off the pose before
    // the "resting on the pose" re-store sees it. LevelSerializer.LoadCoroutine calls ProcessTempCustomLevel(id, transform) for every saved object
    // right after setting its saved pose and before NetworkServer.Spawn (the room-load path only). A controller there is held kinematic with
    // trigger colliders; once its console exists (systems are created after objects) and it is on that console's stored pose, it is stored
    // without being pushed. If no console's pose is near 3 s after the load (8 s if no CAD console exists yet), its physics are given back.
    class LoadHold { public Transform ctl; public Rigidbody rb; public bool kin; public float t0; }
    static readonly List<LoadHold> loadHolds = new List<LoadHold>();
    static void LoadPost(Transform transform) {
        try { if (AbsLook.ctlSnap <= 0f || !HavePose) return;
            if (transform != null && transform.name.StartsWith("ugc_Vectrex_CAD_")) {   // a console of the room: its saved pose is set, and the room's objects (the controller among them) were created before it,
                //  so a load-held controller on this console's stored pose is stored in its bay now, before any physics step
                for (int i = loadHolds.Count - 1; i >= 0; i--) { var x = loadHolds[i]; if (x.ctl == null || x.rb == null || Pinned(x.ctl)) continue;
                    float d = (x.ctl.position - transform.TransformPoint(StoredP)).magnitude, a = Quaternion.Angle(x.ctl.rotation, transform.rotation * StoredQ);
                    if (d <= SnapDist && a <= SnapDeg) { loadHolds.RemoveAt(i); DoPin(x.ctl, transform, "saved stored, restored with the room as its console was made", d, a); } }
                return; }
            var ctl = CtlRoot(transform); if (ctl == null || ctl != transform) return; var rb = ctl.GetComponent<Rigidbody>(); if (rb == null) return;
            foreach (var x in loadHolds) if (x.ctl == ctl) return;
            loadHolds.Add(new LoadHold { ctl = ctl, rb = rb, kin = rb.isKinematic, t0 = Time.unscaledTime }); rb.isKinematic = true; SetTrig(ctl, true); }
        catch (System.Exception e) { if (logs++ < 40) MelonLogger.Msg("bay: " + e.Message); }
    }
    static bool LoadHeld(Transform t) { foreach (var x in loadHolds) if (x.ctl == t) return true; return false; }
    static void LoadHoldTick() {
        for (int i = loadHolds.Count - 1; i >= 0; i--) { var x = loadHolds[i]; if (x.ctl == null || x.rb == null) { loadHolds.RemoveAt(i); continue; }
            float el = Time.unscaledTime - x.t0; if (el < 0.3f) continue; float d = 0f, a = 0f; var cad = AbsLook.ctlSnap > 0f && HavePose ? Near(x.ctl, out d, out a) : null;
            if (cad != null) { loadHolds.RemoveAt(i); DoPin(x.ctl, cad, "saved stored, restored with the room after " + el.ToString("0.0") + " s", d, a); continue; }
            if (el > 8f || (el > 3f && Consoles().Count > 0)) { loadHolds.RemoveAt(i); if (!Held(x.ctl)) { x.rb.isKinematic = x.kin; } SetTrig(x.ctl, false); if (logs++ < 40) MelonLogger.Msg("bay: " + x.ctl.name + " loaded with the room, not on a console's stored pose - its physics given back after " + el.ToString("0.0") + " s"); } }
    }
    static void BeginPrefix(Component __instance) {
        try { var ctl = CtlRoot(__instance); Pin p; if (ctl != null && pins.TryGetValue(ctl.GetInstanceID(), out p)) Unpin(p, false, "grabbed"); if (ctl != null) for (int i = loadHolds.Count - 1; i >= 0; i--) if (loadHolds[i].ctl == ctl) { var x = loadHolds[i]; loadHolds.RemoveAt(i); if (x.rb != null) x.rb.isKinematic = x.kin; SetTrig(ctl, false); } }   // grabbed while held for the load: its own physics are restored before EmuVR's GrabBegin records them (GrabBegin then makes it kinematic for the hand)
        catch (System.Exception e) { if (logs++ < 40) MelonLogger.Msg("bay: " + e.Message); }
    }
    static void Hold() {   // before every render and every fixed step: keep each stored controller on its console's pose, wherever the console is
        foreach (var x in loadHolds) if (x.ctl != null) TrigRefresh(x.ctl);   // a capsule added by EmuVR's cable unblock becomes a trigger before the next physics step
        if (pins.Count == 0) return; List<Pin> gone = null;
        foreach (var p in pins.Values) { if (p.ctl == null || p.cad == null || p.rb == null || !p.ctl.gameObject.activeInHierarchy) { (gone = gone ?? new List<Pin>()).Add(p); continue; } Put(p); TrigRefresh(p.ctl); }
        if (gone != null) foreach (var p in gone) Unpin(p, true, "its console or itself gone");
    }
    // Controller port seats: in the UGC the controller plug sits 11.05 mm too deep, 4.50 mm to the right, 0.64 mm high and 1.0 deg off the CAD port
    // axis. The corrected seat centres the D insert on the CAD DE-9 shell axis with the hood on the shell front (the mating stop). The UGC itself is
    // not edited (EmuVR breaks UGC edits at the plug): the two CableSockets "Controller Port 1 / 2" of each CAD console are moved onto that seat
    // in the console root's frame at run time; their child plug (local pose unchanged) and the cable's end follow.
    // look.txt: plugseat 0 restores the UGC's own seat.
    static readonly Vector3[] SeatP = { new Vector3(-0.0666205f, 0.0595641f, 0.0309046f), new Vector3(-0.0125205f, 0.0596642f, 0.0308889f) };
    static readonly Quaternion SeatQ = new Quaternion(-0.00617292f, 0.70707982f, -0.00616797f, 0.70707986f);
    class Seat { public Transform port; public Vector3 p0; public Quaternion q0; }
    static readonly Dictionary<int, Seat> seats = new Dictionary<int, Seat>(); static float nextSeat; static int seatLogs;
    public static void SeatNow() { nextSeat = 0f; try { Seats(); } catch { } }   // the cable route needs the ports on their seat before the rope is laid; a room load lays it before the 0.5 s seat tick
    static void Seats() {
        if (Time.unscaledTime < nextSeat) return; nextSeat = Time.unscaledTime + 0.5f; bool on = AbsLook.plugSeat > 0f;
        foreach (var cad in Consoles()) foreach (var t in cad.GetComponentsInChildren<Transform>(true)) {
            int k = t.name == "Controller Port 1" ? 0 : t.name == "Controller Port 2" ? 1 : -1; if (k < 0) continue; Seat s;
            if (!seats.TryGetValue(t.GetInstanceID(), out s)) { s = new Seat { port = t, p0 = cad.InverseTransformPoint(t.position), q0 = Quaternion.Inverse(cad.rotation) * t.rotation }; seats[t.GetInstanceID()] = s;
                if (seatLogs++ < 8) MelonLogger.Msg("bay: " + cad.name + " / " + t.name + " - the UGC's seat at mm " + (s.p0 * 1000f).ToString("F3") + " -> cad2's " + (SeatP[k] * 1000f).ToString("F3") + (on ? "" : " (plugseat 0: kept)")); }
            var wp = cad.TransformPoint(on ? SeatP[k] : s.p0); var wq = cad.rotation * (on ? SeatQ : s.q0);
            if ((t.position - wp).sqrMagnitude > 1e-10f || Quaternion.Angle(t.rotation, wq) > 0.01f) t.SetPositionAndRotation(wp, wq);
        }
        var gone = new List<int>(); foreach (var kv in seats) if (kv.Value.port == null) gone.Add(kv.Key); foreach (var id in gone) seats.Remove(id);
    }
    // Controller cable shape: the cable should leave the strain relief along its exit direction and then bend in one smooth arc with no visible
    // corners. EmuVR's Cable is an Obi 3 rope of ~14 mm particles drawn as straight sections (smoothing 0) with no bending resistance (every bend
    // constraint (0, 0)). For the controller's cable only (start or end under ugc_Vectrex_Controller_Hugo*): the rope's Chaikin smoothing =
    // look.txt cablesmooth (default 3; render only), and its bend constraints get stiffness = cablebend (default 0.5; 0 = EmuVR's own) so the
    // cable does not coil. Re-applied when EmuVR regenerates the rope (a reset, more particles paid out).
    static System.Type tCable; static float nextCable; static int cableLogs; static readonly Dictionary<int, int> cableSig = new Dictionary<int, int>();
    static object Fv(object o, string n) { for (var t = o != null ? o.GetType() : null; t != null; t = t.BaseType) { var f = t.GetField(n, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); if (f != null) return f.GetValue(o); } return null; }
    static void Sv(object o, string n, object v) { for (var t = o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); if (f != null) { f.SetValue(o, System.Convert.ChangeType(v, f.FieldType)); return; } } }
    static object Pv(object o, string n) { var p = o != null ? o.GetType().GetProperty(n, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : null; return p != null ? p.GetValue(o, null) : null; }
    static void Cables() {
        if (Time.unscaledTime < nextCable) return; nextCable = Time.unscaledTime + 0.5f;
        if (tCable == null) { foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") tCable = a.GetType("Cable"); if (tCable == null) return; }
        foreach (var o in Object.FindObjectsOfType(tCable)) {
            var c = o as Component; if (c == null) continue; var sp = Fv(c, "startPoint") as Transform; var ep = Fv(c, "endPoint") as Transform;
            if (!((sp != null && CtlRoot(sp) != null) || (ep != null && CtlRoot(ep) != null))) continue;
            var rope = Fv(c, "rope"); if (rope == null) continue;
            uint sm = (uint) Mathf.Clamp(Mathf.RoundToInt(AbsLook.cableSmooth), 0, 4); if (System.Convert.ToUInt32(Fv(rope, "smoothing")) != sm) Sv(rope, "smoothing", sm);
            var bc = Pv(rope, "BendingConstraints"); var bs = bc != null ? Fv(bc, "batches") as System.Collections.IList : null; if (bs == null) continue;
            int n = 0; object first = null; foreach (var b in bs) { var l = Fv(b, "bendingStiffnesses") as System.Collections.IList; if (l != null) { n += l.Count; if (first == null && l.Count > 0) first = l[0]; } }
            if (AbsLook.cableBend <= 0f && !cableSig.ContainsKey(c.GetInstanceID())) continue;   // cablebend 0 and never changed: leave EmuVR's own values
            bool ok = first is Vector2 && Mathf.Abs(((Vector2) first).y - AbsLook.cableBend) < 1e-4f; int sig = n * 1000 + Mathf.RoundToInt(AbsLook.cableBend * 100f); int was;
            if (ok && cableSig.TryGetValue(c.GetInstanceID(), out was) && was == sig) continue; cableSig[c.GetInstanceID()] = sig;   // re-applied when EmuVR regenerates the rope or the key changes
            int set = 0; string ty = "";
            foreach (var b in bs) {
                var fl = b.GetType().GetField("bendingStiffnesses", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); var l = fl != null ? fl.GetValue(b) as System.Collections.IList : null; if (l == null) continue;
                for (int i = 0; i < l.Count; i++) { var e = l[i]; ty = e != null ? e.GetType().FullName : "null"; if (e is Vector2) { var v = (Vector2) e; l[i] = new Vector2(AbsLook.cableBend > 0f ? 0.01f : 0f, AbsLook.cableBend); set++; } }
                var m = b.GetType().GetMethod("PushDataToSolver", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic); if (m != null) try { m.Invoke(b, new object[] { bc }); } catch (System.Exception ex) { if (cableLogs++ < 10) MelonLogger.Msg("cable: push - " + ex.InnerException); } }
            if (cableLogs++ < 16) MelonLogger.Msg("cable: " + c.name + " (our controller's) - smoothing " + Fv(rope, "smoothing") + ", " + n + " bend constraints (" + ty + "), " + set + " set to (0.01, " + AbsLook.cableBend.ToString("0.##") + "); particles used " + Pv(rope, "UsedParticles"));
        }
    }
    public static void FixedTick() { try { Hold(); } catch { } }
    public static void Tick() {
        try {
            if (!hooked) return; LoadHoldTick(); Seats(); try { Cables(); } catch (System.Exception e) { if (cableLogs++ < 10) MelonLogger.Msg("cable: " + e.Message); }
            if (AbsLook.ctlSnap <= 0f || !HavePose) { if (pins.Count > 0) foreach (var p in new List<Pin>(pins.Values)) Unpin(p, true, "ctlsnap 0"); foreach (var t in ctls) SetTrig(t, false); return; }
            Hold();
            foreach (var t in ctls) { if (t == null || Pinned(t) || LoadHeld(t)) continue; float d0, a0; bool zone = Held(t) && Near(t, out d0, out a0) != null; if (zone != trigs.ContainsKey(t.GetInstanceID())) { SetTrig(t, zone); if (logs++ < 40) MelonLogger.Msg("bay: " + t.name + (zone ? " held in the bay zone - its colliders triggers (no push)" : " out of the bay zone - solid again")); } }
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + 0.5f;
            ctls.Clear(); foreach (var t in Object.FindObjectsOfType<Transform>()) if (t.name.StartsWith("ugc_Vectrex_Controller_Hugo") && (t.parent == null || !t.parent.name.StartsWith("ugc_Vectrex_Controller_Hugo"))) ctls.Add(t);
            var goneT = new List<int>(); foreach (var kv in trigs) if (kv.Value.cols.Count > 0 && kv.Value.cols[0] == null) goneT.Add(kv.Key); foreach (var id in goneT) trigs.Remove(id);
            foreach (var t in ctls) {   // a controller resting on the pose and not held (e.g. after a room load)
                if (Pinned(t) || LoadHeld(t)) continue; var rb = t.GetComponent<Rigidbody>(); if (rb == null || rb.isKinematic || rb.velocity.magnitude > RestSpeed || Held(t)) continue;
                float d, a; var cad = Near(t, out d, out a); if (cad != null) DoPin(t, cad, "resting on the pose", d, a);
            }
        } catch (System.Exception e) { if (logs++ < 40) MelonLogger.Msg("bay: " + e.Message); }
    }
}
}
