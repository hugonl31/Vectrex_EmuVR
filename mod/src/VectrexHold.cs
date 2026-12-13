// VectrexStereo - smooths a held object's motion, so a held CAD console moves like a heavy object (the real Vectrex weighs about 7 kg).
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// Without it a held object follows every micro movement of the VR controller and shakes slightly, like a featherweight.
// EmuVR moves a held object in HandGrabber.MoveGrabbedObject(handPos, handRot, teleport): object = hand pose (+) the grab offset, applied with
// Rigidbody.MovePosition / MoveRotation (or by velocity with AltHandPhysics). A Harmony prefix replaces the HAND pose passed in with a filtered
// one, only while that hand holds a CAD Vectrex: two cascaded first-order low-pass stages (= a critically damped second-order filter) on the
// position and the rotation, time constant look.txt holdtau seconds (default 0.045: ~0.09 s lag behind a steady hand motion, controller
// shake above ~5 Hz cut to a fraction). hold=0 switches it off. Untouched: grabbing (the teleport call resets the filter to the hand), the
// distance-grab fly-in (EmuVR's own lerp), the release and its throw velocity (EmuVR takes those from the controller), sockets, cables, overlays.
using System.Collections.Generic; using System.Reflection; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class Hold {
    class S { public Vector3 p1, p2; public Quaternion r1, r2; public int obj; public float last = -1f, tau, mass; public string name; public bool cad; }
    static readonly Dictionary<int, S> st = new Dictionary<int, S>();
    static FieldInfo fGrabbed, fDist, fProg; static PropertyInfo pRb; static int logs, glogs; public static float lastDt;
    static System.IO.StreamWriter csv; static int csvLines;   // test aid: look.txt holdlog=1 writes one line per EmuVR move call while a CAD console is held
    static void Log(string root, float dt, Vector3 ip, Quaternion iq, Vector3 op, Quaternion oq, bool filtered, float tau) {
        if (AbsLook.holdLog <= 0f) { if (csv != null) { csv.Close(); csv = null; } return; }
        if (csv == null) { System.IO.Directory.CreateDirectory("UserData/VectrexStereo"); csv = new System.IO.StreamWriter("UserData/VectrexStereo/hold_log.csv", false); Application.quitting += () => { if (csv != null) { csv.Flush(); csv.Close(); csv = null; } };   /* flushed at exit, so the last row is complete */
            csv.WriteLine("t_s,dt_s,console,filtered,hand_x,hand_y,hand_z,hand_qx,hand_qy,hand_qz,hand_qw,out_x,out_y,out_z,out_qx,out_qy,out_qz,out_qw,tau_s"); MelonLogger.Msg("hold: logging to UserData/VectrexStereo/hold_log.csv"); }
        var c = System.Globalization.CultureInfo.InvariantCulture;
        csv.WriteLine(string.Join(",", new[] { Time.realtimeSinceStartup.ToString("0.00000", c), dt.ToString("0.00000", c), root, filtered ? "1" : "0",
            ip.x.ToString("0.000000", c), ip.y.ToString("0.000000", c), ip.z.ToString("0.000000", c), iq.x.ToString("0.000000", c), iq.y.ToString("0.000000", c), iq.z.ToString("0.000000", c), iq.w.ToString("0.000000", c),
            op.x.ToString("0.000000", c), op.y.ToString("0.000000", c), op.z.ToString("0.000000", c), oq.x.ToString("0.000000", c), oq.y.ToString("0.000000", c), oq.z.ToString("0.000000", c), oq.w.ToString("0.000000", c), tau.ToString("0.0000", c) }));
        if (++csvLines % 90 == 0) csv.Flush();
    }
    public static void Init(HarmonyLib.Harmony h) {
        System.Type tg = null; foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") tg = a.GetType("HandGrabber");
        var F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var m = tg != null ? tg.GetMethod("MoveGrabbedObject", F, null, new[] { typeof(Vector3), typeof(Quaternion), typeof(bool) }, null) : null;
        fGrabbed = tg != null ? tg.GetField("grabbedObject", F) : null; fDist = tg != null ? tg.GetField("distanceGrabData", F) : null;
        fProg = fDist != null ? fDist.FieldType.GetField("progress", F) : null;
        System.Type tgb = fGrabbed != null ? fGrabbed.FieldType : null; pRb = tgb != null ? tgb.GetProperty("GrabbedRigidbody", F) : null;   // (EmuVR's own: the body MoveGrabbedObject moves)
        if (m == null || fGrabbed == null) { MelonLogger.Msg("hold: EmuVR's HandGrabber.MoveGrabbedObject not found - the held console is not smoothed"); return; }
        h.Patch(m, prefix: new HarmonyLib.HarmonyMethod(typeof(Hold).GetMethod("Prefix", BindingFlags.Static | BindingFlags.NonPublic)));
        MelonLogger.Msg("hold: a held CAD Vectrex follows the hand like a heavy object (look.txt hold=" + AbsLook.hold.ToString("0") + ", holdtau=" + AbsLook.holdTau.ToString("0.###") + " s); every other held object by its mass (holdglobal=" + AbsLook.holdGlobal.ToString("0") + ", tau " + AbsLook.holdMin.ToString("0.###") + " + (" + AbsLook.holdMax.ToString("0.###") + " - " + AbsLook.holdMin.ToString("0.###") + ") sqrt(min(m, " + AbsLook.holdCapKg.ToString("0.#") + ") / " + AbsLook.holdCapKg.ToString("0.#") + ") s)");
    }
    // the filter itself (also used by the offline jitter test): two first-order stages toward the target, each exp(-dt / tau)
    public static void Step(ref Vector3 p1, ref Vector3 p2, ref Quaternion r1, ref Quaternion r2, Vector3 pos, Quaternion rot, float dt, float tau) {
        float a = 1f - Mathf.Exp(-dt / Mathf.Max(tau, 1e-4f));
        p1 = Vector3.LerpUnclamped(p1, pos, a); p2 = Vector3.LerpUnclamped(p2, p1, a);
        r1 = Quaternion.Slerp(r1, rot, a); r2 = Quaternion.Slerp(r2, r1, a);
    }
    // Every held object is smoothed, not only the CAD console: tau comes from the grabbed body's own Rigidbody mass, tau = holdmin + (holdmax -
    // holdmin) sqrt(min(m, holdcapkg) / holdcapkg) (EmuVR's masses: a cart of 0.1 kg gets 14 ms, the controller 0.35 kg 18 ms, the TV 16 kg 50 ms);
    // the CAD Vectrex keeps its own holdtau (0.045). Read once at the grab. EmuVR's checks after the move (the 0.08 m buzz, the 0.24 m / 0.2 s
    // "stuck" release) compare the body with the target made from the pose passed in - the filtered one - so the filter never trips them.
    public static float MassTau(float m) {
        float cap = Mathf.Max(AbsLook.holdCapKg, 1e-3f); return AbsLook.holdMin + (AbsLook.holdMax - AbsLook.holdMin) * Mathf.Sqrt(Mathf.Clamp(m, 0f, cap) / cap);
    }
    static void Prefix(object __instance, ref Vector3 __0, ref Quaternion __1, bool __2) {
        try {
            var g = fGrabbed.GetValue(__instance) as Component; int id = ((Object) __instance).GetInstanceID(); S s;
            if (!st.TryGetValue(id, out s)) { s = new S(); st[id] = s; }
            bool fly = fDist != null && fProg != null && (float) fProg.GetValue(fDist.GetValue(__instance)) >= 0f;   // (the distance grab's fly-in: EmuVR's own)
            float now = Time.realtimeSinceStartup, dt = s.last < 0f ? 0f : now - s.last; s.last = now;
            int gid = g != null ? g.GetInstanceID() : 0;
            if (gid != s.obj && g != null) {   // (a new object in this hand: what it is and its tau, once)
                s.name = g.transform.root.name; s.cad = s.name.StartsWith("ugc_Vectrex_CAD_"); Rigidbody rb = null;
                try { if (pRb != null) rb = pRb.GetValue(g, null) as Rigidbody; } catch { } if (rb == null) rb = g.GetComponentInParent<Rigidbody>();
                s.mass = rb != null ? rb.mass : 0f; s.tau = s.cad ? AbsLook.holdTau : MassTau(s.mass);
                if (!s.cad && AbsLook.holdGlobal > 0f && glogs++ < 12) MelonLogger.Msg("hold: " + s.name + " held - mass " + s.mass.ToString("0.###") + " kg" + (rb == null ? " (no Rigidbody: the lightest)" : "") + ", tau " + s.tau.ToString("0.0000") + " s");
            }
            bool on = g != null && (s.cad ? AbsLook.hold > 0f : AbsLook.holdGlobal > 0f);
            if (s.cad) s.tau = AbsLook.holdTau; else if (g != null) s.tau = MassTau(s.mass);   // (look.txt changes apply while held)
            if (!on || fly || __2 || s.tau <= 0f || gid != s.obj || dt <= 0f || dt > 0.25f) {
                s.p1 = s.p2 = __0; s.r1 = s.r2 = __1; s.obj = gid; if (g != null && (s.cad || AbsLook.holdGlobal > 0f)) Log(s.name, dt, __0, __1, __0, __1, false, s.tau); return;   // (start / reset at the hand: no jump)
            }
            Step(ref s.p1, ref s.p2, ref s.r1, ref s.r2, __0, __1, dt, s.tau); lastDt = dt;
            if (s.cad && logs++ == 0) MelonLogger.Msg("hold: " + s.name + " held - its motion filtered (tau " + s.tau.ToString("0.###") + " s, step " + (dt * 1000f).ToString("0.0") + " ms)");
            Log(s.name, dt, __0, __1, s.p2, s.r2, true, s.tau); __0 = s.p2; __1 = s.r2;
        } catch (System.Exception e) { if (logs++ < 3) MelonLogger.Msg("hold: " + e.Message); }
    }
}
}
