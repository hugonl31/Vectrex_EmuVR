// VectrexStereo - test aid: the room-light survey (runs only when UserData\VectrexStereo_lightsurvey.txt exists).
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// Steps through EmuVR's time of day (TimeManager.Time 0..1) and its ceiling light (FanController.LightEnabled) and logs the light the
// room's probes give the Vectrex's screen each time (as the overlay shader's ShadeSH9 sees it); then EmuVR quits.
using System; using System.Reflection; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class LightSurvey {
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static Type T(string n) { foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { var t = a.GetType(n); if (t != null) return t; } return null; }
    static float t0 = -1, next; static int step = -1; static Transform at; static object time0, light0;
    static readonly float[] TIMES = { 0.0f, 0.25f, 0.375f, 0.5f, 0.625f, 0.75f, 0.875f };
    public static float Lum(Vector3 pos, Vector3 n) {
        UnityEngine.Rendering.SphericalHarmonicsL2 sh; LightProbes.GetInterpolatedProbe(pos, null, out sh);
        var c = new Color[2]; sh.Evaluate(new[] { n, -n }, c);
        return Mathf.Max(Mathf.Max(c[0].r, Mathf.Max(c[0].g, c[0].b)), Mathf.Max(c[1].r, Mathf.Max(c[1].g, c[1].b)));
    }
    public static void Tick() {
        if (!System.IO.File.Exists("UserData/VectrexStereo_lightsurvey.txt")) return;
        try {
            if (t0 < 0) t0 = Time.unscaledTime;
            if (at == null) { foreach (Transform t in UnityEngine.Object.FindObjectsOfType<Transform>()) if (t.name == Overlays.SOCKET) at = t;
                              if (at == null) { if (Time.unscaledTime - t0 > 120) Application.Quit(); return; } next = Time.unscaledTime + 8; return; }
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + 4f;
            var tm = T("TimeManager"); var pTime = tm != null ? tm.GetProperty("Time", F) : null;
            var fc = T("FanController"); var inst = fc != null ? fc.GetField("Instance", F).GetValue(null) : null; var pLight = fc != null ? fc.GetProperty("LightEnabled", F) : null;
            if (step == -1) { time0 = pTime != null ? pTime.GetValue(null, null) : null; light0 = inst != null && pLight != null ? pLight.GetValue(inst, null) : null;
                              MelonLogger.Msg("light survey: time now " + time0 + ", ceiling light " + light0 + ", here " + Lum(at.position, -at.forward).ToString("F3")); }
            else {
                int ti = step / 2; bool lit = step % 2 == 0;
                MelonLogger.Msg("light survey: time " + TIMES[ti].ToString("F3") + " ceiling light " + lit + " -> " + Lum(at.position, at.forward).ToString("F3")
                    + " (ambient probe " + AmbLum(at.forward).ToString("F3") + ")");
            }
            step++;
            if (step >= TIMES.Length * 2) {
                if (pTime != null && time0 != null) pTime.SetValue(null, time0, null); if (inst != null && pLight != null && light0 != null) pLight.SetValue(inst, light0, null);
                MelonLogger.Msg("light survey: done"); Application.Quit(); return;
            }
            if (pTime != null) pTime.SetValue(null, TIMES[step / 2], null);
            if (inst != null && pLight != null) pLight.SetValue(inst, step % 2 == 0, null);
        } catch (Exception e) { MelonLogger.Error("light survey: " + (e.InnerException ?? e)); Application.Quit(); }
    }
    static float AmbLum(Vector3 n) { var c = new Color[1]; RenderSettings.ambientProbe.Evaluate(new[] { n }, c); return Mathf.Max(c[0].r, Mathf.Max(c[0].g, c[0].b)); }
}
}
