// VectrexStereo - keeps an overlay's preview art in step with its game when EmuVR reuses menu list items.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// OverlayLook (VectrexOverlays.cs) loads the overlay's art once, in Start, from its medium's game. EmuVR's menu list reuses its items
// (pooled InventoryItem / GameMedium objects) while it scrolls, so a reused item would keep the art of the game it showed before.
// Destroying the look and letting Overlays.Tick add a new one shows the old art briefly and then a destroyed (magenta) material, so
// instead the art is swapped in place every frame in LateTick (after EmuVR's Update and coroutines have given the item its new game,
// before the frame is drawn): the new game's PNG is loaded exactly as OverlayLook.Start loads it, set on the look's own material and on
// its print / lit twins (Sheet.LitTwin), the look's art and name are updated and the old art is freed. The material is never destroyed,
// so nothing is drawn without one. Scratches (only made for overlays out in the room) are rebuilt for the new name by OverlayLook's own
// LateUpdate. Looks are collected by a Harmony postfix on OverlayLook.Start, so OverlayLook itself needs no change.
using System.Collections.Generic; using System.Reflection; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class OverlayRefresh {
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static FieldInfo fName, fArt, fMat, fR, fScrKey, fFailed; static readonly List<OverlayLook> looks = new List<OverlayLook>(); static int logs, swaps; static bool on;
    public static void Init(HarmonyLib.Harmony h) {
        try { var t = typeof(OverlayLook); fName = t.GetField("name_", F); fArt = t.GetField("art", F); fMat = t.GetField("mat", F); fR = t.GetField("r", F); fScrKey = t.GetField("scrKey", F); fFailed = t.GetField("failed", F);
            var mStart = t.GetMethod("Start", F);
            if (fName == null || fArt == null || fMat == null || fR == null || fScrKey == null || fFailed == null || mStart == null) { MelonLogger.Msg("overlay preview: OverlayLook not as expected - off"); return; }
            h.Patch(mStart, postfix: new HarmonyLib.HarmonyMethod(typeof(OverlayRefresh).GetMethod("StartPost", F))); on = true; }
        catch (System.Exception e) { MelonLogger.Msg("overlay preview: init " + e.Message); }
    }
    static void StartPost(OverlayLook __instance) { if (__instance != null && !looks.Contains(__instance)) looks.Add(__instance); }
    public static void LateTick() {
        if (!on) return;
        for (int i = looks.Count - 1; i >= 0; i--) { var l = looks[i]; if (l == null) { looks.RemoveAt(i); continue; }
            try { Check(l); } catch (System.Exception e) { if (logs++ < 60) MelonLogger.Msg("overlay preview: " + e.Message); } }
    }
    static void Check(OverlayLook l) {
        if (l.medium == null || (bool) fFailed.GetValue(l)) return;
        var have = fName.GetValue(l) as string; if (string.IsNullOrEmpty(have)) return;
        var path = Overlays.PathOf(Overlays.GameOf(l.medium)); if (string.IsNullOrEmpty(path)) return;
        var now = System.IO.Path.GetFileNameWithoutExtension(path); if (now == have) return;
        var mat = fMat.GetValue(l) as Material; var r = fR.GetValue(l) as Renderer; if (mat == null || r == null) return;
        string full = System.IO.Path.IsPathRooted(path) ? path : System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), path);
        if (!System.IO.File.Exists(full)) { fName.SetValue(l, now); if (logs++ < 60) MelonLogger.Msg("overlay preview: " + now + " has no file - its look keeps the last art"); return; }
        var art = new Texture2D(2, 2, TextureFormat.RGBA32, true);   // (as OverlayLook.Start)
        ImageConversion.LoadImage(art, System.IO.File.ReadAllBytes(full));
        art.wrapMode = TextureWrapMode.Clamp; art.anisoLevel = 8; art.filterMode = FilterMode.Trilinear;
        var old = fArt.GetValue(l) as Texture2D;
        mat.mainTexture = art; Sheet.LitTwin(r.gameObject, art); fArt.SetValue(l, art); fName.SetValue(l, now); fScrKey.SetValue(l, null);
        if (old != null && old != art) Object.Destroy(old);
        swaps++; if (logs++ < 60 || swaps % 100 == 0) MelonLogger.Msg("overlay preview: " + l.gameObject.name + (Overlays.InInventory(l.medium) ? " (a menu list item)" : "") + " now holds '" + now + "', its art was '" + have + "' - art swapped in place, frame " + Time.frameCount + " (" + swaps + " so far)");
    }
}
}
