// VectrexStereo - the soft edge of the CAD console's phosphor along the glass-edge trace (PhosphorEdge), and each console's phosphor sphere.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// The CAD console's phosphor (EmuVR's screen, which runs on under the frame) ends on the glass-edge trace with a soft thin blur, picture and all,
// where each eye sees it through the glass:
// a layer on the screen's own mesh, VectrexStereo/PhosphorEdge (bundle), multiplying the phosphor, its matte sheen and the 3D picture after
// they are drawn (VectrexPhosphorEdge.shader: the eye's ray refracted at the glass front onto the phosphor, the trace's mask read there).
// Only on a console whose tube has the black void "tube_surround" and no "tube_phosphor_band". The core picture's texture is clamped (the
// phosphor's uv runs past the picture's border: its edge texels, never the far side's).
using System.Collections.Generic; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class PicMaskTex {   // the glass-edge trace's mask (VectrexMask.cs) - for the edge layer and the walls' mirror
    static Texture2D t; static bool tried;
    public static Texture2D Get() {
        if (t != null || tried) return t; tried = true;
        try {
            t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true) { name = "vectrex_picture_mask", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            ImageConversion.LoadImage(t, System.Convert.FromBase64String(PicMask.PNG), true); t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear;
            MelonLogger.Msg("picture mask: " + t.width + " x " + t.height + " (the glass-edge trace, uv " + PicMask.U0 + " .. " + (PicMask.U0 + PicMask.US) + ")");
        } catch (System.Exception e) { MelonLogger.Error("picture mask: " + e.Message); t = null; }
        return t;
    }
}
public static class PhosphorEdge {
    public static float IOR = 1.5f;   // (look.txt edgeior: the glass's index for the edge's refraction; 0 = none)
    class One { public Renderer layer; public Material m; }
    static readonly Dictionary<int, One> edges = new Dictionary<int, One>(); static Shader sh; static bool tried; static int logs;
    public static bool Any { get { foreach (var o in edges.Values) if (o != null && o.m != null) return true; return false; } }
    public static Material For(MonoBehaviour sc) { One o; return sc != null && edges.TryGetValue(sc.GetInstanceID(), out o) && o != null ? o.m : null; }
    static bool T878(MonoBehaviour sc) {
        bool surround = false, band = false;
        foreach (var r in sc.GetComponentsInChildren<Renderer>(true)) { if (r.name == "tube_surround") surround = true; if (r.name == "tube_phosphor_band") band = true; }
        return surround && !band;
    }
    // called from the mod's 0.5 s tick, per screen renderer of a CAD console
    public static void Sync(MonoBehaviour sc, Renderer scr, Texture tex) {
        if (sc == null || scr == null) return; int id = sc.GetInstanceID(); One o;
        if (AbsLook.simple > 0f) IOR = 1.5f;   // simple mode: the glass's own index; look.txt refr scales the glass's apparent DEPTH instead. The gap seen past the edge at a steep
        //  angle is the phosphor 4..13 mm behind the glass; refraction narrows it (a lower index makes it wider).
        if (!edges.TryGetValue(id, out o)) {
            o = null;
            if (T878(sc)) {
                if (sh == null && !tried) { tried = true; var b = EyeHalf.Bundle(); if (b != null) sh = b.LoadAsset<Shader>("Assets/Shader/VectrexPhosphorEdge.shader"); MelonLogger.Msg("phosphor edge: shader " + (sh != null ? sh.name + ", supported " + sh.isSupported : "not in the bundle")); }
                if (sh != null) {
                    o = new One { m = new Material(sh) { name = "vectrex_phosphor_edge" } };
                    o.m.SetTexture("_Mask", PicMaskTex.Get()); o.m.SetVector("_MaskR", new Vector4(PicMask.U0, PicMask.US, 0f, 0f));
                    o.m.SetVector("_PhS", Inner.Of(scr.transform.root)); o.m.SetVector("_GlS", new Vector4(0.026f, 0.008f, -693.575f, 700.0f));
                    o.m.SetVector("_UA", new Vector4(0.0067360f, 0.0000046f, 0.499976f, 0f)); o.m.SetVector("_VA", new Vector4(-0.0000036f, 0.0052230f, 0.499986f, 0f));
                    var g = new GameObject("vectrex_phosphor_edge"); g.layer = scr.gameObject.layer; g.transform.SetParent(scr.transform, false);
                    g.AddComponent<MeshFilter>().sharedMesh = scr.GetComponent<MeshFilter>().sharedMesh; o.layer = g.AddComponent<MeshRenderer>(); o.layer.sharedMaterial = o.m;
                    o.layer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; o.layer.receiveShadows = false;
                    o.layer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; o.layer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    MelonLogger.Msg("phosphor edge: " + sc.gameObject.name + " - the phosphor, its sheen and the picture end on the glass-edge trace (soft, refracted, n " + IOR + ")");
                }
            }
            edges[id] = o;
        }
        if (o == null) return;
        o.m.SetFloat("_IOR", IOR); Inner.Set(o.m, scr.transform.root);
        if (AbsLook.simple > 0f) {   // refr k: the phosphor sphere k of the way from the glass's sphere to its true place - the glass's depth x k, the gap at a steep angle ~ x k
            float k = Mathf.Clamp(AbsLook.refr, 0.02f, 1f); var gs = new Vector4(0.026f, 0.008f, -693.575f, 700.0f); o.m.SetVector("_PhS", Vector4.Lerp(gs, Inner.Of(scr.transform.root), k)); }
        var mf = o.layer.GetComponent<MeshFilter>(); var smf = scr.GetComponent<MeshFilter>(); if (smf != null && mf.sharedMesh != smf.sharedMesh) mf.sharedMesh = smf.sharedMesh;
        if (o.layer.enabled != scr.enabled) o.layer.enabled = scr.enabled;   // (also back on after simple = 0)
        if (tex != null && tex.wrapMode != TextureWrapMode.Clamp) { tex.wrapMode = TextureWrapMode.Clamp; if (logs++ < 3) MelonLogger.Msg("phosphor edge: the core picture clamped at its border (" + tex.width + " x " + tex.height + ")"); }
    }
}
public static partial class Inner {   // the aspheric inner surface for PhosphorEdge / CaseABS (its data: the generated VectrexInner.cs)
    // Two live consoles may have different tubes: each console's own phosphor sphere comes from its marker child
    //  "vectrex_phs <x> <y> <z> <R>" (window frame, mm, written by the Unity build); without one, VectrexInner.cs's PhS.
    static readonly System.Collections.Generic.Dictionary<int, Vector4> ofRoot = new System.Collections.Generic.Dictionary<int, Vector4>();
    public static Vector4 Of(Transform root) {
        if (root == null) return PhS; Vector4 v; int id = root.GetInstanceID(); if (ofRoot.TryGetValue(id, out v)) return v; v = PhS; string src = "the mod's own (VectrexInner.cs)";
        foreach (var tr in root.GetComponentsInChildren<Transform>(true)) if (tr.name.StartsWith("vectrex_phs ")) {
            var p = tr.name.Split(' '); float a, b, c, d; var ci = System.Globalization.CultureInfo.InvariantCulture; var ns = System.Globalization.NumberStyles.Float;
            if (p.Length == 5 && float.TryParse(p[1], ns, ci, out a) && float.TryParse(p[2], ns, ci, out b) && float.TryParse(p[3], ns, ci, out c) && float.TryParse(p[4], ns, ci, out d)) { v = new Vector4(a, b, c, d); src = "its own (" + tr.name + ")"; } break; }
        ofRoot[id] = v; MelonLogger.Msg("phosphor sphere: " + root.name + " - " + src + ": centre (" + v.x.ToString("0.0000") + ", " + v.y.ToString("0.0000") + ", " + v.z.ToString("0.0000") + ") mm, R " + v.w.ToString("0.000") + " mm"); return v;
    }
    public static void Set(Material m, Transform root) { if (m == null) return; m.SetVector("_Inner", new Vector4(T0, T1, 0f, 0f)); m.SetVector("_PhS", Of(root)); }
    public static void Set(Material m) {
        if (m == null) return; m.SetVector("_Inner", new Vector4(T0, T1, 0f, 0f)); m.SetVector("_PhS", PhS);   // the phosphor sphere from VectrexInner.cs; disabled: m.SetFloatArray("_RT", RT); m.SetVector("_GlS", new Vector4(0.026f, 0.008f, -693.575f, 700.0f));
    }
}
}
