// VectrexStereo - MelonLoader mod entry point: 3D Imager stereo picture, power knob, volume, screen light, cable and overlay sheet.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// Vectrex_EMU's libretro core sends a 3D Imager game (3D Mine Storm, 3D Narrow Escape, 3D Crazy Coaster) as one frame
// with both eyes side by side: 1248 x 800, the left eye's 624 x 800 picture on the left, the right eye's on the right.
// EmuVR 1.0.13 renders each eye on its own (multi-pass stereo); while a 3D Imager game runs the screen gets this mod's shader,
// which shows each eye its half of the frame (see EyeHalf). Desktop mode (one view) shows the left eye. Screens with any other
// picture are left as EmuVR made them. The Vectrex folder's emuvr_core.txt sets aspect_ratio = "0.78" (624 / 800), so
// each eye's half fills a Vectrex screen in its own shape.
using System; using System.Collections; using System.Collections.Generic; using System.Reflection;
using System.Runtime.InteropServices; using MelonLoader; using UnityEngine;
[assembly: MelonInfo(typeof(VectrexStereo.Mod), "VectrexStereo", "0.41.5", "Vectrex_EMU")]
[assembly: MelonGame(null, null)]
namespace VectrexStereo {
public class Mod : MelonMod {
    const int SBS_W = 1248, SBS_H = 800;              // the core's side-by-side frame; its aspect ratio identifies it
                                                      //  (RetroArch may send it scaled, e.g. 2496 x 1600)
    static readonly string[] MAPS = { "_EmissionMap", "_EmissionMap_Point" };
    Type scType; FieldInfo fMat, fTex, fScreens; float next; static bool pairWait;   /* a 3D picture waits for its eye layer: scan the next frame */
    static bool PairAsp(MonoBehaviour sc, float asp) { return Mathf.Abs(asp - (float) SBS_W / SBS_H) < 0.004f || (Sheet.IsCad(sc.transform) ? Mathf.Abs(asp - 2f * GlassCutCad.W / GlassCutCad.H) < 0.01f : Mathf.Abs(asp - 1122f / 729f) < 0.004f); }   // the core's eye pair, by its shape
    // The core's eye pair on a screen whose eye layer is not on yet: EmuVR's own material would show the raw pair - its right half blue at the
    // 3D Imager's BIOS boot - to both eyes until the next scan attached the eye layer (up to 0.5 s). It is held dark until then.
    bool EyeLayerMissing(MonoBehaviour sc) {
        if (fTex == null || fScreens == null) return false; var tex = fTex.GetValue(sc) as Texture; if (tex == null || tex.height <= 0 || !PairAsp(sc, (float) tex.width / tex.height)) return false;
        var screens = fScreens.GetValue(sc) as IList; if (screens == null) return false;
        foreach (var s in screens) { var go = s as GameObject; if (go != null && go.GetComponent<EyeHalf>() == null) return true; } return false;
    }
    static readonly Dictionary<int, int> heldDark = new Dictionary<int, int>(); static int heldLogs;
    public override void OnInitializeMelon() {
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) {
            if (a.GetName().Name != "Assembly-CSharp") continue;
            scType = a.GetType("ScreenController");
        }
        if (scType == null) { LoggerInstance.Error("ScreenController not found: EmuVR changed"); return; }
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        fMat = scType.GetField("screenMaterial", F); fTex = scType.GetField("Texture", F); fScreens = scType.GetField("screens", F); fTexS = fTex; fMatS = fMat;
        fRecvS = scType.GetField("receivingTexture", F); fNoiseS = scType.GetField("isNoiseTexture", F); fTexS2 = fTex;
        MelonLogger.Msg("screen light: receivingTexture " + (fRecvS != null) + ", isNoiseTexture " + (fNoiseS != null));
        LoggerInstance.Msg("ScreenController fields: material " + (fMat != null) + ", texture " + (fTex != null) + ", screens " + (fScreens != null));
        // Overlay sheet: RetroArch (started by EmuVR, so it inherits this environment) finds the file's path in VECTREX_SHEET
        // and writes the game's overlay into it instead of painting the overlay into the picture.
        try {
            sheetFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "vectrex_emu_sheet.txt");
            System.IO.File.WriteAllText(sheetFile, ""); Chan.Shared.sheet = sheetFile;
            SetEnvironmentVariable("VECTREX_SHEET", sheetFile); Environment.SetEnvironmentVariable("VECTREX_SHEET", sheetFile);
            LoggerInstance.Msg("overlay sheet: VECTREX_SHEET = " + sheetFile);
        } catch (Exception e) { LoggerInstance.Error("overlay sheet: " + e.Message); sheetFile = null; }
        PatchPower();
        // Overlays as objects (VectrexOverlays.cs): the core reads VECTREX_OVERLAY for an overlay inserted by hand.
        Overlays.Init(HarmonyInstance);
        Hold.Init(HarmonyInstance);   // smooths the console's motion while it is held
        Bay.Init(HarmonyInstance); AutoPlug.Init(HarmonyInstance); LabelLoading.Init(HarmonyInstance); OverlayRefresh.Init(HarmonyInstance); SystemsOnly.Init(HarmonyInstance); NoVolBar.Init(HarmonyInstance); CableRoute.Init(HarmonyInstance);   // Bay: the controller snaps into the console's bay; AutoPlug: a CAD console from the UGC list comes with its controller stored and plugged into port 1; SystemsOnly: Vectrex-only Systems tab (only with UserData/VectrexStereo/vectrex_only.txt); NoVolBar: no volume bar on the CAD Vectrex; CableRoute: the controller cable along the shortest route that misses every body
        if (Overlays.ovlFile != null) { SetEnvironmentVariable("VECTREX_OVERLAY", Overlays.ovlFile); Environment.SetEnvironmentVariable("VECTREX_OVERLAY", Overlays.ovlFile); }
        if (Overlays.cartFile != null) { SetEnvironmentVariable("VECTREX_CART", Overlays.cartFile); Environment.SetEnvironmentVariable("VECTREX_CART", Overlays.cartFile); }
    }
    // For the overlays' light: which screen belongs to which ScreenController (and so which picture), and whether the
    // picture's rows / columns run opposite to the sheet's mm axes.
    public static readonly Dictionary<int, MonoBehaviour> screenOwner = new Dictionary<int, MonoBehaviour>();
    public static FieldInfo fTexS;
    public const bool PIC_FLIP_X = false, PIC_FLIP_Y = false;
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool SetEnvironmentVariable(string name, string value);
    // ---- Switching off: Vectrex_EMU draws the tube's switch-off zap / collapse, but EmuVR stops the game as soon as the console
    // is switched off, so the core could not show it. GameSystemState.InternalPower(false) on the mod's console is held back
    // OFF_HOLD s: first the core is told through VECTREX_POWER ("<number> <1 / 0>", read by the core every few refreshes), it
    // draws the zap and lets the afterglow fade, then EmuVR switches off as before.
    const float OFF_HOLD = 0.8f;
    static string powerFile; static int powerSeq = 1; static bool powerPass, offPending; static float lastToggle = -10f;
    static MethodInfo mInternalPower, mGsPower; static FieldInfo fGsOn, fGsSystem, fGsRa, fRaRunning;
    static void WritePower(MonoBehaviour gs, bool on) {   // each console has its own power file
        var cf = Chan.For(gs != null ? gs.transform : null); if (cf == null || cf.power == null) return;
        try { cf.powerSeq++; System.IO.File.WriteAllText(cf.power, cf.powerSeq + " " + (on ? 1 : 0)); } catch { }
    }
    static object Get(FieldInfo f, object o) { try { return f != null && o != null ? f.GetValue(o) : null; } catch { return null; } }
    static bool Ours(MonoBehaviour b) { return b != null && Sheet.IsConsole(b.gameObject); }
    // Is the game running? EmuVR's own isOn follows its animator, which can report off while RetroArch still runs.
    static bool RaRunning(MonoBehaviour gs) { var sys = Get(fGsSystem, gs); var ra = Get(fGsRa, sys); var r = Get(fRaRunning, ra); return r is bool && (bool) r; }
    // Power knob: the press (TogglePower) decides by what really runs - a running game means switch off (the zap, then EmuVR
    // stops it), otherwise switch on. A second trigger within a second of the last (a finger entering the box twice) and
    // presses while the switch-off runs are ignored.
    static bool TogglePrefix(MonoBehaviour __instance, ref bool __result) {
        if (!Ours(__instance)) return true;
        bool isOn = (bool) (Get(fGsOn, __instance) ?? false), ra = RaRunning(__instance);
        float now = Time.unscaledTime;
        MelonLogger.Msg("power knob: pressed (EmuVR isOn " + isOn + ", RetroArch running " + ra + (offPending ? ", switching off now" : "") + ", " + (now - lastToggle).ToString("F2") + " s since the last)");
        if (offPending || now - lastToggle < 1.0f) { MelonLogger.Msg("power knob: ignored (too soon)"); __result = true; return false; }
        lastToggle = now;
        if (isOn || ra) {
            WritePower(__instance, false); offPending = true;
            MelonCoroutines.Start(PowerOffLater(__instance, isOn));
            __result = true; return false;
        }
        MelonLogger.Msg("power knob: switching on");
        Overlays.EnsureGame(Get(fGsSystem, __instance) as Component);   // no cartridge: the built-in Mine Storm
        return true;   // EmuVR's own path: Power(true) starts the game and the core warms the tube up
    }
    // Knob routing: EmuVR sends the knob's press to the console's components in turn and the first that knows the action
    // takes it. ScreenController also answers TogglePower (it switches the TV picture off / on) and comes before
    // GameSystemState on this console, so the power would never see a press. On the mod's console ScreenController lets
    // TogglePower pass on to GameSystemState.
    static bool ourReset;
    static void ResetLogPrefix(MonoBehaviour __instance) {
        if (!Ours(__instance)) return;
        bool ra = RaRunning(__instance), sent = ra && Overlays.SendReset(__instance); ourReset = sent;
        MelonLogger.Msg("reset knob: pressed - RetroArch running " + ra + (sent ? ", sent to the core (RAM kept: BIOS -> the game's title)" : ""));
    }
    static bool SendResetPrefix() { if (!ourReset) return true; ourReset = false; return false; }   // the mod already sent this reset to the core itself
    static FieldInfo fMsgAction;
    static bool ScreenGesturePrefix(MonoBehaviour __instance, object __0) {
        if (!Ours(__instance) || __0 == null) return true;
        if (fMsgAction == null) fMsgAction = __0.GetType().GetField("actionType", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        var a = fMsgAction != null ? fMsgAction.GetValue(__0) : null;
        if (a == null || Convert.ToInt32(a) != 2) return true;
        MelonLogger.Msg("power knob: press passed on to the power (not the TV switch)");
        return false;
    }
    // Controller cable, for cables with an end at the mod's console or controller. EmuVR lays a new cable out with its first
    // and last 4 cm pointing at the other end, so at the console it would leave the plug sideways towards the controller
    // instead of hanging; CablePointPrefix moves those two points. CableResetPrefix scales Cable.length (how far the cable
    // can stretch) by CABLE_LEN_K.
    const float CABLE_LEN_K = 1f;   // 1 = EmuVR's own maximum; the rest length is kept to the distance instead (see CableTick)
    static FieldInfo fCabStart, fCabEnd, fCabRope, fCabLen; static readonly HashSet<int> cabShort = new HashSet<int>();
    static bool OursT(Transform t) { for (; t != null; t = t.parent) if (t.name.Contains(Sheet.CONSOLE) || t.name.Contains(Sheet.CAD) || t.name.Contains("Vectrex_Controller_Hugo")) return true; return false; }
    static bool OurCable(object cab) {
        var a = Get(fCabStart, cab) as Transform; var b = Get(fCabEnd, cab) as Transform;
        return OursT(a) || OursT(b);
    }
    static void CableResetPrefix(MonoBehaviour __instance) {
        try {
            if (CableRoute.Wants(__instance)) Bay.SeatNow();   // put the ports on their corrected seat before ResetCable reads the plug positions
            if (fCabLen == null || !OurCable(__instance)) return;
            if (!cabList.Contains(__instance)) cabList.Add(__instance);
            if (cabShort.Contains(__instance.GetInstanceID())) return;
            float L = Convert.ToSingle(fCabLen.GetValue(__instance)); fCabLen.SetValue(__instance, L * CABLE_LEN_K); cabShort.Add(__instance.GetInstanceID());
            MelonLogger.Msg("cable: ours, length " + L.ToString("F2") + " -> " + (L * CABLE_LEN_K).ToString("F2") + " m");
        } catch (Exception e) { MelonLogger.Error("cable length: " + e.Message); }
    }
    static void CablePointPrefix(MonoBehaviour __instance, ref Vector3 __0) {
        try {
            if (!OurCable(__instance)) return;
            var a = Get(fCabStart, __instance) as Transform; var b = Get(fCabEnd, __instance) as Transform; var rope = Get(fCabRope, __instance) as Component;
            if (a == null || b == null || rope == null) return;
            var rt = rope.transform; Vector3 ls = rt.InverseTransformPoint(a.position), le = rt.InverseTransformPoint(b.position);
            // EmuVR makes the rope exactly as long as this first path, so it drops from each plug by ~20 % of the
            // distance, which gives the cable its slack from the start.
            float drop = Mathf.Clamp(Vector3.Distance(a.position, b.position) * 0.2f, 0.04f, 0.15f);
            Vector3 dir = (le - ls).normalized * 0.04f, down = rt.InverseTransformDirection(Vector3.down).normalized * drop;
            // Start where the cord leaves the plug: the rope's pinned first 1.5 cm runs along the plug's forward axis, inside it.
            if (CableRoute.Wants(__instance)) { if ((__0 - (ls + dir)).sqrMagnitude < 1e-8f) __0 = ls + rt.InverseTransformDirection(a.forward) * (CableRoute.StubD(a, __instance) * 0.66f); else if ((__0 - (le - dir)).sqrMagnitude < 1e-8f) __0 = le + rt.InverseTransformDirection(b.forward) * (CableRoute.StubD(b, __instance) * 0.66f); return; }   // a routed cable leaves each plug along its cord with no drop; the route starts 2 cm out
            if ((__0 - (ls + dir)).sqrMagnitude < 1e-8f) __0 = ls + rt.InverseTransformDirection(a.forward) * 0.015f + down;
            else if ((__0 - (le - dir)).sqrMagnitude < 1e-8f) __0 = le + rt.InverseTransformDirection(b.forward) * 0.015f + down;
        } catch { }
    }
    // Cable length: the real controller cord is a short coiled one. EmuVR only shortens a cable when it is made and lets it
    // out when pulled, never back in. The mod's cables are kept just longer than the straight line between their two plugs
    // (x CABLE_SLACK_K + CABLE_SLACK_M), every 0.1 s: drawn in as the controller comes close and let out as it goes away,
    // as a coiled cord does.
    const float CABLE_SLACK_K = 1.08f, CABLE_SLACK_M = 0.03f;
    static readonly List<MonoBehaviour> cabList = new List<MonoBehaviour>(); static readonly HashSet<int> cabLimp = new HashSet<int>(); static float cabNext, cabSay; static bool cabLogged; static readonly HashSet<string> cabErrs = new HashSet<string>();
    static FieldInfo fCabCursor; static PropertyInfo pRestLen; static MethodInfo mChangeLen;
    static void CableTick() {
        if (Time.unscaledTime < cabNext || cabList.Count == 0) return; cabNext = Time.unscaledTime + 0.1f;
        cabList.RemoveAll(c => c == null);
        foreach (var cab in cabList) {
            try {
                var a = Get(fCabStart, cab) as Transform; var b = Get(fCabEnd, cab) as Transform; var rope = Get(fCabRope, cab) as Component;
                if (a == null || b == null || rope == null) continue;
                if (fCabCursor == null) fCabCursor = cab.GetType().GetField("cursor", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var cur = Get(fCabCursor, cab); if (cur == null) continue;
                if (pRestLen == null) pRestLen = rope.GetType().GetProperty("RestLength", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (mChangeLen == null) mChangeLen = cur.GetType().GetMethod("ChangeLength", new[] { typeof(float) });
                if (pRestLen == null || mChangeLen == null) { if (!cabLogged) { cabLogged = true; MelonLogger.Error("cable: RestLength / ChangeLength not found"); } continue; }
                { var pis = rope.GetType().GetProperty("InSolver"); if (pis != null && !(bool) pis.GetValue(rope, null)) continue; }   // (not set up yet)
                float rest = Convert.ToSingle(pRestLen.GetValue(rope, null)); if (rest <= 0) continue;
                // The rope's bending stiffness carries the plug's direction on (straight out of the plug, then a stiff part);
                // with the bend constraints disabled the cable hangs from where it leaves the plug.
                if (AbsLook.cableBend <= 0f && !cabLimp.Contains(cab.GetInstanceID())) {   // look.txt cablebend > 0 keeps the bend constraints on at that stiffness (Bay.Cables); cablebend 0 disables them here
                    var pb = rope.GetType().GetProperty("BendingConstraints"); var bc = pb != null ? pb.GetValue(rope, null) : null;
                    var pin = bc != null ? bc.GetType().GetProperty("InSolver") : null;
                    if (bc != null && pin != null && (bool) pin.GetValue(bc, null)) {
                        bc.GetType().GetMethod("Disable").Invoke(bc, null); cabLimp.Add(cab.GetInstanceID());
                        MelonLogger.Msg("cable: bending stiffness off (hangs from the plug)");
                    }
                }
                else if (AbsLook.cableBend > 0f && cabLimp.Contains(cab.GetInstanceID())) {
                    var pb = rope.GetType().GetProperty("BendingConstraints"); var bc = pb != null ? pb.GetValue(rope, null) : null; var me = bc != null ? bc.GetType().GetMethod("Enable") : null;
                    if (me != null) { me.Invoke(bc, null); cabLimp.Remove(cab.GetInstanceID()); MelonLogger.Msg("cable: bending stiffness on (look.txt cablebend " + AbsLook.cableBend.ToString("0.##") + ")"); }
                }
                float target = CableRoute.Target(cab, a, b, Vector3.Distance(a.position, b.position) * CABLE_SLACK_K + CABLE_SLACK_M);   // stored controller: taut along the route that misses every body; taken out: this rule, never shorter than that route
                float step = Mathf.Clamp(target - rest, -0.04f, 0.25f);   // (in gently, out at once)
                if (Mathf.Abs(step) < 0.005f) continue;
                mChangeLen.Invoke(cur, new object[] { rest + step });
                if (Time.unscaledTime > cabSay) { cabSay = Time.unscaledTime + 5f; MelonLogger.Msg("cable: kept to the distance - rest " + rest.ToString("F2") + " m -> " + Convert.ToSingle(pRestLen.GetValue(rope, null)).ToString("F2") + ", target " + target.ToString("F2") + " m"); }
            } catch (Exception e) { var ie = e.InnerException ?? e; string k = ie.GetType().Name + ie.Message;
                if (!cabErrs.Contains(k)) { cabErrs.Add(k); MelonLogger.Error("cable tick: " + ie); } }
        }
    }
    static void OpenConsolePrefix(object __instance) {
        try {
            Transform t = null; var comp = __instance as Component; if (comp != null) t = comp.transform;
            if (t == null && fGsRa != null) foreach (var o in UnityEngine.Object.FindObjectsOfType(fGsRa.DeclaringType)) if (fGsRa.GetValue(o) == __instance) { t = ((Component) o).transform; break; }
            if (t == null || Sheet.ConsoleRoot(t) == null) return;                       // not one of the mod's consoles: nothing set
            string kind = Sheet.IsCad(t) ? "cad" : "classic";
            SetEnvironmentVariable("VECTREX_CONSOLE", kind); Environment.SetEnvironmentVariable("VECTREX_CONSOLE", kind);
            MelonLogger.Msg("console: VECTREX_CONSOLE = " + kind + " for " + Sheet.ConsoleRoot(t).name + " (RetroArch starting)");
            var cf = Chan.For(t);   // the console's own channel files
            if (cf != null) foreach (var kv in new[] { new[] { "VECTREX_SHEET", cf.sheet }, new[] { "VECTREX_OVERLAY", cf.ovl }, new[] { "VECTREX_CART", cf.cart }, new[] { "VECTREX_POWER", cf.power } })
                if (kv[1] != null) { SetEnvironmentVariable(kv[0], kv[1]); Environment.SetEnvironmentVariable(kv[0], kv[1]); }
            if (cf != null && cf != Chan.Shared) MelonLogger.Msg("console: its channel " + System.IO.Path.GetFileName(cf.sheet) + " / _overlay / _cart / _power");
        } catch (Exception e) { MelonLogger.Msg("console: " + e.Message); }
    }
    static bool PowerPrefix(MonoBehaviour __instance, bool on) {
        if (!Ours(__instance)) return true;
        MelonLogger.Msg("power: InternalPower(" + on + ") isOn " + Get(fGsOn, __instance) + (powerPass ? " (after the zap)" : ""));
        if (powerPass) return true;
        if (on) { WritePower(__instance, true); return true; }
        bool isOn = (bool) (Get(fGsOn, __instance) ?? false);
        if (!isOn || offPending) return true;          // EmuVR's own switch-off (e.g. RetroArch lost): no hold
        return true;
    }
    // Power control from the mod, e.g. switching the console on again after its game changed (a cartridge in / out while on).
    public static void SwitchOff(Component gameSystem) {
        try {
            if (gameSystem == null || mInternalPower == null) return;
            var st = gameSystem.GetComponent(mInternalPower.DeclaringType); if (st == null) return;
            powerPass = true; mInternalPower.Invoke(st, new object[] { false }); powerPass = false; MelonLogger.Msg("power: switched off (the self-test's end)");
        } catch (Exception e) { powerPass = false; MelonLogger.Error("switch off: " + (e.InnerException ?? e).Message); }
    }
    public static void SwitchOn(Component gameSystem) {
        try {
            if (gameSystem == null || mInternalPower == null) return;
            Overlays.EnsureGame(gameSystem);
            Type gss = mInternalPower.DeclaringType; var st = gameSystem.GetComponent(gss);
            if (st == null) return;
            if ((bool) (Get(fGsOn, st as MonoBehaviour) ?? false) && RaRunning(st as MonoBehaviour)) return;
            mInternalPower.Invoke(st, new object[] { true }); MelonLogger.Msg("power: on again with the new game");
        } catch (Exception e) { MelonLogger.Error("switch on: " + (e.InnerException ?? e).Message); }
    }
    static IEnumerator PowerOffLater(MonoBehaviour gs, bool viaState) {
        float until = Time.unscaledTime + OFF_HOLD;
        while (Time.unscaledTime < until) yield return null;
        try {
            if (gs == null) yield break;
            bool isOn = (bool) (Get(fGsOn, gs) ?? false);
            powerPass = true;
            if (isOn) { mInternalPower.Invoke(gs, new object[] { false }); MelonLogger.Msg("power: switched off (EmuVR's switch-off)"); }
            else { var sys = Get(fGsSystem, gs); if (sys != null && mGsPower != null) mGsPower.Invoke(sys, new object[] { false }); MelonLogger.Msg("power: switched off (game stopped; EmuVR had it as off)"); }
        } catch (Exception e) { MelonLogger.Error("power off: " + e); }
        finally { powerPass = false; offPending = false; }
    }
    void PatchPower() {
        try {
            powerFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "vectrex_emu_power.txt");
            System.IO.File.WriteAllText(powerFile, powerSeq + " 1"); Chan.Shared.power = powerFile;
            SetEnvironmentVariable("VECTREX_POWER", powerFile); Environment.SetEnvironmentVariable("VECTREX_POWER", powerFile);
            Type gss = null;
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") gss = a.GetType("GameSystemState");
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            mInternalPower = gss != null ? gss.GetMethod("InternalPower", F, null, new[] { typeof(bool) }, null) : null;
            fGsOn = gss != null ? gss.GetField("isOn", F) : null;
            fGsSystem = gss != null ? gss.GetField("gameSystem", F) : null;
            var gsys = fGsSystem != null ? fGsSystem.FieldType : null;
            fGsRa = gsys != null ? gsys.GetField("retroarch", F) : null;
            fRaRunning = fGsRa != null ? fGsRa.FieldType.GetField("isRunning", F) : null;
            mGsPower = gsys != null ? gsys.GetMethod("Power", F, null, new[] { typeof(bool) }, null) : null;
            var mToggle = gss != null ? gss.GetMethod("TogglePower", F) : null;
            LoggerInstance.Msg("power: members gameSystem " + (fGsSystem != null) + ", retroarch " + (fGsRa != null) + ", isRunning " + (fRaRunning != null) + ", GameSystem.Power " + (mGsPower != null) + ", TogglePower " + (mToggle != null));
            var mResetSys = gss != null ? gss.GetMethod("ResetSystem", F) : null;
            if (mResetSys != null) HarmonyInstance.Patch(mResetSys, prefix: new HarmonyLib.HarmonyMethod(typeof(Mod).GetMethod("ResetLogPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
            Type tRa = null; foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()) if (asm.GetName().Name == "Assembly-CSharp") tRa = asm.GetType("Retroarch");
            var mSendReset = tRa != null ? tRa.GetMethod("SendReset", F) : null;
            if (mSendReset != null) HarmonyInstance.Patch(mSendReset, prefix: new HarmonyLib.HarmonyMethod(typeof(Mod).GetMethod("SendResetPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
            LoggerInstance.Msg("reset: Retroarch.SendReset " + (mSendReset != null));
            LoggerInstance.Msg("reset: GameSystemState.ResetSystem " + (mResetSys != null));
            var mRestore = scType != null ? scType.GetMethod("RestoreLight", F, null, Type.EmptyTypes, null) : null;
            if (mRestore != null) HarmonyInstance.Patch(mRestore, postfix: new HarmonyLib.HarmonyMethod(typeof(Mod).GetMethod("RestoreLightPostfix", BindingFlags.Static | BindingFlags.NonPublic)));
            LoggerInstance.Msg("screen light: RestoreLight " + (mRestore != null));
            var mScrGesture = scType != null ? scType.GetMethod("OnGestureMessage", F) : null;
            LoggerInstance.Msg("power: ScreenController.OnGestureMessage " + (mScrGesture != null));
            if (mScrGesture != null) HarmonyInstance.Patch(mScrGesture, prefix: new HarmonyLib.HarmonyMethod(typeof(Mod).GetMethod("ScreenGesturePrefix", BindingFlags.Static | BindingFlags.NonPublic)));
            {   // the controller cable
                Type cab = null; foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()) if (asm.GetName().Name == "Assembly-CSharp") cab = asm.GetType("Cable");
                fCabStart = cab != null ? cab.GetField("startPoint", F) : null; fCabEnd = cab != null ? cab.GetField("endPoint", F) : null;
                fCabRope = cab != null ? cab.GetField("rope", F) : null; fCabLen = cab != null ? cab.GetField("length", F) : null;
                var mReset = cab != null ? cab.GetMethod("ResetCable", F) : null; var mPoint = cab != null ? cab.GetMethod("AddControlPoint", F) : null;
                LoggerInstance.Msg("cable: members start " + (fCabStart != null) + ", end " + (fCabEnd != null) + ", rope " + (fCabRope != null) + ", length " + (fCabLen != null) + ", ResetCable " + (mReset != null) + ", AddControlPoint " + (mPoint != null ? mPoint.GetParameters().Length + " par" : "no"));
                if (mReset != null) HarmonyInstance.Patch(mReset, prefix: new HarmonyLib.HarmonyMethod(typeof(Mod).GetMethod("CableResetPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
                if (mPoint != null && mPoint.GetParameters().Length == 1 && mPoint.GetParameters()[0].ParameterType == typeof(Vector3))
                    HarmonyInstance.Patch(mPoint, prefix: new HarmonyLib.HarmonyMethod(typeof(Mod).GetMethod("CablePointPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
            }
            if (mToggle != null) HarmonyInstance.Patch(mToggle, prefix: new HarmonyLib.HarmonyMethod(typeof(Mod).GetMethod("TogglePrefix", BindingFlags.Static | BindingFlags.NonPublic)));
            if (mInternalPower == null || fGsOn == null) { LoggerInstance.Error("power: GameSystemState.InternalPower / isOn not found - EmuVR changed; switch-off effect off"); return; }
            HarmonyInstance.Patch(mInternalPower, prefix: new HarmonyLib.HarmonyMethod(typeof(Mod).GetMethod("PowerPrefix", BindingFlags.Static | BindingFlags.NonPublic)));
            { var mOpen = fGsRa != null ? fGsRa.FieldType.GetMethod("OpenInternal", F, null, new[] { typeof(bool) }, null) : null;   // which console starts RetroArch (sets its channel files)
              if (mOpen != null) { HarmonyInstance.Patch(mOpen, prefix: new HarmonyLib.HarmonyMethod(typeof(Mod).GetMethod("OpenConsolePrefix", BindingFlags.Static | BindingFlags.NonPublic))); Chan.Hooked = true; }
              LoggerInstance.Msg("console: Retroarch.OpenInternal " + (mOpen != null ? "hooked" : "not found - the core falls back to its option")); }
            LoggerInstance.Msg("power: VECTREX_POWER = " + powerFile + ", switch-off held " + OFF_HOLD + " s for the core's zap");
        } catch (Exception e) { LoggerInstance.Error("power: " + e.Message); }
    }
    string sheetFile;
    // ---- Self-test (test aid: runs only when UserData\VectrexStereo_test.txt exists): a side-by-side test picture on the
    // first screen, photographed by the mod's own camera (one view = the left eye: the red half only), then EmuVR quits.
    float t0 = -1; int stage; Texture2D testTex; Camera testCam; GameObject testScreen;
    bool SelfTest() {
        if (!System.IO.File.Exists("UserData/VectrexStereo_test.txt")) return false;
        if (t0 < 0) t0 = Time.unscaledTime;
        float t = Time.unscaledTime - t0;
        if (stage == 0 && t > 20) {
            stage = 1;
            testTex = new Texture2D(SBS_W, SBS_H, TextureFormat.RGBA32, false);
            var px = new Color32[SBS_W * SBS_H];
            for (int y = 0; y < SBS_H; y++) for (int x = 0; x < SBS_W; x++) {
                bool left = x < SBS_W / 2; int ex = x % (SBS_W / 2);
                bool box = ex > 150 && ex < 474 && (y > 300 && y < 320 || y > 480 && y < 500) || (ex > 150 && ex < 170 || ex > 454 && ex < 474) && y > 300 && y < 500;
                px[y * SBS_W + x] = box ? new Color32(255, 255, 255, 255) : left ? new Color32(220, 30, 30, 255) : new Color32(30, 60, 220, 255);
            }
            testTex.SetPixels32(px); testTex.Apply();
            foreach (var o in UnityEngine.Object.FindObjectsOfType(scType)) {
                var sc = o as MonoBehaviour; var screens = fScreens.GetValue(sc) as IList; var mat = fMat.GetValue(sc) as Material;
                if (screens == null || screens.Count == 0 || mat == null) continue;
                testScreen = screens[0] as GameObject; if (testScreen == null) continue;
                const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                var fOn = scType.GetField("tvOn", F);
                var mTog = scType.GetMethod("TVToggle", F, null, Type.EmptyTypes, null);
                LoggerInstance.Msg("tvOn before: " + (fOn != null ? fOn.GetValue(sc) : "?") + ", TVToggle " + (mTog != null));
                if (fOn != null && !(bool) fOn.GetValue(sc) && mTog != null) try { mTog.Invoke(sc, null); } catch (Exception e) { LoggerInstance.Msg("toggle: " + e.InnerException); }
                var fRx = scType.GetField("receivingTexture", F); if (fRx != null) fRx.SetValue(sc, true);
                var rcv = scType.GetField("screenReceiver", F) != null ? scType.GetField("screenReceiver", F).GetValue(sc) : null;
                var pTex = rcv != null ? rcv.GetType().GetProperty("Texture", F) : null;
                if (pTex != null) pTex.SetValue(rcv, testTex, null); else fTex.SetValue(sc, testTex);
                var mStart = scType.GetMethod("OnTextureShareStart", F); if (mStart != null) try { mStart.Invoke(sc, null); } catch (Exception e) { LoggerInstance.Msg("start: " + e.InnerException); }
                fTex.SetValue(sc, testTex);
                var mCh = scType.GetMethod("OnTextureShareChange", F); if (mCh != null) try { mCh.Invoke(sc, null); } catch (Exception e) { LoggerInstance.Msg("change: " + e.InnerException); }
                LoggerInstance.Msg("receiver " + (rcv != null) + ", texture property " + (pTex != null) + ", tvOn " + (fOn != null));
                LoggerInstance.Msg("test picture on " + sc.gameObject.name + " / " + testScreen.name);
                break;
            }
        }
        if (stage == 1 && t > 30 && testScreen != null) {
            stage = 2;
            var r = testScreen.GetComponent<Renderer>(); var b = r.bounds;
            var go = new GameObject("VectrexStereoTestCam"); testCam = go.AddComponent<Camera>();
            var rt = new RenderTexture(600, 600, 24); testCam.targetTexture = rt; testCam.stereoTargetEye = StereoTargetEyeMask.None;
            testCam.nearClipPlane = 0.02f;
            float d = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) * 1.3f + 0.15f;
            Vector3[] dirs = { testScreen.transform.forward, -testScreen.transform.forward, testScreen.transform.up, -testScreen.transform.up, testScreen.transform.right, -testScreen.transform.right };
            for (int k = 0; k < dirs.Length; k++) {
                go.transform.position = b.center + dirs[k] * d; go.transform.LookAt(b.center);
                testCam.Render();
                var tex = new Texture2D(600, 600, TextureFormat.RGB24, false); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 600, 600), 0, 0); RenderTexture.active = null;
                System.IO.File.WriteAllBytes("UserData/VectrexStereo_test" + k + ".png", ImageConversion.EncodeToPNG(tex));
            }
            LoggerInstance.Msg("test photos saved, screen bounds " + b.size);
            var eye = testScreen.GetComponent<EyeHalf>(); LoggerInstance.Msg("EyeHalf on the screen: " + (eye != null));
        }
        if (stage == 2 && t > 33) Application.Quit();
        return true;
    }
    Dictionary<int, string> seen = new Dictionary<int, string>();
    // Power-on volume: the Vectrex starts at a fixed volume each time it is switched on. EmuVR keeps a volume per screen
    // (ScreenController.volume, a network SyncVar, set through its property so the sound follows); the console's screens
    // are watched every frame, so the first moment is not loud.
    const float VOLUME_ON = 0.70f;   // EmuVR's volume runs 0..2 and is shown as % of 2: 0.70 = 35 %
    List<MonoBehaviour> ours = new List<MonoBehaviour>(); Dictionary<int, bool> wasOn = new Dictionary<int, bool>();
    FieldInfo fOn, fVol, fMaxVol; PropertyInfo pNetVol; MethodInfo mVolChanged; bool volLogged;
    void PowerVolume() {
        if (fOn == null) {
            const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            fOn = scType.GetField("tvOn", F); fVol = scType.GetField("volume", F); fMaxVol = scType.GetField("soundMaxVolume", F);
            pNetVol = scType.GetProperty("Networkvolume", F); mVolChanged = scType.GetMethod("OnVolumeChanged", F);
            if (fOn == null || fVol == null) { LoggerInstance.Error("volume: ScreenController.tvOn / volume not found"); fOn = null; return; }
        }
        foreach (var sc in ours) {
            if (sc == null) continue;
            bool on = (bool) fOn.GetValue(sc); bool was; wasOn.TryGetValue(sc.GetInstanceID(), out was); wasOn[sc.GetInstanceID()] = on;
            if (!on || was) continue;
            float before = Convert.ToSingle(fVol.GetValue(sc));
            float max = fMaxVol != null ? Convert.ToSingle(fMaxVol.GetValue(sc)) : 1f;
            float v = VOLUME_ON;                                                      // (EmuVR's scale: 0..2)
            try { if (pNetVol != null) pNetVol.SetValue(sc, v, null); else fVol.SetValue(sc, v); } catch (Exception e) { LoggerInstance.Msg("volume: " + e.Message); fVol.SetValue(sc, v); }
            try { if (mVolChanged != null && mVolChanged.GetParameters().Length == 1) mVolChanged.Invoke(sc, new object[] { v }); } catch { }
            if (!volLogged) { volLogged = true; LoggerInstance.Msg("volume: switched on, " + before + " -> " + fVol.GetValue(sc) + " (soundMaxVolume " + max + ")"); }
        }
    }
    // Screen light: the screen's own light (EmuVR's _EmissionColor, set at the TV's switch-on and then left alone) x SCREEN_GAIN,
    // on the mod's console only. In the headset the 1122 px picture covers ~230 px, so a thin white line is averaged with the
    // black around it: more light on the screen is what brightens it (the core's own picture is already white in the lines'
    // middle). The 3D shader's _Gain follows the same level (EyeHalf).
    public const float SCREEN_GAIN = 1.0f;   // 1.0 = stock: EmuVR's own screen light
    static readonly Dictionary<int, Color> emSet = new Dictionary<int, Color>(), emOrig = new Dictionary<int, Color>(); float emLoggedGain = -1;
    // EmuVR's reflection probes switch every screen's light off and on around their own render (ReflectionProbeManager ->
    // ScreenController.Disable/RestoreLight), and "on" is EmuVR's own 1x, set after the mod's LateUpdate right before the
    // frame: once the room's lights changed (the probes re-render) the screen would stay at 1x. So the gain is applied again
    // straight after each restore.
    static void RestoreLightPostfix(MonoBehaviour __instance) {
        try {
            if (!Ours(__instance) || fMatS == null) return;
            var mat = fMatS.GetValue(__instance) as Material; if (mat == null || !mat.HasProperty("_EmissionColor")) return;
            var c = mat.GetColor("_EmissionColor"); int id = mat.GetInstanceID();
            emOrig[id] = c; var n = Live(__instance) ? c * Gain() : Color.black; n.a = c.a; mat.SetColor("_EmissionColor", n); emSet[id] = n;
            if (restoreLogs++ < 3) MelonLogger.Msg("screen light: EmuVR switched it on again (reflections) - x" + Overlays.Look.light + " again");
        } catch { }
    }
    static readonly Dictionary<int, bool> liveWas = new Dictionary<int, bool>(); static int liveLogs;
    static int restoreLogs; static FieldInfo fMatS, fRecvS, fNoiseS, fTexS2;
    // Screen light gain: fixed at 1.0.
    static float Gain() { return 1.0f; }   // EmuVR's own screen light, never above it (no extra bloom); the core sets the level
    public static float CurrentGain = 2.4f;
    // Glass edge band: a slightly blurred 3 mm dark border along the glass's edge. The tube face's grey goes through a mask on
    // its albedo (the screen's UV 0..1 = the glass window 145.7 x 188.5 mm; the core darkens the picture the same way):
    // 0 within 3 mm of the glass's superellipse outline, with a 1.5 mm soft step.
    static Texture2D edgeTex, edgeTexCad;
    // A console with the thick tube glass (its UGC has a glass_front): its picture sits on the phosphor behind the glass
    // and runs on under the frame, so there is no edge band. Looked up once per screen.
    static readonly Dictionary<int, bool> tubeOf = new Dictionary<int, bool>();
    static bool Tube(MonoBehaviour sc) {
        bool t; int id = sc.GetInstanceID(); if (tubeOf.TryGetValue(id, out t)) return t;
        t = false; foreach (var r in sc.GetComponentsInChildren<Renderer>(true)) if (r.name == "glass_front") { t = true; break; }
        tubeOf[id] = t; MelonLogger.Msg("screen: " + sc.gameObject.name + (t ? " - thick tube glass: no edge band" : " - the glass-edge band")); return t;
    }
    static Texture2D EdgeMask(bool cad = false) {   // the CAD console has its own window size and edge
        if (!cad && edgeTex != null) return edgeTex; if (cad && edgeTexCad != null) return edgeTexCad;
        int w = 292, h = 377; var et = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = cad ? "vectrex_glass_edge_cad" : "vectrex_glass_edge" };
        if (cad) edgeTexCad = et; else edgeTex = et;
        double A = (cad ? GlassCutCad.W : 145.7) / 2, B = (cad ? GlassCutCad.H : 188.5) / 2, N = 7.17, IN = 3.0, SOFT = 0.75; var px = new Color32[w * h];
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) {
            double u = ((x + 0.5) / w - 0.5) * 2 * A, v = ((y + 0.5) / h - 0.5) * 2 * B;
            double d = (cad ? GlassCutCad.At(Math.Atan2(v, u) * 57.29578) : GlassCut.At(Math.Atan2(v, u) * 57.29578)) - Math.Sqrt(u * u + v * v);   // the glass's edge where the bezel walls cut it
            double t = (d - (IN - SOFT)) / (2 * SOFT); t = t < 0 ? 0 : t > 1 ? 1 : t; byte k = (byte) (255 * t * t * (3 - 2 * t));
            px[y * w + x] = new Color32(k, k, k, 255);
        }
        et.SetPixels32(px); et.Apply(); return et;
    }
    // Is the core's own picture on the screen? Receiving, not EmuVR's noise, and a texture present.
    public static bool IsLive(MonoBehaviour sc) { return Live(sc); }
    static bool Live(MonoBehaviour sc) {
        try {
            if (fRecvS != null && !(bool) fRecvS.GetValue(sc)) return false;
            if (fNoiseS != null && (bool) fNoiseS.GetValue(sc)) return false;
            if (fTexS2 != null && fTexS2.GetValue(sc) as Texture == null) return false;
        } catch { }
        return true;
    }
    public override void OnLateUpdate() {
        OverlayRefresh.LateTick();   // a reused menu-list overlay's art is swapped in place in the same frame (no stale art, no magenta)
        if (fMat == null) return;
        foreach (var sc in ours) {
            if (sc == null) continue;
            var mat = fMat.GetValue(sc) as Material; if (mat == null || !mat.HasProperty("_EmissionColor")) continue;
            // The gain applies to the whole picture alike, so lines, glow and trail keep their ratios; the brightness level
            // itself is set by the core (its option "Screen light in EmuVR").
            // The screen is a lit surface (EmuVR/Screen, its _Color 0.078): Vectrex_EMU's phosphor grey (0.92, 0.95, 1.0) x the
            // core's "Tube face in room light" (0.4: EmuVR's daylight then gives Vectrex_EMU's 0.2) - grey in light, black
            // in the dark. The vectors' light is the emission added over it, untouched.
            { var em = Tube(sc) ? Texture2D.whiteTexture : EdgeMask(Sheet.IsCad(sc.transform)); if (mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != em) mat.SetTexture("_MainTex", em); }   // no edge band behind the thick glass
            if (mat.HasProperty("_Color")) { float tg = Mathf.Clamp(Overlays.Look.tube, 0f, 1f); float ms = Matte.ShadeFor(sc.transform); Face.Apply(mat, new Color(0.92f * tg * ms, 0.95f * tg * ms, 1.0f * tg * ms, 1f)); }   // only with face=1
            float gain = Gain(); CurrentGain = gain;
            var c = mat.GetColor("_EmissionColor"); Color was, orig; int id = mat.GetInstanceID();
            { bool lv = Live(sc); bool lw; if (!liveWas.TryGetValue(id, out lw) || lw != lv) { liveWas[id] = lv; if (liveLogs++ < 20) LoggerInstance.Msg("screen light: the core's picture " + (lv ? "there - x" + gain : "not there yet - dark")); } }
            bool waitEye = Live(sc) && EyeLayerMissing(sc); int held; heldDark.TryGetValue(id, out held);
            if (waitEye) { pairWait = true; heldDark[id] = held + 1; }
            else if (held > 0) { heldDark[id] = 0; if (heldLogs++ < 20) LoggerInstance.Msg("screen light: " + sc.gameObject.name + "'s 3D picture held dark " + held + " frame(s) until its eye layer was on - the core's raw eye pair never shown"); }
            if (!Live(sc) || waitEye) {   // EmuVR shows a grey placeholder at boot before the core's picture: keep the screen dark until the picture arrives (and a 3D pair until its eye layer is on)
                if (!(emSet.TryGetValue(id, out was) && was == c)) emOrig[id] = c;
                var blk = Color.black; blk.a = c.a; if (c != blk) mat.SetColor("_EmissionColor", blk); emSet[id] = blk; continue;
            }
            if (!(emSet.TryGetValue(id, out was) && was == c)) emOrig[id] = c;   // (EmuVR set its own: that is the base)
            if (!emOrig.TryGetValue(id, out orig)) continue;
            var n = orig * gain; n.a = orig.a;
            if (emSet.TryGetValue(id, out was) && was == n) continue;            // the mod's value at this gain is still set
            mat.SetColor("_EmissionColor", n); emSet[id] = n;
            if (orig.maxColorComponent > 0.5f && gain != emLoggedGain) { emLoggedGain = gain; LoggerInstance.Msg("screen light: EmuVR's " + orig + " x " + gain); }
        }
        Matte.Sync(ours, fMat, fScreens);   // the matte phosphor: EmuVR's screen kept, with a sheen layer over it
        Wear.Tick(ours);   // the case's Genesis-style wear
        ReflOcc.Tick(ours);   // baked occlusion on the reflection probe term; the spot light's specular at full shadow strength
        Raw.Sync(ours, fMat, fScreens, fTex);   // raw2d: the 2D picture through the mod's plain unlit shader
        MassFix.Apply(ours);   // the CAD console's centre of mass and inertia
    }
    public override void OnFixedUpdate() { Bay.FixedTick(); }   // keeps a stored controller on its console
    public override void OnUpdate() {
        CableTick(); Bay.Tick(); AutoPlug.Tick(); MenuFace.Tick(); CableRoute.Tick();   // MenuFace: the menu preview's grey screen; CableRoute: the stored controller's cable held on its route
        Overlays.Tick(sheetFile); Motor.Tick(sheetFile);   // Motor: the 3D Imager motor, head-locked, from the sheet's imager line (the overlay preview refresh runs in OnLateUpdate)
        OverlayTest.Tick();
        CadTest.Tick();   // test aid: runs only when UserData/VectrexCad_test.txt exists
        CaseLook.Tick(ours);
        AbsLook.Tick(ours); AbsLook.CoreTick(); BlackLook.Tick(ours);   // the glossy zones on slab B and the black parts (BlackLook: a lit black material), live from look.txt
        PostProbe.Tick();
        LightSurvey.Tick();
        SelfTest();
        if (scType != null) PowerVolume();
        if (scType == null || fMat == null || fTex == null || fScreens == null || Time.unscaledTime < next && !pairWait) return;
        next = Time.unscaledTime + 0.5f; pairWait = false;
        foreach (var o in UnityEngine.Object.FindObjectsOfType(scType)) {
            var sc = o as MonoBehaviour; if (sc == null) continue;
            if (Sheet.IsConsole(sc.gameObject) && !ours.Contains(sc)) ours.Add(sc); ours.RemoveAll(x => x == null);
            var mat = fMat.GetValue(sc) as Material; var tex = fTex.GetValue(sc) as Texture; var screens = fScreens.GetValue(sc) as IList;
            if (mat == null || screens == null) continue;
            float asp = tex != null && tex.height > 0 ? (float) tex.width / tex.height : 0;
            bool sbs = PairAsp(sc, asp);   // or the pair sized from the console's window; the core rounds each eye to whole pixels (CAD at 1x-4x within 0.006)
            string key = tex == null ? "none" : tex.width + " x " + tex.height; string old;
            if (sbs && (!seen.TryGetValue(sc.GetInstanceID(), out old) || old != key))
                LoggerInstance.Msg("picture " + key + " on " + sc.gameObject.name + " (3D Imager pair)");
            seen[sc.GetInstanceID()] = key;
            bool glass = Mathf.Abs(asp - 561f / 729f) < 0.006f;          // (one picture of the glass window: not the 3D pair)
            foreach (var s in screens) {
                var go = s as GameObject; if (go == null) continue;
                screenOwner[go.GetInstanceID()] = sc;
                Sheet.Update(go, null, sc);   // no sheet file: the game's own overlay is an overlay object (Overlays.PlaceAuto)
                if (Sheet.IsConsole(sc.gameObject)) Overlays.SocketOn(go, sc);
                if (Sheet.IsCad(sc.transform)) PhosphorEdge.Sync(sc, go.GetComponent<Renderer>(), tex);   // the phosphor ends softly on the glass-edge trace, where each eye sees it through the glass
                var eye = go.GetComponent<EyeHalf>();
                if (sbs && eye == null) { eye = go.AddComponent<EyeHalf>(); eye.sc = sc; eye.fTex = fTex; eye.fMat = fMat; eye.Setup(); LoggerInstance.Msg("stereo on: " + sc.gameObject.name + " / " + go.name); }
                else if (!sbs && eye != null) { eye.Off(); UnityEngine.Object.Destroy(eye); LoggerInstance.Msg("stereo off: " + sc.gameObject.name); }
            }
        }
    }
}
// EyeHalf, on a screen_mesh: the mod's shader (VectrexStereo/Screen, from UserData\VectrexStereo\vectrexstereo.bundle, built
// with Unity 2018.4) shows each eye its half of the picture - the GPU knows the eye in each pass (unity_StereoEyeIndex).
// EmuVR's material goes back when the 3D game ends. This cannot be done on the CPU side: Unity 2018's multi-pass stereo
// calls OnWillRenderObject once a frame for both eyes, so the CPU cannot tell the eyes apart.
public class EyeHalf : MonoBehaviour {
    static Shader shader; static bool tried;
    public MonoBehaviour sc; public FieldInfo fTex;
    Material emuvrMat, ours; Renderer r; float t0;
    static AssetBundle bundle; static bool btried;
    public static AssetBundle Bundle() {
        if (btried) return bundle; btried = true;
        string path = System.IO.Path.Combine(System.IO.Path.Combine("UserData", "VectrexStereo"), "vectrexstereo.bundle");
        try { bundle = AssetBundle.LoadFromFile(path); } catch (Exception e) { MelonLogger.Error("bundle: " + e.Message); }
        if (bundle == null) MelonLogger.Error("no shader bundle at " + path);
        return bundle;
    }
    public static Shader LoadShader() {
        if (tried) return shader; tried = true;
        try {
            var b = Bundle();
            if (b == null) return null;
            shader = b.LoadAsset<Shader>("Assets/Shader/VectrexStereoScreen.shader");
            MelonLogger.Msg("shader " + (shader != null ? shader.name + ", supported " + shader.isSupported : "not in the bundle"));
        } catch (Exception e) { MelonLogger.Error("bundle: " + e.Message); }
        return shader;
    }
    // EmuVR's own screen material stays on the phosphor, so its powered-off grey face, the room's light and the matte sheen look
    // exactly as in 2D. Its picture maps (_EmissionMap, _EmissionMap_Point: the core's side-by-side frame) are black while the 3D
    // game runs; each eye's half is ADDED over it by a child layer drawing the same mesh (VectrexStereo/Screen, Blend One One, no
    // depth write) at EmuVR's own screen light: black adds 0.
    public FieldInfo fMat; GameObject layerGo; Renderer layerR;
    static readonly HashSet<EyeHalf> live = new HashSet<EyeHalf>(); static bool hooked;
    readonly Dictionary<int, Dictionary<string, Texture>> saved = new Dictionary<int, Dictionary<string, Texture>>();
    static readonly string[] PICS = { "_EmissionMap", "_EmissionMap_Point" };
    public void Setup() {
        r = GetComponent<Renderer>(); t0 = Time.unscaledTime;
        var sh = LoadShader(); if (sh == null || r == null) return;
        SpinUp.Reset();   // a new 3D picture: the spin-up check starts over
        ImagerStart.PowerOn(sc);   // the standing disc's angle for this power-on (VectrexImagerStart.cs)
        ours = new Material(sh) { name = "vectrex_eye_picture" }; ours.SetFloat("_SrcB", 1f); ours.SetFloat("_DstB", 1f); ours.SetFloat("_ZW", 0f); ours.SetFloat("_Stereo", 1f);
        ours.renderQueue = 2002;   // (after the phosphor and its sheen layer, Geometry+1)
        var mf = GetComponent<MeshFilter>();
        layerGo = new GameObject("vectrex_eye_picture"); layerGo.layer = gameObject.layer; layerGo.transform.SetParent(transform, false);
        layerGo.AddComponent<MeshFilter>().sharedMesh = mf != null ? mf.sharedMesh : null; layerR = layerGo.AddComponent<MeshRenderer>(); layerR.sharedMaterial = ours;
        layerR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; layerR.receiveShadows = false;
        layerR.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; layerR.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        live.Add(this);
        if (!hooked) { hooked = true; Camera.onPreCull += c => { foreach (var e in live) if (e != null) e.Blank(); }; }
        MelonLogger.Msg("screen " + name + ": the 3D picture added onto EmuVR's own phosphor (" + (r.sharedMaterial != null ? r.sharedMaterial.shader.name : "?") + ", its picture maps black while 3D runs) by " + sh.name);
    }
    void Blank(Material m) {
        if (m == null) return; Dictionary<string, Texture> d; int id = m.GetInstanceID(); if (!saved.TryGetValue(id, out d)) { d = new Dictionary<string, Texture>(); saved[id] = d; }
        foreach (var p in PICS) { if (!m.HasProperty(p)) continue; var cur = m.GetTexture(p); if (cur != Texture2D.blackTexture) { d[p] = cur; m.SetTexture(p, Texture2D.blackTexture); } }
    }
    void Blank() { if (r != null) Blank(r.sharedMaterial); if (fMat != null && sc != null) Blank(fMat.GetValue(sc) as Material); }
    void Restore(Material m) {
        Dictionary<string, Texture> d; if (m == null || !saved.TryGetValue(m.GetInstanceID(), out d)) return;
        foreach (var kv in d) if (m.HasProperty(kv.Key) && m.GetTexture(kv.Key) == Texture2D.blackTexture) m.SetTexture(kv.Key, kv.Value);
    }
    void LateUpdate() {
        if (ours == null || r == null) return;
        emuvrMat = r.sharedMaterial; Blank();
        var tex = sc != null && fTex != null ? fTex.GetValue(sc) as Texture : null;
        var show = ImagerClean.Show(tex);   // 3D Imager games: the glow and trails cleaned (VectrexImagerClean.cs); else the core's picture as it is
        ImagerStart.Shown(name, show, tex);   // what the eye layer is given after a power-on, and on which path - logged (VectrexImagerStart.cs)
        if (show != null && ours.mainTexture != show) ours.mainTexture = show;
        if (emuvrMat != null && emuvrMat.HasProperty("_EmissionColor"))   // (EmuVR's screen light, already x the mod's gain 1.0)
            ours.SetFloat("_Gain", emuvrMat.GetColor("_EmissionColor").maxColorComponent * SpinUp.Factor(tex));   // dark during the 3D Imager's spin-up (VectrexSpinUp.cs)
        var mf = GetComponent<MeshFilter>(); var lmf = layerGo != null ? layerGo.GetComponent<MeshFilter>() : null; if (mf != null && lmf != null && lmf.sharedMesh != mf.sharedMesh) lmf.sharedMesh = mf.sharedMesh;
        if (layerR != null && layerR.enabled != r.enabled) layerR.enabled = r.enabled;
        if (t0 > 0 && Time.unscaledTime - t0 > 10) { t0 = -1; MelonLogger.Msg("10 s on: picture " + (tex != null ? tex.width + " x " + tex.height : "none") + ", the eye layer on " + name + " " + (layerR != null && layerR.enabled) + ", EmuVR's material kept " + (r.sharedMaterial != null ? r.sharedMaterial.shader.name : "?")); Measure(); }
    }
    // Log only: the 3D depth compared with a real Vectrex. A game's eye offsets are real millimetres on the real glass
    // (145.7 mm wide) for real eyes; here they are a share of the screen's width, seen by the player's eyes in the world.
    void Measure() {
        try {
            var cam = Camera.main;
            Vector3 l = UnityEngine.XR.InputTracking.GetLocalPosition(UnityEngine.XR.XRNode.LeftEye), rr = UnityEngine.XR.InputTracking.GetLocalPosition(UnityEngine.XR.XRNode.RightEye);
            float ipd = (rr - l).magnitude;                                  // (tracking space: real metres)
            float rig = cam != null && cam.transform.parent != null ? cam.transform.parent.lossyScale.x : 1f;
            float eyesWorld = ipd * rig;                                     // (the eyes' distance in the world)
            var b = r.bounds; float w = Mathf.Sqrt(b.size.x * b.size.x + b.size.z * b.size.z); // (the screen's width, world: it stands upright)
            float dist = cam != null ? Vector3.Distance(cam.transform.position, b.center) : 0;
            float strength = eyesWorld > 0 ? (w / eyesWorld) / (Sheet.WinW(transform) / 1000f / ipd) : 0;
            MelonLogger.Msg(string.Format("3D check: IPD {0:0.0} mm, world scale {1:0.000} (eyes {2:0.0} mm apart in the world), screen {3:0.0} mm wide, eyes {4:0} mm from it; offsets x {5:0.00} of a real Vectrex's (1.00 = real)",
                ipd * 1000, rig, eyesWorld * 1000, w * 1000, dist * 1000, strength));
            // The world scale measured from the eyes' own view matrices (what each eye really sees from), the
            // scale of every parent above the camera, and EmuVR's player scale (settings.ini player_scale)
            if (cam != null) {
                Vector3 le = cam.GetStereoViewMatrix(Camera.StereoscopicEye.Left).inverse.GetColumn(3);
                Vector3 re = cam.GetStereoViewMatrix(Camera.StereoscopicEye.Right).inverse.GetColumn(3);
                float ew = (re - le).magnitude;
                MelonLogger.Msg(string.Format("size check: eyes {0:0.0} mm apart in the world by their view matrices, IPD {1:0.0} mm -> the world looks x {2:0.000} its real size (1.000 = real; above 1 = too big)",
                    ew * 1000, ipd * 1000, ew > 0 ? ipd / ew : 0));
                string chain = ""; for (var t = cam.transform; t != null; t = t.parent) chain += t.name + " " + t.localScale.x.ToString("0.000") + (t.parent != null ? " < " : "");
                MelonLogger.Msg("size check: camera parents (local scale): " + chain);
                foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) {
                    if (a.GetName().Name != "Assembly-CSharp") continue;
                    var tp = a.GetType("PlayerVRSetup"); var pp = tp != null ? tp.GetProperty("PlayerScale", BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : null;
                    var ts = a.GetType("Settings"); var ps = ts != null ? ts.GetProperty("PlayerScale", BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : null;
                    object v1 = null, v2 = null; try { v1 = pp != null ? pp.GetValue(null, null) : null; } catch { } try { v2 = ps != null ? ps.GetValue(null, null) : null; } catch { }
                    MelonLogger.Msg("size check: PlayerVRSetup.PlayerScale " + (v1 ?? "?") + ", Settings.PlayerScale " + (v2 ?? "?"));
                }
            }
        } catch (Exception e) { MelonLogger.Msg("3D check: " + e.Message); }
    }
    public void Off() { live.Remove(this); if (r != null) Restore(r.sharedMaterial); if (fMat != null && sc != null) Restore(fMat.GetValue(sc) as Material); if (layerGo != null) { UnityEngine.Object.Destroy(layerGo); layerGo = null; } }
    void OnDestroy() { Off(); }
}
// Overlay sheet (class Sheet): the game's overlay as a sheet of its own in front of the glass. The core writes
// "<overlay png>|<1 shown, 0 off>" to the sheet file. On the classic console (Vectrex_6ea33871) the sheet sits just in front
// of the case's matte frame (behind the clips; the frame's plane is 3.9 deg off the glass's own), the frame edge's size minus
// 1 mm with its rounded corners; the overlay art is its real 162 x 207 mm, centred on the picture (VectrexStereo/Sheet:
// _Sheet, _Art), and the console's glass lies 10 mm behind it in the middle (VectrexGlassFlatten.cs). Seen from the side,
// the picture behind slides against the print, as on a real Vectrex.
// Chan: each console gets its own channel files, set before its RetroArch starts (OpenConsolePrefix).
public static class Chan {
    public class Files { public string sheet, ovl, cart, power; public int ovlSeq = 1, cartSeq = 1, powerSeq = 1; public string lastBoot; public int lastAuto = -9; public bool sheetSeen; }
    public static readonly Files Shared = new Files();     // the mod's default files: the fallback when RetroArch's start is not hooked
    public static bool Hooked;
    static readonly Dictionary<int, Files> by = new Dictionary<int, Files>();
    public static Files For(Transform t) {
        var root = t != null ? Sheet.ConsoleRoot(t) : null;
        if (!Hooked || root == null) return Shared;
        Files f; int id = root.gameObject.GetInstanceID(); if (by.TryGetValue(id, out f)) return f;
        string tmp = System.IO.Path.GetTempPath(), k = (id < 0 ? "m" : "") + Math.Abs(id);
        f = new Files { sheet = System.IO.Path.Combine(tmp, "vectrex_emu_sheet_" + k + ".txt"), ovl = System.IO.Path.Combine(tmp, "vectrex_emu_overlay_" + k + ".txt"),
                        cart = System.IO.Path.Combine(tmp, "vectrex_emu_cart_" + k + ".txt"), power = System.IO.Path.Combine(tmp, "vectrex_emu_power_" + k + ".txt") };
        try { System.IO.File.WriteAllText(f.sheet, ""); System.IO.File.WriteAllText(f.ovl, "1 0"); System.IO.File.WriteAllText(f.cart, "1 -"); System.IO.File.WriteAllText(f.power, "1 1"); } catch { }
        by[id] = f; MelonLogger.Msg("channel: " + root.name + " - its own files vectrex_emu_*_" + k + ".txt"); return f;
    }
    public static IEnumerable<Files> All() { yield return Shared; foreach (var f in by.Values) yield return f; }
}
public static class Sheet {
    public const string CONSOLE = "Vectrex_6ea33871";
    // The CAD console (UGC id "Vectrex_CAD_<guid 8>") carries its own data: children vectrex_overlay_anchor (the sheet's centre,
    // +z towards the player, +y up) and vectrex_case_frame (the case walls' frame: its position O, -right = X the player's
    // right, up = Y, forward = N towards the player), and its window (GlassCutCad: W x H mm and the glass's edge).
    // The classic console keeps every constant here unchanged.
    public const string CAD = "Vectrex_CAD_", ANCHOR = "vectrex_overlay_anchor", CASE_FRAME = "vectrex_case_frame";
    public static Transform ConsoleRoot(Transform t) { for (; t != null; t = t.parent) if (t.name.Contains(CONSOLE) || t.name.Contains(CAD)) return t; return null; }
    public static bool IsConsole(GameObject g) { return g != null && (g.name.Contains(CONSOLE) || g.name.Contains(CAD)); }
    public static bool IsCad(Transform any) { var r = ConsoleRoot(any); return r != null && r.name.Contains(CAD); }
    static readonly Dictionary<int, Transform> found = new Dictionary<int, Transform>();
    public static Transform Child(Transform any, string name) {
        var r = ConsoleRoot(any); if (r == null || !r.name.Contains(CAD)) return null;
        int id = r.GetInstanceID() * 31 + name.GetHashCode(); Transform c;
        if (found.TryGetValue(id, out c) && c != null) return c;
        c = null; foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == name) { c = t; break; }
        found[id] = c; return c;
    }
    public static Transform Anchor(Transform any) { return Child(any, ANCHOR); }
    public static float WinW(Transform any) { return IsCad(any) ? GlassCutCad.W : 145.7f; }
    public static float WinH(Transform any) { return IsCad(any) ? GlassCutCad.H : 188.5f; }
    public static readonly Vector3 POS = new Vector3(0.163354f, -0.062439f, -0.195105f);     // screen_mesh's local space: 0.5 mm in front of the frame, on the picture's middle
    public static readonly Vector3 NRM = new Vector3(0.64136f, -0.06224f, -0.76471f), UP = new Vector3(-0.03946f, -0.99806f, 0.04814f);
    public const float SCALE = 0.39863f, W = 0.162f, H = 0.207f;
    // Lit twins: a twin of the sheet's mesh drawn over it with VectrexStereo/SheetLit (Unity's Standard lighting), so the print
    // is lit by the room's lamps and probes like any prop and the clear plastic glints where a light shines on it.
    // The opaque print is a second twin (VectrexStereo/SheetPrint): Unity draws shadows only on opaque surfaces, so the print
    // takes the room's shadows as a poster does.
    static Shader litShader, printShader;
    static GameObject Twin(GameObject sheet, string name, Shader sh, Texture art, bool shadows) {
        var t = sheet.transform.Find(name); GameObject go = t != null ? t.gameObject : null;
        if (go == null) {
            go = new GameObject(name); go.layer = sheet.layer; go.transform.SetParent(sheet.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = sheet.GetComponent<MeshFilter>().sharedMesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = new Material(sh);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = shadows;
        }
        go.GetComponent<MeshRenderer>().sharedMaterial.mainTexture = art;
        return go;
    }
    public static GameObject LitTwin(GameObject sheet, Texture art) {
        var b = EyeHalf.Bundle();
        if (litShader == null && b != null) litShader = b.LoadAsset<Shader>("Assets/Shader/VectrexSheetLit.shader");
        if (printShader == null && b != null) printShader = b.LoadAsset<Shader>("Assets/Shader/VectrexSheetPrint.shader");
        if (sheet == null) return null;
        if (printShader != null) Twin(sheet, "vectrex_sheet_print", printShader, art, true);
        return litShader != null ? Twin(sheet, "vectrex_sheet_lit", litShader, art, false) : null;
    }
    public static Shader Shader() {
        if (shader == null) { var b = EyeHalf.Bundle(); if (b != null) shader = b.LoadAsset<Shader>("Assets/Shader/VectrexSheet.shader"); }
        return shader;
    }   // the overlay is 162 x 207 mm as in the emulator; the console's frame edge fits round it +1 mm; corners r 9.5 mm in the shader
    static Shader shader; static Mesh quad;
    static Dictionary<int, GameObject> sheets = new Dictionary<int, GameObject>();
    static Dictionary<int, string> loaded = new Dictionary<int, string>();
    public static void Update(GameObject screen, string file, MonoBehaviour sc) {
        int id = screen.GetInstanceID(); GameObject sh; sheets.TryGetValue(id, out sh);
        string png = null; bool on = false;
        if (file != null) try {
            var t = System.IO.File.Exists(file) ? Overlays.FirstLine(System.IO.File.ReadAllText(file)) : "";
            int bar = t.LastIndexOf('|');
            if (bar > 0) { png = t.Substring(0, bar).Replace('/', '\\'); on = t.Substring(bar + 1).Trim() == "1"; }
        } catch { }
        if (png == null) { if (sh != null && sh.activeSelf) { sh.SetActive(false); MelonLogger.Msg("overlay sheet off (no overlay)"); } return; }
        if (sh == null) {
            if (Shader() == null) { MelonLogger.Error("overlay sheet: no VectrexStereo/Sheet shader in the bundle"); return; }
            sh = new GameObject("VectrexOverlaySheet");
            var anc = Anchor(screen.transform);
            if (anc != null) {   // the CAD console carries the sheet's pose in its anchor: centre, +z towards the player, +y up
                sh.transform.SetParent(anc, false); sh.transform.localPosition = Vector3.zero; sh.transform.localRotation = Quaternion.Euler(0, 180, 0);
                var ls = anc.lossyScale; sh.transform.localScale = new Vector3(W / ls.x, H / ls.y, 1 / ls.z);
            } else {
            sh.transform.SetParent(screen.transform, false);
            sh.transform.localPosition = POS;
            sh.transform.localRotation = Quaternion.LookRotation(-NRM, UP);          // (the quad faces -z: towards the player)
            sh.transform.localScale = new Vector3(W / SCALE, H / SCALE, 1);
            }
            sh.AddComponent<MeshFilter>().sharedMesh = Quad();
            var r = sh.AddComponent<MeshRenderer>(); r.sharedMaterial = new Material(shader); ScratchMaker.SetConstants(r.sharedMaterial);
            var look = sh.AddComponent<AutoSheetLook>(); look.sc = sc;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            sheets[id] = sh;
            MelonLogger.Msg("overlay sheet: made on " + screen.transform.root.name + " / " + screen.name + ", screen scale " + screen.transform.lossyScale.x.ToString("0.0000")
                + ", sheet " + (sh.GetComponent<MeshRenderer>().bounds.size * 1000).ToString("F0") + " mm");
        }
        string have; loaded.TryGetValue(id, out have);
        if (have != png) {
            loaded[id] = png;
            try {
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                ImageConversion.LoadImage(tex, System.IO.File.ReadAllBytes(png));
                tex.wrapMode = TextureWrapMode.Clamp; tex.anisoLevel = 8; tex.filterMode = FilterMode.Trilinear;
                var m = sh.GetComponent<MeshRenderer>().sharedMaterial; var old = m.mainTexture; m.mainTexture = tex;
                if (old != null) UnityEngine.Object.Destroy(old);
                MelonLogger.Msg("overlay sheet: " + System.IO.Path.GetFileName(png) + " " + tex.width + " x " + tex.height);
                var look = sh.GetComponent<AutoSheetLook>(); if (look != null) look.SetArt(System.IO.Path.GetFileNameWithoutExtension(png));
                LitTwin(sh, tex);
            } catch (Exception e) { MelonLogger.Error("overlay sheet: " + png + ": " + e.Message); }
        }
        if (sh.activeSelf != on) { sh.SetActive(on); MelonLogger.Msg("overlay sheet " + (on ? "shown" : "off (SELECT)")); }
    }
    static Mesh Quad() {
        if (quad != null) return quad;
        quad = new Mesh { name = "vectrex_sheet" };
        quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0) };
        quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        quad.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
        quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        quad.RecalculateBounds(); return quad;
    }
}
// The game's own overlay sheet gets the same scratches (each overlay its own) and the tube's light on them as an
// overlay inserted by hand (OverlayLook).
public class AutoSheetLook : MonoBehaviour {
    public MonoBehaviour sc; RenderTexture[] scr; string name_; LightPipe light; Material mat;
    public void SetArt(string name) {
        if (name == name_) return; name_ = name;
        if (scr != null) foreach (var t in scr) if (t != null) t.Release();
        mat = GetComponent<MeshRenderer>().sharedMaterial;
        scr = ScratchMaker.Make(name); ScratchMaker.Bind(mat, scr);
    }
    void LateUpdate() {
        if (mat == null || scr == null) return;
        mat.SetVector("_PU", transform.right); mat.SetVector("_PV", transform.up); mat.SetVector("_PN", -transform.forward);
        var tex = sc != null && Mod.fTexS != null ? Mod.fTexS.GetValue(sc) as Texture : null;
        if (tex != null) { if (light == null) light = new LightPipe(); light.Run(tex, mat, transform); }
        else { LightPipe.Unbind(mat); if (light != null) { light.Release(); light = null; } }
    }
    void OnDisable() { if (light != null) { light.Release(); light = null; } LightPipe.Unbind(mat); }
    void OnDestroy() { if (scr != null) foreach (var t in scr) if (t != null) t.Release(); }
}
}
