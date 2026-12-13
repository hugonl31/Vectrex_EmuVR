// VectrexStereo - the matte phosphor face of the CAD console's screen: the face's grey, its sheen layer and the bezel's shade layer.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// The picture stays EmuVR's own: EmuVR/Screen stays on the CAD console's phosphor (screen_mesh) with all its keywords (LCD_MODE, SUBPIXEL_MODE,
// _EMISSION, _SPECGLOSSMAP) and EmuVR's / the mod's values. Only two things change on it, on the CAD console only:
//  - its _SpecGlossMap becomes black (specular 0, smoothness 0): the face's own mirror is gone; its grey diffuse and its picture stay;
//  - the tube grey (_Color, set by the mod in OnLateUpdate) x Shade - the matte face's calibrated grey.
// The matte face's light is a separate, non-emissive layer: a child of each phosphor renderer drawing the same mesh with
// VectrexStereo/PhosphorSheen (bundle), added over it - roughness 0.55, F0 0.04, an orange peel of 0.4 mm / 1 deg, filtered against
// glitter (the peel goes flat below 4 px per cell and at grazing views) and streaks (faded at the UV border). Not on the 3D Imager picture
// (EyeHalf) and not on any other console. Off = true restores EmuVR's look: its _SpecGlossMap back, the layer hidden, the grey x 1.
using System.Collections; using System.Collections.Generic; using System.Reflection; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
// The phosphor face's grey: ours (look.txt face=1) or EmuVR's own _Color, kept per material from before it was first changed
public static class Face {
    static readonly Dictionary<int, Color> orig = new Dictionary<int, Color>(); static int logs;
    public static void Apply(Material m, Color ours) {
        if (m == null || !m.HasProperty("_Color")) return; int id = m.GetInstanceID(); var cur = m.GetColor("_Color");
        if (Overlays.Look.face) { if (!orig.ContainsKey(id)) orig[id] = cur; if (cur != ours) m.SetColor("_Color", ours); }
        else { Color o; if (orig.TryGetValue(id, out o) && cur != o) m.SetColor("_Color", o); }
        if (logs++ < 2) MelonLogger.Msg("phosphor face: " + (Overlays.Look.face ? "ours (face=1): " + ours : "EmuVR's own (face=0): " + m.GetColor("_Color")));
    }
}
public static class Matte {
    public static bool Off;
    public static float Shade = 1f, Roughness = 0.55f, F0 = 0.04f, Occl = 1f, BumpMM = 0.4f, BumpDeg = 1.0f;   // Shade: the matte face's grey factor, calibrated in the same light
    static Shader sh; static bool tried; static Material sheen; static Texture2D noSpec; static int logs;
    static readonly Dictionary<int, Texture> origSpec = new Dictionary<int, Texture>();
    static readonly Dictionary<int, Renderer> layer = new Dictionary<int, Renderer>();
    // The shade layer: VectrexStereo/PhosphorShade subtracts the part of EmuVR's diffuse that each shadow-casting light loses to the bezel;
    // its frame, _Apt and _Grey are set per console by CaseLook.
    static readonly Dictionary<int, Renderer> shadeLayer = new Dictionary<int, Renderer>(); static readonly Dictionary<int, UnityEngine.Rendering.ShadowCastingMode> castOrig = new Dictionary<int, UnityEngine.Rendering.ShadowCastingMode>(); static Shader shadeSh; static bool shadeTried; static Material shadeMat;
    static void ShadeOff(int id, Renderer r) {   // simple mode: no shade layer, the phosphor's own shadow casting as EmuVR set it
        Renderer sr; if (shadeLayer.TryGetValue(id, out sr) && sr != null && sr.enabled) sr.enabled = false;
        UnityEngine.Rendering.ShadowCastingMode c0; if (castOrig.TryGetValue(id, out c0) && r.shadowCastingMode != c0) r.shadowCastingMode = c0;
    }
    static Material Shade_() {
        if (shadeMat == null && !shadeTried) { shadeTried = true; var b = EyeHalf.Bundle(); if (b != null) shadeSh = b.LoadAsset<Shader>("Assets/Shader/VectrexPhosphorShade.shader");
            MelonLogger.Msg("phosphor shade: " + (shadeSh != null ? "the shader loaded, supported " + shadeSh.isSupported : "no PhosphorShade in the bundle - the bezel does not shade EmuVR's diffuse"));
            if (shadeSh != null && shadeSh.isSupported) shadeMat = new Material(shadeSh) { name = "vectrex_phosphor_shade" }; }
        return shadeMat;
    }
    public static float ShadeFor(Transform t) { if (!Sheet.IsCad(t)) return 1f; float s = Off || !Overlays.Look.matte || sh == null && tried ? 1f : Shade; return s * (AbsLook.simple > 0f ? AbsLook.simpleGrey : 1f); }   // simple mode: no sheen adds its light, so the grey is scaled by simplegrey to keep the powered-off grey
    static Texture firstSpec; static int copyLogs;
    static void Spec(Material m, bool on) {   // EmuVR's own _SpecGlossMap is kept per material, and the first one seen is used for copies made from ours
        if (m == null || !m.HasProperty("_SpecGlossMap")) return; var cur = m.GetTexture("_SpecGlossMap"); int mid = m.GetInstanceID();
        if (on && cur != NoSpec()) { origSpec[mid] = cur; if (firstSpec == null) firstSpec = cur; m.SetTexture("_SpecGlossMap", NoSpec()); }
        else if (!on && cur == NoSpec()) { Texture o; m.SetTexture("_SpecGlossMap", origSpec.TryGetValue(mid, out o) ? o : firstSpec); }
    }
    static Material Sheen() {
        if (sheen == null && !tried) { tried = true; var b = EyeHalf.Bundle(); if (b != null) sh = b.LoadAsset<Shader>("Assets/Shader/VectrexPhosphorSheen.shader");
            MelonLogger.Msg("matte phosphor: " + (sh != null ? "the sheen layer's shader loaded" : "no sheen shader in the bundle - EmuVR's screen stays as it is"));
            if (sh != null) sheen = new Material(sh) { name = "vectrex_phosphor_sheen" }; }
        if (sheen != null) { sheen.SetFloat("_Roughness", Roughness); sheen.SetFloat("_F0", F0); sheen.SetFloat("_Occl", Occl); sheen.SetFloat("_BumpMM", BumpMM); sheen.SetFloat("_BumpDeg", BumpDeg); sheen.SetVector("_WinMM", new Vector4(148.456f, 191.461f, 0f, 0f)); sheen.SetFloat("_AAPx", Mathf.Max(0.25f, AbsLook.peelAA));   /* the CAD phosphor's real UV span (u 0.006736 / mm, v 0.005223 / mm), so a peel cell is exactly 0.4 mm */ sheen.SetFloat("_NoEdge", PhosphorEdge.Any ? 1f : 0f); }   // no fade at the UV border when the edge layer is on: the phosphor runs on under the frame and the edge layer cuts it
        return sheen;
    }
    public static Material SheenIfOn() { return !Off && Overlays.Look.matte ? Sheen() : null; }   // the phosphor band's sheen layer (VectrexBand.cs)
    static Texture2D NoSpec() {
        if (noSpec == null) { noSpec = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "vectrex_nospec", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[16]; for (int i = 0; i < 16; i++) px[i] = new Color32(0, 0, 0, 0); noSpec.SetPixels32(px); noSpec.Apply(false, true); }
        return noSpec;
    }
    public static void Sync(List<MonoBehaviour> scs, FieldInfo fMat, FieldInfo fScreens) {
        if (fMat == null || fScreens == null) return;
        foreach (var sc in scs) {
            if (sc == null || !Sheet.IsCad(sc.transform)) continue;
            var em = fMat.GetValue(sc) as Material; var screens = fScreens.GetValue(sc) as IList; if (em == null || screens == null) continue;
            bool on = !Off && Overlays.Look.matte && Sheen() != null;   // only with matte=1 in look.txt
            bool glossy = AbsLook.simple > 0f && AbsLook.glassMode >= 1.5f;   // glassmode 2, the stock-TV way: EmuVR's own glossy screen
            Spec(em, on && !glossy);
            foreach (var s in screens) {
                var go = s as GameObject; if (go == null) continue; var r = go.GetComponent<Renderer>(); var mf = go.GetComponent<MeshFilter>();
                if (r == null || mf == null) continue;
                // EmuVR can give the renderer its own copy of the screen material (SetupScreenMaterial again): the black specular and the grey
                // go onto the material the renderer really draws too, not only onto ScreenController.screenMaterial
                var rm = r.sharedMaterial;
                if (rm != null && rm != em && rm.shader == em.shader) {
                    Spec(rm, on && !glossy);
                    if (rm.HasProperty("_Color")) { float tg = Mathf.Clamp(Overlays.Look.tube, 0f, 1f), ms = (on ? Shade : 1f) * (AbsLook.simple > 0f ? AbsLook.simpleGrey : 1f); Face.Apply(rm, new Color(0.92f * tg * ms, 0.95f * tg * ms, 1.0f * tg * ms, 1f)); }
                    if (copyLogs++ < 4) MelonLogger.Msg("matte phosphor: " + go.name + " draws its own copy of EmuVR's screen material - the matte values set on it too");
                }
                int id = r.GetInstanceID(); Renderer lr;
                bool sheenOn = on;   // the orange-peel sheen layer, also in simple mode (without the bezel term there)
                if (!layer.TryGetValue(id, out lr) || lr == null) {
                    if (!sheenOn) { ShadeOff(id, r); continue; }
                    var g = new GameObject("vectrex_phosphor_sheen"); g.layer = go.layer; g.transform.SetParent(go.transform, false);
                    g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh; lr = g.AddComponent<MeshRenderer>(); lr.sharedMaterial = sheen;
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = true; layer[id] = lr;
                    if (logs++ < 6) MelonLogger.Msg("matte phosphor: " + sc.gameObject.name + " / " + go.name + ": EmuVR's screen kept (its specular map black), the sheen layer on top - roughness " + Roughness.ToString("F2") + ", peel " + BumpMM.ToString("F1") + " mm / " + BumpDeg.ToString("F1") + " deg, grey x " + Shade.ToString("F2"));
                }
                bool vis = sheenOn && r.enabled; if (lr.enabled != vis) lr.enabled = vis;
                PeelBake.Sync(go, r, mf, rm != null ? rm : em, sheenOn);   // Vectrex_EMU's baked peel layer
                var mfl = lr.GetComponent<MeshFilter>(); if (mfl.sharedMesh != mf.sharedMesh) mfl.sharedMesh = mf.sharedMesh;
                Renderer sr; bool shOn = AbsLook.shade > 0f && AbsLook.simple <= 0f && Shade_() != null;
                {   // the phosphor casts no shadow while the bezel shades it: a convex sphere lit at a grazing angle shadows itself in Unity's shadow
                    // map and loses light where the geometry leaves it lit; EmuVR's own setting comes back with shade=0
                    UnityEngine.Rendering.ShadowCastingMode c0; if (!castOrig.TryGetValue(id, out c0)) { c0 = r.shadowCastingMode; castOrig[id] = c0; }
                    var want = shOn ? UnityEngine.Rendering.ShadowCastingMode.Off : c0; if (r.shadowCastingMode != want) r.shadowCastingMode = want;
                }
                if (!shadeLayer.TryGetValue(id, out sr) || sr == null) {
                    if (shOn) { var g2 = new GameObject("vectrex_phosphor_shade"); g2.layer = go.layer; g2.transform.SetParent(go.transform, false);
                        g2.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh; sr = g2.AddComponent<MeshRenderer>(); sr.sharedMaterial = shadeMat;
                        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; sr.receiveShadows = true; shadeLayer[id] = sr;
                        if (logs++ < 8) MelonLogger.Msg("phosphor shade: " + sc.gameObject.name + " / " + go.name + ": the bezel's shadow layer on EmuVR's diffuse"); }
                }
                if (sr != null) { bool sv = shOn && r.enabled; if (sr.enabled != sv) sr.enabled = sv; var mfs = sr.GetComponent<MeshFilter>(); if (mfs.sharedMesh != mf.sharedMesh) mfs.sharedMesh = mf.sharedMesh; }
            }
        }
    }
}
}
