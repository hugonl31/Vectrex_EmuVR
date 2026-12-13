// VectrexStereo - reflection occlusion: the CAD console's own shape blocks the room probe's reflection and the window spot's highlights.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// Without this nearly every surface reflects the sun even when the sun is behind the console: EmuVR's room probe [Main] has no occlusion
// (Unity's deferred reflections darken it only by the G-buffer occlusion), and its Window Light spot has shadow strength 0.6.
// 1. The probe term: a bake of the exact CAD model's mirror visibility per direction as real SH order 3 (16 coefficients, object space),
//    packed as UserData/VectrexStereo/vxreflocc.bin (format VXR3):
//    - the case meshes: four RGBAHalf textures each in the mesh's wear-map chart UV (property block _VxSHMode 1, _VxSH0.._VxSH3); the six with triangles
//      that have no chart (UV2 (0, 0): the shell's upper bezel strip, parts of the raisers / panel / slot / back / bay) also get their per-vertex
//      coefficients as streams TEXCOORD3..6, which the shader uses on those triangles alone (and, where the file has them, voxel boxes in a 3D atlas);
//    - case_black, tube_surround and the plugs: 16 floats per vertex as Renderer.additionalVertexStreams TEXCOORD3..6 (mode 2), with the mesh's own
//      positions (UGC meshes are not readable at runtime, so the file carries their float32 positions; the plugs' two-sided copy is the mod's own
//      and readable - its second half, the inside, gets 0: closed);
//    - the front panel words and the volume arc: four textures over the object x / y grid (mode 3).
//    The shaders (VxReflOcc.cginc: Vectrex/CasePlasticWear, VectrexStereo/CaseABS, Vectrex/CasePlasticWords2RO, Vectrex/CaseBlackRO, Vectrex/StandardRO)
//    apply vis = saturate(sum k_l c_lm Y_lm(R)) to the probe term only. The plugs get per-renderer copies of their Standard materials on
//    Vectrex/StandardRO; the words' and the black parts' UGC materials are swapped to their RO copies.
// 2. The spot: GraphicsSettings' deferred light shader -> Hidden/VxDeferredShading (Unity 2018.4's own + our pixels' specular at full shadow
//    strength); our shaders flag their pixels while it is set.
// look.txt: reflocc (1; 0 = off, every shader back to its look before), spotspec (1; 0 = Unity's own deferred light shader back, no flag),
// refllobe (0 = the mirror visibility, the bake's fit target; 1 = GGX band factors per mesh, where the data file has them).
using System; using System.Collections.Generic; using MelonLoader; using UnityEngine; using UnityEngine.Rendering;
namespace VectrexStereo {
public static class ReflOcc {
    class TexE { public string path, mesh; public int nv; public Texture2D[] t = new Texture2D[4]; public Vector4 k = Vector4.one; public VtxE v; public Texture3D[] vol; public Vector4[] boxO = new Vector4[12], boxN = new Vector4[12]; public Vector4 boxA; public int boxes; }   // v: the mesh's per-vertex coefficients for its triangles without a wear chart (null if none); vol: voxel boxes for those triangles, one 3D atlas
    class VtxE { public string path, mesh; public int nv; public Vector3[] pos; public Vector4[][] sh = new Vector4[4][]; public Vector4 k = Vector4.one; }
    static readonly List<TexE> texE = new List<TexE>(); static readonly List<VtxE> vtxE = new List<VtxE>();
    static string[] gridMeshes; static Vector4 gridST, gridK = Vector4.one; static readonly Texture2D[] gridT = new Texture2D[4]; static bool loaded, tried;
    static Shader shWords, shBlack, shStd, shDef; static MaterialPropertyBlock mpb; static float nextScan; static int logs;
    class On { public Renderer r; public int mode; public Texture2D[] t; public Vector4 k; public TexE te; }
    static readonly Dictionary<int, On> onR = new Dictionary<int, On>();
    static readonly Dictionary<int, Mesh> streamOf = new Dictionary<int, Mesh>();
    static readonly Dictionary<int, KeyValuePair<Material, Shader>> swapped = new Dictionary<int, KeyValuePair<Material, Shader>>();   // (UGC material -> its own shader)
    static readonly Dictionary<int, Material> plugCopy = new Dictionary<int, Material>(); static readonly Dictionary<int, Material> plugSrc = new Dictionary<int, Material>(); static readonly List<Renderer> plugs = new List<Renderer>();
    static bool defSet, defRefused; static BuiltinShaderMode defMode0; static Shader defShader0;
    static Texture2D HalfTex(System.IO.BinaryReader br, int w, int h, string name) {   // (w x h RGBAHalf texels, raw little-endian: the texture's own layout)
        var t = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        t.LoadRawTextureData(br.ReadBytes(w * h * 8)); t.Apply(false, true); return t;
    }
    static VtxE ReadVtx(System.IO.BinaryReader br, string path, string mesh, int nv, Vector4 k) {   // (positions float32 x 3, then per vertex 16 coefficients)
        var x = new VtxE { path = path, mesh = mesh, nv = nv, k = k, pos = new Vector3[nv] }; for (int i = 0; i < nv; i++) x.pos[i] = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle());
        for (int c = 0; c < 4; c++) x.sh[c] = new Vector4[nv]; for (int i = 0; i < nv; i++) for (int c = 0; c < 4; c++) x.sh[c][i] = V4(br); return x; }
    static Vector4 V4(System.IO.BinaryReader br) { return new Vector4(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle()); }
    static bool Load() {
        if (tried) return loaded; tried = true;
        try {
            var b = System.IO.File.ReadAllBytes("UserData/VectrexStereo/vxreflocc.bin"); var br = new System.IO.BinaryReader(new System.IO.MemoryStream(b));
            if (new string(br.ReadChars(4)) != "VXR3") throw new Exception("not VXR3"); int fver = (int) br.ReadUInt32(); int nt = (int) br.ReadUInt32(), nvx = (int) br.ReadUInt32(), ng = (int) br.ReadUInt32();
            Func<string> str = () => { int n = (int) br.ReadUInt32(); return System.Text.Encoding.UTF8.GetString(br.ReadBytes(n)); };
            for (int e = 0; e < nt; e++) { var x = new TexE { path = str(), mesh = str() }; x.nv = (int) br.ReadUInt32(); x.k = V4(br); int w = (int) br.ReadUInt32(), h = (int) br.ReadUInt32();
                for (int c = 0; c < 4; c++) x.t[c] = HalfTex(br, w, h, "vx_sh_" + x.mesh + "_" + c);
                if (br.ReadUInt32() != 0) x.v = ReadVtx(br, x.path, x.mesh, x.nv, x.k);
                if (fver >= 2 && br.ReadUInt32() != 0) { x.boxes = (int) br.ReadUInt32(); for (int k = 0; k < x.boxes; k++) { x.boxO[k] = V4(br); x.boxN[k] = V4(br); } x.boxA = V4(br);
                    int nx = (int) x.boxA.x, ny = (int) x.boxA.y, nz = (int) x.boxA.z; x.vol = new Texture3D[4];
                    for (int c = 0; c < 4; c++) { var px = new Color[nx * ny * nz]; for (int i = 0; i < px.Length; i++) px[i] = new Color(Mathf.HalfToFloat(br.ReadUInt16()), Mathf.HalfToFloat(br.ReadUInt16()), Mathf.HalfToFloat(br.ReadUInt16()), Mathf.HalfToFloat(br.ReadUInt16()));
                        var t3 = new Texture3D(nx, ny, nz, TextureFormat.RGBAHalf, false) { name = "vx_shv_" + x.mesh + "_" + c, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear }; t3.SetPixels(px); t3.Apply(false, true); x.vol[c] = t3; } }
                texE.Add(x); }
            for (int e = 0; e < nvx; e++) { string pa = str(), me = str(); int nv = (int) br.ReadUInt32(); var k = V4(br); vtxE.Add(ReadVtx(br, pa, me, nv, k)); }
            if (ng > 0) { int nm = (int) br.ReadUInt32(); gridMeshes = new string[nm]; for (int i = 0; i < nm; i++) gridMeshes[i] = str(); gridK = V4(br); gridST = V4(br);
                int w = (int) br.ReadUInt32(), h = (int) br.ReadUInt32(); for (int c = 0; c < 4; c++) gridT[c] = HalfTex(br, w, h, "vx_sh_grid_" + c); }
            var wb = Wear.WearBundle();
            if (wb != null) { shWords = wb.LoadAsset<Shader>("Assets/Shader/VectrexCasePlasticWords2RO.shader"); shBlack = wb.LoadAsset<Shader>("Assets/Shader/VectrexCaseBlackRO.shader"); shStd = wb.LoadAsset<Shader>("Assets/Shader/VectrexStandardRO.shader"); shDef = wb.LoadAsset<Shader>("Assets/Shader/VxDeferredShading.shader"); }
            loaded = true;
            MelonLogger.Msg("reflocc: SH visibility - " + texE.Count + " textured meshes, " + vtxE.Count + " per-vertex meshes" + (gridMeshes != null ? ", the decals' grid " + gridT[0].width + " x " + gridT[0].height : "") + "; shaders words " + Ok(shWords) + ", black " + Ok(shBlack) + ", standard " + Ok(shStd) + ", deferred " + Ok(shDef)
                + "; EmuVR deferred shading " + GraphicsSettings.GetShaderMode(BuiltinShaderType.DeferredShading) + ", deferred reflections " + GraphicsSettings.GetShaderMode(BuiltinShaderType.DeferredReflections));
        } catch (Exception e) { MelonLogger.Msg("reflocc: no bake - " + e.Message); }
        return loaded;
    }
    static string Ok(Shader s) { return s == null ? "MISSING" : s.isSupported ? "ok" : "unsupported"; }
    static string PathOf(Transform t, Transform root) { var l = new List<string>(); for (; t != null && t != root; t = t.parent) l.Add(t.name); l.Reverse(); return string.Join("/", l.ToArray()); }
    static bool PathIs(string path, string ep) { return path == ep || path.EndsWith("/" + ep); }
    static void Deferred() {   // (spotspec: our deferred light shader in, or Unity's own back)
        bool want = AbsLook.spotSpec > 0f && shDef != null && shDef.isSupported && !defRefused;
        if (want && !defSet) {
            defMode0 = GraphicsSettings.GetShaderMode(BuiltinShaderType.DeferredShading); defShader0 = GraphicsSettings.GetCustomShader(BuiltinShaderType.DeferredShading);
            if (defMode0 == BuiltinShaderMode.UseCustom && defShader0 != null && defShader0 != shDef && defShader0.name != "Hidden/Internal-DeferredShading") { defRefused = true; MelonLogger.Msg("reflocc: EmuVR has its own deferred light shader (" + defShader0.name + ") - spotspec not applied"); return; }
            GraphicsSettings.SetCustomShader(BuiltinShaderType.DeferredShading, shDef); GraphicsSettings.SetShaderMode(BuiltinShaderType.DeferredShading, BuiltinShaderMode.UseCustom); defSet = true;
            MelonLogger.Msg("reflocc: spotspec on - the deferred light shader is " + shDef.name + " (was " + defMode0 + (defShader0 != null ? " / " + defShader0.name : "") + ")");
        } else if (!want && defSet) {
            GraphicsSettings.SetShaderMode(BuiltinShaderType.DeferredShading, defMode0); GraphicsSettings.SetCustomShader(BuiltinShaderType.DeferredShading, defShader0); defSet = false;
            MelonLogger.Msg("reflocc: spotspec off - Unity's deferred light shader back (" + defMode0 + ")");
        }
    }
    static void Swap(Material m, Shader to, bool on, string where) {   // (a UGC material onto its RO copy, or back)
        if (m == null || to == null || !to.isSupported) return; int id = m.GetInstanceID(); KeyValuePair<Material, Shader> kv;
        if (on) { if (m.shader == to) return; if (!swapped.ContainsKey(id)) swapped[id] = new KeyValuePair<Material, Shader>(m, m.shader); int q = m.renderQueue; m.shader = to; m.renderQueue = q; if (logs++ < 40) MelonLogger.Msg("reflocc: " + where + " / " + m.name + " -> " + to.name); }
        else if (swapped.TryGetValue(id, out kv) && m.shader == to) { int q = m.renderQueue; m.shader = kv.Value; m.renderQueue = q; }
    }
    static void PlugMats(Renderer r, bool on) {   // (the plug's Standard materials: copies of its own on Vectrex/StandardRO for this renderer alone - EmuVR's controller shares them)
        var cur = r.sharedMaterials; bool ch = false;
        for (int i = 0; i < cur.Length; i++) { var m = cur[i]; if (m == null) continue; Material o;
            if (on) { if (m.shader == shStd) continue; if (m.shader == null || !(m.shader.name == "Standard" || m.shader.name == "Instancing/Standard")) continue;
                if (!plugCopy.TryGetValue(m.GetInstanceID(), out o) || o == null) { o = new Material(m) { name = m.name + "_vxro" }; int q = m.renderQueue; o.shader = shStd; o.renderQueue = q; plugCopy[m.GetInstanceID()] = o; plugSrc[o.GetInstanceID()] = m; }
                cur[i] = o; ch = true; }
            else if (plugSrc.TryGetValue(m.GetInstanceID(), out o) && o != null) { cur[i] = o; ch = true; } }
        if (ch) { r.sharedMaterials = cur; if (logs++ < 40) MelonLogger.Msg("reflocc: plug " + PathOf(r.transform, r.transform.root) + " - materials " + (on ? "on Vectrex/StandardRO (its own copies)" : "back to EmuVR's")); }
    }
    static Mesh Stream(VtxE e, Mesh m) {   // (positions = the mesh's own; TEXCOORD3..6 = the 16 SH coefficients. The plug's two-sided copy: its second half = the inside, 0 = closed)
        int nv = e.nv; Vector3[] pos = e.pos; var ch = new List<Vector4>[4]; for (int c = 0; c < 4; c++) ch[c] = new List<Vector4>(e.sh[c]);
        if (m.vertexCount == nv * 2 && m.isReadable) { pos = m.vertices; float dmax = 0f; for (int i = 0; i < nv; i++) dmax = Mathf.Max(dmax, (pos[i] - e.pos[i]).magnitude);
            if (dmax > 1e-5f) { MelonLogger.Msg("reflocc: " + m.name + " - its vertices are not the bake's (max " + dmax + " m): skipped"); return null; }
            for (int c = 0; c < 4; c++) for (int i = 0; i < nv; i++) ch[c].Add(Vector4.zero); }
        else if (m.vertexCount != nv) return null;
        var s = new Mesh { name = m.name + "_vxsh" }; if (pos.Length > 65000) s.indexFormat = IndexFormat.UInt32; s.vertices = pos; for (int c = 0; c < 4; c++) s.SetUVs(3 + c, ch[c]); s.bounds = m.bounds; s.UploadMeshData(true); return s;
    }
    static void Scan(IEnumerable<MonoBehaviour> consoles, bool on) {
        var gone = new List<int>(); foreach (var kv in onR) if (kv.Value.r == null) gone.Add(kv.Key); foreach (var id in gone) { onR.Remove(id); streamOf.Remove(id); }
        plugs.RemoveAll(x => x == null);
        foreach (var sc in consoles) {
            if (sc == null || !Sheet.IsCad(sc.transform)) continue; var root = sc.transform.root;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) {
                var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue; var mesh = mf.sharedMesh; string mn = mesh.name, path = PathOf(r.transform, root); int id = r.GetInstanceID();
                if (gridMeshes != null && Array.IndexOf(gridMeshes, mn) >= 0) { if (!onR.ContainsKey(id)) { onR[id] = new On { r = r, mode = 3, t = gridT, k = gridK }; MelonLogger.Msg("reflocc: " + path + " (" + mn + ") - the panel grid's SH"); }
                    foreach (var m in r.sharedMaterials) if (m != null && m.shader != null && (m.shader.name == "Vectrex/CasePlasticWords2" || m.shader == shWords)) Swap(m, shWords, on, path); continue; }
                TexE te = null; foreach (var x in texE) if (x.mesh == mn && PathIs(path, x.path) && mesh.vertexCount == x.nv) { te = x; break; }
                if (te != null) { if (!onR.ContainsKey(id)) { onR[id] = new On { r = r, mode = 1, t = te.t, k = te.k, te = te }; MelonLogger.Msg("reflocc: " + path + " (" + mn + ", " + mesh.vertexCount + " v) - SH textures " + te.t[0].width + " x " + te.t[0].height + (te.v != null ? " + per-vertex SH on TEXCOORD3..6 for its triangles without a chart" : "") + (te.vol != null ? " + " + te.boxes + " voxel boxes (atlas " + te.vol[0].width + " x " + te.vol[0].height + " x " + te.vol[0].depth + ") for them" : "")); }
                    if (te.v != null) { Mesh st0; if (!streamOf.TryGetValue(id, out st0) || st0 == null || st0.vertexCount != mesh.vertexCount) { var s0 = Stream(te.v, mesh); if (s0 != null) { r.additionalVertexStreams = s0; streamOf[id] = s0; } } else if (r.additionalVertexStreams != st0) r.additionalVertexStreams = st0; }
                    continue; }
                VtxE ve = null; string bn = mn.EndsWith("_2s") ? mn.Substring(0, mn.Length - 3) : mn;
                foreach (var x in vtxE) if (x.mesh == bn && PathIs(path, x.path) && (mesh.vertexCount == x.nv || mesh.vertexCount == x.nv * 2)) { ve = x; break; }
                if (ve == null) continue;
                Mesh st;
                if (!streamOf.TryGetValue(id, out st) || st == null || st.vertexCount != mesh.vertexCount) {
                    var s = Stream(ve, mesh); if (s == null) continue; r.additionalVertexStreams = s; streamOf[id] = s; onR[id] = new On { r = r, mode = 2, t = null, k = ve.k };
                    MelonLogger.Msg("reflocc: " + path + " (" + mn + ", " + mesh.vertexCount + " v) - SH per vertex on TEXCOORD3..6" + (mesh.vertexCount != ve.nv ? " (two-sided: the inside closed)" : ""));
                } else if (r.additionalVertexStreams != st) r.additionalVertexStreams = st;
                if (ve.mesh == "ctl_de9_plug") { if (!plugs.Contains(r)) plugs.Add(r); }
                if (ve.mesh == "case_black" || ve.mesh == "tube_surround") foreach (var m in r.sharedMaterials) if (m != null && m.shader != null && (m.shader.name == "Vectrex/CaseBlack" || m.shader == shBlack)) Swap(m, shBlack, on, path);
            }
        }
    }
    public static void Tick(IEnumerable<MonoBehaviour> consoles) {
        try {
            if (!Load()) return;
            bool on = AbsLook.reflOcc > 0f || AbsLook.spotSpec > 0f;   // (the RO shaders: either part wants them)
            Deferred();
            Shader.SetGlobalFloat("_VxRefOcc", AbsLook.reflOcc > 0f ? 1f : 0f); Shader.SetGlobalVector("_VxSHMap", new Vector4(AbsLook.reflT0, 1f / Mathf.Max(AbsLook.reflT1 - AbsLook.reflT0, 0.01f), 0f, 0f)); Shader.SetGlobalFloat("_VxSpotSpec", defSet ? 1f : 0f);
            float t = Time.unscaledTime; if (t >= nextScan) { nextScan = t + 2f; Scan(consoles, on); }
            foreach (var r in plugs) if (r != null) PlugMats(r, on);
            if (mpb == null) mpb = new MaterialPropertyBlock();
            foreach (var o in onR.Values) { var r = o.r; if (r == null) continue; r.GetPropertyBlock(mpb); mpb.SetFloat("_VxROOn", 1f); mpb.SetFloat("_VxSHMode", o.mode); mpb.SetVector("_VxSHK", AbsLook.reflLobe > 0f ? o.k : Vector4.one);
                if (o.t != null) { mpb.SetTexture("_VxSH0", o.t[0]); mpb.SetTexture("_VxSH1", o.t[1]); mpb.SetTexture("_VxSH2", o.t[2]); mpb.SetTexture("_VxSH3", o.t[3]); }
                if (o.mode == 3) mpb.SetVector("_VxSHGridST", gridST);
                if (o.te != null && o.te.vol != null) { mpb.SetFloat("_VxSHVolOn", 1f); mpb.SetFloat("_VxBoxCount", o.te.boxes); mpb.SetVector("_VxBoxA", o.te.boxA); mpb.SetVectorArray("_VxBoxO", o.te.boxO); mpb.SetVectorArray("_VxBoxN", o.te.boxN); mpb.SetTexture("_VxSHV0", o.te.vol[0]); mpb.SetTexture("_VxSHV1", o.te.vol[1]); mpb.SetTexture("_VxSHV2", o.te.vol[2]); mpb.SetTexture("_VxSHV3", o.te.vol[3]); }
                r.SetPropertyBlock(mpb); }
        } catch (Exception e) { if (logs++ < 40) MelonLogger.Msg("reflocc: " + e); }
    }
}
}
