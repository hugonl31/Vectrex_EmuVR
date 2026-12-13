// VectrexStereo - raw2d: the CAD console's 2D picture exactly as the Vectrex_EMU core delivers it.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// The picture is drawn by our plain unlit screen shader (VectrexStereo/Screen with _Stereo 0: the whole core frame, x EmuVR's own screen
// light level - 1.0 - and 0 until the core's picture is there), in place of EmuVR/Screen (its LCD / subpixel mask, distance filtering and
// lit grey face change the picture). The 3D Imager keeps its own eye-half path (EyeHalf). raw2d=0 in look.txt gives EmuVR's material back.
// Only on the CAD console; other consoles keep EmuVR's.
using System.Collections; using System.Collections.Generic; using System.Reflection; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class Raw {
    static readonly Dictionary<int, Material> mine = new Dictionary<int, Material>(), emuvr = new Dictionary<int, Material>(); static int logs;
    static bool Ours(Material m) { return m != null && m.shader != null && m.shader.name.StartsWith("VectrexStereo/"); }
    public static void Sync(List<MonoBehaviour> scs, FieldInfo fMat, FieldInfo fScreens, FieldInfo fTex) {
        if (fMat == null || fScreens == null || fTex == null) return;
        foreach (var sc in scs) {
            if (sc == null || !Sheet.IsCad(sc.transform)) continue;
            var em = fMat.GetValue(sc) as Material; var screens = fScreens.GetValue(sc) as IList; var tex = fTex.GetValue(sc) as Texture; if (screens == null) continue;
            float level = em != null && em.HasProperty("_EmissionColor") ? em.GetColor("_EmissionColor").maxColorComponent : 0f;   // (EmuVR's screen light: 1.0 live, 0 before the picture is there)
            foreach (var s in screens) {
                var go = s as GameObject; if (go == null) continue; var r = go.GetComponent<Renderer>(); if (r == null) continue;
                var eye = go.GetComponent<EyeHalf>(); if (eye != null && eye.enabled) continue;   // (the 3D Imager: its own eye-half path)
                int id = r.GetInstanceID(); Material m;
                if (Overlays.Look.raw2d) {
                    if (!mine.TryGetValue(id, out m) || m == null) {
                        var sh = EyeHalf.LoadShader(); if (sh == null) continue;
                        m = new Material(sh) { name = "vectrex_raw_screen" }; m.SetFloat("_Stereo", 0f); m.SetFloat("_Swap", 0f); mine[id] = m;
                        if (logs++ < 4) MelonLogger.Msg("raw picture: " + sc.gameObject.name + " / " + go.name + " - the core's frame as it is (VectrexStereo/Screen, whole frame, x EmuVR's screen light), EmuVR/Screen set aside (raw2d=1)");
                    }
                    if (r.sharedMaterial != m) { if (!Ours(r.sharedMaterial)) emuvr[id] = r.sharedMaterial; r.sharedMaterial = m; }
                    if (tex != null && m.mainTexture != tex) m.mainTexture = tex;
                    if (m.GetFloat("_Gain") != level) m.SetFloat("_Gain", level);
                } else if (mine.TryGetValue(id, out m) && r.sharedMaterial == m) {
                    Material o; if (emuvr.TryGetValue(id, out o) && o != null) r.sharedMaterial = o; else if (em != null) r.sharedMaterial = em;
                    if (logs++ < 8) MelonLogger.Msg("raw picture: " + go.name + " - EmuVR's screen material back (raw2d=0)");
                }
            }
        }
    }
}
}
