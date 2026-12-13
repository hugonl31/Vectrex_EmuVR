// VectrexStereo - routes the controller cable the shortest clear way between its two plugs.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// When a cable is made (the room load's re-plug and AutoPlug's ManualConnect -> Cable.Start -> Cable.ResetCable), EmuVR (1) walks a 1 cm grid
// out of both plugs (Cable.Pathfinder; only colliders on LayerDatabase.CableCollision count). In the bay the P1 port and the stored controller's
// cable exit face into the same tight cavity, so the walk gives up ("blockedSocket"), EmuVR slides its solid unblock capsule into the socket and
// walks again; (2) it lays the rope along what it found and pays it out at the cursor to Cable.length - 1.00 m for our 70 mm plug-to-plug
// distance. That 1 m coil is pushed through the bay, under and in front of the console (the Obi rope collides with the console's, the
// controller's and the desk's Obi colliders), and the mod's length keeper (CableTick) then reels it in at 0.4 m/s, which leaves a cable that
// is too long, turns in loops and dips into the console floor.
// For a cable with an end on our controller or our CAD console (look.txt cableroute 1, the default):
//  - Cable.Pathfinder is replaced. The console's ports are put on their seat first (Bay.SeatNow - a room load lays the rope before the bay's
//    0.5 s seat tick). The route runs between the rope's two pinned cord points (EmuVR pins particles 0 / 1 at each plug and 15 mm out along
//    its cord) and keeps the drawn cord's radius + 0.5 mm (then touching) clear of every solid collider on EmuVR's cable mask - the console,
//    the stored controller (its colliders are triggers while stored: still counted), the desk, the room; the plugs and EmuVR's unblock capsule
//    are not. A straight line that is clear is used as it is; else a weighted A* on a 2.5 mm grid (5 mm if that finds nothing), pulled straight
//    wherever a capsule of that radius fits (string pulling). A pinned point inside a body starts the route from the nearest free point within 10 mm.
//    The route goes to EmuVR as Cable.manualPath, evenly 5 mm apart (EmuVR's ObiCurve is a Catmull-Rom spline: uneven spans overshoot into
//    loops), with blockedSocket false (no unblock capsule) and CablePlug.isLoadingManual cleared (no hint line); EmuVR's own ResetCable then
//    builds the rope along it. Typical result: the stored controller's cable about 97 mm plug to plug (straight 70 mm), found in 1-4 ms.
//  - the rope is held on the route while the controller is stored (see Hold below) and let go to EmuVR's physics the moment it leaves the bay.
//  - look.txt cabledensity (default 1 = EmuVR's 70 particles per metre) multiplies the rope's particle count; values of 2 / 3 make the rope
//    wiggle (its 3 mm particles keep 6+ mm apart).
//  - the reset's last ChangeLength(Cable.length) lays the rope at the route's length + 2 mm instead of 1.00 m (no coil); Cable.length itself
//    (how far it can be pulled out) is EmuVR's.
//  - the length keeper (CableTick; its own rule is 1.08 x the straight line + 3 cm): while the plugs are as laid (the controller stored), the
//    route + 2 mm, taut along it (the rule's length would leave slack that drops down the bay slot); taken out: the rule, never shorter than
//    the current route (re-routed every 0.5 s at most while the plugs move), so the cable pays out around the bay lip instead of being pulled
//    tight over it.
//  - first / last path points 4 cm straight down (used for other new cables) are not applied to these cables: they would send the stored
//    controller's end through the bay floor plate into the desk; the cord leaves each plug along its own direction and follows the route.
//  - if no route is found the cable is left to EmuVR's own pathfinder (logged).
//  - the "white trail": EmuVR's CablePlug.Update draws a hint line (its LineRenderer, 32 points, material keyword LOADING_MODE, see-through)
//    from the port's plug 15 cm out along each plug and into the other plug for as long as CablePlug.isLoadingManual is set - ResetCable sets
//    it while its pathfinder runs. The route is ready at once and the flag is cleared with it: no hint line.
using System.Collections; using System.Collections.Generic; using System.Reflection; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class CableRoute {
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static System.Type tCable, tPlug; static FieldInfo fStart, fEnd, fManualPath, fBlocked, fLength, fThick, fCount; static object layerDb; static FieldInfo fMask;
    static int logs; static readonly Collider[] buf = new Collider[64];
    class Info { public float len, live, next, holdLog; public Vector3 rel, relLive; public bool pending; public List<Vector3> route; public Transform root; public GameObject hold; public MonoBehaviour cab; public float dA = 0.015f, dB = 0.015f; public bool stubDone; }
    static readonly Dictionary<int, Info> info = new Dictionary<int, Info>(); static readonly Dictionary<int, int> count0 = new Dictionary<int, int>();
    static void Log(string s) { if (logs++ < 80) MelonLogger.Msg("cable route: " + s); }
    public static void Init(HarmonyLib.Harmony h) {
        try {
            System.Type tCursor = null;
            foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) { var n = a.GetName().Name; if (n == "Assembly-CSharp") { tCable = a.GetType("Cable"); tPlug = a.GetType("CablePlug"); var tl = a.GetType("LayerDatabase"); if (tl != null) { var pi = tl.GetProperty("Instance", F); layerDb = pi != null ? (object) pi : null; fMask = tl.GetField("CableCollision", F); } } if (n == "Obi") tCursor = a.GetType("Obi.ObiRopeCursor"); }
            if (tCable == null) { Log("EmuVR's Cable not found - off"); return; }
            fStart = tCable.GetField("startPoint", F); fEnd = tCable.GetField("endPoint", F); fManualPath = tCable.GetField("manualPath", F); fBlocked = tCable.GetField("blockedSocket", F);
            fLength = tCable.GetField("length", F); fThick = tCable.GetField("thickness", F); fCount = tCable.GetField("particleCount", F);
            var mPath = tCable.GetMethod("Pathfinder", F); var mLen = tCursor != null ? tCursor.GetMethod("ChangeLength", new[] { typeof(float) }) : null;
            bool ok = mPath != null && fStart != null && fEnd != null && fManualPath != null && fBlocked != null && fLength != null;
            if (ok) h.Patch(mPath, prefix: new HarmonyLib.HarmonyMethod(typeof(CableRoute).GetMethod("PathPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
            if (ok && mLen != null) h.Patch(mLen, prefix: new HarmonyLib.HarmonyMethod(typeof(CableRoute).GetMethod("LenPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
            Log("hooks: Cable.Pathfinder " + (ok ? "replaced for our cables" : "NOT found - EmuVR's own") + ", ObiRopeCursor.ChangeLength " + (mLen != null) + ", the cable mask " + (fMask != null ? "LayerDatabase.CableCollision" : "missing (all layers)"));
        } catch (System.Exception e) { MelonLogger.Error("cable route init: " + e); }
    }
    static int Mask() {
        try { var inst = layerDb is PropertyInfo ? ((PropertyInfo) layerDb).GetValue(null, null) : null; var m = inst != null && fMask != null ? fMask.GetValue(inst) : null; if (m is LayerMask) return ((LayerMask) m).value; } catch { }
        return ~0;
    }
    static Transform Root(Transform t, string pre) { Transform r = null; for (; t != null; t = t.parent) if (t.name.StartsWith(pre)) r = t; return r; }
    public static bool Wants(object cab) {
        if (AbsLook.cableRoute <= 0f || fStart == null) return false; var a = fStart.GetValue(cab) as Transform; var b = fEnd.GetValue(cab) as Transform; if (a == null || b == null) return false;
        return Root(a, "ugc_Vectrex_Controller_Hugo") != null || Root(b, "ugc_Vectrex_Controller_Hugo") != null || Root(a, "ugc_Vectrex_CAD_") != null || Root(b, "ugc_Vectrex_CAD_") != null;
    }
    // ---------------------------------------------------------------- what blocks the cable
    static Transform pa, pb;   // (the two plugs of the cable being routed)
    static bool Blocks(Collider c) {
        if (c == null || !c.enabled) return false; var t = c.transform;
        if ((pa != null && t.IsChildOf(pa)) || (pb != null && t.IsChildOf(pb))) return false;
        if (c.name.StartsWith("CablePlugCollider") || (tPlug != null && c.GetComponentInParent(tPlug) != null)) return false;   // (plugs, EmuVR's unblock capsule)
        if (c.isTrigger) return Root(t, "ugc_Vectrex_Controller_Hugo") != null;   // (the stored controller's colliders are triggers while it is in the bay: still its body)
        var rb = c.attachedRigidbody; if (rb != null && rb.GetComponent("HandGrabber") != null) return false;
        return true;
    }
    static int mask;
    static bool Free(Vector3 p, float r) { int n = Physics.OverlapSphereNonAlloc(p, r, buf, mask, QueryTriggerInteraction.Collide); for (int i = 0; i < n; i++) if (Blocks(buf[i])) return false; return true; }
    static bool Clear(Vector3 p, Vector3 q, float r) { int n = Physics.OverlapCapsuleNonAlloc(p, q, r, buf, mask, QueryTriggerInteraction.Collide); for (int i = 0; i < n; i++) if (Blocks(buf[i])) return false; return true; }
    // EmuVR pins the rope's first two particles at the plug and 15 mm out along its cord (ResetCable's ObiParticleHandle): the route starts there.
    // Stored, the controller's cord points down into the bay floor plate and that 15 mm point lies about 1.6 mm inside it, so for our cables the
    // pinned point is put at the longest distance <= 15 mm (>= 6 mm) that is clear of every body by the drawn cord's radius (StubD; EmuVR's
    // handle is moved there once the rope is made - SetStub). A pinned point still inside a body starts the route from the nearest free point
    // within 10 mm (Out).
    public static float StubD(Transform plug, object cab) {
        float th = cab != null && fThick != null ? Mathf.Max(0.001f, System.Convert.ToSingle(fThick.GetValue(cab))) : 0.003f; var o0 = pa; var o1 = pb; pa = plug; pb = null; mask = Mask();
        try { for (float d = 0.015f; d >= 0.0059f; d -= 0.001f) if (Free(plug.position + plug.forward * d, th * 0.5f)) return d; return 0.015f; } finally { pa = o0; pb = o1; }
    }
    static Vector3 Pinned(Transform plug, float d) { return plug.position + plug.forward * d; }
    static Vector3 Out(Vector3 p0, Vector3 toward, float r, out bool moved) {
        moved = false; if (Free(p0, r)) return p0; float best = 1e9f; Vector3 bp = p0;
        for (int d = 1; d <= 4; d++) { for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) for (int k = -1; k <= 1; k++) { if (i == 0 && j == 0 && k == 0) continue;
                var q = p0 + new Vector3(i, j, k).normalized * (0.0025f * d); if (!Free(q, r)) continue; float sc = (q - toward).magnitude; if (sc < best) { best = sc; bp = q; } }
            if (best < 1e8f) { moved = true; return bp; } }
        return p0;
    }
    // ---------------------------------------------------------------- the route: weighted A* on a grid, then string pulling
    class Heap { readonly List<KeyValuePair<float, long>> a = new List<KeyValuePair<float, long>>(); public int Count { get { return a.Count; } }
        public void Push(float f, long k) { a.Add(new KeyValuePair<float, long>(f, k)); int i = a.Count - 1; while (i > 0) { int p = (i - 1) / 2; if (a[p].Key <= a[i].Key) break; var t = a[p]; a[p] = a[i]; a[i] = t; i = p; } }
        public long Pop() { var top = a[0].Value; var last = a[a.Count - 1]; a.RemoveAt(a.Count - 1); if (a.Count > 0) { a[0] = last; int i = 0; for (;;) { int l = 2 * i + 1, r = l + 1, m = i; if (l < a.Count && a[l].Key < a[m].Key) m = l; if (r < a.Count && a[r].Key < a[m].Key) m = r; if (m == i) break; var t = a[m]; a[m] = a[i]; a[i] = t; i = m; } } return top; } }
    static long Key(int i, int j, int k) { return ((long) (i + 1048576) << 42) | ((long) (j + 1048576) << 21) | (long) (k + 1048576); }
    static void Unkey(long key, out int i, out int j, out int k) { i = (int) ((key >> 42) & 0x1FFFFF) - 1048576; j = (int) ((key >> 21) & 0x1FFFFF) - 1048576; k = (int) (key & 0x1FFFFF) - 1048576; }
    static List<Vector3> Search(Vector3 a0, Vector3 b0, float r, float h, int budget, float pad, out int used) {
        used = 0; var lo = Vector3.Min(a0, b0) - Vector3.one * pad; var hi = Vector3.Max(a0, b0) + Vector3.one * pad;
        var g = new Dictionary<long, float>(); var from = new Dictionary<long, long>(); var free = new Dictionary<long, bool>(); var closed = new HashSet<long>(); var open = new Heap();
        long s = Key(0, 0, 0); g[s] = 0f; open.Push(Vector3.Distance(a0, b0) * 1.3f, s); long goal = long.MinValue;
        while (open.Count > 0 && used < budget) {
            long cur = open.Pop(); if (!closed.Add(cur)) continue; used++; int i, j, k; Unkey(cur, out i, out j, out k); var p = a0 + new Vector3(i, j, k) * h;
            if ((p - b0).magnitude < h * 1.8f && Clear(p, b0, r)) { goal = cur; break; }
            float gc = g[cur];
            for (int di = -1; di <= 1; di++) for (int dj = -1; dj <= 1; dj++) for (int dk = -1; dk <= 1; dk++) {
                if (di == 0 && dj == 0 && dk == 0) continue; long nk = Key(i + di, j + dj, k + dk); if (closed.Contains(nk)) continue;
                var q = a0 + new Vector3(i + di, j + dj, k + dk) * h; if (q.x < lo.x || q.y < lo.y || q.z < lo.z || q.x > hi.x || q.y > hi.y || q.z > hi.z) continue;
                bool fr; if (!free.TryGetValue(nk, out fr)) { fr = Free(q, r); free[nk] = fr; } if (!fr) continue;
                float ng = gc + h * Mathf.Sqrt(di * di + dj * dj + dk * dk); float og; if (g.TryGetValue(nk, out og) && og <= ng) continue;
                g[nk] = ng; from[nk] = cur; open.Push(ng + Vector3.Distance(q, b0) * 1.3f, nk); }
        }
        if (goal == long.MinValue) return null;
        var path = new List<Vector3> { b0 }; for (long c = goal; ; ) { int i, j, k; Unkey(c, out i, out j, out k); path.Add(a0 + new Vector3(i, j, k) * h); long pr; if (!from.TryGetValue(c, out pr)) break; c = pr; }
        path.Reverse(); path[0] = a0;
        // string pulling: from each kept point straight to the farthest one a capsule of radius r still reaches
        var o = new List<Vector3> { path[0] }; int at = 0;
        while (at < path.Count - 1) { int best = at + 1; for (int t = path.Count - 1; t > at + 1; t--) if (Clear(path[at], path[t], r)) { best = t; break; } o.Add(path[best]); at = best; }
        return o;
    }
    static float Len(Transform a, Transform b, List<Vector3> r) { float L = Vector3.Distance(a.position, r[0]) + Vector3.Distance(r[r.Count - 1], b.position); for (int i = 1; i < r.Count; i++) L += Vector3.Distance(r[i - 1], r[i]); return L; }
    // returns the route (world points, plug exit to plug exit) or null
    static List<Vector3> Route(Component cab, Transform a, Transform b, int budget, out string how) { return Route(cab, a, b, budget, false, out how); }
    static float dA = 0.015f, dB = 0.015f;   // (the pinned cord lengths of the last route)
    static List<Vector3> Route(Component cab, Transform a, Transform b, int budget, bool light, out string how) {
        how = ""; pa = a; pb = b; mask = Mask(); float th = fThick != null ? System.Convert.ToSingle(fThick.GetValue(cab)) : 0.003f;
        try {
            th = Mathf.Max(0.001f, th); dA = StubD(a, cab); dB = StubD(b, cab); pa = a; pb = b; mask = Mask(); var A = Pinned(a, dA); var B = Pinned(b, dB);
            foreach (var r in light ? new[] { th * 0.5f + 0.0005f } : new[] { th * 0.5f + 0.0005f, th * 0.5f }) {   // (the drawn cord's radius (Cable.thickness / 2) + 0.5 mm, then touching)
                bool ma, mb; var a0 = Out(A, B, r, out ma); var b0 = Out(B, A, r, out mb);
                var head = new List<Vector3>(); if (ma) head.Add(A); var tail = new List<Vector3>(); if (mb) tail.Add(B);
                if (Clear(a0, b0, r)) { how = "straight, clear by " + (r * 1000f).ToString("0.#") + " mm" + Moved(ma, mb); var l = new List<Vector3>(head) { a0, b0 }; l.AddRange(tail); return l; }
                foreach (var hp in light ? new[] { new Vector3(0.005f, 0.12f, 0f) } : new[] { new Vector3(0.0025f, 0.06f, 0f), new Vector3(0.005f, 0.12f, 0f) }) { int used; var p = Search(a0, b0, r, hp.x, budget, hp.y, out used);
                    if (p != null) { how = p.Count + " points (A* " + (hp.x * 1000f).ToString("0.#") + " mm grid, " + used + " cells, clear by " + (r * 1000f).ToString("0.#") + " mm" + Moved(ma, mb) + ")"; var l = new List<Vector3>(head); l.AddRange(p); l.AddRange(tail); return l; }
                    how += (how.Length > 0 ? "; " : "") + "no route on the " + (hp.x * 1000f).ToString("0.#") + " mm grid at " + (r * 1000f).ToString("0.#") + " mm (" + used + " cells)"; }
            }
            return null;
        } finally { pa = null; pb = null; }
    }
    static string Moved(bool ma, bool mb) { return ma || mb ? "; " + (ma && mb ? "both pinned cord points" : ma ? "the start's pinned cord point" : "the end's pinned cord point") + " in a body - left to the nearest free point" : ""; }
    static List<Vector3> Even(List<Vector3> r, float step) {
        var o = new List<Vector3> { r[0] }; for (int i = 1; i < r.Count; i++) { float L = Vector3.Distance(r[i - 1], r[i]); int n = Mathf.Max(1, Mathf.RoundToInt(L / step)); for (int k = 1; k <= n; k++) o.Add(Vector3.Lerp(r[i - 1], r[i], (float) k / n)); }
        return o;
    }
    static IEnumerator Empty() { yield break; }
    // EmuVR's Cable.Pathfinder(begin, end) - replaced for our cables
    static bool PathPrefix(MonoBehaviour __instance, Transform __0, Transform __1, ref IEnumerator __result) {
        try {
            if (__0 == null || __1 == null || !Wants(__instance)) return true;
            Bay.SeatNow();   // the ports on their seat first: the plugs move with them
            float t0 = Time.realtimeSinceStartup; string how; var r = Route(__instance, __0, __1, 40000, out how); float ms = (Time.realtimeSinceStartup - t0) * 1000f;
            if (r == null) { Log(__instance.name + ": " + how + " - EmuVR's own pathfinder (" + ms.ToString("0") + " ms)"); return true; }
            fManualPath.SetValue(__instance, Even(r, 0.005f).ToArray()); fBlocked.SetValue(__instance, false);   // (EmuVR's ObiCurve is a Catmull-Rom spline through these: evenly 5 mm apart (as the 10 / 15 mm plug-exit points) it follows the route; uneven spans overshoot into loops)
            int pc0; if (!count0.TryGetValue(__instance.GetInstanceID(), out pc0)) { pc0 = fCount != null ? System.Convert.ToInt32(fCount.GetValue(__instance)) : 0; count0[__instance.GetInstanceID()] = pc0; }
            if (fCount != null && pc0 > 0) fCount.SetValue(__instance, Mathf.Max(1, Mathf.RoundToInt(pc0 * Mathf.Clamp(AbsLook.cableDensity, 1f, 6f))));   // (read by ResetCable right after this, for the rope's resolution)
            var op = tPlug != null ? __0.GetComponent(tPlug) : null; var fl = tPlug != null ? tPlug.GetField("isLoadingManual", F) : null; if (op != null && fl != null) fl.SetValue(op, false);   // (no "loading" hint line: EmuVR draws it while its pathfinder runs)
            float L = Len(__0, __1, r), D = Vector3.Distance(__0.position, __1.position);
            Info old; if (info.TryGetValue(__instance.GetInstanceID(), out old)) Release(old, "re-laid");
            var root = Root(__0, "ugc_Vectrex_CAD_") ?? Root(__1, "ugc_Vectrex_CAD_") ?? __0.root; var loc = new List<Vector3> { root.InverseTransformPoint(__0.position) }; foreach (var q in r) loc.Add(root.InverseTransformPoint(q)); loc.Add(root.InverseTransformPoint(__1.position));
            info[__instance.GetInstanceID()] = new Info { len = L, live = L, rel = Rel(__0, __1), relLive = Rel(__0, __1), pending = true, route = loc, root = root, cab = __instance, dA = dA, dB = dB };
            __result = Empty();
            Log(__instance.name + " (" + Who(__0) + " -> " + Who(__1) + "): laid along the shortest clear route - " + how + ", " + (L * 1000f).ToString("0") + " mm plug to plug (straight " + (D * 1000f).ToString("0") + " mm), " + ms.ToString("0") + " ms; particles " + (fCount != null ? fCount.GetValue(__instance) : "?") + " per metre (EmuVR's " + pc0 + ")");
            return false;
        } catch (System.Exception e) { MelonLogger.Error("cable route: " + e); return true; }
    }
    static string Who(Transform t) { if (Root(t, "ugc_Vectrex_Controller_Hugo") != null) return "the controller"; return Root(t, "ugc_Vectrex_CAD_") != null && t.parent != null ? t.parent.name : t.name; }
    // the reset's last ObiRopeCursor.ChangeLength(Cable.length): the rope laid at the route's length, not EmuVR's 1 m
    static void LenPrefix(MonoBehaviour __instance, ref float __0) {
        try {
            if (tCable == null || info.Count == 0) return; var cab = __instance.GetComponent(tCable); if (cab == null) return; Info inf;
            if (!info.TryGetValue(cab.GetInstanceID(), out inf) || !inf.pending) return; float L = System.Convert.ToSingle(fLength.GetValue(cab)); if (Mathf.Abs(__0 - L) > 1e-4f) return;
            inf.pending = false; float nl = Mathf.Min(L, inf.len + 0.002f); Log(cab.name + ": the rope laid at " + (nl * 1000f).ToString("0") + " mm (EmuVR's " + (L * 1000f).ToString("0") + " mm)"); __0 = nl;
        } catch (System.Exception e) { MelonLogger.Error("cable route length: " + e); }
    }
    // the length keeper's target (CableTick's own rule is 1.08 x the straight line + 3 cm, in gently, out at once):
    //  - the plugs as when the rope was laid (the controller stored, within 1 cm): the route's length + 2 mm - taut along the route, no slack to sag into the bay;
    //  - otherwise (taken out, delivered): the rule, but never shorter than the current route + 3 % + 5 mm (re-routed every 0.5 s at most while the plugs move).
    static Vector3 Rel(Transform a, Transform b) { return Quaternion.Inverse(a.rotation) * (b.position - a.position); }
    public static float Target(Component cab, Transform a, Transform b, float rule) {
        Info inf; if (cab == null || !info.TryGetValue(cab.GetInstanceID(), out inf) || AbsLook.cableRoute <= 0f) return rule;
        var rel = Rel(a, b); if ((rel - inf.rel).magnitude < 0.01f) return inf.len + 0.002f;
        if ((rel - inf.relLive).magnitude >= 0.005f && Time.unscaledTime >= inf.next) { inf.next = Time.unscaledTime + 0.5f; inf.relLive = rel; string how; var r = Route(cab, a, b, 2000, true, out how); inf.live = r != null ? Len(a, b, r) : Vector3.Distance(a.position, b.position); }
        return Mathf.Max(rule, inf.live * 1.03f + 0.005f);
    }
    public static void Forget(Component cab) { Info inf; if (cab != null && info.TryGetValue(cab.GetInstanceID(), out inf)) { Release(inf, "forgotten"); info.Remove(cab.GetInstanceID()); } }
    // ---------------------------------------------------------------- held on the route while the controller is stored
    // In the bay the cable runs through a slot 4-11 mm wide between the console's inside and the stored controller (whose colliders are triggers, so the
    // rope does not collide with it); under its own weight a free rope there can sag off the route, and its 14 mm segments can cut the button housing's
    // corner. While the controller is stored and the plugs are as when the rope was laid, the rope's inner particles are held on the route
    // (an ObiParticleHandle under the console: they move with it if the console is carried; the route's corners are particles, so no segment cuts one); the
    // moment the controller leaves the bay - grabbed, or the plugs move - they are let go and the cable is EmuVR's physics again. Put back into the bay, the
    // rope is held on the route again once its length is back to the route's.
    static System.Type tHandle; static MethodInfo mAdd; static PropertyInfo pActor; static float nextHold;
    public static void Tick() {
        if (info.Count == 0 || Time.unscaledTime < nextHold) return; nextHold = Time.unscaledTime + 0.1f; List<int> gone = null;
        foreach (var kv in info) { var inf = kv.Value; if (inf.cab == null || inf.root == null) { Release(inf, "gone"); (gone = gone ?? new List<int>()).Add(kv.Key); continue; }
            try { var a = fStart.GetValue(inf.cab) as Transform; var b = fEnd.GetValue(inf.cab) as Transform; if (a == null || b == null) continue;
                var ctl = Root(a, "ugc_Vectrex_Controller_Hugo") ?? Root(b, "ugc_Vectrex_Controller_Hugo"); bool stored = ctl != null && Bay.Pinned(ctl) && (Rel(a, b) - inf.rel).magnitude < 0.01f && AbsLook.cableRoute > 0f;
                if (!stored) { if (inf.hold != null) Release(inf, ctl != null && !Bay.Pinned(ctl) ? "the controller left the bay" : "the plugs moved"); continue; }
                if (!inf.pending && !inf.stubDone) SetStub(inf, a, b);
                if (inf.hold == null && !inf.pending) Hold(inf); }
            catch (System.Exception e) { if (logs < 80) Log("hold: " + e.Message); } }
        if (gone != null) foreach (var k in gone) info.Remove(k);
    }
    static void SetStub(Info inf, Transform a, Transform b) {
        inf.stubDone = true;
        foreach (var e in new[] { new { h = "startHandle", t = a, d = inf.dA }, new { h = "endHandle", t = b, d = inf.dB } }) { if (e.d >= 0.0149f) continue;
            var hd = Fv(inf.cab, e.h) as Component; var lp = hd != null ? Fv(hd, "handledParticlePositions") as List<Vector3> : null; if (lp == null || lp.Count < 2) continue;
            lp[1] = hd.transform.InverseTransformPoint(e.t.position + e.t.forward * e.d); Log(inf.cab.name + ": " + (e.h == "startHandle" ? "start" : "end") + " plug's pinned cord " + (e.d * 1000f).ToString("0") + " mm instead of EmuVR's 15 mm (its 15 mm point is in a body)"); }
    }
    static void Release(Info inf, string why) { if (inf == null || inf.hold == null) return; Object.Destroy(inf.hold); inf.hold = null; Log((inf.cab != null ? inf.cab.name : "a cable") + ": let go (" + why + ") - EmuVR's physics"); }
    static void Hold(Info inf) {
        var rope = Fv(inf.cab, "rope"); if (rope == null || !(bool) Pv(rope, "InSolver")) return;
        float rest = System.Convert.ToSingle(Pv(rope, "RestLength")); if (Mathf.Abs(rest - (inf.len + 0.002f)) > 0.005f) return;   // (its length back to the route's first)
        var dc = Pv(rope, "DistanceConstraints"); var bt = dc != null ? dc.GetType().GetMethod("GetFirstBatch").Invoke(dc, null) : null; var si = bt != null ? Fv(bt, "springIndices") as List<int> : null;
        int cnt = bt != null ? System.Convert.ToInt32(Pv(bt, "ConstraintCount")) : 0; if (si == null || cnt < 3) return;
        var chain = new List<int> { si[0] }; for (int c = 0; c < cnt && 2 * c + 1 < si.Count; c++) chain.Add(si[2 * c + 1]);
        var pts = Place(inf, chain.Count); if (pts == null) { if (Time.unscaledTime > inf.holdLog) { inf.holdLog = Time.unscaledTime + 30f; Log(inf.cab.name + ": not held - " + chain.Count + " particles for " + (inf.route.Count - 1) + " route legs"); } return; }
        if (tHandle == null) { foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies()) if (asm.GetName().Name == "Obi") tHandle = asm.GetType("Obi.ObiParticleHandle"); if (tHandle == null) return;
            mAdd = tHandle.GetMethod("AddParticle", new[] { typeof(int), typeof(Vector3), typeof(Quaternion), typeof(float), typeof(float) }); pActor = tHandle.GetProperty("Actor"); }
        var inv = Fv(rope, "invMasses") as float[]; if (inv == null || mAdd == null || pActor == null) return;
        var go = new GameObject("VectrexCableHold"); go.transform.SetParent(inf.root, false); var hd = go.AddComponent(tHandle); pActor.SetValue(hd, rope, null);
        for (int k = 2; k < chain.Count - 2; k++) { int i = chain[k]; mAdd.Invoke(hd, new object[] { i, pts[k], Quaternion.identity, i < inv.Length ? inv[i] : 1f, 0f }); }   // (0 / 1 and the last two: EmuVR's own plug handles)
        inf.hold = go; if (Time.unscaledTime > inf.holdLog) { inf.holdLog = Time.unscaledTime + 5f; Log(inf.cab.name + ": held on its route while the controller is stored - " + (chain.Count - 4) + " particles, " + (inf.len * 1000f).ToString("0") + " mm plug to plug"); }
    }
    // n points from plug to plug along the route, evenly spaced but with every route corner on a point (no chord cuts a corner); null if too few points
    static List<Vector3> Place(Info inf, int n) {
        var w = new List<Vector3>(); foreach (var q in inf.route) w.Add(inf.root.TransformPoint(q));
        var seg = new List<float>(); float tot = 0f; for (int i = 1; i < w.Count; i++) { float l = Vector3.Distance(w[i - 1], w[i]); seg.Add(l); tot += l; }
        int spans = n - 1; if (spans < seg.Count || tot <= 0f) return null;
        var cnt = new int[seg.Count]; int used = 0; var rem = new List<KeyValuePair<float, int>>();
        for (int i = 0; i < seg.Count; i++) { float ex = seg[i] / tot * spans; cnt[i] = Mathf.Max(1, Mathf.FloorToInt(ex)); used += cnt[i]; rem.Add(new KeyValuePair<float, int>(ex - Mathf.Floor(ex), i)); }
        rem.Sort((x, y) => y.Key.CompareTo(x.Key)); for (int j = 0; used < spans; j = (j + 1) % rem.Count) { cnt[rem[j].Value]++; used++; }
        while (used > spans) { int bi = -1; float bl = 1e9f; for (int i = 0; i < seg.Count; i++) if (cnt[i] > 1 && seg[i] / cnt[i] < bl) { bl = seg[i] / cnt[i]; bi = i; } if (bi < 0) return null; cnt[bi]--; used--; }
        var o = new List<Vector3> { w[0] }; for (int i = 0; i < seg.Count; i++) for (int k = 1; k <= cnt[i]; k++) o.Add(Vector3.Lerp(w[i], w[i + 1], (float) k / cnt[i]));
        return o;
    }
    static object Fv(object o, string n) { for (var t = o != null ? o.GetType() : null; t != null; t = t.BaseType) { var f = t.GetField(n, F); if (f != null) return f.GetValue(o); } return null; }
    static object Pv(object o, string n) { for (var t = o != null ? o.GetType() : null; t != null; t = t.BaseType) { var p = t.GetProperty(n, F); if (p != null) return p.GetValue(o, null); } return null; }
}
}
