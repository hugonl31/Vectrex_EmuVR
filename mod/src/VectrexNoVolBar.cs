// VectrexStereo - hides EmuVR's on-screen volume bar on the CAD Vectrex, like a real Vectrex (the volume itself still changes).
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// In EmuVR 1.0.13, ScreenController.OnVolumeChanged (the SyncVar hook of its volume, fired by the mod's power-on volume and by
// every user change) calls ScreenOverlayController.SetVolume(volume), the only caller of ScreenOverlayRenderer.Render. That draws
// the bar into the overlay texture and turns on the screen material's OVERLAY_MODE; its Update turns OVERLAY_MODE off 2 s later.
// The sound level is ScreenController.volume itself - SetVolume only draws.
// A Harmony prefix on SetVolume skips it for a screen under one of the CAD consoles (ugc_Vectrex_CAD_*), so no bar is drawn;
// every other screen and system is untouched, and the sound volume changes as before.
using System.Reflection; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class NoVolBar {
    static int logs;
    public static void Init(HarmonyLib.Harmony h) {
        try {
            System.Type t = null; foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") t = a.GetType("ScreenOverlayController");
            var m = t != null ? t.GetMethod("SetVolume", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) : null;
            if (m == null) { MelonLogger.Msg("volbar: EmuVR's ScreenOverlayController.SetVolume not found - its volume bar stays"); return; }
            h.Patch(m, prefix: new HarmonyLib.HarmonyMethod(typeof(NoVolBar).GetMethod("Pre", BindingFlags.Static | BindingFlags.NonPublic)));
            MelonLogger.Msg("volbar: EmuVR's volume bar never drawn on a CAD Vectrex's screen (the volume itself still changes)");
        } catch (System.Exception e) { MelonLogger.Msg("volbar: " + e.Message); }
    }
    static bool Ours(Component c) { for (var t = c != null ? c.transform : null; t != null; t = t.parent) if (t.name.StartsWith("ugc_Vectrex_CAD_")) return true; return false; }
    static bool Pre(Component __instance, float volume) {
        try { if (!Ours(__instance)) return true;
            if (logs++ < 6) MelonLogger.Msg("volbar: the volume of " + __instance.name + " changed to " + volume.ToString("0.###") + " - no bar drawn (our Vectrex)");
            return false; }
        catch { return true; }
    }
}
}
