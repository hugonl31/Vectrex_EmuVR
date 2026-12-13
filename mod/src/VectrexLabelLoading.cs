// VectrexStereo - hides EmuVR's label "loading" circle on Vectrex cartridge labels.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// When a cart label loads cold (no compressed copy in Saved Data\Cache\Local yet), EmuVR's GameMedium.SetupLabelCoroutine first shows a
// 128 px copy of the label made by LabelData.BlitLoadingOverlay: the label blitted through Materials/BlitOverlay, whose _Overlay is
// Textures/Loading_Overlay (a grey loading circle), stored under the id '<game>_loading'. It is replaced only after BC7Enc.Encode has
// finished the final label. In the menu list and in the room that circle shows faintly through or over the Vectrex cart label.
// While that coroutine runs for a Vectrex game (Games\Vectrex\...), a prefix on BlitLoadingOverlay makes the same 128 px copy (same size,
// mips, downscale above 300 px) without the overlay. The final label, the cart and its wear are untouched; every other system keeps
// EmuVR's own loading symbol.
using System.Reflection; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class LabelLoading {
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static FieldInfo fMedium, fGame, fPath; static MethodInfo mBlit; static object cur; static int logs, left;
    static void Log(string s) { if (logs++ < 12) MelonLogger.Msg("label loading: " + s); }
    public static void Init(HarmonyLib.Harmony h) {
        try { System.Type tGM = null, tLD = null; foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") { tGM = a.GetType("GameMedium"); tLD = a.GetType("LabelData"); }
            System.Type co = null; if (tGM != null) foreach (var n in tGM.GetNestedTypes(F)) if (n.Name.StartsWith("<SetupLabelCoroutine>")) co = n;
            var mMove = co != null ? co.GetMethod("MoveNext", F) : null; var mOver = tLD != null ? tLD.GetMethod("BlitLoadingOverlay", F) : null;
            fMedium = co != null ? co.GetField("gameMedium", F) : null; fGame = tGM != null ? tGM.GetField("game", F) : null; mBlit = tLD != null ? tLD.GetMethod("Blit", F, null, new[] { typeof(Texture), typeof(int), typeof(int), typeof(Material) }, null) : null;
            if (mMove == null || mOver == null || fMedium == null || fGame == null || mBlit == null) { Log("EmuVR's label code not as expected - left as it is (coroutine " + (mMove != null) + ", BlitLoadingOverlay " + (mOver != null) + ")"); return; }
            fPath = fGame.FieldType.GetField("path", F);
            h.Patch(mMove, prefix: new HarmonyLib.HarmonyMethod(typeof(LabelLoading).GetMethod("MovePre", F)), postfix: new HarmonyLib.HarmonyMethod(typeof(LabelLoading).GetMethod("MovePost", F)));
            h.Patch(mOver, prefix: new HarmonyLib.HarmonyMethod(typeof(LabelLoading).GetMethod("OverPre", F)));
            Log("on - a Vectrex cart's cold label shows without EmuVR's loading circle (GameMedium.SetupLabelCoroutine / LabelData.BlitLoadingOverlay)"); }
        catch (System.Exception e) { Log("init: " + e.Message); }
    }
    static void MovePre(object __instance) { try { cur = fMedium.GetValue(__instance); } catch { cur = null; } }
    static void MovePost() { cur = null; }
    static bool Vectrex(object medium) {
        var g = medium != null ? fGame.GetValue(medium) : null; var p = g != null && fPath != null ? fPath.GetValue(g) as string : null;
        return p != null && p.Replace('/', '\\').IndexOf("\\Vectrex\\", System.StringComparison.OrdinalIgnoreCase) >= 0 && p.IndexOf("Vectrex Overlay", System.StringComparison.OrdinalIgnoreCase) < 0;
    }
    static bool OverPre(Texture __0, ref RenderTexture __result) {
        if (cur == null || __0 == null) return true;
        try { if (!Vectrex(cur)) return true;
            var rt = RenderTexture.GetTemporary(128, 128, 0, RenderTextureFormat.Default); rt.useMipMap = true; rt.autoGenerateMips = false;   // (as EmuVR's: 128 px, mips made once)
            var src = __0.width > 300 || __0.height > 300 ? mBlit.Invoke(null, new object[] { __0, 128, 128, null }) as Texture : __0;
            Graphics.Blit(src, rt); rt.GenerateMips(); __result = rt; left++;
            if (left <= 3 || left % 50 == 0) Log("a Vectrex cart label loading cold (" + left + " so far) - shown without the loading circle");
            return false; }
        catch (System.Exception e) { Log("blit: " + e.Message + " - EmuVR's own"); return true; }
    }
}
}
