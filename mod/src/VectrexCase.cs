// VectrexStereo - the walls round the screen inside the bezel ("case_walls"): their material and the frame they are drawn in.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// The inside of the bezel is shiny black ABS that reflects the vectors and shows Vectrex_EMU's 'case' reflections and wear. The walls
// (the console's "case_walls", VectrexCaseBuild) get VectrexStereo/CaseWall: the glass's frame (solved from the mesh: uv = mm in the glass
// window, uv2.x = depth mm), the screen's live picture and light every frame, Vectrex_EMU's case scratch map
// (UserData/VectrexStereo/case_scratches.png, casemodel.scratch_map over these walls; its bounds in case_scratches_bounds.txt).
// The CAD console's walls get VectrexStereo/CaseABS instead: plain moulded ABS with Unity's own reflections.
using System; using System.Collections.Generic; using System.Linq;
using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class CaseLook {
    class One { public Renderer r; public Material m; public Vector3 O, X, Y, N; public MonoBehaviour sc; public Vector4 win; public bool abs; public Renderer sheen; public MaterialPropertyBlock mpb; public Renderer shade; public MaterialPropertyBlock mpbS; }
    static Shader absShader; static bool absTried;   // the CAD console's walls - plain moulded ABS, VectrexStereo/CaseABS
    static readonly Dictionary<int, One> walls = new Dictionary<int, One>(); static float next; static Texture2D scratch, wear2; static Vector4 bounds; static Shader shader; static bool tried;
    public static void Tick(IEnumerable<MonoBehaviour> screens) {
        try {
            if (Time.unscaledTime > next) { next = Time.unscaledTime + 1f; Find(screens); }
            foreach (var kv in walls) {
                var w = kv.Value; if (w.r == null || w.m == null) continue;
                var t = w.r.transform;
                w.m.SetVector("_GO", t.TransformPoint(w.O)); w.m.SetVector("_GX", t.TransformDirection(w.X).normalized);
                w.m.SetVector("_GY", t.TransformDirection(w.Y).normalized); w.m.SetVector("_GN", t.TransformDirection(w.N).normalized);
                var tex = w.sc != null && Mod.fTexS != null ? Mod.fTexS.GetValue(w.sc) as Texture : null;
                bool lit = tex != null && Mod.IsLive(w.sc);
                w.m.SetTexture("_Screen", lit ? tex : null); w.m.SetFloat("_Lit", lit ? 1f : 0f); w.m.SetFloat("_Gain", Mod.CurrentGain);
                w.m.SetFloat("_Refl", Overlays.Look.caseRefl); w.m.SetFloat("_Wear", Overlays.Look.caseWear);
                { var em = PhosphorEdge.For(w.sc); if (em != null) { em.SetVector("_GO", t.TransformPoint(w.O)); em.SetVector("_GX", t.TransformDirection(w.X).normalized); em.SetVector("_GY", t.TransformDirection(w.Y).normalized); em.SetVector("_GN", t.TransformDirection(w.N).normalized); } }   // the phosphor edge layer in the same frame
                if (w.abs) {   // the CAD console's sheen layer - the frame hood occludes its room reflection; per console, a property block
                    if (w.sheen == null) foreach (var rr in w.r.transform.root.GetComponentsInChildren<Renderer>(true)) if (rr.name == "vectrex_phosphor_sheen") w.sheen = rr;
                    GlassLook.Tick(w.r.transform.root, t, w.O, w.X, w.Y, w.N);   // the glass - its highlights with the lights' shadows
                    if (w.shade == null) foreach (var rr in w.r.transform.root.GetComponentsInChildren<Renderer>(true)) if (rr.name == "vectrex_phosphor_shade") w.shade = rr;
                    if (w.shade != null) { if (w.mpbS == null) w.mpbS = new MaterialPropertyBlock(); w.shade.GetPropertyBlock(w.mpbS); w.mpbS.SetFloat("_Apt", AbsLook.shade > 0f ? 1f : 0f);   // the phosphor's shade layer (look.txt shade)
                        w.mpbS.SetVector("_GO", t.TransformPoint(w.O)); w.mpbS.SetVector("_GX", t.TransformDirection(w.X).normalized); w.mpbS.SetVector("_GY", t.TransformDirection(w.Y).normalized); w.mpbS.SetVector("_GN", t.TransformDirection(w.N).normalized);
                        var pm = w.shade.transform.parent != null ? w.shade.transform.parent.GetComponent<Renderer>() : null; var pmat = pm != null ? pm.sharedMaterial : null;
                        if (pmat != null && pmat.HasProperty("_Color")) w.mpbS.SetColor("_Grey", pmat.GetColor("_Color")); w.shade.SetPropertyBlock(w.mpbS); }
                    if (w.sheen != null) { if (w.mpb == null) w.mpb = new MaterialPropertyBlock(); w.sheen.GetPropertyBlock(w.mpb); w.mpb.SetFloat("_Hood", AbsLook.hood); w.mpb.SetFloat("_Apt", AbsLook.shade > 0f && AbsLook.simple <= 0f ? 1f : 0f);
                        w.mpb.SetVector("_GO", t.TransformPoint(w.O)); w.mpb.SetVector("_GX", t.TransformDirection(w.X).normalized); w.mpb.SetVector("_GY", t.TransformDirection(w.Y).normalized); w.mpb.SetVector("_GN", t.TransformDirection(w.N).normalized); w.sheen.SetPropertyBlock(w.mpb); }
                    AbsLook.Set(w.m, true); Inner.Set(w.m, w.r.transform.root); w.m.SetTexture("_Mask", PicMaskTex.Get()); w.m.SetVector("_MaskR", new Vector4(PicMask.U0, PicMask.US, 0f, 0f));
                    w.m.SetVector("_PhS", Inner.Of(w.r.transform.root)); w.m.SetVector("_UA", new Vector4(0.0067360f, 0.0000046f, 0.499976f, 0f)); w.m.SetVector("_VA", new Vector4(-0.0000036f, 0.0052230f, 0.499986f, 0f)); continue; }
                // the one physical reflection: the mirror against the phosphor sphere the picture lies on (fitted in the case frame, mm),
                //  the picture taken by its own uv; no glare, no tube-lit scratches
                w.m.SetFloat("_V2O", 1f); w.m.SetVector("_PhS", Inner.Of(w.r.transform.root));   // the phosphor on its own sphere, out to the outline + 15 mm
                w.m.SetVector("_UA", new Vector4(0.0067360f, 0.0000046f, 0.499976f, 0f)); w.m.SetVector("_VA", new Vector4(-0.0000036f, 0.0052230f, 0.499986f, 0f));
                w.m.SetTexture("_Mask", PicMaskTex.Get()); w.m.SetVector("_MaskR", new Vector4(PicMask.U0, PicMask.US, 0f, 0f));   // the mirrored picture ends on the +3 outline too
            }
        } catch (Exception e) { if (errs++ < 3) MelonLogger.Error("case walls: " + e); }
    }
    static int errs;
    static void Find(IEnumerable<MonoBehaviour> screens) {
        if (shader == null && !tried) { tried = true; var b = EyeHalf.Bundle(); if (b != null) shader = b.LoadAsset<Shader>("Assets/Shader/VectrexCaseWall.shader"); MelonLogger.Msg("case walls: shader " + (shader != null)); }
        if (shader == null) return;
        if (scratch == null) {
            try {
                scratch = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, name = "vectrex_case_scratches" };
                ImageConversion.LoadImage(scratch, System.IO.File.ReadAllBytes("UserData/VectrexStereo/case_scratches.png"));
                var bb = System.IO.File.ReadAllText("UserData/VectrexStereo/case_scratches_bounds.txt").Split(' ').Select(s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                bounds = new Vector4(bb[0], bb[1], bb[2], bb[3]);
                MelonLogger.Msg("case walls: scratch map " + scratch.width + " x " + scratch.height + ", bounds " + bounds);
            } catch (Exception e) { MelonLogger.Msg("case walls: no scratch map (" + e.Message + ")"); }
            try {   // (the moulding's waves and haze, one unique map over the frame - the same bounds)
                wear2 = new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4, name = "vectrex_case_wall_wear" };
                ImageConversion.LoadImage(wear2, System.IO.File.ReadAllBytes("UserData/VectrexStereo/case_wall_wear.png"));
                MelonLogger.Msg("case walls: moulding map " + wear2.width + " x " + wear2.height);
            } catch (Exception e) { wear2 = null; MelonLogger.Msg("case walls: no moulding map (" + e.Message + ")"); }
        }
        foreach (var sc in screens) {
            if (sc == null) continue; var root = sc.transform.root;
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true)) {
                if (r.name != "case_walls" || walls.ContainsKey(r.GetInstanceID())) continue;
                var mf = r.GetComponent<MeshFilter>(); var mesh = mf != null ? mf.sharedMesh : null; if (mesh == null) continue;
                var one = new One { r = r, sc = sc };
                one.win = new Vector4(Sheet.WinW(r.transform), Sheet.WinH(r.transform), 0, 0);
                if (!FromConsole(one) && !Solve(mesh, one) && !FromFile(one)) { MelonLogger.Msg("case walls: no frame (mesh unreadable, no case_frame.txt) - left as it is"); walls[r.GetInstanceID()] = one; continue; }
                if (Sheet.IsCad(r.transform)) {   // the CAD console: moulded ABS only, with Unity's own reflections; no mirror, glare or tube-lit scratches
                    if (absShader == null && !absTried) { absTried = true; var bb2 = EyeHalf.Bundle(); if (bb2 != null) absShader = bb2.LoadAsset<Shader>("Assets/Shader/VectrexCaseABS.shader"); MelonLogger.Msg("case walls: the ABS shader " + (absShader != null)); }
                    if (absShader != null) { one.abs = true; one.m = new Material(absShader) { name = "vectrex_case_walls_abs" }; AbsLook.Set(one.m, true); r.sharedMaterial = one.m; walls[r.GetInstanceID()] = one;
                        MelonLogger.Msg("case walls: on " + root.name + " - moulded black ABS (" + AbsLook.Describe() + "): the room's light and probes, and the vectors mirrored once, blurred and wavy (T891)"); continue; }
                }
                one.m = new Material(shader); one.m.SetTexture("_Scratch", scratch); one.m.SetVector("_Bounds", bounds); one.m.SetVector("_Win", one.win);
                if (wear2 != null) { one.m.SetTexture("_Wear2", wear2); one.m.SetFloat("_HasWear2", 1); }
                r.sharedMaterial = one.m; walls[r.GetInstanceID()] = one;
                MelonLogger.Msg("case walls: on " + root.name + " - glossy ABS, Vectrex_EMU's reflections and wear");
            }
        }
    }
    // EmuVR's UGC meshes are not readable, so the frame comes from the console or from case_frame.txt (written by VectrexCaseBuild): O, X, Y, N
    // in the console's local space, which is the walls' own space too (they sit on the console's root unmoved).
    // The CAD console carries its frame as a child, vectrex_case_frame: position O, -right X (the player's right), up Y, forward N (towards the
    // player), in the walls' local space like the file's.
    static bool FromConsole(One o) {
        var f = Sheet.Child(o.r.transform, Sheet.CASE_FRAME); if (f == null) return false;
        var t = o.r.transform; o.O = t.InverseTransformPoint(f.position); o.X = t.InverseTransformDirection(-f.right); o.Y = t.InverseTransformDirection(f.up); o.N = t.InverseTransformDirection(f.forward);
        MelonLogger.Msg("case walls: the frame from the console (" + Sheet.CASE_FRAME + "), window " + o.win.x.ToString("0.000") + " x " + o.win.y.ToString("0.000") + " mm"); return true;
    }
    static bool FromFile(One o) {
        try {
            var L = System.IO.File.ReadAllLines("UserData/VectrexStereo/case_frame.txt").Where(l => l.Trim().Length > 0).Select(l => l.Trim().Split(' ').Select(q => float.Parse(q, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).ToArray();
            o.O = new Vector3(L[0][0], L[0][1], L[0][2]); o.X = new Vector3(L[1][0], L[1][1], L[1][2]); o.Y = new Vector3(L[2][0], L[2][1], L[2][2]); o.N = new Vector3(L[3][0], L[3][1], L[3][2]);
            MelonLogger.Msg("case walls: the frame from case_frame.txt"); return true;
        } catch (Exception e) { MelonLogger.Msg("case walls: case_frame.txt (" + e.Message + ")"); return false; }
    }
    // the frame: local = O + X x + Y y + N z (x, y: uv mm; z: uv2.x mm) by least squares
    static bool Solve(Mesh m, One o) {
        if (!m.isReadable) return false;
        var v = m.vertices; var uv = m.uv; var uv2 = new List<Vector2>(); m.GetUVs(1, uv2); if (uv2.Count != v.Length) return false;
        var A = new double[4, 4]; var b = new double[3][]; for (int c = 0; c < 3; c++) b[c] = new double[4];
        for (int i = 0; i < v.Length; i++) {
            double[] f = { 1, uv[i].x, uv[i].y, uv2[i].x };
            for (int a = 0; a < 4; a++) { for (int k = 0; k < 4; k++) A[a, k] += f[a] * f[k]; for (int c = 0; c < 3; c++) b[c][a] += f[a] * v[i][c]; }
        }
        var s = new double[3][]; for (int c = 0; c < 3; c++) s[c] = Gauss(A, b[c]);
        o.O = new Vector3((float) s[0][0], (float) s[1][0], (float) s[2][0]); o.X = new Vector3((float) s[0][1], (float) s[1][1], (float) s[2][1]);
        o.Y = new Vector3((float) s[0][2], (float) s[1][2], (float) s[2][2]); o.N = new Vector3((float) s[0][3], (float) s[1][3], (float) s[2][3]);
        return true;
    }
    static double[] Gauss(double[,] M, double[] bb) {
        int n = 4; var a = (double[,]) M.Clone(); var x = (double[]) bb.Clone();
        for (int i = 0; i < n; i++) { int p = i; for (int k = i + 1; k < n; k++) if (Math.Abs(a[k, i]) > Math.Abs(a[p, i])) p = k;
            for (int k = 0; k < n; k++) { var tmp = a[i, k]; a[i, k] = a[p, k]; a[p, k] = tmp; } var tb = x[i]; x[i] = x[p]; x[p] = tb;
            for (int k = i + 1; k < n; k++) { double f = a[k, i] / a[i, i]; for (int j = i; j < n; j++) a[k, j] -= f * a[i, j]; x[k] -= f * x[i]; } }
        var r = new double[n]; for (int i = n - 1; i >= 0; i--) { double s = x[i]; for (int j = i + 1; j < n; j++) s -= a[i, j] * r[j]; r[i] = s / a[i, i]; }
        return r;
    }
}
}
