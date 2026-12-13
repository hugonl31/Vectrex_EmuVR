// VectrexStereo - gives the system menu's preview of the CAD console the same grey switched-off screen as a placed console.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// In EmuVR 1.0.13 the UGC list item (InventoryItem) shows a copy of the console prefab (its field "asset"). No ScreenController
// runs on it, so its screen_mesh keeps the UGC Kit's own Screen material (Standard, albedo 0.10 grey, smoothness 0.7: near black
// and glossy). On a placed console, ScreenController applies EmuVR's screen material instead, which the mod turns into the matte
// tube grey (Face.Apply: (0.92, 0.95, 1.0) x tube x the matte shade, with the face's own mirror off).
// Here, once per second while list items exist, the screen_mesh renderers of every list item whose prop is a CAD console
// (ugc_Vectrex_CAD_*) get their own copy of that material with the placed console's grey and a matte finish
// (smoothness = 1 - the sheen roughness). The prefab, its shared material and every placed console are untouched.
// There is no look.txt key for this: it follows the tube / matte settings just like a placed console.
using System.Collections.Generic; using System.Reflection; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class MenuFace {
    static System.Type tII; static FieldInfo fAsset, fProp, fId; static bool tried; static float next; static int logs;
    static readonly Dictionary<int, Material> done = new Dictionary<int, Material>();
    public static void Tick() {
        try {
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + 1f;
            if (!tried) { tried = true; foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) if (a.GetName().Name == "Assembly-CSharp") tII = a.GetType("InventoryItem");
                var F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; if (tII != null) { fAsset = tII.GetField("asset", F); fProp = tII.GetField("prop", F); }
                if (fAsset == null || fProp == null) MelonLogger.Msg("menu face: EmuVR's InventoryItem.asset / prop not found - the menu's preview keeps its own screen"); }
            if (fAsset == null || fProp == null) return;
            float tg = Mathf.Clamp(Overlays.Look.tube, 0f, 1f), ms = (Matte.Off || !Overlays.Look.matte ? 1f : Matte.Shade) * (AbsLook.simple > 0f ? AbsLook.simpleGrey : 1f);   /* same as Matte.ShadeFor for a CAD console */ var grey = new Color(0.92f * tg * ms, 0.95f * tg * ms, 1.0f * tg * ms, 1f);
            foreach (var o in Object.FindObjectsOfType(tII)) {
                var item = o as Component; if (item == null) continue; var prop = fProp.GetValue(item); if (prop == null) continue;
                if (fId == null) fId = prop.GetType().GetField("id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var id = fId != null ? fId.GetValue(prop) as string : null; if (id == null || !id.StartsWith("ugc_Vectrex_CAD_")) continue;
                var asset = fAsset.GetValue(item) as GameObject; if (asset == null) continue;
                foreach (var r in asset.GetComponentsInChildren<Renderer>(true)) {
                    if (!r.name.StartsWith("screen_mesh")) continue; Material m;
                    if (!done.TryGetValue(r.GetInstanceID(), out m) || m == null || r.sharedMaterial != m) {
                        var src = r.sharedMaterial; if (src == null || !src.HasProperty("_Color")) continue;
                        m = new Material(src) { name = src.name + " (vectrex menu face)" }; r.sharedMaterial = m; done[r.GetInstanceID()] = m;
                        if (logs++ < 4) MelonLogger.Msg("menu face: " + id + " list preview / " + r.name + " - " + src.shader.name + " _Color " + src.GetColor("_Color") + " -> the placed console's off grey " + grey + ", matte");
                    }
                    if (m.GetColor("_Color") != grey) m.SetColor("_Color", grey);
                    if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 1f - Matte.Roughness);
                    if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
                }
            }
            if (done.Count > 64) { var gone = new List<int>(); foreach (var kv in done) if (kv.Value == null) gone.Add(kv.Key); foreach (var k in gone) done.Remove(k); }
        } catch (System.Exception e) { if (logs++ < 6) MelonLogger.Msg("menu face: " + e.Message); }
    }
}
}
