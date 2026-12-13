// VectrexStereo - test aid: logs the cameras' post-processing (runs only when UserData\VectrexStereo_ppprobe.txt exists).
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// Writes each PostProcessVolume's profile, its effects and their settings (auto exposure, bloom, colour grading) into the log, to explain
// why the time of day changes the vectors' brightness: at 25 s and again after the clock is set to night (45 s) and day (65 s); then EmuVR quits.
using System; using System.Collections; using System.Linq; using System.Reflection;
using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class PostProbe {
    static float t0 = -1; static int stage; static bool armed;
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static Type T(string n) { foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { var t = a.GetType(n); if (t != null) return t; } return null; }
    public static void Tick() {
        // one run per trigger, desktop only: the trigger is deleted the moment it is seen, and a VR start never runs it (a left-over trigger
        //  would otherwise run the probe in a VR session and close EmuVR)
        if (!armed) {
            if (!System.IO.File.Exists("UserData/VectrexStereo_ppprobe.txt")) return;
            try { System.IO.File.Delete("UserData/VectrexStereo_ppprobe.txt"); } catch { }
            if (UnityEngine.XR.XRSettings.enabled) { MelonLoader.MelonLogger.Msg("ppprobe: trigger found in a VR session - deleted, not run"); return; }
            armed = true;
        }
        if (t0 < 0) t0 = Time.unscaledTime; float t = Time.unscaledTime - t0;
        if (stage == 0 && t > 25) { stage = 1; Dump("start"); PowerOn(); }
        if (stage == 1 && t > 30) { stage = 7; Screen("on, day"); }
        if (stage == 7 && t > 33) { stage = 2; Lights(false); }
        if (stage == 2 && t > 41) { stage = 3; Screen("lights off"); }
        if (stage == 3 && t > 43) { stage = 4; Lights(true); }
        if (stage == 4 && t > 51) { stage = 8; Screen("lights on"); SetTime(0f); }
        if (stage == 8 && t > 60) { stage = 5; Screen("night"); Application.Quit(); }
    }
    static void PowerOn() {
        foreach (var o in UnityEngine.Object.FindObjectsOfType(T("GameSystemState"))) { var c = o as Component; if (!c.name.Contains(Sheet.CONSOLE)) continue;
            c.GetType().GetMethod("InternalPower", F, null, new[] { typeof(bool) }, null).Invoke(c, new object[] { true }); MelonLogger.Msg("ppprobe: switched on"); }
    }
    static void Lights(bool on) {
        var fc = T("FanController"); var inst = fc != null ? fc.GetField("Instance", F).GetValue(null) : null; var pl = fc != null ? fc.GetProperty("LightEnabled", F) : null;
        if (inst != null && pl != null) pl.SetValue(inst, on, null); MelonLogger.Msg("ppprobe: room light " + (on ? "on" : "off"));
    }
    static void SetTime(float v) { var tm = T("TimeManager"); var p = tm != null ? tm.GetProperty("Time", F) : null; if (p != null) p.SetValue(null, v, null); MelonLogger.Msg("ppprobe: time set to " + v); }
    static string Val(object v) {
        if (v == null) return "null";
        var vf = v.GetType().GetField("value", F); var of = v.GetType().GetField("overrideState", F);
        if (vf != null) return vf.GetValue(v) + (of != null ? ((bool) of.GetValue(v) ? "" : " (not set)") : "");
        return v.ToString();
    }
    static int shot;
    static void Screen(string when) {
        try {
            var sct = T("ScreenController"); var fm = sct.GetField("screenMaterial", F);
            foreach (var o in UnityEngine.Object.FindObjectsOfType(sct)) {
                var sc = o as Component; if (!sc.name.Contains(Sheet.CONSOLE)) continue;
                var m = fm.GetValue(sc) as Material;
                var sm = sc.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "screen_mesh");
                if (m != null && when == "start") {
                    MelonLogger.Msg("ppprobe: screen shader " + m.shader.name + ", keywords " + string.Join(" ", m.shaderKeywords));
                    foreach (var pn in new[] { "_Color", "_MainTex", "_EmissionMap", "_Glossiness", "_Metallic", "_SpecColor", "_OcclusionStrength", "_BumpMap", "_Mode", "_Brightness", "_Contrast", "_Gamma" })
                        if (m.HasProperty(pn)) { string v; try { v = pn.EndsWith("Tex") || pn.EndsWith("Map") ? (m.GetTexture(pn) != null ? m.GetTexture(pn).name + " " + m.GetTexture(pn).width + "x" + m.GetTexture(pn).height : "none") : pn.Contains("Color") ? m.GetColor(pn).ToString() : m.GetFloat(pn).ToString("F3"); } catch { v = "?"; } MelonLogger.Msg("ppprobe:   " + pn + " = " + v); }
                    var r = sc.GetComponentsInChildren<Renderer>(true).FirstOrDefault(x => x.name == "screen_mesh");
                    if (r != null) MelonLogger.Msg("ppprobe: screen renderer probes " + r.lightProbeUsage + ", reflections " + r.reflectionProbeUsage + ", shadows receive " + r.receiveShadows);
                }
                MelonLogger.Msg("ppprobe " + when + ": screen material emission " + (m != null && m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor").ToString() : "?") + ", the screen's renderer uses " + (sm != null ? sm.sharedMaterial.name + " emission " + (sm.sharedMaterial.HasProperty("_EmissionColor") ? sm.sharedMaterial.GetColor("_EmissionColor").ToString() : "-") + ", same as EmuVR's: " + (sm.sharedMaterial == m) : "no screen_mesh"));
                if (sm != null) {
                    var go = new GameObject("ppcam"); var cam = go.AddComponent<Camera>(); var rt = new RenderTexture(600, 600, 24, RenderTextureFormat.ARGBHalf); cam.targetTexture = rt; cam.allowHDR = true; cam.stereoTargetEye = StereoTargetEyeMask.None; cam.nearClipPlane = 0.02f; cam.fieldOfView = 40;
                    var c = sm.bounds.center; var fwd = sc.transform.forward; go.transform.position = c + fwd * 0.6f; go.transform.LookAt(c, Vector3.up); cam.Render();
                    var tex = new Texture2D(600, 600, TextureFormat.RGBAHalf, false); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 600, 600), 0, 0); RenderTexture.active = null;
                    float mx = 0; double sum = 0; int n = 0; foreach (var px in tex.GetPixels()) { float v = Mathf.Max(px.r, Mathf.Max(px.g, px.b)); if (v > mx) mx = v; if (v > 0.2f) { sum += v; n++; } }
                    var ldr = new Texture2D(600, 600, TextureFormat.RGB24, false); ldr.SetPixels(tex.GetPixels().Select(px => new Color(Mathf.Clamp01(px.r), Mathf.Clamp01(px.g), Mathf.Clamp01(px.b))).ToArray()); ldr.Apply();
                    System.IO.File.WriteAllBytes("UserData/ppprobe_" + (shot++) + "_" + when.Replace(" ", "_").Replace(",", "") + ".png", ImageConversion.EncodeToPNG(ldr));
                    MelonLogger.Msg("ppprobe " + when + ": the screen in HDR - brightest " + mx.ToString("F2") + ", mean of the lit " + (n > 0 ? (sum / n).ToString("F2") : "-") + " over " + n + " px");
                    // (and the walls close up, from the side and from above-left: their reflections)
                    foreach (var off in new[] { new Vector3(0.18f, 0.05f, 0), new Vector3(-0.12f, 0.12f, 0) }) {
                        var o2 = sc.transform.TransformDirection(off); go.transform.position = c + fwd * 0.32f + o2; go.transform.LookAt(c + o2 * 0.15f, Vector3.up); cam.fieldOfView = 34; cam.Render();
                        RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 600, 600), 0, 0); RenderTexture.active = null;
                        var l2 = new Texture2D(600, 600, TextureFormat.RGB24, false); l2.SetPixels(tex.GetPixels().Select(px => new Color(Mathf.Clamp01(px.r), Mathf.Clamp01(px.g), Mathf.Clamp01(px.b))).ToArray()); l2.Apply();
                        System.IO.File.WriteAllBytes("UserData/ppprobe_" + (shot++) + "_" + when.Replace(" ", "_").Replace(",", "") + "_walls.png", ImageConversion.EncodeToPNG(l2));
                    }
                    UnityEngine.Object.Destroy(go); rt.Release();
                }
            }
        } catch (Exception e) { MelonLogger.Error("ppprobe screen: " + e); }
    }
    static void Dump(string when) {
        Screen(when);
        try {
            foreach (var cam in Camera.allCameras) MelonLogger.Msg("ppprobe " + when + ": camera " + cam.name + " hdr " + cam.allowHDR + " enabled " + cam.enabled + " comps " + string.Join(",", cam.GetComponents<Component>().Select(c => c.GetType().Name).ToArray()));
            var tVol = T("UnityEngine.Rendering.PostProcessing.PostProcessVolume");
            if (tVol == null) { MelonLogger.Msg("ppprobe: no PostProcessing v2"); return; }
            foreach (var o in UnityEngine.Object.FindObjectsOfType(tVol)) {
                var vol = o as Component; var prof = (tVol.GetField("sharedProfile", F) ?? tVol.GetField("profile", F)).GetValue(vol);
                MelonLogger.Msg("ppprobe " + when + ": volume " + vol.name + " global " + tVol.GetField("isGlobal", F).GetValue(vol) + " weight " + tVol.GetField("weight", F).GetValue(vol) + " enabled " + ((Behaviour) vol).enabled + " profile " + prof);
                if (prof == null) continue;
                var settings = prof.GetType().GetField("settings", F).GetValue(prof) as IList;
                foreach (var s in settings) {
                    var en = s.GetType().GetField("enabled", F).GetValue(s);
                    var fields = s.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public).Where(f => f.Name != "enabled" && f.Name != "active").Select(f => f.Name + "=" + Val(f.GetValue(s)));
                    MelonLogger.Msg("ppprobe " + when + ":   " + s.GetType().Name + " enabled " + Val(en) + ": " + string.Join(", ", fields.ToArray()));
                }
            }
            var tLayer = T("UnityEngine.Rendering.PostProcessing.PostProcessLayer");
            if (tLayer != null) foreach (var o in UnityEngine.Object.FindObjectsOfType(tLayer)) MelonLogger.Msg("ppprobe " + when + ": layer on " + ((Component) o).name + " enabled " + ((Behaviour) o).enabled);
        } catch (Exception e) { MelonLogger.Error("ppprobe: " + e); }
    }
}
}
