// VectrexStereo - optional Vectrex-only Systems tab in EmuVR's menu.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// Active ONLY when the marker file UserData\VectrexStereo\vectrex_only.txt exists (intended for a standalone Vectrex install;
// deliberately not a look.txt key). Without the file nothing is patched and EmuVR behaves exactly as before.
//  - EmuVR 1.0.13's menu (InventoryScrollView.PopulateItems, itemType Systems) lists PropManager.GetProps("Systems"): every
//    system Prop whose media is not "Generic" - EmuVR's built-in consoles (GameCube, NES, ...) and the UGC consoles - plus a
//    generic box for each scanned medium no system covers. PopulateItems is the only caller of GetProps, so a postfix on
//    GetProps that returns, for "Systems" only, a NEW list containing just the Vectrex systems (media token "Vectrex", e.g.
//    ugc_Vectrex_CAD_cc2e15bf) hides the others from the list. EmuVR's own cached list is never changed, and rooms / netplay
//    find their systems through PropManager.FindSystem / GetObjectById (its dictionaries), so a saved room with a hidden
//    system still loads it.
//  - A line "cad" in the marker file keeps only the CAD consoles (ugc_Vectrex_CAD_*), not other creators' Vectrex consoles.
//  - The Objects tab (GetProps("Objects"), EmuVR's built-in objects): other systems' accessories are hidden the same way -
//    the NES Zappers ("Zapper (Orange)", "Zapper (Gray)") and the PlayStation GunCons ("GunCon (USA)" ... "GunCon (Red)"),
//    the only built-in objects tied to a system among EmuVR 1.0.13's 37. There is no light-gun class in Assembly-CSharp, so
//    they are matched by name. Furniture, food, candles, the clock and the trash can stay; rooms still load hidden objects
//    (GetObjectById).
//  - Other tabs (Games, Screens, Objects (UGC)) are not touched.
using System.Collections; using System.Collections.Generic; using System.Reflection; using MelonLoader;
namespace VectrexStereo {
public static class SystemsOnly {
    const string MARK = "UserData/VectrexStereo/vectrex_only.txt";
    static bool cadOnly; static int logs; static FieldInfo fId, fMedia, fName;
    static void Log(string s) { if (logs++ < 20) MelonLogger.Msg("vectrex only: " + s); }
    public static void Init(HarmonyLib.Harmony h) {
        try {
            if (!System.IO.File.Exists(MARK)) return;   // normal install: no marker, nothing patched or logged
            foreach (var l in System.IO.File.ReadAllLines(MARK)) if (l.Trim().ToLowerInvariant() == "cad") cadOnly = true;
            System.Type tPM = null, tProp = null;
            foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") { tPM = a.GetType("PropManager"); tProp = a.GetType("Prop"); }
            var m = tPM != null ? tPM.GetMethod("GetProps", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, new[] { typeof(string) }, null) : null;
            if (m == null || tProp == null) { Log("the marker is there but PropManager.GetProps(string) / Prop not found - the Systems tab left as it is"); return; }
            fId = tProp.GetField("id"); fMedia = tProp.GetField("media"); fName = tProp.GetField("name");
            h.Patch(m, postfix: new HarmonyLib.HarmonyMethod(typeof(SystemsOnly).GetMethod("Post", BindingFlags.Static | BindingFlags.NonPublic)));
            Log("on (" + MARK + "): the menu's Systems tab lists only " + (cadOnly ? "our CAD consoles (ugc_Vectrex_CAD_*)" : "the Vectrex systems (media Vectrex)") + ", the Objects tab without other systems' accessories (Zapper*, GunCon*); the other systems / objects stay in the game (rooms still load them), only hidden from the list");
        } catch (System.Exception e) { Log("init: " + e.Message); }
    }
    static readonly string[] Accessories = { "Zapper", "GunCon" };   // name prefixes of other systems' built-in accessories
    static bool KeepObject(object p) { var n = fName.GetValue(p) as string ?? ""; foreach (var a in Accessories) if (n.StartsWith(a)) return false; return true; }
    static bool Keep(object p) {
        var id = fId.GetValue(p) as string ?? ""; if (cadOnly) return id.StartsWith("ugc_Vectrex_CAD_");
        foreach (var t in (fMedia.GetValue(p) as string ?? "").Split('|')) if (t.Trim().ToLowerInvariant() == "vectrex") return true; return false;
    }
    static void Post(string filter, ref object __result) {
        try {
            if (filter != "Systems" && filter != "Objects") return; var src = __result as IList; if (src == null) return; bool sys = filter == "Systems";
            var dst = (IList) System.Activator.CreateInstance(__result.GetType()); var hid = new List<string>(); var kept = new List<string>();
            foreach (var p in src) { if (p != null && (sys ? Keep(p) : KeepObject(p))) { dst.Add(p); kept.Add(fName.GetValue(p) as string); } else if (p != null) hid.Add(fName.GetValue(p) as string); }
            __result = dst;
            Log(filter + " tab: " + kept.Count + " listed (" + string.Join(" ; ", kept.ToArray()) + "), " + hid.Count + " hidden (" + string.Join(" ; ", hid.ToArray()) + ")");
        } catch (System.Exception e) { Log("filter: " + e.Message); }
    }
}
}
