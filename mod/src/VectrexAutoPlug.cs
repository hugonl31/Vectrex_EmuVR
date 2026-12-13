// VectrexStereo - a CAD Vectrex taken from the UGC list arrives with its controller stored in the bay and plugged into port 1.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// The user can still take the controller out of the bay and unplug it, and the controller UGC stays in the list for port 2.
// How a list spawn is detected:
//  - Host (also single-player, where EmuVR is the host and the list never sends the network command): InventoryItem.GrabInstance(handGrab)
//    branches on NetworkManager.IsClientOnly; the host instantiates the item itself, grabs it (HandGrabber.InventoryGrab in VR,
//    ObjectGrabber.Grab on the desktop) and ends with Mirror NetworkServer.Spawn(item, null). A prefix / postfix on GrabInstance marks
//    "a list spawn is running" and a postfix on NetworkServer.Spawn(GameObject, NetworkConnection) queues a CAD console spawned inside it.
//  - Netplay client: EmuVR 1.0.13's list spawn (NetworkSpawner.CallCmdClientInventorySpawn, on the host) ends in TargetGrab(target)
//    (desktop, handType < 0) or TargetHandGrab(handType, item, ...) (VR), their only caller. A postfix on both means "fresh from the
//    UGC list". A room load (LevelSerializer.LoadCoroutine) never calls them, so a loaded room keeps its own saved controller.
// What happens next:
//  - Only the host (Mirror NetworkServer.active) spawns; a netplay client gets the host's networked controller and plug.
//  - Once the console has grown to its room size: one controller UGC instance (PropManager.GetObjectPrefabById, Instantiate under
//    LevelSerializer.container, NetworkServer.Spawn - the room load's own recipe) on the bay's stored pose (VectrexBay), stored with
//    the bay pin; 0.5 s later it is plugged into Controller Port 1 with CableSocket.ManualConnect (the call the room load re-plugs
//    with, so the save records it like a hand-made plug), then EmuVR's Cable.ResetCable.
//  - Skipped when that console already has a controller stored or anything in port 1, when the controller UGC is not installed or
//    fails to load, or with look.txt ctlautoplug 0.
//  - A console that goes away (deleted, binned, put back into the menu) while the controller made for it is still stored in its bay
//    takes that controller with it (EmuVR's own ObjectDestroyer shrink, networked). Once the controller has been out of the bay it
//    belongs to the room and stays.
//  - EmuVR loads a UGC's bundle only when it is needed (a room that has it, or a click on its list item), so in a fresh session where
//    the console is taken first the controller's Prop has no prefab yet. The controller is then loaded the way the UGC list's own
//    click does it - InventoryItem.LoadProp -> NetworkSpawner.CmdSyncProp(hash) -> RpcSyncProp -> PropManager.LoadByHash ->
//    PropManager.Load (bundle + async asset load, on every player) - started as soon as the console is queued and polled every 0.1 s
//    for at most 30 s without blocking. Like the list's own LoadProp, it counts as ready only when this player's prefab is there and
//    every other player's state for it is >= 2. If no load has started after 3 s, PropManager.Load(prop) is started directly (this
//    player only). A failed or timed-out load is logged with its reason and the console is left alone. Only that one UGC is loaded.
using System.Collections.Generic; using System.Reflection; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class AutoPlug {
    const string CtlId = "ugc_Vectrex_Controller_Hugo_1e30ad72";
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    class Job { public Transform cad; public float t, lastScale = -1f; public int step, tries; public Transform ctl; public bool grown, loadAsked, direct; public float loadT0 = -1f; }
    static readonly List<Job> jobs = new List<Job>(); static int logs;
    class Kit { public Transform cad, ctl; public bool wasOut; }   // (each console and the controller made for it; the controller goes with the console while it was never taken out)
    static readonly List<Kit> kits = new List<Kit>();
    static System.Type tLS, tSock; static MethodInfo mPrefab, mSpawn, mConnect; static PropertyInfo pActive; static FieldInfo fActive;
    static MethodInfo mObjById, mLoad, mCoStart, mCmdSync; static FieldInfo fNSInst, fPlayers, fLocal, fRemote;   // (loading the controller UGC as the list does)
    const float LoadWait = 30f, DirectAfter = 3f;
    static int listDepth, listFrame = -1; static bool listHand;   // (inside InventoryItem.GrabInstance - the host's list spawn - and which grab it was)
    static void Log(string s) { if (logs++ < 60) MelonLogger.Msg("autoplug: " + s); }
    public static void Init(HarmonyLib.Harmony h) {
        try {
            System.Reflection.Assembly ac = null, mir = null;
            foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) { if (a.GetName().Name == "Assembly-CSharp") ac = a; if (a.GetName().Name == "Mirror") mir = a; }
            if (ac == null) { Log("Assembly-CSharp not found - off"); return; }
            var tNS = ac.GetType("NetworkSpawner"); var tPM = ac.GetType("PropManager"); tLS = ac.GetType("LevelSerializer"); tSock = ac.GetType("CableSocket");
            var mTG = tNS != null ? tNS.GetMethod("TargetGrab", F) : null; var mTHG = tNS != null ? tNS.GetMethod("TargetHandGrab", F) : null;
            mPrefab = tPM != null ? tPM.GetMethod("GetObjectPrefabById", F) : null; mConnect = tSock != null ? tSock.GetMethod("ManualConnect", F) : null;
            var tSrv = mir != null ? mir.GetType("Mirror.NetworkServer") : null;
            if (tSrv != null) { pActive = tSrv.GetProperty("active", F); if (pActive == null) fActive = tSrv.GetField("active", F);
                foreach (var m in tSrv.GetMethods(F)) { var ps = m.GetParameters(); if (m.Name == "Spawn" && ps.Length == 2 && ps[0].ParameterType == typeof(GameObject) && ps[1].ParameterType.Name == "NetworkConnection") mSpawn = m; } }
            if (mTG == null || mTHG == null || mPrefab == null || mConnect == null || mSpawn == null || tLS == null || (pActive == null && fActive == null)) {
                Log("not all EmuVR methods found (TargetGrab " + (mTG != null) + ", TargetHandGrab " + (mTHG != null) + ", GetObjectPrefabById " + (mPrefab != null) + ", CableSocket.ManualConnect " + (mConnect != null)
                    + ", NetworkServer.Spawn " + (mSpawn != null) + ", NetworkServer.active " + (pActive != null || fActive != null) + ") - off"); return; }
            {   // (EmuVR's lazy UGC load via the list's own LoadProp path; if not found, no controller is made while it is not loaded)
                var tProp = ac.GetType("Prop"); var tCM = ac.GetType("CoroutineManager"); var tSP = ac.GetType("SessionPlayer");
                mObjById = tPM.GetMethod("GetObjectById", F); mLoad = tProp != null ? tPM.GetMethod("Load", F, null, new[] { tProp }, null) : null;
                mCoStart = tCM != null ? tCM.GetMethod("Start", F, null, new[] { typeof(System.Collections.IEnumerator) }, null) : null;
                fNSInst = tNS.GetField("Instance", F); mCmdSync = tNS.GetMethod("CmdSyncProp", F, null, new[] { typeof(string) }, null);
                if (tSP != null) { fPlayers = tSP.GetField("Players", F); fLocal = tSP.GetField("LocalPlayer", F); fRemote = tSP.GetField("remotePropStates", F); }
                if (mObjById == null || mLoad == null || mCoStart == null || fNSInst == null || mCmdSync == null)
                    Log("the UGC loader not all found (GetObjectById " + (mObjById != null) + ", PropManager.Load(Prop) " + (mLoad != null) + ", CoroutineManager.Start " + (mCoStart != null) + ", NetworkSpawner.CmdSyncProp " + (mCmdSync != null) + ") - a controller UGC that is not loaded yet gets no controller");
            }
            var tII = ac.GetType("InventoryItem"); var mGI = tII != null ? tII.GetMethod("GrabInstance", F) : null;   // (the host's list spawn)
            if (mGI == null || mGI.GetParameters().Length != 1) { Log("InventoryItem.GrabInstance(bool) not found - the host's list spawn is not hooked (only a netplay client's)"); }
            else { h.Patch(mGI, prefix: new HarmonyLib.HarmonyMethod(typeof(AutoPlug).GetMethod("GIPre", BindingFlags.Static | BindingFlags.NonPublic)), postfix: new HarmonyLib.HarmonyMethod(typeof(AutoPlug).GetMethod("GIPost", BindingFlags.Static | BindingFlags.NonPublic)));
                h.Patch(mSpawn, postfix: new HarmonyLib.HarmonyMethod(typeof(AutoPlug).GetMethod("SpawnPost", BindingFlags.Static | BindingFlags.NonPublic)));
                var tHG = ac.GetType("HandGrabber"); var mIG = tHG != null ? tHG.GetMethod("InventoryGrab", F) : null; var tOG = ac.GetType("ObjectGrabber"); var mOG = tOG != null ? tOG.GetMethod("Grab", F) : null;
                if (mIG != null) h.Patch(mIG, postfix: new HarmonyLib.HarmonyMethod(typeof(AutoPlug).GetMethod("IGPost", BindingFlags.Static | BindingFlags.NonPublic)));
                if (mOG != null) h.Patch(mOG, postfix: new HarmonyLib.HarmonyMethod(typeof(AutoPlug).GetMethod("OGPost", BindingFlags.Static | BindingFlags.NonPublic))); }
            h.Patch(mTG, postfix: new HarmonyLib.HarmonyMethod(typeof(AutoPlug).GetMethod("TGPost", BindingFlags.Static | BindingFlags.NonPublic)));
            h.Patch(mTHG, postfix: new HarmonyLib.HarmonyMethod(typeof(AutoPlug).GetMethod("THGPost", BindingFlags.Static | BindingFlags.NonPublic)));
            Log("on (look.txt ctlautoplug=" + AbsLook.ctlAutoPlug.ToString("0") + "): a CAD console from the UGC list gets its controller stored in the bay and plugged into port 1 (host only)");
            Log("hooks: the host's list spawn InventoryItem.GrabInstance + NetworkServer.Spawn " + (mGI != null) + "; a netplay client's TargetGrab / TargetHandGrab True");
        } catch (System.Exception e) { Log("init: " + e.Message); }
    }
    static bool Host() { try { var v = pActive != null ? pActive.GetValue(null, null) : fActive.GetValue(null); return v is bool && (bool) v; } catch { return false; } }
    static void GIPre(object[] __args) { listDepth++; listFrame = Time.frameCount; listHand = __args != null && __args.Length > 0 && __args[0] is bool && (bool) __args[0]; }
    static void GIPost() { if (listDepth > 0) listDepth--; }
    static bool InList() { if (listDepth > 0 && listFrame != Time.frameCount) listDepth = 0; return listDepth > 0; }   // (a GrabInstance that threw: its flag ends with its frame)
    static bool Ours(GameObject g) { for (var t = g != null ? g.transform : null; t != null; t = t.parent) if (t.name.StartsWith("ugc_Vectrex_CAD_")) return true; return false; }
    static void IGPost(object[] __args) { try { var g = __args != null && __args.Length > 1 ? __args[1] as GameObject : null; if (InList() && Ours(g)) Log(g.name + ": the list spawn's VR hand grab (HandGrabber.InventoryGrab, hand " + __args[0] + ")"); } catch { } }
    static void OGPost(object[] __args) { try { var g = __args != null && __args.Length > 2 ? __args[2] as GameObject : null; if (InList() && Ours(g)) Log(g.name + ": the list spawn's desktop grab (ObjectGrabber.Grab)"); } catch { } }
    static void SpawnPost(object[] __args) { try { if (!InList()) return; var g = __args != null && __args.Length > 0 ? __args[0] as GameObject : null; if (Ours(g)) Queue(g, "InventoryItem.GrabInstance(" + (listHand ? "hand" : "desktop") + ") -> NetworkServer.Spawn"); } catch (System.Exception e) { Log("spawn: " + e.Message); } }
    static void TGPost(GameObject target) { Queue(target, "TargetGrab"); }
    static void THGPost(GameObject item) { Queue(item, "TargetHandGrab"); }
    static void Queue(GameObject g, string via) {
        try {
            if (g == null || AbsLook.ctlAutoPlug <= 0f) return; Transform r = null;
            for (var t = g.transform; t != null; t = t.parent) if (t.name.StartsWith("ugc_Vectrex_CAD_")) r = t;
            if (r == null) return;
            if (!Host()) { Log(r.name + " from the UGC list (" + via + ") - not the host: nothing made here (the host's controller arrives over the network)"); return; }
            foreach (var j in jobs) if (j.cad == r) return;
            var job = new Job { cad = r, t = Time.unscaledTime + 0.5f }; jobs.Add(job); Log(r.name + " fresh from the UGC list (" + via + ") - its controller follows");
            LoadCtl(job);   // (start loading the controller UGC now, while the console grows in)
        } catch (System.Exception e) { Log("queue: " + e.Message); }
    }
    public static void Tick() {
        KitTick();
        if (jobs.Count == 0) return;
        for (int i = jobs.Count - 1; i >= 0; i--) { var j = jobs[i]; if (j.cad == null) { jobs.RemoveAt(i); continue; } if (Time.unscaledTime < j.t) continue;
            bool done; try { done = Step(j); } catch (System.Exception e) { Log("step " + j.step + ": " + e.Message); done = true; } if (done) jobs.RemoveAt(i); }
    }
    static void KitTick() {
        for (int i = kits.Count - 1; i >= 0; i--) { var k = kits[i];
            if (k.ctl == null) { kits.RemoveAt(i); continue; }
            if (k.cad != null) { if (!k.wasOut && !Bay.Pinned(k.ctl)) { k.wasOut = true; Log(k.cad.name + ": its controller has been out of the bay - it is his now and stays if the console goes"); } continue; }
            kits.RemoveAt(i); if (k.wasOut) continue;
            try { System.Type tOD = null; foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") tOD = a.GetType("ObjectDestroyer");
                var md = tOD != null ? tOD.GetMethod("Destroy", F) : null;
                if (md != null) md.Invoke(null, new object[] { k.ctl.gameObject, k.ctl.position }); else Object.Destroy(k.ctl.gameObject);
                Log("a console that came with its controller is gone (deleted / binned / put back) while the controller was still stored - the controller goes with it (" + (md != null ? "EmuVR's ObjectDestroyer" : "Destroy") + ")"); }
            catch (System.Exception e) { Log("kit: " + e.Message); } }
    }
    static object Fld(object o, string n) { if (o == null) return null; for (var t = o.GetType(); t != null; t = t.BaseType) { var f = t.GetField(n, F); if (f != null) return f.GetValue(o); } return null; }
    static Component Sock(Transform root, string name) { foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (name == null || t.name == name) { var c = t.GetComponent(tSock); if (c != null) return c; } return null; }
    static bool Connected(Component sock) { return Fld(Fld(sock, "plug"), "connectedPlug") != null; }   // (a console port's own plug reads isPlugged True with nothing connected)
    static object CtlProp() { try { return mObjById != null ? mObjById.Invoke(null, new object[] { CtlId }) : null; } catch { return null; } }
    static float PropState(object p) { var v = Fld(p, "state"); return v is float ? (float) v : -1f; }
    static void LoadCtl(Job j) {   // (the UGC list's own load - NetworkSpawner.CmdSyncProp(hash), as InventoryItem.LoadProp; only when its prefab is not there)
        try {
            if (j.loadAsked || mPrefab == null) return; var p = CtlProp(); if (p == null || mCmdSync == null) return; var hash = Fld(p, "hash") as string; var ns = fNSInst.GetValue(null); if (string.IsNullOrEmpty(hash) || (ns as Object) == null) return;
            bool here = mPrefab.Invoke(null, new object[] { CtlId }) as GameObject != null; float rm = RemoteMin(hash); if (here && rm >= 2f) return;   // (loaded here and by every player: nothing to do)
            j.loadAsked = true; j.loadT0 = Time.unscaledTime;
            Log("the controller UGC " + CtlId + " is not loaded yet " + (here ? "by every player (the lowest other player's state " + rm.ToString("0.##") + ")" : "(state " + PropState(p).ToString("0.##") + ")") + " - loading it as the UGC list does (NetworkSpawner.CmdSyncProp " + hash + "), waiting up to " + LoadWait.ToString("0") + " s");
            mCmdSync.Invoke(ns, new object[] { hash });
        } catch (System.Exception e) { Log("load: " + (e.InnerException != null ? e.InnerException.Message : e.Message)); }
    }
    static float RemoteMin(string hash) {   // (as InventoryItem.Update: the lowest state of that UGC over the other players; a player without it = 0)
        float m = 2f; try { var ps = fPlayers != null ? fPlayers.GetValue(null) as System.Collections.IDictionary : null; var me = fLocal != null ? fLocal.GetValue(null) : null; if (ps == null || fRemote == null) return m;
            foreach (var pl in ps.Values) { if (pl == null || ReferenceEquals(pl, me)) continue; var d = fRemote.GetValue(pl) as System.Collections.IDictionary; var v = d != null && d.Contains(hash) ? d[hash] : null; m = Mathf.Min(m, v is float ? (float) v : 0f); } }
        catch { } return m;
    }
    static bool CtlReady(Job j, GameObject prefab, out string why) {   // why null = keep waiting
        why = null; var p = CtlProp();
        if (prefab == null && p == null) { why = mObjById == null ? "is not loaded and EmuVR's UGC loader was not found" : "is not in EmuVR's UGC list (not installed?)"; return false; }
        var hash = p != null ? Fld(p, "hash") as string : null; float rm = hash != null ? RemoteMin(hash) : 2f;
        if (prefab != null && rm >= 2f) return true;
        if (!j.loadAsked) { LoadCtl(j); if (!j.loadAsked) { why = "is not loaded and its load could not be started"; return false; } }
        float el = Time.unscaledTime - j.loadT0, st = PropState(p);
        if (prefab == null && !j.direct && el > DirectAfter && st <= 1f && st > 0f && mLoad != null && mCoStart != null) {   // (the network command never started a load: EmuVR's own PropManager.Load, this player only)
            j.direct = true; try { mCoStart.Invoke(null, new object[] { mLoad.Invoke(null, new object[] { p }) }); Log("no load had started " + el.ToString("0.0") + " s after CmdSyncProp (state " + st.ToString("0.##") + ") - PropManager.Load(" + CtlId + ") started directly"); }
            catch (System.Exception e) { why = "could not be loaded (PropManager.Load: " + (e.InnerException != null ? e.InnerException.Message : e.Message) + ")"; return false; } }
        if (prefab == null && st == 0f && el > 2f) { why = "failed to load (EmuVR set its state to 0 - its reason is in EmuVR's UGC log)"; return false; }
        if (el > LoadWait) { why = prefab == null ? "did not load within " + LoadWait.ToString("0") + " s (state " + st.ToString("0.##") + ")" : "is loaded here but not by every player within " + LoadWait.ToString("0") + " s (the lowest other player's state " + rm.ToString("0.##") + ")"; return false; }
        return false;
    }
    static bool Step(Job j) {
        if (j.step == 0) {
            float sc = j.cad.lossyScale.x; bool growing = j.cad.GetComponent("InventoryGrabScaler") != null || Mathf.Abs(sc - j.lastScale) > 1e-4f; j.lastScale = sc;   // (the list item grows from its list size - InventoryGrabScaler on the desktop, the hand's own grab in VR: wait till its scale holds, up to 5 s)
            if (!j.grown) {
            if (growing && j.tries++ < 20) { j.t = Time.unscaledTime + 0.25f; return false; }
            if (j.tries > 0) Log(j.cad.name + ": waited " + (j.tries * 0.25f).ToString("0.00") + " s for its grow-in from the list size" + (j.cad.GetComponent("InventoryGrabScaler") != null ? " (still on - placed anyway)" : "") + ", scale now " + j.cad.lossyScale.x.ToString("0.###"));
            j.tries = 0; j.grown = true; }
            if (Bay.StoredIn(j.cad)) { Log(j.cad.name + ": a controller is stored in it already - nothing made"); return true; }
            var port = Sock(j.cad, "Controller Port 1"); if (port != null && Connected(port)) { Log(j.cad.name + ": something is in port 1 already - nothing made"); return true; }
            var prefab = mPrefab.Invoke(null, new object[] { CtlId }) as GameObject; string why;
            if (!CtlReady(j, prefab, out why)) {   // (not loaded yet - load it as the list does and come back every 0.1 s)
                if (why == null) { j.t = Time.unscaledTime + 0.1f; return false; }
                Log(j.cad.name + ": the controller UGC " + CtlId + " " + why + " - nothing made, the console left alone"); return true; }
            if (j.loadT0 >= 0f) Log(j.cad.name + ": the controller UGC " + CtlId + " loaded " + (Time.unscaledTime - j.loadT0).ToString("0.00") + " s after its load was asked (" + (j.direct ? "PropManager.Load, directly" : "NetworkSpawner.CmdSyncProp, as the list does") + ") - making its controller");
            var ls = tLS.GetProperty("Instance", F) != null ? tLS.GetProperty("Instance", F).GetValue(null, null) : null; var cont = Fld(ls, "container") as GameObject;
            var go = cont != null ? (GameObject) Object.Instantiate(prefab, cont.transform) : (GameObject) Object.Instantiate(prefab);
            go.transform.SetPositionAndRotation(j.cad.TransformPoint(Bay.StoredP), j.cad.rotation * Bay.StoredQ);
            mSpawn.Invoke(null, new object[] { go, null });
            j.ctl = go.transform; Bay.StoreNow(j.ctl, j.cad, "with its console from the UGC list"); kits.Add(new Kit { cad = j.cad, ctl = j.ctl });
            Log(j.cad.name + ": controller " + go.name + " made, stored " + Bay.Pinned(j.ctl)); j.step = 1; j.t = Time.unscaledTime + 0.5f; return false;
        }
        if (j.ctl == null) { Log(j.cad.name + ": its controller is gone before the plug"); return true; }
        var ps = Sock(j.cad, "Controller Port 1"); var cs = Sock(j.ctl, null);
        if (ps == null || cs == null || Fld(ps, "plug") == null || Fld(cs, "plug") == null) { if (++j.tries < 10) { j.t = Time.unscaledTime + 0.5f; return false; } Log(j.cad.name + ": no plug to connect (port 1 " + (ps != null) + ", the controller's socket " + (cs != null) + ")"); return true; }
        if (Connected(ps)) { Log(j.cad.name + ": port 1 taken meanwhile - not plugged"); return true; }
        mConnect.Invoke(ps, new object[] { cs });
        var a = Fld(ps, "plug"); var cable = Fld(a, "cable") as MonoBehaviour; bool ok = ReferenceEquals(Fld(a, "connectedPlug"), Fld(cs, "plug"));
        if (cable != null && Fld(cable, "rope") != null) { var mr = cable.GetType().GetMethod("ResetCable", F); if (mr != null && mr.GetParameters().Length == 0) { var co = mr.Invoke(cable, null) as System.Collections.IEnumerator; if (co != null) cable.StartCoroutine(co); } }   // (a cable just connected with ManualConnect has no rope yet - its own Cable.Start resets it next frame; resetting it here throws a NullReferenceException in ResetCable)
        Log(j.cad.name + ": plugged into port 1 - connected to its controller " + ok + ", cable " + (cable != null) + (cable != null ? " (reset)" : ""));
        return true;
    }
}
}
