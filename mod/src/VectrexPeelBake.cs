// VectrexStereo - Vectrex_EMU's phosphor "orange peel" baked into a texture for the CAD console's phosphor.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// Vectrex_EMU (src/frontend/vecrender.py): hash() / vnoise() / bumps(), bscale = 1834 / ph / 3.2: one noise cell = 3.2 px of a 1834 px picture
// over 224 mm = 0.3908 mm; gr = (vnoise(p - 0.35) - vnoise(p + 0.35)) * 4 (smooth bumps, lit from the upper left); the phosphor grey is
// multiplied by (1 + 0.005 gr), its room light by (1 + 0.018 gr). Baked once over the CAD phosphor's UV (u 0.006736 / mm, v 0.005223 / mm:
// 148.456 x 191.461 mm) into a 2048 x 2048 R8 texture (gr * 32 + 128; about 5 x 4 texels a cell), mipmapped and trilinear, so the averaged
// mips go flat at a distance instead of shimmering. VectrexStereo/PhosphorBake applies it as those two multipliers, with strength
// look.txt peelbake (1 = Vectrex_EMU's).
using System.Collections.Generic; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class PeelBake {
    static Shader sh; static bool tried; static Material mat; static Texture2D tex; static int logs;
    static readonly Dictionary<int, Renderer> layer = new Dictionary<int, Renderer>();
    static readonly Dictionary<int, MaterialPropertyBlock> mpbs = new Dictionary<int, MaterialPropertyBlock>();
    static float Fract(float x) { return x - Mathf.Floor(x); }
    static float Hash(float px, float py) {   // Vectrex_EMU's hash: no sine
        float x = Fract(px * 0.1031f), y = Fract(py * 0.1031f), z = Fract(px * 0.1031f);
        float d = x * (y + 33.33f) + y * (z + 33.33f) + z * (x + 33.33f); x += d; y += d; z += d;
        return Fract((x + y) * z);
    }
    static float VNoise(float px, float py) {
        float ix = Mathf.Floor(px), iy = Mathf.Floor(py), fx = px - ix, fy = py - iy; fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
        float a = Hash(ix, iy), b = Hash(ix + 1f, iy), c = Hash(ix, iy + 1f), d = Hash(ix + 1f, iy + 1f);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }
    public static float Bumps(float px, float py) { return (VNoise(px - 0.35f, py - 0.35f) - VNoise(px + 0.35f, py + 0.35f)) * 4f; }
    // The field is computed on a worker thread (pure arithmetic, no Unity call) so EmuVR's frame never waits for it (it takes seconds on the
    // main thread); the texture is made and uploaded on the main thread once the bytes are ready. Until then no baked layer is drawn.
    const int N = 2048; const float W = 148.456f, H = 191.461f, CELL = 224f / 1834f * 3.2f;
    // The CAD phosphor's UV runs u 0.0024 .. 0.9976, v -0.0205 .. 1.0205 (it extends about 3.9 mm past the window, under the frame), and a bake
    // over 0 .. 1 with clamping would repeat its edge row there as a streak. The field covers UV -0.05 .. 1.05 instead: the same physical place for
    // each point (centred on uv 0.5), only more of it.
    public const float U0 = -0.05f, US = 1.10f;
    static byte[] field; static volatile bool fieldReady; static long fieldMs; static double fieldRms;
    static void BakeField() {
        var sw = System.Diagnostics.Stopwatch.StartNew(); var px = new byte[N * N]; double s2 = 0;
        for (int j = 0; j < N; j++) { float y = (U0 + US * (j + 0.5f) / N - 0.5f) * H / CELL;
            for (int i = 0; i < N; i++) { float x = (U0 + US * (i + 0.5f) / N - 0.5f) * W / CELL; float g = Bumps(x, y); s2 += g * g;
                int v = (int) System.Math.Round(g * 32f + 128f); px[j * N + i] = (byte) (v < 0 ? 0 : v > 255 ? 255 : v); } }
        // the whole mip chain too, 2 x 2 box averages like Unity's own mip build: LoadRawTextureData of a mipmapped texture takes every level
        int total = 0; for (int n = N; n >= 1; n /= 2) total += n * n;
        var all = new byte[total]; System.Buffer.BlockCopy(px, 0, all, 0, N * N); int src = 0, dst = N * N;
        for (int n = N / 2; n >= 1; n /= 2) { int m = n * 2;
            for (int j = 0; j < n; j++) for (int i = 0; i < n; i++) { int o = src + 2 * j * m + 2 * i; all[dst + j * n + i] = (byte) ((all[o] + all[o + 1] + all[o + m] + all[o + m + 1] + 2) / 4); }
            src = dst; dst += n * n; }
        field = all; fieldMs = sw.ElapsedMilliseconds; fieldRms = System.Math.Sqrt(s2 / ((double) N * N)); fieldReady = true;
    }
    static Texture2D Tex() {
        if (tex != null) return tex;
        if (!fieldReady) return null;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var t = new Texture2D(N, N, TextureFormat.R8, true, true) { name = "vectrex_peel_bake", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 8 };
        t.LoadRawTextureData(field); t.Apply(false, true); field = null; tex = t; sw.Stop();
        MelonLogger.Msg("peel bake: Vectrex_EMU's peel (cells " + (CELL * 1000f).ToString("0") + " um, gr rms " + fieldRms.ToString("0.00") + ") baked into " + N + " x " + N + " on a worker thread in " + fieldMs + " ms; uploaded with its mips in " + sw.ElapsedMilliseconds + " ms on the main thread");
        return tex;
    }
    static Material Mat() {
        if (mat == null && !tried) { tried = true; var b = EyeHalf.Bundle(); if (b != null) sh = b.LoadAsset<Shader>("Assets/Shader/VectrexPhosphorBake.shader");
            MelonLogger.Msg("peel bake: VectrexStereo/PhosphorBake " + (sh != null ? "supported " + sh.isSupported : "missing - no baked peel")); if (sh != null && !sh.isSupported) sh = null;
            if (sh != null) { new System.Threading.Thread(BakeField) { IsBackground = true, Name = "vectrex_peel_bake" }.Start(); } }
        if (mat == null && sh != null) { Texture2D t = null; try { t = Tex(); } catch (System.Exception e) { MelonLogger.Msg("peel bake: the texture failed - no baked peel (" + e.Message + ")"); sh = null; field = null; }
            if (t != null) { mat = new Material(sh) { name = "vectrex_phosphor_bake", renderQueue = 2002 }; mat.SetTexture("_Bake", t); mat.SetFloat("_U0", U0); mat.SetFloat("_US", US); } }   // queue 2002: before the edge layer (VectrexStereo/PhosphorEdge, 2003), which then multiplies the baked peel to black past the trace as well; at the same queue their order would be undefined
        return mat;
    }
    // per CAD phosphor renderer r: its mesh mf, the material it draws rm (EmuVR/Screen: its _Color is the albedo); on = the matte look is on
    public static void Sync(GameObject go, Renderer r, MeshFilter mf, Material rm, bool on) {
        int id = r.GetInstanceID(); Renderer lr; bool want = on && AbsLook.peelBake > 0f;
        if (!layer.TryGetValue(id, out lr) || lr == null) {
            if (!want || Mat() == null) return;
            var g = new GameObject("vectrex_phosphor_bake"); g.layer = go.layer; g.transform.SetParent(go.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh; lr = g.AddComponent<MeshRenderer>(); lr.sharedMaterial = mat;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = true; layer[id] = lr; mpbs[id] = new MaterialPropertyBlock();
            if (logs++ < 4) MelonLogger.Msg("peel bake: " + go.name + " - Vectrex_EMU's peel on the phosphor (grey x (1 + 0.005 k gr), its light x (1 + 0.018 k gr)), k = look.txt peelbake " + AbsLook.peelBake.ToString("0.##"));
        }
        bool vis = want && r.enabled; if (lr.enabled != vis) lr.enabled = vis; if (!vis) return;
        var mfl = lr.GetComponent<MeshFilter>(); if (mfl.sharedMesh != mf.sharedMesh) mfl.sharedMesh = mf.sharedMesh;
        var p = mpbs[id]; lr.GetPropertyBlock(p); p.SetFloat("_K", AbsLook.peelBake); if (rm != null && rm.HasProperty("_Color")) p.SetColor("_Grey", rm.GetColor("_Color")); lr.SetPropertyBlock(p);
    }
}
}
