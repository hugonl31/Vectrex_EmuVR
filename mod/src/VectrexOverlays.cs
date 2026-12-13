// VectrexStereo - Vectrex overlays as objects, like cartridges, with their own socket on the console's screen.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// Each overlay is a "game" of the media "Vectrex Overlay" (Games\Vectrex Overlay\<name>.bin holds the overlay's PNG; Custom\Labels\Vectrex
// Overlay\<name>.png its picture in the game list), drawn by the UGC "Vectrex Overlay Hugo" (a 162 x 207 mm sheet).
// Taken out of the list it lies about in the room as a see-through sheet with its print and Vectrex_EMU's scratches;
// held to the Vectrex's screen it pops into place as a cartridge does into the slot (an EmuVR socket of its own on the
// console, made here), and is pulled off as one. The game's own (automatic) overlay is an option of the core
// (Automatic overlay, SELECT shows / hides it): the last action wins - an overlay put on by hand hides the automatic
// one (the core is told through VECTREX_OVERLAY), SELECT bringing the automatic one back takes the hand-placed one off.
//
// EmuVR's sockets are made for one cartridge per console, so three of its steps are steered for overlays:
//   NetworkPlayer.AttachMediumLocal - it attaches to the console's first socket (the cartridge slot): an overlay goes
//     to its own socket instead;
//   GameSystem.set_GameMedium - attaching makes the medium the console's game: not for an overlay;
//   Socket.Detach - pulling a medium out empties the console's game: not when it is the overlay.
using System; using System.Collections; using System.Collections.Generic; using System.Reflection;
using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class Overlays {
    public const string MEDIA = "Vectrex Overlay", SOCKET = "VectrexOverlaySocket";
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    public static Type tMedium, tSocket, tGame, tGameSystem, tGamesManager;
    static FieldInfo fGame, fInInv, fMedia, fPath, fFemale, fType, fReady, fGsys, fOwner, fAttached;
    static MethodInfo mManualAttach, mDetach, mPool;
    public static string ovlFile; static int ovlSeq = 1;
    static bool ready;
    public static void Init(HarmonyLib.Harmony harmony) {
        try {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) {
                if (a.GetName().Name != "Assembly-CSharp") continue;
                tMedium = a.GetType("GameMedium"); tSocket = a.GetType("Socket"); tGame = a.GetType("Game");
                tGameSystem = a.GetType("GameSystem"); tGamesManager = a.GetType("GamesManager");
            }
            fGame = tMedium.GetField("game", F); fInInv = tMedium.GetField("isInInventory", F);
            fMedia = tGame.GetField("media", F); fPath = tGame.GetField("path", F);
            fFemale = tSocket.GetField("isFemale", F); fType = tSocket.GetField("typeData", F); fReady = tSocket.GetField("readySocket", F);
            fGsys = tSocket.GetField("gameSystem", F); fOwner = tSocket.GetField("_ownerObject", F); fAttached = tSocket.GetField("_attachedSocket", F);
            mManualAttach = tSocket.GetMethod("ManualAttach", F); mDetach = tSocket.GetMethod("Detach", F);
            mPool = tGamesManager.GetMethod("PoolMedium", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            MelonLogger.Msg("overlays: members game " + (fGame != null) + ", media " + (fMedia != null) + ", socket fields " + (fFemale != null && fType != null && fReady != null && fGsys != null && fOwner != null && fAttached != null)
                + ", ManualAttach " + (mManualAttach != null) + ", Detach " + (mDetach != null) + ", PoolMedium " + (mPool != null ? (mPool.IsStatic ? "static" : "instance") : "no"));
            Type np = null; foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") np = a.GetType("NetworkPlayer");
            var mAttachLocal = np != null ? np.GetMethod("AttachMediumLocal", BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : null;
            var mSetMedium = tGameSystem.GetMethod("set_GameMedium", F);
            MelonLogger.Msg("overlays: AttachMediumLocal " + (mAttachLocal != null ? mAttachLocal.GetParameters().Length + " par, static " + mAttachLocal.IsStatic : "no") + ", set_GameMedium " + (mSetMedium != null));
            if (mAttachLocal == null || mSetMedium == null || mDetach == null || mManualAttach == null) { MelonLogger.Error("overlays: EmuVR changed - overlay objects off"); return; }
            harmony.Patch(mAttachLocal, prefix: new HarmonyLib.HarmonyMethod(typeof(Overlays).GetMethod("AttachLocalPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
            harmony.Patch(mSetMedium, prefix: new HarmonyLib.HarmonyMethod(typeof(Overlays).GetMethod("SetMediumPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
            harmony.Patch(mDetach, prefix: new HarmonyLib.HarmonyMethod(typeof(Overlays).GetMethod("DetachPrefix", BindingFlags.Static | BindingFlags.NonPublic)),
                                   postfix: new HarmonyLib.HarmonyMethod(typeof(Overlays).GetMethod("DetachPostfix", BindingFlags.Static | BindingFlags.NonPublic)),
                                   finalizer: new HarmonyLib.HarmonyMethod(typeof(Overlays).GetMethod("DetachFinalizer", BindingFlags.Static | BindingFlags.NonPublic)));
            if (mPool != null) harmony.Patch(mPool, prefix: new HarmonyLib.HarmonyMethod(typeof(Overlays).GetMethod("PoolPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
            // The overlay socket leaves the console's own state alone (its insert / remove animation decides when its
            // cartridge slot may be used) and is always free to grab from; a cartridge always goes to the slot
            Type gss = null; foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") gss = a.GetType("GameSystemState");
            fSelectable = tSocket.GetField("attachedSelectable", F); pCanGrab = fSelectable != null ? fSelectable.FieldType.GetProperty("CanGrab", F) : null;
            pGameSocket = tGameSystem.GetProperty("GameSocket", F);
            Func<string, HarmonyLib.HarmonyMethod> H = n => new HarmonyLib.HarmonyMethod(typeof(Overlays).GetMethod(n, BindingFlags.Static | BindingFlags.NonPublic));
            var mSetAtt = tSocket.GetMethod("set_AttachedSocket", F); if (mSetAtt != null) harmony.Patch(mSetAtt, prefix: H("SetAttPrefix"), postfix: H("SetAttPostfix"));
            var mUpd = tSocket.GetMethod("Update", F); if (mUpd != null) harmony.Patch(mUpd, prefix: H("UpdatePrefix"), postfix: H("UpdatePostfix"), finalizer: H("UpdateFinalizer"));
            // Pulling a medium out, EmuVR names only the console (AttachMediumLocal(console, null, false)) and detaches the
            // console's first socket - the medium being grabbed is remembered here and its own socket let go
            var mGrab = tSocket.GetMethod("OnGrabbed_Message", F); if (mGrab != null) harmony.Patch(mGrab, prefix: H("GrabPrefix"), postfix: H("GrabPostfix"));
            fCopy = tSocket.GetField("attachedColliderCopy", F);
            // EmuVR's hand takes the closest of what it touches by its grab points, and the Vectrex would always win; a hand at an
            // overlay on our screen gets the overlay
            Type hgr = null; foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") { hgr = a.GetType("HandGrabber"); tHandGrabbable = a.GetType("HandGrabbable"); }
            fClosest = hgr != null ? hgr.GetField("closestGrabbable", F) : null; mSetClosest = hgr != null ? hgr.GetMethod("SetClosestGrabbable", F) : null;
            var mUcg = hgr != null ? hgr.GetMethod("UpdateClosestGrabbable", F) : null; mUcgS = mUcg;
            if (mUcg != null && fClosest != null && mSetClosest != null) harmony.Patch(mUcg, prefix: H("ClosestPrefix"));
            fGrabbedObj = hgr != null ? hgr.GetField("grabbedObject", F) : null;
            fCands = hgr != null ? hgr.GetField("grabCandidates", F) : null; fGrip = hgr != null ? hgr.GetField("gripTransform", F) : null;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") tCablePlug = a.GetType("CablePlug");
            MelonLogger.Msg("overlays: T754 steering - candidates " + (fCands != null) + ", grip " + (fGrip != null) + ", CablePlug " + (tCablePlug != null));
            MelonLogger.Msg("overlays: hand steering " + (mUcg != null && fClosest != null && mSetClosest != null));
            // As on a real Vectrex: no cartridge means the built-in Mine Storm, and a cartridge put in or pulled out while on
            // restarts with that. EmuVR switches a console off when its game changes; on ours an empty slot is the
            // built-in game and a change while on switches it on again
            mSetGame = tGameSystem.GetMethod("set_Game", F); pGame = tGameSystem.GetProperty("Game", F); fGamePath = tGameSystem.GetField("gamePath", F);
            fRa = tGameSystem.GetField("retroarch", F); fRaRun = fRa != null ? fRa.FieldType.GetField("isRunning", F) : null;
            mFindGame = tGamesManager.GetMethod("FindGame", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (mSetGame != null) harmony.Patch(mSetGame, prefix: H("SetGamePrefix"), postfix: H("SetGamePostfix"));
            MelonLogger.Msg("overlays: built-in Mine Storm - set_Game " + (mSetGame != null) + ", Game " + (pGame != null) + ", gamePath " + (fGamePath != null) + ", isRunning " + (fRaRun != null) + ", FindGame " + (mFindGame != null));
            if (gss != null) foreach (var mi in gss.GetMethods(F)) if (mi.DeclaringType == gss && (mi.Name == "Insert" || mi.Name == "Remove" || mi.Name == "CancelSpindle")) harmony.Patch(mi, prefix: H("StatePrefix"));
            MelonLogger.Msg("overlays: socket steering - attachedSelectable " + (fSelectable != null) + ", CanGrab " + (pCanGrab != null) + ", GameSocket " + (pGameSocket != null) + ", set_AttachedSocket " + (mSetAtt != null) + ", Update " + (mUpd != null));
            cartFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "vectrex_emu_cart.txt");
            try { System.IO.File.WriteAllText(cartFile, cartSeq + " -"); } catch { cartFile = null; } Chan.Shared.cart = cartFile;
            ovlFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "vectrex_emu_overlay.txt");
            Chan.Shared.ovl = ovlFile; WriteManual(Chan.Shared, 0);
            ready = true;
            MelonLogger.Msg("overlays: on, VECTREX_OVERLAY = " + ovlFile);
        } catch (Exception e) { MelonLogger.Error("overlays: " + e); }
    }
    static void WriteManual(Chan.Files cf, int kind) { if (cf == null || cf.ovl == null) return; try { cf.ovlSeq++; System.IO.File.WriteAllText(cf.ovl, cf.ovlSeq + " " + kind); } catch { } }   // (the console's own channel file; kind: 0 none, 1 by hand, 2 the game's own)
    static string StemOf(Component med) { var p = med != null ? PathOf(GameOf(med)) : null; return p != null ? System.IO.Path.GetFileNameWithoutExtension(p) : null; }

    // ---- what is what
    public static object GameOf(Component medium) { return medium != null && fGame != null ? fGame.GetValue(medium) : null; }
    public static string MediaOf(object game) { return game != null ? fMedia.GetValue(game) as string : null; }
    public static string PathOf(object game) { return game != null ? fPath.GetValue(game) as string : null; }
    public static bool InInventory(Component medium) { try { return fInInv != null && (bool) fInInv.GetValue(medium); } catch { return false; } }
    public static bool IsOverlay(Component medium) { return medium != null && MediaOf(GameOf(medium)) == MEDIA; }
    static Component MediumOf(GameObject go) { return go != null ? go.GetComponentInParent(tMedium) : null; }
    static Component MaleOf(GameObject medium) { return medium != null ? medium.GetComponentInChildren(tSocket, true) : null; }
    public static Component Attached(Component socket) { return socket != null ? fAttached.GetValue(socket) as Component : null; }
    static readonly HashSet<int> ourIds = new HashSet<int>();
    static bool IsOverlaySocket(Component s) { return s != null && ourIds.Contains(s.GetInstanceID()); }
    static FieldInfo fSelectable; static PropertyInfo pCanGrab, pGameSocket;
    static Component GameSocketOf(GameObject console) {   // (the console's cartridge slot)
        var gs = console != null ? console.GetComponentInParent(tGameSystem) : null;
        var sk = gs != null && pGameSocket != null ? pGameSocket.GetValue(gs, null) as Component : null;
        if (sk != null && !IsOverlaySocket(sk)) return sk;
        if (console != null) foreach (var c in console.GetComponentsInChildren(tSocket, true)) if (!IsOverlaySocket(c) && (bool) fFemale.GetValue(c)) return c;
        return null;
    }

    // ---- the patches
    static bool AttachLocalPrefix(GameObject __0, GameObject __1, bool __2) {
        try {
            if (Trace) MelonLogger.Msg("trace attach: system " + (__0 != null ? __0.name : "null") + ", medium " + (__1 != null ? __1.name : "null") + ", attaching " + __2 + ", grabbing " + (grabbing != null ? grabbing.transform.root.name : "none"));
            if (__1 == null && !__2 && grabbing != null) __1 = MediumOf(grabbing.gameObject) != null ? MediumOf(grabbing.gameObject).gameObject : null;
            var medium = MediumOf(__1); bool ov = IsOverlay(medium);
            var ovs = FindSocket(__0);
            if (!ov && ovs == null) return true;            // (a console without our overlay socket: EmuVR's own way)
            var male = __1 == null ? null : (grabbing != null && MediumOf(grabbing.gameObject) == medium ? grabbing : MaleOf(__1));
            if (male == null) return !ov && __1 != null;
            string nm = System.IO.Path.GetFileNameWithoutExtension(PathOf(GameOf(medium)));
            if (__2) {
                var fem = fReady.GetValue(male) as Component;
                if (ov) { if (!IsOverlaySocket(fem)) fem = ovs; }
                else if (fem == null || IsOverlaySocket(fem)) fem = GameSocketOf(__0);   // (a cartridge: the slot, never the screen)
                if (fem == null) { MelonLogger.Msg((ov ? "overlay" : "cartridge") + ": no socket for " + nm); return !ov; }
                mManualAttach.Invoke(fem, new object[] { male });
                MelonLogger.Msg(ov ? "overlay: " + nm + " put on the screen" : "cartridge: " + nm + " into the slot");
            } else {
                var fem = Attached(male);                    // (out of the socket it is really in)
                if (fem == null) return !ov;
                mDetach.Invoke(fem, null);
                MelonLogger.Msg(ov ? "overlay: " + nm + " taken off" : "cartridge: " + nm + " taken out");
            }
        } catch (Exception e) { MelonLogger.Error("overlay attach: " + (e.InnerException ?? e)); }
        return false;
    }
    static bool detaching;
    static bool SetMediumPrefix(object __0) {
        if (__0 == null) return !detaching;              // (the overlay coming off: the console keeps its game)
        return !IsOverlay(__0 as Component);             // (an overlay never becomes the console's game)
    }
    static int traces; public static bool Trace { get { return System.IO.File.Exists("UserData/VectrexStereo_overlaytest.txt"); } }
    static bool DetachPrefix(Component __instance, out bool __state) {
        __state = IsOverlaySocket(__instance);
        if (__state && Attached(__instance) == null) { __state = false; return false; }   // (an empty overlay socket: nothing to let go)
        if (__state) detaching = true;
        if (__state && Trace && traces++ < 6) MelonLogger.Msg("overlay socket: Detach from " + Environment.StackTrace);
        return true;
    }
    static Exception DetachFinalizer(Exception __exception, bool __state) { if (__state) detaching = false; return __exception; }   // (even if EmuVR's Detach fails)
    static void PoolPrefix(object __0) { if (IsOverlay(__0 as Component) && Trace && traces++ < 6) MelonLogger.Msg("overlay: pooled by " + Environment.StackTrace); }
    static void DetachPostfix(bool __state) { if (__state) detaching = false; }
    static int ourOp; static bool puttingBack;
    static Type tHandGrabbable; static FieldInfo fClosest; static MethodInfo mSetClosest, mUcgS; static int handLog; static bool ucgInner;
    static FieldInfo fGrabbedObj, fCands, fGrip; static Type tCablePlug;
    // Hand steering: it only overrides EmuVR's pick when everything the hand touches is the console itself, the overlay or the
    // seated cartridge - another cartridge, a plug or any other object: EmuVR picks, as without the mod. It judges by this frame's
    // candidates, not by last frame's pick (otherwise EmuVR's own choice would be skipped every frame while the hand stayed in the box).
    static bool ClosestPrefix(MonoBehaviour __instance) {
        if (ucgInner) return true;   // (EmuVR's own pick, called by PickWithout)
        try {
            if (fGrabbedObj != null && fGrabbedObj.GetValue(__instance) as UnityEngine.Object != null) return true;   // (holding something)
            var cl = fClosest.GetValue(__instance) as Component;
            var cands = fCands != null ? fCands.GetValue(__instance) as IDictionary : null;
            var grip = fGrip != null ? fGrip.GetValue(__instance) as Transform : null; Vector3 gp = grip != null ? grip.position : __instance.transform.position;
            // (no cartridge steering - the colliders leave a free corridor round the cart, so EmuVR itself picks it)
            // the overlay on the screen
            foreach (var kv in sockets) {
                var s = kv.Value; if (s == null) continue;
                var male = Attached(s); if (male == null) continue;
                var med = MediumOf(male.gameObject); if (med == null) continue;
                var gsys = s.GetComponentInParent(tGameSystem); var slot = gsys != null ? GameSocketOf(gsys.gameObject) : null;
                var l = s.transform.InverseTransformPoint(gp);   // (the hand's grip point, tested against a box tight round the sheet)
                if (!InOverlayGrabBox(l)) {   // (the box is a hard limit - outside it the attached overlay is never the pick: a hand touching it and otherwise only the console takes the
                    //  console; touching the overlay alone (its edge, from outside) takes nothing. Anything else in the hand (a cart, a plug): EmuVR picks.)
                    if (!Touches(cands, med)) continue;
                    if (!OnlyOurs(cands, gsys, med, null)) { PickWithout(__instance, cl, cands, med, gp); return false; }   // (a cable plug or cart also in the hand: EmuVR's own rule among the others, the overlay left out)
                    if (gsys != null && TouchesConsole(cands, gsys)) { if (SteerTo(__instance, cl, gsys.gameObject, "overlay box: the console outside it", l)) return false; }
                    else { if (cl != null && mSetClosest != null) mSetClosest.Invoke(__instance, new object[] { null, null }); return false; }
                    continue;
                }
                if (!OnlyOurs(cands, gsys, med, null)) continue;   // (a seated cartridge the hand touches: EmuVR picks)
                if (Steer(__instance, cl, med, "overlay", l)) return false;
            }
        } catch (Exception e) { if (traces++ < 3) MelonLogger.Error("overlay hand: " + e.Message); }
        return true;
    }
    // The steering box round the attached overlay, kept small so the case can still be grabbed everywhere: in the overlay
    // socket's frame (metres; z out of the screen), measured at the hand's grip point - the sheet (163.8 x 208.6 mm) + 10 mm
    // round it, from 10 mm behind its face to 60 mm in front. Outside it EmuVR picks, as without the mod.
    public const float GrabHX = 0.092f, GrabHY = 0.114f, GrabZ0 = -0.010f, GrabZ1 = 0.060f;
    public static bool InOverlayGrabBox(Vector3 l) { return Mathf.Abs(l.x) <= GrabHX && Mathf.Abs(l.y) <= GrabHY && l.z >= GrabZ0 && l.z <= GrabZ1; }
    // (true when every grabbable the hand touches is the console itself or one of the given media; a plug or anything else -> false)
    static bool OnlyOurs(IDictionary cands, Component gsys, Component a, Component b) {
        if (cands == null) return true;
        foreach (var k in cands.Keys) {
            var c = k as Component; if (c == null) continue; var g = c.gameObject;
            if ((a != null && g == a.gameObject) || (b != null && g == b.gameObject)) continue;
            bool console = gsys != null && c.GetComponentInParent(tGameSystem) == gsys && MediumOf(g) == null && (tCablePlug == null || c.GetComponentInParent(tCablePlug) == null);
            if (!console) return false;
        }
        return true;
    }
    static bool Touches(IDictionary cands, Component med) { if (cands == null) return false; foreach (var k in cands.Keys) { var c = k as Component; if (c != null && (c.gameObject == med.gameObject || c.transform.IsChildOf(med.transform))) return true; } return false; }
    static bool TouchesConsole(IDictionary cands, Component gsys) { if (cands == null) return false; foreach (var k in cands.Keys) { var c = k as Component; if (c != null && c.GetComponentInParent(tGameSystem) == gsys && MediumOf(c.gameObject) == null) return true; } return false; }
    static int boxLog;
    // (the pick among the candidates other than the overlay, made by EmuVR itself - the overlay's entries lifted out of grabCandidates,
    //  EmuVR's UpdateClosestGrabbable run once (its own Collider.ClosestPoint ranking and skip rules), the entries put back)
    static void PickWithout(MonoBehaviour hand, Component cl, IDictionary cands, Component med, Vector3 gp) {
        var keep = new List<KeyValuePair<object, object>>();
        foreach (var k in cands.Keys) { var c = k as Component; if (c != null && (c.gameObject == med.gameObject || c.transform.IsChildOf(med.transform))) keep.Add(new KeyValuePair<object, object>(k, cands[k])); }
        foreach (var kv in keep) cands.Remove(kv.Key);
        ucgInner = true;
        try { var ps = mUcgS.GetParameters(); var args = new object[ps.Length]; for (int n = 0; n < ps.Length; n++) args[n] = ps[n].IsOptional ? ps[n].DefaultValue : (ps[n].ParameterType.IsValueType ? Activator.CreateInstance(ps[n].ParameterType) : null); mUcgS.Invoke(hand, args); }
        finally { ucgInner = false; foreach (var kv in keep) cands[kv.Key] = kv.Value; }
        // (EmuVR returns early - no SetClosestGrabbable - when one candidate with one grab point is left and it was the previous pick; the
        //  pick can then still be the overlay the hand has just left the box of: set it to that remaining candidate, or to nothing)
        var now = fClosest.GetValue(hand) as Component;
        if (now != null && (now.gameObject == med.gameObject || now.transform.IsChildOf(med.transform))) {
            Component rest = null; int n = 0;
            foreach (var k in cands.Keys) { var c = k as Component; if (c == null || c.gameObject == med.gameObject || c.transform.IsChildOf(med.transform)) continue; rest = c; n++; }
            if (n == 1) mSetClosest.Invoke(hand, new object[] { rest, FirstGrabPoint(rest) }); else mSetClosest.Invoke(hand, new object[] { null, null });
        }
    }
    static MemberInfo mGrabPts; static bool gpLooked;
    static Collider FirstGrabPoint(Component g) {   // (its own grab points' first - EmuVR's GrabPoints - else its first collider)
        if (!gpLooked) { gpLooked = true; var B = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; mGrabPts = (MemberInfo) g.GetType().GetProperty("GrabPoints", B) ?? (MemberInfo) g.GetType().GetField("grabPoints", B) ?? g.GetType().GetField("m_grabPoints", B); }
        object v = null; try { v = mGrabPts is PropertyInfo ? ((PropertyInfo) mGrabPts).GetValue(g, null) : mGrabPts is FieldInfo ? ((FieldInfo) mGrabPts).GetValue(g) : null; } catch (Exception) { }
        var l = v as IList; if (l != null) foreach (var o in l) { var c = o as Collider; if (c != null) return c; }
        return g.GetComponent<Collider>();
    }
    static bool SteerTo(MonoBehaviour hand, Component cl, GameObject target, string what, Vector3 l) {   // (the pick set to the target - the console root's own grabbable)
        var hg = target.GetComponent(tHandGrabbable); if (hg == null) hg = target.GetComponentInParent(tHandGrabbable); if (hg == null) return false;
        if (cl != null && cl.gameObject == (hg as Component).gameObject) return true;
        if (boxLog < 8) { boxLog++; MelonLogger.Msg(what + " - grip at (" + (l * 1000f).ToString("F0") + ") mm, EmuVR's last pick " + (cl != null ? cl.name : "nothing")); }
        Collider col = null; foreach (var c in (hg as Component).GetComponentsInChildren<Collider>()) if (!c.isTrigger && c.enabled) { col = c; break; }
        mSetClosest.Invoke(hand, new object[] { hg, col }); return true;
    }
    static bool Steer(MonoBehaviour hand, Component cl, Component med, string what, Vector3 l) {
        var hg = med.GetComponent(tHandGrabbable); if (hg == null) return false;
        if (handLog < 8) { handLog++; MelonLogger.Msg(what + " hand: at (" + (l * 1000f).ToString("F0") + ") mm, EmuVR's last pick " + (cl != null ? cl.name : "nothing")); }
        if (cl != null && cl.gameObject == med.gameObject) return true;   // (already it: EmuVR's choice skipped - no flip, no buzz)
        var col = med.GetComponent<Collider>();   // (its own collider - the overlay's grab zone is switched off once it leaves the screen)
        if (col == null) foreach (var c in med.GetComponentsInChildren<Collider>()) if (!c.isTrigger) { col = c; break; }
        mSetClosest.Invoke(hand, new object[] { hg, col });
        return true;
    }
    // ---- the built-in Mine Storm (a real Vectrex: no cartridge, the console's own game)
    const string BUILT_IN = "Games\\Vectrex\\Mine Storm.bin";
    static MethodInfo mSetGame, mFindGame; static PropertyInfo pGame; static FieldInfo fGamePath, fRa, fRaRun; static bool setGuard;
    static bool OurConsole(Component gs) { return gs != null && Sheet.IsConsole(gs.gameObject); }
    static bool Running(Component gs) { var ra = fRa != null ? fRa.GetValue(gs) : null; var r = ra != null && fRaRun != null ? fRaRun.GetValue(ra) : null; return r is bool && (bool) r; }
    public static object BuiltIn() { try { return mFindGame != null ? mFindGame.Invoke(null, new object[] { BUILT_IN }) : null; } catch { return null; } }
    // (switching on with an empty slot: the built-in game, not kept in the room's save - gamePath stays empty)
    public static void EnsureGame(Component gs) {
        if (!OurConsole(gs) || pGame == null || pGame.GetValue(gs, null) != null) return;
        var ms = BuiltIn(); if (ms == null) { MelonLogger.Msg("built-in: no " + BUILT_IN + " in the game list"); return; }
        setGuard = true; try { mSetGame.Invoke(gs, new object[] { ms }); } finally { setGuard = false; }
        if (fGamePath != null) fGamePath.SetValue(gs, "");
        MelonLogger.Msg("built-in: no cartridge - Mine Storm");
    }
    // While running, a plain 6809 cartridge (or the empty slot) goes to the running core at once (VECTREX_CART: it loads,
    // resets and goes on), as on a real Vectrex; UVMC2 / PiTrex / flash / 3D Imager games still restart RetroArch - without waiting
    public static string cartFile; static int cartSeq = 1;
    // The reset knob's press goes to the core directly, as a cartridge swap does (the core takes it in a frame that
    // run-ahead keeps)
    public static bool SendReset(Component console) {   // (writes the console's own channel file)
        var cf = Chan.For(console != null ? console.transform : null); if (cf == null || cf.cart == null) return false;
        try { cf.cartSeq++; System.IO.File.WriteAllText(cf.cart, cf.cartSeq + " RESET"); return true; } catch { return false; }
    }
    static FieldInfo fGameField, fRaGame;
    static bool Hot(string path) {
        if (string.IsNullOrEmpty(path)) return false;
        string ext = System.IO.Path.GetExtension(path).ToLowerInvariant(), name = System.IO.Path.GetFileNameWithoutExtension(path);
        if (ext != ".bin" && ext != ".vec" && ext != ".gam") return false;
        if (name.StartsWith("3D ") || name.Contains("Rocket Sledge")) return false;
        try { var full = System.IO.Path.GetFullPath(path); if (new System.IO.FileInfo(full).Length > 65536) return false; } catch { return false; }
        return true;
    }
    static bool SetGamePrefix(Component __instance, object __0, out bool __state) {
        __state = false;
        if (setGuard || !OurConsole(__instance) || !Running(__instance)) return true;
        var g = __0 ?? BuiltIn(); var old = pGame != null ? pGame.GetValue(__instance, null) : null;
        var cf = Chan.For(__instance.transform);   // (the console's own channel files)
        if (g != null && cf != null && cf.cart != null && Hot(PathOf(g)) && Hot(PathOf(old))) {
            if (fGameField == null) fGameField = tGameSystem.GetField("_game", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            var ra = fRa.GetValue(__instance); if (fRaGame == null && ra != null) fRaGame = ra.GetType().GetField("game", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            fGameField.SetValue(__instance, g); if (ra != null && fRaGame != null) fRaGame.SetValue(ra, g);
            if (fGamePath != null) fGamePath.SetValue(__instance, __0 == null ? "" : PathOf(g));
            try { cf.cartSeq++; System.IO.File.WriteAllText(cf.cart, cf.cartSeq + " " + System.IO.Path.GetFullPath(PathOf(g))); } catch { }
            MelonLogger.Msg("cartridge: " + (__0 == null ? "out - the built-in Mine Storm" : System.IO.Path.GetFileNameWithoutExtension(PathOf(g))) + ", booted at once (no restart)");
            return false;
        }
        __state = true; return true;
    }
    static void SetGamePostfix(Component __instance, object __0, bool __state) {
        if (setGuard || !OurConsole(__instance)) return;
        if (__0 == null) EnsureGame(__instance);            // (the cartridge out: the console's own game)
        if (__state) { MelonLogger.Msg("built-in: game changed while on - starting again"); MelonCoroutines.Start(OnAgain(__instance)); }
    }
    static IEnumerator OnAgain(Component gs) {
        float until = Time.unscaledTime + 0.25f; while (Time.unscaledTime < until) yield return null;   // (RetroArch closed first)
        Mod.SwitchOn(gs);
    } static Component grabbing; static FieldInfo fCopy;
    static void GrabPrefix(Component __instance) {
        if (!(bool) fFemale.GetValue(__instance)) grabbing = __instance;
        if (Trace) MelonLogger.Msg("trace grab: " + __instance.transform.root.name + "/" + __instance.name + " female " + fFemale.GetValue(__instance) + ", attached to " + (Attached(__instance) != null ? Attached(__instance).name : "nothing"));
    }
    static void GrabPostfix() { grabbing = null; }
    static void SetAttPrefix(Component __instance, out bool __state) { __state = IsOverlaySocket(__instance); if (__state) ourOp++; }
    static void SetAttPostfix(bool __state) { if (__state) ourOp--; }
    static bool StatePrefix() { return ourOp == 0 && !detaching; }   // (the console's insert / remove / spindle: not for the overlay)
    // The socket keeps the colliders inside its box (matchingColliders) and the one it would take (LastMatchingCollider, with
    // its selectable lastSelectable). A collider it never saw leave (moved with the overlay as it came off) or one without a
    // selectable made its Update fail every frame before it let go of the ready state - and a release then snapped the overlay
    // back on. Before each Update: only colliders still there and still inside the box, and a match always with its selectable.
    static FieldInfo fMatching, fLastSel; static PropertyInfo pLastMatch, pReady; static Type tSelectable; static bool matchInit;
    static void CleanMatches(Component s) {
        if (!matchInit) { matchInit = true; const BindingFlags A = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            fMatching = tSocket.GetField("matchingColliders", A); fLastSel = tSocket.GetField("lastSelectable", A);
            pLastMatch = tSocket.GetProperty("LastMatchingCollider", A); pReady = tSocket.GetProperty("ReadyCollider", A);
            tSelectable = fLastSel != null ? fLastSel.FieldType : null;
            MelonLogger.Msg("overlay socket: matches " + (fMatching != null) + ", last " + (pLastMatch != null) + ", owner " + (fLastSel != null) + ", ready " + (pReady != null)); }
        if (fMatching == null || pLastMatch == null) return;
        var list = fMatching.GetValue(s) as System.Collections.IList; if (list == null) return;
        var box = s.GetComponent<BoxCollider>(); Bounds bb = box != null ? box.bounds : new Bounds(s.transform.position, Vector3.one * 0.3f);
        bool changed = false;
        for (int i = list.Count - 1; i >= 0; i--) {
            var c = list[i] as Collider;
            if (c == null || !c.enabled || !c.gameObject.activeInHierarchy || !bb.Intersects(c.bounds) || (tSelectable != null && c.GetComponentInParent(tSelectable) == null)) { list.RemoveAt(i); changed = true; }
        }
        var last = pLastMatch.GetValue(s, null) as Collider;
        if (last != null && !list.Contains(last)) { pLastMatch.SetValue(s, list.Count > 0 ? list[list.Count - 1] : null, null); changed = true; }
        last = pLastMatch.GetValue(s, null) as Collider;
        if (last != null && fLastSel != null && fLastSel.GetValue(s) as UnityEngine.Object == null) fLastSel.SetValue(s, last.GetComponentInParent(tSelectable));
        if (last == null && pReady != null && pReady.GetValue(s, null) as UnityEngine.Object != null) { pReady.SetValue(s, null, null); changed = true; }
        if (changed && matchLog++ < 20) MelonLogger.Msg("overlay socket: stale matches let go (" + list.Count + " left)");
    }
    static int matchLog;
    static void UpdatePrefix(Component __instance, out object __state) {
        __state = null; if (!IsOverlaySocket(__instance)) return;
        try { CleanMatches(__instance); } catch (Exception e) { if (matchLog++ < 3) MelonLogger.Error("overlay socket matches: " + e.Message); }
        __state = fGsys.GetValue(__instance); fGsys.SetValue(__instance, null);   // (free whatever the console's slot is doing)
    }
    // If Update throws (e.g. after a hand lets an overlay go) the postfix never runs and the socket keeps no console: every
    // later attach would fail (Socket.Attach reads gameSystem). Given back whatever happens
    static int updErr;
    static Exception UpdateFinalizer(Component __instance, object __state, Exception __exception) {
        if (__state != null && fGsys.GetValue(__instance) == null) fGsys.SetValue(__instance, __state);
        if (__exception != null && IsOverlaySocket(__instance)) { if (updErr++ < 3) MelonLogger.Error("overlay socket update: " + __exception); return null; }
        return __exception;
    }
    static void UpdatePostfix(Component __instance, object __state) {
        if (__state == null) return;
        fGsys.SetValue(__instance, __state); Keep(__instance);
        var sel = fSelectable != null ? fSelectable.GetValue(__instance) : null;
        if (sel != null && pCanGrab != null) try { pCanGrab.SetValue(sel, true, null); } catch { }
    }

    // ---- the overlay socket on our console's screen: where the game's own overlay hangs (Sheet), world scale 1
    static readonly Dictionary<int, Component> sockets = new Dictionary<int, Component>();
    static readonly Dictionary<int, float> madeAt = new Dictionary<int, float>();
    static Component FindSocket(GameObject console) {
        if (console == null) return null;
        foreach (var c in console.GetComponentsInChildren(tSocket, true)) if (IsOverlaySocket(c)) return c;
        return null;
    }
    public static Component SocketOn(GameObject screen, MonoBehaviour screenController) {
        if (!ready || screen == null) return null;
        Component s; int id = screen.GetInstanceID();
        if (sockets.TryGetValue(id, out s) && s != null) { Keep(s); return s; }
        var go = new GameObject(SOCKET);
        var anc = Sheet.Anchor(screen.transform);
        if (anc != null) {   // (the anchor is the overlay's place - its +z towards the player, as the overlay's printed face)
            go.transform.SetParent(anc, false); go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            var la = anc.lossyScale; go.transform.localScale = new Vector3(1f / la.x, 1f / la.y, 1f / la.z);
        } else {
        go.transform.SetParent(screen.transform, false);
        go.transform.localPosition = Sheet.POS;
        go.transform.localRotation = Quaternion.LookRotation(Sheet.NRM, Sheet.UP);   // (the overlay's +z, its printed face, towards the player)
        var ls = screen.transform.lossyScale; go.transform.localScale = new Vector3(1f / ls.x, 1f / ls.y, 1f / ls.z);
        }
        var col = go.AddComponent<BoxCollider>(); col.isTrigger = true;
        col.size = new Vector3(Sheet.W + 0.10f, Sheet.H + 0.10f, 0.14f); col.center = new Vector3(0, 0, 0.06f);   // (from the sheet out towards the player: 50 mm round the sheet, z -10 .. +130 mm)
        s = go.AddComponent(tSocket);
        // (Socket requires a Rigidbody: AddComponent gave it a free one - held still, or it falls out of the world)
        var srb = go.GetComponent<Rigidbody>(); if (srb != null) { srb.isKinematic = true; srb.useGravity = false; }
        fFemale.SetValue(s, true); fType.SetValue(s, MEDIA);
        var gsys = screenController != null ? screenController.GetComponentInParent(tGameSystem) : null;
        fGsys.SetValue(s, gsys); fOwner.SetValue(s, gsys != null ? gsys.gameObject : screen.transform.root.gameObject);
        sockets[id] = s; madeAt[s.GetInstanceID()] = Time.unscaledTime; ourIds.Add(s.GetInstanceID());
        MelonLogger.Msg("overlay socket: made on " + screen.transform.root.name + " (console " + (gsys != null) + ")");
        // (no slot padding - EmuVR's own put-in trigger)
        return s;
    }
    // The cart slot's put-in trigger (EmuVR's System Socket box, 60 across x 100 along the slot x 13 mm high, from the UGC)
    // made 90 x 120 x 40 mm and 10 mm further out - set in world size, so the old console (scaled) gets the same; the hold still needs
    // EmuVR's rotation match (18 degrees per axis)
    static readonly HashSet<int> padded = new HashSet<int>();
    static void PadSlot(Component gsys) {
        if (gsys == null || padded.Contains(gsys.GetInstanceID())) return;
        var slot = GameSocketOf(gsys.gameObject); var bc = slot != null ? slot.GetComponent<BoxCollider>() : null;
        if (bc == null || !bc.isTrigger) { MelonLogger.Msg("cart slot: no trigger box on " + gsys.name); return; }
        var ls = slot.transform.lossyScale; var was = Vector3.Scale(bc.size, ls) * 1000f;
        bc.size = new Vector3(0.090f / ls.x, 0.120f / ls.y, 0.040f / ls.z); bc.center = new Vector3(0, 0.010f / ls.y, 0);
        padded.Add(gsys.GetInstanceID());
        MelonLogger.Msg("cart slot: put-in trigger on " + gsys.name + " " + was.ToString("F0") + " mm -> (90, 120, 40) mm, centre 10 mm out");
    }
    static void Keep(Component s) {   // (its Start gives it the console's name for a type: an overlay's again)
        if (fGsys.GetValue(s) == null) { var g = s.GetComponentInParent(tGameSystem); if (g != null) { fGsys.SetValue(s, g); MelonLogger.Msg("overlay socket: its console given back"); } }
        if ((string) fType.GetValue(s) != MEDIA) fType.SetValue(s, MEDIA);
        if (!(bool) fFemale.GetValue(s)) fFemale.SetValue(s, true);
    }

    // ---- every 0.25 s: the overlay objects get their look; who wins on our screen; overlays put back after a load
    // Two kinds of overlay on the screen (in normal play the mod no longer places the automatic one itself - see below):
    //  - the automatic one (core option, off by default): put on by the mod at each booted game, swapped at once for the next
    //    game's own (a cartridge swapped live too), stays when switched off, SELECT takes it off / puts it on;
    //  - one put on by hand (any, the right one too, or the automatic one pulled off and put back): a world object - it
    //    never changes with the games and SELECT leaves it alone; only a hand takes it off.
    static bool autoOn;
    static float next; static readonly Dictionary<int, int> state = new Dictionary<int, int>();   // (per socket: 0 none, 1 by hand, 2 automatic)
    static readonly Dictionary<int, Component> autoMed = new Dictionary<int, Component>();
    static string lastBoot; static int lastAuto = -9; static bool sheetSeen;
    const string AUTO_FILE = "UserData/VectrexStereo_autooverlay.txt";   // (the automatic one's name while it is on: known again after a load)
    public static void Tick(string sheetFile) {
        // (SELECT while switched off no longer places an automatic overlay - see SelectWhileOff)
        if (!ready || Time.unscaledTime < next) return; next = Time.unscaledTime + 0.25f;
        try {
            foreach (var o in UnityEngine.Object.FindObjectsOfType(tMedium)) {
                var m = o as Component; if (m == null || !IsOverlay(m)) continue;
                if (m.GetComponent<OverlayLook>() == null) { var l = m.gameObject.AddComponent<OverlayLook>(); l.medium = m; }
                if (AbsLook.noPush > 0f && m.GetComponent<OverlayNoPush>() == null) m.gameObject.AddComponent<OverlayNoPush>();   // (keeps the overlay from pushing the case while it is put on)
            }
            foreach (var lf in Chan.All()) Look.Read(lf.sheet);   // (every console's sheet file - the options are global, the lines alike)
            if (Time.unscaledTime > portNext) { portNext = Time.unscaledTime + 2f; Ports(); }
            var reads = new Dictionary<Chan.Files, object[]>();   // (each console's own sheet file, read once a tick)
            foreach (var kv in new List<KeyValuePair<int, Component>>(sockets)) {
                var s = kv.Value; if (s == null) { sockets.Remove(kv.Key); continue; }
                var cf = Chan.For(s.transform); if (cf == null || cf.sheet == null) continue;
                object[] rd;
                if (!reads.TryGetValue(cf, out rd)) {
                    int a0 = AutoState(cf.sheet); string st0 = AutoStem(cf.sheet), b0 = BootToken(cf.sheet);
                    bool bt0 = cf.sheetSeen && b0 != null && b0 != cf.lastBoot;        // (the first look is only where things stand)
                    bool on0 = cf.sheetSeen && !bt0 && cf.lastAuto == 0 && a0 == 1, off0 = cf.sheetSeen && !bt0 && cf.lastAuto == 1 && a0 == 0;
                    if (!placing) { cf.sheetSeen = true; cf.lastBoot = b0; cf.lastAuto = a0; }
                    reads[cf] = rd = new object[] { a0, st0, b0, bt0, on0, off0 };
                }
                int auto = (int) rd[0]; string stem = (string) rd[1]; bool booted = (bool) rd[3], selOn = (bool) rd[4], selOff = (bool) rd[5]; autoOn = auto == 1;
                Keep(s);
                var male = Attached(s); int sid = s.GetInstanceID();
                var onMed = male != null ? MediumOf(male.gameObject) : null;
                Component am; autoMed.TryGetValue(sid, out am);
                int was; bool known = state.TryGetValue(sid, out was);
                if (am != null && onMed != am && !placing) { autoMed.Remove(sid); am = null; }   // (pulled off by hand: an ordinary object from now on)
                int now = onMed == null ? 0 : onMed == am ? 2 : 1;
                if (placing) continue;
                if (now != was || !known) {
                    state[sid] = now; WriteManual(cf, now);   // (tells the core what is on the screen)
                    MelonLogger.Msg("overlay: " + (now == 2 ? "the automatic one (" + StemOf(onMed) + ") on the screen" : now == 1 ? StemOf(onMed) + " on the screen by hand" : "none on the screen"));
                }
                // (no automatic overlay - nothing is placed or taken off by the mod)
                float t0; madeAt.TryGetValue(sid, out t0);
                if (now == 0 && Time.unscaledTime - t0 < 20f) PutBack(s);
            }
        } catch (Exception e) { MelonLogger.Error("overlays tick: " + e); }
    }
    // With the Vectrex off, SELECT would show the last booted game's overlay (Mine Storm if none) and SELECT again hide it.
    // RetroArch is not running then, so the mod reads SELECT itself - EmuVR's own virtual
    // pad (VirtualGamepadInput: map.values[vrMode][2] = RetroArch's SELECT, read with OVRInput / SteamVRInput as EmuVR does)
    static bool selInit, selHeld; static FieldInfo fVrMode, fMap, fValues; static MethodInfo mOvrGet, mSteamGet, mControlled; static Type tOvrCtl;
    static void SelInit() {
        selInit = true;
        const BindingFlags A = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        try {
            var vg = AT("VirtualGamepadInput"); fVrMode = vg != null ? vg.GetField("vrMode", A) : null; fMap = vg != null ? vg.GetField("map", A) : null;
            fValues = fMap != null ? fMap.FieldType.GetField("values", A) : null;
            var ovr = AT("OVRInput"); if (ovr != null) foreach (var mi in ovr.GetMethods(A)) { var ps = mi.GetParameters();
                if (mi.Name == "Get" && mi.ReturnType == typeof(bool) && ps.Length == 2 && ps[0].ParameterType.Name == "Button") { mOvrGet = mi; tOvrCtl = ps[1].ParameterType; } }
            var sv = AT("SteamVRInput"); if (sv != null) foreach (var mi in sv.GetMethods(A)) { var ps = mi.GetParameters();
                if (mi.Name == "Get" && mi.ReturnType == typeof(bool) && ps.Length == 1) mSteamGet = mi; }
            var pc = tGameSystem.GetProperty("ControlledSystem", A); mControlled = pc != null ? pc.GetGetMethod(true) : null;
        } catch (Exception e) { MelonLogger.Error("overlay SELECT (off): " + e.Message); }
        MelonLogger.Msg("overlay SELECT (off): pad " + (fValues != null) + ", Oculus " + (mOvrGet != null) + ", SteamVR " + (mSteamGet != null) + ", controlled " + (mControlled != null));
    }
    static bool SelectDown() {
        if (fValues == null || fVrMode == null) return false;
        var map = fMap.GetValue(null); if (map == null) return false;
        int mode = Convert.ToInt32(fVrMode.GetValue(null)); if (mode < 0) return false;
        var rows = fValues.GetValue(map) as Array; if (rows == null || mode >= rows.Length) return false;
        var row = rows.GetValue(mode) as Array; if (row == null || row.Length < 3) return false;
        var code = row.GetValue(2); if (Convert.ToInt32(code) < 0) return false;
        if (mode == 0 && mOvrGet != null) return (bool) mOvrGet.Invoke(null, new object[] { Enum.ToObject(mOvrGet.GetParameters()[0].ParameterType, Convert.ToInt32(code)), Enum.ToObject(tOvrCtl, 3) });
        if (mSteamGet != null) { var pt = mSteamGet.GetParameters()[0].ParameterType;
            return (bool) mSteamGet.Invoke(null, new object[] { pt.IsEnum ? Enum.ToObject(pt, Convert.ToInt32(code)) : Convert.ChangeType(code, pt) }); }
        return false;
    }
    static void OffSelectPoll(string sheetFile) {
        try {
            if (!selInit) SelInit();
            bool down = false; try { down = SelectDown(); } catch { }
            bool press = down && !selHeld; selHeld = down;
            if (press) SelectWhileOff(sheetFile, true);
        } catch (Exception e) { if (traces++ < 3) MelonLogger.Error("overlay SELECT (off): " + e); }
    }
    // (also the self-test's way in: needsControl false)
    public static void SelectWhileOff(string sheetFile, bool needsControl) {
        if (sheetFile != "-") { MelonLogger.Msg("overlay: SELECT while off - no automatic overlay any more (O367)"); return; }
        foreach (var kv in sockets) {
            var s = kv.Value; if (s == null) continue;
            var gs = s.GetComponentInParent(tGameSystem); if (gs == null) continue;
            var ra = fRa != null ? fRa.GetValue(gs) : null; bool running = ra != null && fRaRun != null && (bool) fRaRun.GetValue(ra);
            if (running) continue;                                                  // (on: the core has SELECT)
            if (needsControl && mControlled != null && !ReferenceEquals(mControlled.Invoke(null, null), gs)) continue;   // (the pad is another system's)
            if (!OptionOn()) { MelonLogger.Msg("overlay: SELECT while off - the Automatic overlay option is off"); return; }
            if (placing) return;
            int sid = s.GetInstanceID(); var male = Attached(s); var onMed = male != null ? MediumOf(male.gameObject) : null;
            Component am; autoMed.TryGetValue(sid, out am);
            if (onMed != null && onMed == am) {
                mDetach.Invoke(s, null); autoMed.Remove(sid); MelonCoroutines.Start(Vanish(onMed)); KeepAuto(0);
                MelonLogger.Msg("overlay: SELECT while off - the automatic one (" + StemOf(onMed) + ") taken off");
            } else if (onMed == null) {
                var scf = Chan.For(s.transform); var stem = AutoStem(scf != null && scf.sheet != null ? scf.sheet : sheetFile) ?? "Mine Storm"; KeepAuto(1);
                MelonLogger.Msg("overlay: SELECT while off - the last booted game's (" + stem + ") put on");
                MelonCoroutines.Start(PlaceAuto(s, stem));
            } else MelonLogger.Msg("overlay: SELECT while off - one put on by hand stays");
            return;
        }
    }
    static void KeepAuto(int on) {   // (the core's own memory of the choice, TEMP\vectrex_emu_auto_overlay.txt: read at the next boot)
        try { System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "vectrex_emu_auto_overlay.txt"), on + "\n"); } catch { }
    }
    static bool OptionOn() {   // (the core option, as RetroArch keeps it)
        try { foreach (var l in System.IO.File.ReadAllLines("RetroArch/retroarch-core-options.cfg"))
                  if (l.Trim().StartsWith("vectrex_emu_overlay")) return l.Contains("\"on\""); } catch { }
        return false;
    }
    // The overlay's look - the core's options (Vectrex_EMU's sliders), the sheet file's "look" line
    public static class Look {
        // (matte = our phosphor sheen layer (+ EmuVR's specular map black), face = our tinted grey phosphor face in place of EmuVR's
        //  own _Color - both on by default; matte=0 / face=0 in look.txt switch them off)
        public static bool matte = true, face = true, raw2d = false;   // (the phosphor look by default - the matte sheen and the grey face on, 2D through EmuVR's screen; raw2d: the 2D picture through our plain unlit shader, VectrexRaw.cs, only on request)
        public static bool scr = true, glow = true, lamps = true; public static float light = 2.4f, tube = 0.32f, caseRefl = 1f, caseWear = 1f, wear = 0.25f, fine = 1f, medium = 1f, large = 0.1f, scrib = 1f, glint = 1f, reach = 1f, glowk = 0.2f;
        public static string Key { get { return wear + "/" + fine + "/" + medium + "/" + large + "/" + scrib; } }
        static string seen;
        const string USER = "UserData/VectrexStereo/look.txt";
        static string UserLook() {
            try {
                if (!System.IO.File.Exists(USER)) System.IO.File.WriteAllText(USER,
                    "# VectrexStereo: the overlay's and the screen bezel's look (key=value; a line starting with # is a note)\r\n" +
                    "# scr 1/0 scratches, wear (all) fine medium large scrib glint reach: x; glow 1/0 the plastic's glow, glowk its strength;\r\n" +
                    "# lamps 1/0 scratches catch the room's lamps; tube: the tube face's grey in room light; crefl / cwear: the bezel walls' reflections / wear\r\n" +
                    "# matte 1/0 the phosphor's matte sheen layer; face 1/0 our tinted grey phosphor face; raw2d 1/0 the 2D picture as the core sends it (0: EmuVR's own screen shader)\r\n" +
                    "scr=1 wear=0.25 fine=1 medium=1 large=0.1 scrib=1 glint=1 reach=1 glow=1 glowk=0.2 lamps=1 tube=0.32 crefl=1 cwear=1\r\n");
                var sb = new System.Text.StringBuilder();
                foreach (var l in System.IO.File.ReadAllLines(USER)) { var t = l.Trim(); if (t.Length > 0 && t[0] != '#') sb.Append(' ').Append(t); }
                return sb.ToString();
            } catch { return ""; }
        }
        public static void Read(string file) {
            try {
                if (file == null || !System.IO.File.Exists(file)) return;
                foreach (var l in System.IO.File.ReadAllLines(file)) {
                    if (!l.StartsWith("look ") || l == seen) continue; seen = l;
                    foreach (var kv in (l.Substring(5) + UserLook()).Split(' ')) {   // (the user file after the core's line - it wins)
                        int e = kv.IndexOf('='); if (e < 0) continue; float v;
                        if (!float.TryParse(kv.Substring(e + 1), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) continue;
                        switch (kv.Substring(0, e)) {
                            case "scr": scr = v != 0; break; case "wear": wear = v; break; case "fine": fine = v; break; case "medium": medium = v; break;
                            case "large": large = v; break; case "scrib": scrib = v; break; case "glint": glint = v; break; case "reach": reach = v; break;
                            case "glow": glow = v != 0; break; case "lamps": lamps = v != 0; break; case "light": light = v; break; case "tube": tube = v; break; case "crefl": caseRefl = v; break; case "cwear": caseWear = v; break; case "glowk": glowk = v; break; case "matte": matte = v != 0; break; case "face": face = v != 0; break; case "raw2d": raw2d = v != 0; break;
                        }
                    }
                    MelonLogger.Msg("overlay look: " + l.Substring(5));
                }
            } catch { }
        }
    }
    // EmuVR gives each port a plug of its own (Resources "CablePlug", grabbed to pull a cable); on our console its colliders
    // shrink to the port's opening, 18 x 11 mm, 12 mm deep, on the port, so the hand reaches the buttons instead
    static float portNext; static readonly HashSet<int> portsDone = new HashSet<int>(); static Type tPlug; static FieldInfo fPlugSocket, fSockOwner;
    static void Ports() {
        try {
            if (tPlug == null) { tPlug = AT("CablePlug"); var ts = AT("CableSocket"); const BindingFlags A = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                fPlugSocket = tPlug != null ? tPlug.GetField("socket", A) : null; fSockOwner = ts != null ? ts.GetField("ownerObject", A) : null; }
            if (tPlug == null || fPlugSocket == null || fSockOwner == null) return;
            foreach (var o in UnityEngine.Object.FindObjectsOfType(tPlug)) {
                var plug = o as Component; if (plug == null || portsDone.Contains(plug.GetInstanceID())) continue;
                var sock = fPlugSocket.GetValue(plug) as Component; var owner = sock != null ? fSockOwner.GetValue(sock) as GameObject : null;
                if (owner == null || !Sheet.IsConsole(owner)) continue;
                if (plug.transform.parent != sock.transform) continue;      // (only a plug sitting in its port - not one out on a cable)
                portsDone.Add(plug.GetInstanceID());
                var rt = owner.transform; var t = plug.transform;
                Func<Vector3, Vector3> L = w => { var v = t.InverseTransformVector(w); return new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)); };
                var size = L(rt.right.normalized * 0.018f) + L(rt.up.normalized * 0.011f) + L(rt.forward.normalized * 0.012f);
                foreach (var c in plug.GetComponentsInChildren<Collider>(true)) {
                    string was = c.GetType().Name + " " + c.bounds.size.ToString("F3");
                    var b = c as BoxCollider; var sp = c as SphereCollider; var cap = c as CapsuleCollider;
                    if (b != null && c.transform == t) { b.center = Vector3.zero; b.size = size; }
                    else if (b != null) { b.center = c.transform.InverseTransformPoint(t.position); var v = c.transform.InverseTransformVector(t.TransformVector(size)); b.size = new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)); }
                    else if (sp != null) { sp.center = sp.transform.InverseTransformPoint(t.position); sp.radius = 0.0055f / Mathf.Max(1e-6f, sp.transform.lossyScale.x); }
                    else if (cap != null) { cap.center = cap.transform.InverseTransformPoint(t.position); cap.radius = 0.0055f / Mathf.Max(1e-6f, cap.transform.lossyScale.x); cap.height = 0.018f / Mathf.Max(1e-6f, cap.transform.lossyScale.x); }
                    MelonLogger.Msg("port " + sock.name + ": " + c.name + " " + was + " m -> " + c.bounds.size.ToString("F3") + " (trigger " + c.isTrigger + ")");
                }
            }
        } catch (Exception e) { MelonLogger.Error("ports: " + e.Message); }
    }
    // (an overlay on our screen - the screen's light x 1.6 then)
    // (the overlay sockets and their put-in triggers, for OverlayNoPush)
    public static List<Component> OurSockets() { var l = new List<Component>(); foreach (var kv in sockets) if (kv.Value != null) l.Add(kv.Value); return l; }
    public static GameObject OwnerOf(Component s) { var o = fOwner != null ? fOwner.GetValue(s) as GameObject : null; return o != null ? o : s.transform.root.gameObject; }
    public static bool AnyOn() { foreach (var kv in sockets) if (kv.Value != null && Attached(kv.Value) != null) return true; return false; }
    static string SavedAuto() { try { return System.IO.File.Exists(AUTO_FILE) ? System.IO.File.ReadAllText(AUTO_FILE).Trim() : null; } catch { return null; } }
    static string savedWritten;
    static void SaveAuto(string stem) { if (stem == savedWritten) return; savedWritten = stem; try { System.IO.File.WriteAllText(AUTO_FILE, stem ?? ""); } catch { } }
    static string BootToken(string file) {   // (the core writes "boot <n>", new at each booted game)
        try { foreach (var l in System.IO.File.ReadAllLines(file)) if (l.StartsWith("boot ")) return l.Substring(5).Trim(); } catch { }
        return null;
    }
    static bool placing; static string failedStem;
    static string AutoStem(string file) {
        try { var t = FirstLine(System.IO.File.ReadAllText(file)); int bar = t.LastIndexOf('|'); return bar > 0 ? System.IO.Path.GetFileNameWithoutExtension(t.Substring(0, bar)) : null; } catch { return null; }
    }
    static Type AT(string n) { foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { var t = a.GetType(n); if (t != null) return t; } return null; }
    // (as the game list does: the overlay's model loaded, the overlay taken out (GamesManager.GetMedium), spawned, put on)
    public static Component MediumOn(Component socket) { var m = Attached(socket); return m != null ? MediumOf(m.gameObject) : null; }
    public static bool TestTakeOff(Component socket) { if (socket == null || Attached(socket) == null) return false; mDetach.Invoke(socket, null); return Attached(socket) == null; }
    public static Component SocketFor(Component console) { Component any = null; foreach (var kv in sockets) if (kv.Value != null && kv.Value.GetComponentInParent(tGameSystem) == console) { if (Attached(kv.Value) != null) return kv.Value; if (any == null) any = kv.Value; } return any; }   // (the one holding an overlay first)
    public static IEnumerator TestPlaceByHand(Component s, string stem) { while (placing) yield return null; yield return PlaceAuto(s, stem); if (s != null) autoMed.Remove(s.GetInstanceID()); MelonLogger.Msg("overlay (self-test): " + stem + " put on by hand"); }
    static IEnumerator PlaceAuto(Component s, string stem) {
        if (placing) yield break;
        placing = true; string path = "Games\\Vectrex Overlay\\" + stem + ".bin";
        const BindingFlags A = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        var pm = AT("PropManager"); object prop = null; FieldInfo fPrefab = null;
        // (at EmuVR's start the overlay's model may not be known yet - waited for, up to 20 s)
        float known = Time.unscaledTime + 20f;
        while (Time.unscaledTime < known) { try { prop = pm.GetMethod("FindMedium", A).Invoke(null, new object[] { MEDIA }); } catch { } if (prop != null) break; yield return new WaitForSeconds(0.5f); }
        try { fPrefab = prop != null ? prop.GetType().GetField("prefab", A) : null;
              if (prop != null && fPrefab != null && fPrefab.GetValue(prop) == null)
                  foreach (var mi in pm.GetMethods(A)) if (mi.Name == "Load" && mi.GetParameters().Length == 1 && mi.GetParameters()[0].ParameterType == prop.GetType()) {
                      var r = mi.Invoke(null, new object[] { prop }); if (r is IEnumerator) MelonCoroutines.Start((IEnumerator) r); }
        } catch (Exception e) { MelonLogger.Error("overlay (automatic): " + (e.InnerException ?? e).Message); }
        float until = Time.unscaledTime + 15f;
        while (prop != null && fPrefab != null && fPrefab.GetValue(prop) == null && Time.unscaledTime < until) yield return null;
        Component med = null; bool threw = false;
        for (int tries = 0; tries < 30 && med == null; tries++) {   // (a failed take-out is tried again - at EmuVR's start the model takes seconds to load)
            if (tries > 0) yield return new WaitForSeconds(1f);
            try { med = tGamesManager.GetMethod("GetMedium", A).Invoke(null, new object[] { path }) as Component; }
            catch (Exception e) { if (tries % 5 == 0) MelonLogger.Msg("overlay (automatic): not yet (" + (e.InnerException ?? e).GetType().Name + "), try " + (tries + 1)); med = null; threw = true; }
        }
        try {
            if (med == null) { if (!threw) failedStem = stem; MelonLogger.Msg("overlay (automatic): no " + path + " in the game list"); }
            else {
                var ns = AT("Mirror.NetworkServer"); if (ns != null) foreach (var mi in ns.GetMethods(A)) if (mi.Name == "Spawn" && mi.GetParameters().Length >= 1 && mi.GetParameters()[0].ParameterType == typeof(GameObject)) {
                    var args = new object[mi.GetParameters().Length]; args[0] = med.gameObject; mi.Invoke(null, args); break; }
                med.transform.position = s.transform.position; med.transform.rotation = s.transform.rotation;
            }
        } catch (Exception e) { MelonLogger.Error("overlay (automatic): " + (e.InnerException ?? e)); med = null; }
        yield return null;
        try {
            var male = med != null ? MaleOf(med.gameObject) : null;
            if (male != null && s != null && Attached(s) == null) { autoMed[s.GetInstanceID()] = med; mManualAttach.Invoke(s, new object[] { male }); MelonLogger.Msg("overlay: the game's own (" + stem + ") put on the screen by the placing routine (called only by the hand test)"); }
            else if (med != null && Attached(s) != null && Attached(s) != male) { MelonCoroutines.Start(Vanish(med)); }
        } catch (Exception e) { MelonLogger.Error("overlay (automatic): " + (e.InnerException ?? e)); }
        placing = false;
    }
    // the core's own overlay: 1 shown, 0 hidden, -1 none (the sheet file: "<png>|<1 / 0>", empty = none)
    static int AutoState(string file) {
        try {
            if (file == null || !System.IO.File.Exists(file)) return -1;
            var t = FirstLine(System.IO.File.ReadAllText(file)); int bar = t.LastIndexOf('|');
            return bar > 0 ? (t.Substring(bar + 1).Trim() == "1" ? 1 : 0) : -1;
        } catch { return -1; }
    }
    public static string FirstLine(string t) { int n = t.IndexOf('\n'); return (n >= 0 ? t.Substring(0, n) : t).Trim(); }
    static IEnumerator Vanish(Component medium) {
        yield return null;
        try {
            if (mPool != null && mPool.IsStatic) mPool.Invoke(null, new object[] { medium });
            else UnityEngine.Object.Destroy(medium.gameObject);
        } catch (Exception e) { MelonLogger.Error("overlay vanish: " + e.Message); if (medium != null) UnityEngine.Object.Destroy(medium.gameObject); }
    }
    // (a room saved with an overlay on the screen: the overlay is back at that place, loose - into the socket again; also
    //  the moment an overlay object appears, before it can fall off)
    public static void TryPutBack() {
        foreach (var kv in sockets) { var s = kv.Value; if (s == null || Attached(s) != null) continue;
            float t0; madeAt.TryGetValue(s.GetInstanceID(), out t0); if (Time.unscaledTime - t0 < 20f) PutBack(s); }
    }
    static void PutBack(Component s) {
        foreach (var o in UnityEngine.Object.FindObjectsOfType(tMedium)) {
            var m = o as Component; if (m == null || !IsOverlay(m) || InInventory(m)) continue;
            var male = MaleOf(m.gameObject); if (male == null || Attached(male) != null) continue;
            if (Vector3.Distance(male.transform.position, s.transform.position) > 0.02f) continue;
            if (Quaternion.Angle(male.transform.rotation, s.transform.rotation) > 12f) continue;
            puttingBack = true; try { mManualAttach.Invoke(s, new object[] { male }); } finally { puttingBack = false; }
            MelonLogger.Msg("overlay: " + System.IO.Path.GetFileNameWithoutExtension(PathOf(GameOf(m))) + " back on the screen (room loaded)");
            return;
        }
    }
    // EmuVR copies an attached medium's collider onto the console - at the overlay's own place, so the console would always
    // win the hand. On our screen that copy is switched off and the overlay gets a thin grab zone (a trigger) just in front of it
    public static void GrabZone(MonoBehaviour look, Component medium, ref GameObject zone) {
        var male = MaleOf(medium.gameObject); var fem = male != null ? Attached(male) : null;
        bool on = fem != null && IsOverlaySocket(fem);
        if (on) {
            var cp = fCopy != null ? fCopy.GetValue(fem) as Transform : null;
            if (cp != null && cp.gameObject.activeSelf) cp.gameObject.SetActive(false);
            if (zone == null) {
                zone = new GameObject("overlay_grab_zone"); zone.layer = medium.gameObject.layer;
                zone.transform.SetParent(medium.transform, false);
                var bc = zone.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = new Vector3(0.162f, 0.207f, 0.02f); bc.center = new Vector3(0, 0, 0.011f);
            }
            if (!zone.activeSelf) zone.SetActive(true);
        } else if (zone != null && zone.activeSelf) zone.SetActive(false);
    }
    public static void TestPutBackWindow() { foreach (var k in new List<int>(madeAt.Keys)) madeAt[k] = Time.unscaledTime; }   // (the self-test)
    // (an overlay on a CAD console's own socket - OnOurScreen never holds there (its socket is not under EmuVR's screen object), so the lit
    //  pass (LightPipe) does not run on the CAD console. For the luminance-keeping film only, the console's own picture is found here: the ScreenController
    //  of the CAD console the overlay socket belongs to, and the socket as "where" (its window size))
    public static bool OnCadScreen(Component medium, out MonoBehaviour screenController, out Transform where) {
        screenController = null; where = null; var male = MaleOf(medium.gameObject); var fem = male != null ? Attached(male) : null;
        if (fem == null || !IsOverlaySocket(fem)) return false;
        Transform root = null; for (var t = fem.transform; t != null; t = t.parent) if (t.name.StartsWith("ugc_Vectrex_CAD_")) root = t;
        if (root == null) return false;
        foreach (var v in Mod.screenOwner.Values) { if (v == null) continue; for (var t = v.transform; t != null; t = t.parent) if (t == root) { screenController = v; break; } if (screenController != null) break; }
        where = fem.transform; return screenController != null;
    }
    public static bool OnOurScreen(Component medium, out MonoBehaviour screenController, out GameObject screen) {
        screenController = null; screen = null;
        var male = MaleOf(medium.gameObject); var fem = male != null ? Attached(male) : null;
        if (fem == null || !IsOverlaySocket(fem)) return false;
        screen = fem.transform.parent != null ? fem.transform.parent.gameObject : null;
        foreach (var kv in Mod.screenOwner) if (screen != null && kv.Key == screen.GetInstanceID()) screenController = kv.Value;
        return screen != null;
    }
}

// the overlay object's look: its print on our sheet shader (the PNG from the overlay's file), its scratches (made once,
// on the graphics card: ScratchMaker) and, on a running screen, the tube's light for them (LightPipe)
public class OverlayLook : MonoBehaviour {
    [NonSerialized] public Component medium;            // (not copied with a copied overlay - each has its own)
    [NonSerialized] public GameObject zone; Rigidbody rb; Material litMat; string scrKey; Renderer r; Material mat; Texture2D art; string name_; RenderTexture[] scr; LightPipe light; bool failed, logged; float born;
    void Start() {
        try {
            foreach (var o in GetComponents<OverlayLook>()) if (o != this && o.GetInstanceID() < GetInstanceID()) { failed = true; Destroy(this); return; }
            if (medium == null || medium.gameObject != gameObject) medium = GetComponent(Overlays.tMedium);
            var game = Overlays.GameOf(medium); var path = Overlays.PathOf(game);
            name_ = System.IO.Path.GetFileNameWithoutExtension(path);
            var lab = transform.Find("media_label"); r = lab != null ? lab.GetComponent<Renderer>() : null;
            var sh = Sheet.Shader(); if (r == null || sh == null) { failed = true; MelonLogger.Error("overlay look: " + (r == null ? "no media_label" : "no shader")); return; }
            mat = new Material(sh);
            art = new Texture2D(2, 2, TextureFormat.RGBA32, true);
            string full = System.IO.Path.IsPathRooted(path) ? path : System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), path);
            ImageConversion.LoadImage(art, System.IO.File.ReadAllBytes(full));
            art.wrapMode = TextureWrapMode.Clamp; art.anisoLevel = 8; art.filterMode = FilterMode.Trilinear;
            mat.mainTexture = art;
            ScratchMaker.SetConstants(mat);
            r.sharedMaterial = mat; born = Time.unscaledTime;
            var lit = Sheet.LitTwin(r.gameObject, art);   // (the print and the plastic's gloss, lit like any prop)
            litMat = lit != null ? lit.GetComponent<MeshRenderer>().sharedMaterial : null;
            if (litMat != null) ScratchMaker.SetConstants(litMat);
            // The UGC's clear plastic (its edge and back, Standard, alpha 0.25) lies behind the print, lit by the room, and would tint
            // the film; it is made nearly invisible
            var edge = transform.Find("overlay_edge"); var er = edge != null ? edge.GetComponent<Renderer>() : null;
            if (er != null && er.sharedMaterial != null) { var em = new Material(er.sharedMaterial); em.color = new Color(0.6f, 0.65f, 0.7f, 0.04f); em.SetFloat("_Glossiness", 0.95f); er.sharedMaterial = em; }
            Overlays.TryPutBack();
        } catch (Exception e) { failed = true; MelonLogger.Error("overlay look " + name_ + ": " + e.Message); }
    }
    void LateUpdate() {
        if (failed || mat == null || r == null) return;
        if (r.sharedMaterial != mat) r.sharedMaterial = mat;          // (EmuVR's label loader sets its own)
        // The sheet's collider is only 0.6 mm thin: while loose it uses continuous collision detection, or a fall
        // could take it through the table
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic && rb.collisionDetectionMode != CollisionDetectionMode.ContinuousDynamic) rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        // (its scratches once it is out in the room - not for the game list's own copies: ~20 MB of the graphics card each)
        bool inv = Overlays.InInventory(medium);
        bool want = !inv && Overlays.Look.scr;
        if (scr != null && (!want || scrKey != Overlays.Look.Key)) { foreach (var t in scr) if (t != null) t.Release(); scr = null; mat.SetFloat("_ScrOn", 0f); if (litMat != null) litMat.SetFloat("_ScrOn", 0f); }
        if (scr == null && want && Time.unscaledTime - born > 0.5f) { scrKey = Overlays.Look.Key; scr = ScratchMaker.Make(name_); ScratchMaker.Bind(mat, scr); if (litMat != null) ScratchMaker.Bind(litMat, scr); }
        ScratchMaker.Live(mat); if (litMat != null) ScratchMaker.Live(litMat);
        mat.SetFloat("_LumKeep", Mathf.Clamp01(AbsLook.overlayLum));   // (the luminance-keeping film - look.txt overlaylum)
        mat.SetFloat("_Limit", Mod.CurrentGain);   // (the picture behind it limited at the screen's own brightest, not at 1: no clipping)
        MonoBehaviour sc; GameObject screen; Texture tex = null;
        Overlays.GrabZone(this, medium, ref zone);
        mat.SetVector("_PU", -transform.right); mat.SetVector("_PV", transform.up); mat.SetVector("_PN", transform.forward);
        if (litMat != null) { litMat.SetVector("_PU", -transform.right); litMat.SetVector("_PV", transform.up); litMat.SetVector("_PN", transform.forward); }
        bool on = Overlays.OnOurScreen(medium, out sc, out screen);
        if (on && sc != null && Mod.fTexS != null) tex = Mod.fTexS.GetValue(sc) as Texture;
        if (on && tex != null && scr != null) {
            if (light == null) light = new LightPipe();
            light.Run(tex, mat, screen != null ? screen.transform : transform);
            if (!logged) { logged = true; MelonLogger.Msg("overlay " + name_ + ": lit by the screen (" + tex.width + " x " + tex.height + ")"); }
        } else { LightPipe.Unbind(mat); if (light != null) { light.Release(); light = null; } logged = false;
            MonoBehaviour csc = null; Transform cw = null; Texture ct = null;   // (on a CAD console: the picture for the film alone - rebound every frame, unbound with the rest)
            if (AbsLook.overlayLum > 0f && Mod.fTexS != null && Overlays.OnCadScreen(medium, out csc, out cw)) ct = Mod.fTexS.GetValue(csc) as Texture;
            if (ct != null) { LightPipe.BindPicture(ct, mat, cw); if (!lumLogged) { lumLogged = true; MelonLogger.Msg("overlay " + name_ + ": on a CAD console - its picture bound for the luminance-keeping film (overlaylum " + AbsLook.overlayLum.ToString("0.##") + ")"); } }
            else lumLogged = false; }
    }
    bool lumLogged;
    void OnDisable() { LightPipe.Unbind(mat); if (light != null) { light.Release(); light = null; } logged = false;
                       if (Overlays.Trace) MelonLogger.Msg("overlay " + name_ + ": disabled, parent " + (transform.parent != null ? transform.parent.name : "-") + " | " + Environment.StackTrace); }
    void OnDestroy() {
        if (Overlays.Trace) MelonLogger.Msg("overlay " + name_ + ": destroyed | " + Environment.StackTrace);
        if (light != null) light.Release();
        if (scr != null) foreach (var t in scr) if (t != null) t.Release();
        if (art != null) Destroy(art); if (mat != null) Destroy(mat);
    }
}

// Vectrex_EMU's scratch maker (vecrender _scr_make; seed 7415, each overlay its own variation),
// at 1024 texels the sheet's height
public static class ScratchMaker {
    const int TH = 1024; static readonly int TW = (int) Math.Round(TH * 162 / 207.0); static readonly float TPM = TH / 207f;
    const int SEED = 7415, NB = 4096, SEG = 24;
    static readonly int[] COUNTS = { 9843, 24276, 8177, 3480, 2900, 2418, 684, 112, 8, 2 };
    static readonly float[] TIERS = { 15f, 35f, 0.04f, 0.005f };
    const float BASE0 = 1.8145f, BASE1 = 1.202f, BASE2 = 0.5043f, FINE_W = 0.0376f, STEP_W = 0.0538f, FINE_1M = 18.53f;
    static readonly float[] DMG = { 1.0f, 1.0f, 0.1f };   // (Wear type: fine, medium, damage - Vectrex_EMU's defaults)
    const float WEAR = 0.25f;                             // (Vectrex_EMU's Wear slider: x1 is stock; EmuVR uses x0.25)
    static Mesh tmpl; static Material gen; static float hMean, hMax;
    // the room's light on the scratches: x the room light EmuVR gives the sheet (Vectrex_EMU's evening room, room_light(0.0648)
    // = 0.056, against EmuVR's light of ~0.6 on a sheet in a lit room)
    public const float ROOM_SCR = 0.1f;
    public static float Ref { get { return 4 * FINE_1M * 15.42f * 0.65f * 0.7628f * FINE_W; } }
    static void Setup() {
        if (tmpl != null) return;
        var v = new Vector3[NB * SEG * 2]; var ix = new int[v.Length]; int n = 0;
        for (int j = 0; j < NB; j++) for (int k = 0; k < SEG; k++) { v[n] = new Vector3(j, k / (float) SEG, 0); ix[n] = n; n++; v[n] = new Vector3(j, (k + 1) / (float) SEG, 0); ix[n] = n; n++; }
        tmpl = new Mesh { name = "vectrex_scratch_template" }; tmpl.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        tmpl.vertices = v; tmpl.SetIndices(ix, MeshTopology.Lines, 0); tmpl.bounds = new Bounds(Vector3.zero, Vector3.one * 1e6f);
        double tot = 0, mx = 0;
        for (int yi = 0; yi < 64; yi++) for (int xi = 0; xi < 48; xi++) {
            double x = xi / 47.0, y = yi / 63.0;
            double mid = Math.Exp(-((x - 0.5) * (x - 0.5) / 0.08 + (y - 0.62) * (y - 0.62) / 0.12));
            double edge = Math.Exp(-Math.Min(x, 1 - x) / 0.06) * 0.6;
            double corner = 1 - 0.7 * Math.Exp(-(Math.Pow(Math.Min(x, 1 - x), 2) + Math.Pow(Math.Min(y, 1 - y), 2)) / 0.02);
            double d = (0.25 + mid + edge) * corner; tot += d; mx = Math.Max(mx, d);
        }
        hMean = (float) (tot / (64 * 48) / mx); hMax = (float) mx;
        var b = EyeHalf.Bundle(); var sh = b != null ? b.LoadAsset<Shader>("Assets/Shader/VectrexScratchGen.shader") : null;
        if (sh != null) gen = new Material(sh);
        MelonLogger.Msg("scratches: maker " + (gen != null ? "ready" : "MISSING") + ", " + TW + " x " + TH + ", handled mean " + hMean.ToString("F4") + " max " + hMax.ToString("F3"));
    }
    static float lobeA2 = -1, lobeA4;
    static void Lobe() {   // (scr_lobe(1): |cos|^4's harmonics)
        if (lobeA2 >= 0) return; double p = 4, m0 = 0, s2 = 0, s4 = 0; int n = 720;
        for (int i = 0; i < n; i++) { double x = (i + 0.5) * Math.PI / n, f = Math.Pow(Math.Abs(Math.Cos(x)), p); m0 += f; s2 += f * Math.Cos(2 * x); s4 += f * Math.Cos(4 * x); }
        lobeA2 = (float) (2 * s2 / m0); lobeA4 = (float) (2 * s4 / m0);
    }
    public static void SetConstants(Material m) {
        Lobe();
        m.SetFloat("_Ref", Ref); m.SetFloat("_Glint", 1f * BASE2); m.SetFloat("_Scrk", 2.5f * 0.85f * 0.5f);
        m.SetFloat("_A2", lobeA2); m.SetFloat("_A4", lobeA4); m.SetFloat("_Gk", 2f); m.SetFloat("_Glow", 0.718f);
        m.SetVector("_Pen", new Vector4(0.45f, 0.85f, 1.5f, 0)); m.SetFloat("_ScrOn", 0f); m.SetFloat("_Lit", 0f);
        m.SetFloat("_RoomScr", ROOM_SCR); m.SetFloat("_Depth", 10f);
    }
    // (the look's live parts: glint strength, plastic glow)
    public static void Live(Material m) {
        m.SetFloat("_Glint", Overlays.Look.glint * BASE2);
        m.SetFloat("_Glow", Overlays.Look.glow ? 0.718f : 0f); m.SetFloat("_GlowK", Overlays.Look.glowk);
        m.SetFloat("_ScrLamp", Overlays.Look.lamps ? 0.3f : 0f);   // (the room's lamps on the scratches - SheetLit only)
    }
    public static void Bind(Material m, RenderTexture[] t) {
        if (t == null) return;
        m.SetTexture("_SA", t[0]); m.SetTexture("_SB", t[1]); m.SetTexture("_SC", t[2]); m.SetFloat("_ScrOn", 1f);
    }
    public static RenderTexture[] Make(string name) {
        Setup(); if (gen == null) return null;
        var t = new RenderTexture[3];
        for (int i = 0; i < 3; i++) { t[i] = new RenderTexture(TW, TH, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "vectrex_scratch_" + i }; t[i].Create(); }
        int nsum = 0; for (int i = 0; i < name.Length; i++) nsum += (i + 1) * name[i];
        float sd = (float) ((SEED * 7919L + nsum) % 9973 + 1);
        float[] dmg = { Overlays.Look.fine, Overlays.Look.medium, Overlays.Look.large }; float wear = Overlays.Look.wear;   // (the core's options)
        Func<int, float> num = k => { float bse = k <= 5 ? BASE0 : BASE1; int g = k <= 3 ? 0 : k <= 7 ? 1 : 2; return bse * wear * dmg[g]; };
        var prev = RenderTexture.active;
        gen.SetVector("_Scrib", new Vector4(0.04f * Overlays.Look.scrib, 1f, 0, 0)); gen.SetVector("_Llen", new Vector4(TIERS[0], TIERS[1], TIERS[2], TIERS[3]));
        gen.SetFloat("_Seed", sd); gen.SetFloat("_Dmax", hMax);
        Action<RenderTexture, float, int, float, float, float, float, float, float, float, int> draw = (rt, n, stepid, mode, place, L0, L1, d0, d1, wv, chan) => {
            float cand = n / (place > 0.5f ? hMean : 1f); int whole = (int) cand;
            int total = whole + (((sd * 0.6180339f + stepid * 0.37f) % 1f) < cand - whole ? 1 : 0);
            gen.SetFloat("_StepId", stepid); gen.SetFloat("_Mode", mode); gen.SetFloat("_Place", place); gen.SetFloat("_L0", L0); gen.SetFloat("_L1", L1);
            gen.SetFloat("_D0", d0); gen.SetFloat("_D1", d1); gen.SetFloat("_Wv", wv); gen.SetFloat("_Chan", chan); gen.SetFloat("_Off", 0f);
            Graphics.SetRenderTarget(rt); GL.PushMatrix(); GL.LoadOrtho();
            for (int b = 0; b < total; b += NB) {
                gen.SetFloat("_Batch", b / NB); gen.SetFloat("_Limit", Math.Min(NB, total - b));
                gen.SetPass(0); Graphics.DrawMeshNow(tmpl, Matrix4x4.identity);
            }
            GL.PopMatrix();
        };
        foreach (var rt in t) { Graphics.SetRenderTarget(rt); GL.Clear(true, true, new Color(0, 0, 0, 0)); }
        float k1 = num(1), fineN = COUNTS[0] * k1, fw = FINE_W * TPM * Mathf.Sqrt(k1);
        draw(t[0], fineN, 0, 0, 0, 5f, 80f, 0.3f, 1.0f, fw, 0);
        draw(t[1], fineN, 0, 0, 0, 5f, 80f, 0.3f, 1.0f, fw, 1);
        for (int c = 2; c <= 3; c++)
            for (int i = 0; i < 9; i++) {
                float depth = (0.02f + 1.58f * Mathf.Pow(i / 8f, 3)) * (i >= 6 ? 1.1f : 1f);
                float kn = num(i + 2), kd = Mathf.Sqrt(kn); if (kn <= 0) continue;
                draw(c == 2 ? t[1] : t[2], COUNTS[i + 1] * kn, i + 1, 1, 1, 5f, 80f, 0.75f, 1.25f, depth * kd * STEP_W * TPM, c);
            }
        RenderTexture.active = prev;
        MelonLogger.Msg("scratches: made for " + name + " (seed " + sd + ", " + Overlays.Look.Key + ")");
        return t;
    }
}

// the tube's light under an overlay on a running screen (vecrender _scratches / _harmonics), every frame, quarter size
public class LightPipe {
    const float QPM = 2.22f;                         // (quarter pixels per mm: Vectrex_EMU's window at its reference size, / 4)
    static readonly int QW = (int) (162 * QPM), QH = (int) (207 * QPM);
    static Material mat;
    RenderTexture q0, q1a, q1b, b1, b2, b3; RenderTexture[] h = new RenderTexture[3], v = new RenderTexture[2]; bool flip; float lastT = -1;
    static RenderTexture RT() { var t = new RenderTexture(QW, QH, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; t.Create(); return t; }
    public static LightPipe Last; Texture lastScreen;
    // (the self-test: the screen's picture and its light resampled onto the sheet, side by side - the same way up?)
    public void Dump(string path) {
        if (q0 == null || lastScreen == null) return;
        var a = new RenderTexture(QW, QH, 0, RenderTextureFormat.ARGB32); Graphics.Blit(lastScreen, a);
        var b = new RenderTexture(QW, QH, 0, RenderTextureFormat.ARGB32); Graphics.Blit(q0, b);
        var t = new Texture2D(QW * 2, QH, TextureFormat.RGB24, false);
        RenderTexture.active = a; t.ReadPixels(new Rect(0, 0, QW, QH), 0, 0);
        RenderTexture.active = b; t.ReadPixels(new Rect(0, 0, QW, QH), QW, 0); RenderTexture.active = null;
        System.IO.File.WriteAllBytes(path, ImageConversion.EncodeToPNG(t)); a.Release(); b.Release();
    }
    public void Run(Texture screen, Material sheet, Transform where = null) {   // (where: the overlay socket, which tells the console and its window size)
        Last = this; lastScreen = screen;
        if (mat == null) { var b = EyeHalf.Bundle(); var sh = b != null ? b.LoadAsset<Shader>("Assets/Shader/VectrexScratchLight.shader") : null; if (sh == null) return; mat = new Material(sh); }
        if (q0 == null) { q0 = RT(); q1a = RT(); q1b = RT(); b1 = RT(); b2 = RT(); b3 = RT(); for (int i = 0; i < 3; i++) h[i] = RT(); for (int i = 0; i < 2; i++) v[i] = RT(); }
        // the picture's place on the sheet: the core sends the glass window (145.7 x 188.5 mm) or the whole sheet,
        // centred on it; texture v runs up as the picture does (Mod.PIC_FLIP_Y if not)
        float asp = screen.height > 0 ? (float) screen.width / screen.height : 0.78f;
        bool glass = Mathf.Abs(asp - 561f / 729f) < 0.006f;
        float pw = glass ? Sheet.WinW(where) : 162f, ph = glass ? Sheet.WinH(where) : 207f;
        var picK = new Vector4(Mod.PIC_FLIP_X ? -1f / pw : 1f / pw, Mod.PIC_FLIP_Y ? -1f / ph : 1f / ph, 0, 0);
        mat.SetVector("_PicK", picK); mat.SetVector("_PicOff", Vector4.zero);
        mat.SetVector("_Step", new Vector4(1f / (QPM * pw) / 4f * (Mod.PIC_FLIP_X ? -1 : 1), 1f / (QPM * ph) / 4f, 0, 0));
        Graphics.Blit(screen, q0, mat, 0);
        float now = Time.unscaledTime, dt = lastT < 0 ? 1f : now - lastT; lastT = now;
        float a = 1f - Mathf.Exp(-Mathf.Clamp(dt, 0f, 1f) / 0.15f);
        var src = flip ? q1a : q1b; var dst = flip ? q1b : q1a; flip = !flip;
        mat.SetTexture("_Prev", src); mat.SetFloat("_A", a); Graphics.Blit(q0, dst, mat, 1);
        // the harmonics (sigma 4 and 12 quarter px, weights 1 and 0.7: Glint reach x1)
        mat.SetFloat("_S1", 4f); mat.SetFloat("_S2", 12f); float rr = Mathf.Clamp(Overlays.Look.reach, 0f, 2f); mat.SetFloat("_W1", 1f * (1.5f - 0.5f * rr)); mat.SetFloat("_W2", 0.7f * rr);
        mat.SetVector("_Px", new Vector4(1f / QW, 1f / QH, 0, 0));
        for (int p = 0; p < 3; p++) { mat.SetFloat("_Part", p); Graphics.Blit(dst, h[p], mat, 2); }
        mat.SetTexture("_H1", h[0]); mat.SetTexture("_H2", h[1]); mat.SetTexture("_H3", h[2]);
        for (int p = 0; p < 2; p++) { mat.SetFloat("_Part", p); Graphics.Blit(h[0], v[p], mat, 3); }
        // the light blurred: M once, F three times (from the unsmoothed picture, as Vectrex_EMU's B1 = Q0)
        Graphics.Blit(q0, b1);
        for (int it = 0; it < 3; it++) {
            mat.SetVector("_Dir", new Vector4(1f / QW, 0, 0, 0)); Graphics.Blit(b1, b2, mat, 4);
            mat.SetVector("_Dir", new Vector4(0, 1f / QH, 0, 0)); Graphics.Blit(b2, b1, mat, 4);
            if (it == 0) Graphics.Blit(b1, b3);
        }
        sheet.SetTexture("_Screen", screen); sheet.SetVector("_PicK", picK); sheet.SetVector("_PicOff", Vector4.zero);
        sheet.SetVector("_ScrPx", new Vector4(1.5f / Mathf.Max(1, screen.width), 1.5f / Mathf.Max(1, screen.height), 0, 0));
        sheet.SetTexture("_M", b3); sheet.SetTexture("_F", b1); sheet.SetTexture("_V1", v[0]); sheet.SetTexture("_V2", v[1]);
        sheet.SetFloat("_Lit", 1f);
    }
    // The screen's picture is RetroArch's - it goes when RetroArch stops, and a sheet off the screen that still has it bound
    // can crash the NVIDIA driver after switching off and on (sampled or not, the card reads a bound texture's description):
    // unbound whenever the sheet is not lit by a running screen
    // (the picture and its place on the sheet - as Run maps them - for VectrexStereo/Sheet's film only (_LumOn), nothing else of the lit pass)
    public static void BindPicture(Texture screen, Material sheet, Transform where) {
        float asp = screen.height > 0 ? (float) screen.width / screen.height : 0.78f; bool glass = Mathf.Abs(asp - 561f / 729f) < 0.006f;
        float pw = glass ? Sheet.WinW(where) : 162f, ph = glass ? Sheet.WinH(where) : 207f;
        sheet.SetTexture("_Screen", screen); sheet.SetVector("_PicK", new Vector4(Mod.PIC_FLIP_X ? -1f / pw : 1f / pw, Mod.PIC_FLIP_Y ? -1f / ph : 1f / ph, 0, 0)); sheet.SetVector("_PicOff", Vector4.zero); sheet.SetFloat("_LumOn", 1f);
    }
    public static void Unbind(Material m) {
        if (m == null) return;
        m.SetFloat("_LumOn", 0f);
        m.SetFloat("_Lit", 0f); m.SetTexture("_Screen", null); m.SetTexture("_M", null); m.SetTexture("_F", null); m.SetTexture("_V1", null); m.SetTexture("_V2", null);
    }
    public void Release() {
        foreach (var t in new[] { q0, q1a, q1b, b1, b2, b3, h[0], h[1], h[2], v[0], v[1] }) if (t != null) t.Release();
        q0 = null;
    }
}
// Keeps the overlay from pushing the case while it is put on, without a physical pocket in the case colliders: while the
// overlay is KINEMATIC (held by a hand - EmuVR holds kinematically - or in EmuVR's own
// put-in / attached) and inside one of our sockets' put-in triggers, it ignores the console's colliders: it cannot push the case. When it turns
// dynamic again (let go), collisions come back; if it overlaps the console then, it is first moved straight out along the socket's normal (the
// anchor's +z, out of the screen) until clear, 2 mm steps, at most 150 mm. look.txt key nopush (default 1; 0 = off).
public class OverlayNoPush : MonoBehaviour {
    Rigidbody rb; bool ignoring, wasKin; List<Collider> con = new List<Collider>(); Collider[] mine; static int logs, dbg, dbgN;
    void FixedUpdate() {
        try {
            if (rb == null) { rb = GetComponent<Rigidbody>(); if (rb == null) rb = GetComponentInParent<Rigidbody>(); if (rb == null) return; wasKin = rb.isKinematic; }
            if (mine == null || (!ignoring && Time.frameCount % 25 == 0)) { var l = new List<Collider>(); foreach (var c in rb.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) l.Add(c); mine = l.ToArray(); }   // (re-read when solid: EmuVR may add / swap colliders)   // (re-read: EmuVR may add / swap colliders on a held object)
            Component sock = null; Vector3 p = rb.worldCenterOfMass;
            foreach (var s in Overlays.OurSockets()) { var t = s.GetComponent<BoxCollider>(); if (t == null || !t.isTrigger) continue; var q = t.transform.InverseTransformPoint(p) - t.center; var h = t.size * 0.5f;
                if (Mathf.Abs(q.x) <= h.x && Mathf.Abs(q.y) <= h.y && Mathf.Abs(q.z) <= h.z) { sock = s; break; } }
            bool kin = rb.isKinematic, want = kin && sock != null && AbsLook.noPush > 0f;
            if (want && !ignoring) { con.Clear(); var root = Overlays.OwnerOf(sock); var crb = root.GetComponent<Rigidbody>();
                foreach (var c in root.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger && (crb == null || c.attachedRigidbody == crb)) con.Add(c);
                { var l = new List<Collider>(); foreach (var c in rb.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger) l.Add(c); mine = l.ToArray(); }
                Set(true); ignoring = true; if (logs++ < 6) MelonLogger.Msg("overlay no-push: console colliders ignored (" + con.Count + ") - held / put in, inside the put-in trigger"); }
            else if (want && ignoring) Set(true);
            if (want && ignoring && AbsLook.noPushDbg > 0f && dbgN < 120) {   // (debug: what the overlay overlaps while ignoring - any collider under the console, its rigidbody, and the console's speed)
                var root = Overlays.OwnerOf(sock); var crb = root.GetComponent<Rigidbody>(); Vector3 d_; float dist_;
                foreach (var b_ in root.GetComponentsInChildren<Collider>(true)) { if (b_.isTrigger) continue; foreach (var a_ in mine) if (a_ != null && Physics.ComputePenetration(a_, a_.transform.position, a_.transform.rotation, b_, b_.transform.position, b_.transform.rotation, out d_, out dist_) && dist_ > 0.0001f) {
                    dbgN++; MelonLogger.Msg("overlay no-push dbg: overlaps " + b_.name + "/" + (b_ is MeshCollider && ((MeshCollider) b_).sharedMesh != null ? ((MeshCollider) b_).sharedMesh.name : b_.GetType().Name) + " " + (dist_ * 1000f).ToString("F2") + " mm, its rb " + (b_.attachedRigidbody != null ? b_.attachedRigidbody.name : "none") + (b_.attachedRigidbody == crb ? " (console)" : " (OTHER)") + ", in the ignore list " + con.Contains(b_) + ", console speed " + (crb != null ? (crb.velocity.magnitude * 1000f).ToString("F3") : "-") + " mm/s"); } }
            }   // (every physics step: Unity drops an IgnoreCollision pair whenever either collider is disabled / enabled)
            else if (!want && ignoring) { Set(false); ignoring = false; if (logs++ < 6) MelonLogger.Msg("overlay no-push: collisions back (" + (kin ? "out of the trigger" : "let go") + ")"); }
            if (wasKin && !kin) { if (sock == null) foreach (var s in Overlays.OurSockets()) { sock = s; break; } if (sock != null && transform.root != Overlays.OwnerOf(sock).transform.root) Clear(sock); }   // (never an attached one - it sits under the console)   // (let go: an overlapping sheet out first)
            wasKin = kin;
        } catch (System.Exception e) { if (logs++ < 6) MelonLogger.Error("overlay no-push: " + e.Message); }
    }
    List<Collider> madeTrig = new List<Collider>();
    void OnDisable() { Set(false); ignoring = false; }   // (never leave the sheet a trigger)
    void Set(bool ig) {   // (the overlay's own solid colliders become triggers while it is held / put in inside the put-in trigger - a trigger
        //  pushes nothing; pair-wise IgnoreCollision left 0.2-0.4 mm (EmuVR re-enables colliders between steps). The hand still finds it (trigger events
        //  with its rigidbody), EmuVR's put-in matches the Media Socket trigger. Solid again when let go / out of the trigger)
        if (ig) { foreach (var a in mine) if (a != null && !a.isTrigger) { a.isTrigger = true; madeTrig.Add(a); } }
        else { foreach (var a in madeTrig) if (a != null) a.isTrigger = false; madeTrig.Clear(); }
    }
    bool Overlaps(Vector3 off, List<Collider> cs) { Vector3 d; float dist; foreach (var a in mine) { if (a == null) continue; foreach (var b in cs) if (b != null && Physics.ComputePenetration(a, a.transform.position + off, a.transform.rotation, b, b.transform.position, b.transform.rotation, out d, out dist) && dist > 0.0005f) return true; } return false; }
    void Clear(Component sock) {
        var root = Overlays.OwnerOf(sock); var crb = root.GetComponent<Rigidbody>(); var cs = new List<Collider>();
        foreach (var c in root.GetComponentsInChildren<Collider>(true)) if (!c.isTrigger && (crb == null || c.attachedRigidbody == crb)) cs.Add(c);
        Vector3 n = sock.transform.forward, off = Vector3.zero; int k = 0;
        while (k < 75 && Overlaps(off, cs)) { off += n * 0.002f; k++; }
        if (k > 0) { rb.position += off; transform.position += off; if (logs++ < 12) MelonLogger.Msg("overlay no-push: let go overlapping the console - moved " + (k * 2) + " mm straight out"); }
    }
}
}
