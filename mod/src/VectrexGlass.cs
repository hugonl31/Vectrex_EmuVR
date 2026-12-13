// VectrexStereo - the CAD console's front glass: its material, its light highlights and its optional live reflection.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// The CAD console's glass_front uses Unity's Standard shader in transparent mode, and Unity gives a transparent object no shadows, so the
// sun / lamp highlight on it shone through the room's walls. While look.txt shade > 0:
//  - glass_front keeps the UGC's own Standard material (its room reflection from the probes is unchanged) but no light lights it directly: it
//    moves to an unused layer (29, else 30 / 31 / 28 / 27 - one no renderer uses) and every light's culling mask leaves that layer out (EmuVR
//    does the same: its sun leaves out the "ReflectiveGlass" layer); the main camera renders every layer. The masks are set right before every
//    camera culls (Camera.onPreCull), so a light created in that same frame also leaves the glass unlit;
//  - a child renderer vectrex_glass_spec (on the glass's original layer) draws the lights' highlights with VectrexStereo/GlassSpec in the
//    opaque queue: Unity's Standard direct term, each light with its own shadow, multiplied by the bezel's visibility.
// shade = 0: the glass's layer and every light's mask are restored and the highlight renderer is off.
using System.Collections.Generic; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class GlassLook {
    // The colour probe renders all six faces every frame. If the distance cube renders only one face a frame, a moving object's distances lag
    // its colours by up to 5 frames, and where a face still holds the wall behind it the object's colour is marched as if far away, which shows
    // a briefly enlarged ghost reflection. DistSlice false = all six distance faces every frame, in step with the colours.
    // DistSlice / RefBegin / RefEnd / TimeDist are test aids for frame captures and timing.
    public static bool DistSlice = false;   // test aid: true = DistMode 1
    // Distance-face modes (all six faces cost about 0.65 ms a frame): 0 = the faces that see a NEAR object (the background cubes' near list:
    // small renderers within 0.9 m, tested at their bounds' 8 corners, 12 edge midpoints and centre; all six if the probe is inside one), plus
    // the faces of the frame before (an object leaving a face clears it) and the rotating face; 1 = one face a frame; 2 = all six.
    public static int DistMode = -1, LastDistMask; static readonly Dictionary<int, int> prevNear = new Dictionary<int, int>();   // DistMode -1 = from look.txt reflsync (1 -> all six, 0 -> one face a frame); test aids may set 0 / 1 / 2 directly
    static int FaceOf(Vector3 d) { var a = new Vector3(Mathf.Abs(d.x), Mathf.Abs(d.y), Mathf.Abs(d.z)); if (a.x >= a.y && a.x >= a.z) return d.x >= 0 ? 0 : 1; if (a.y >= a.z) return d.y >= 0 ? 2 : 3; return d.z >= 0 ? 4 : 5; }
    static int NearFaces(G h, Vector3 P) {
        int m = 0;
        foreach (var r in h.near) { if (r == null) continue; var b = r.bounds; if (b.Contains(P)) return 63; Vector3 c = b.center, e = b.extents;
            for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) for (int k = -1; k <= 1; k++) m |= 1 << FaceOf(c + Vector3.Scale(e, new Vector3(i, j, k)) - P); }
        return m; }
    static readonly Dictionary<int, RenderTexture> refSave = new Dictionary<int, RenderTexture>();
    public static void RefBegin() {   // test aid: saves this frame's distances, then draws all six faces now - a reference image of the same frame
        foreach (var kv in glass) { var h = kv.Value; if (h == null || h.dcam == null || h.drt == null) continue; RenderTexture sv;
            if (!refSave.TryGetValue(kv.Key, out sv) || sv == null) { sv = new RenderTexture(h.drt.width, h.drt.height, 0, h.drt.format) { dimension = UnityEngine.Rendering.TextureDimension.Cube, filterMode = FilterMode.Point }; sv.Create(); refSave[kv.Key] = sv; }
            for (int f = 0; f < 6; f++) Graphics.CopyTexture(h.drt, f, 0, sv, f, 0);
            Shader.SetGlobalVector("_VxProbeWS", h.probe.transform.position); h.dcam.RenderToCubemap(h.drt, 63); } }
    public static string TimeDist() {   // test aid: times the distance cube alone (1 face, the near faces, all six; 60 renders each after 5 warm-up renders, then a 1-px read-back that waits for the GPU): CPU and CPU+GPU ms per render
        var sb = new System.Text.StringBuilder(); var rt = new RenderTexture(4, 4, 0); var tx = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        foreach (var h in glass.Values) { if (h == null || h.dcam == null || h.drt == null) continue; Shader.SetGlobalVector("_VxProbeWS", h.probe.transform.position);
            int nm = NearFaces(h, h.probe.transform.position) | (1 << 0); int pop = 0; for (int q = nm; q != 0; q &= q - 1) pop++; sb.Append("near-faces mask " + nm + " (" + pop + " faces); ");
            foreach (var m in new[] { 1, nm, 63, 1, nm, 63 }) { for (int i = 0; i < 5; i++) h.dcam.RenderToCubemap(h.drt, m); RenderTexture.active = rt; tx.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                var sw = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 60; i++) h.dcam.RenderToCubemap(h.drt, m); var cpu = sw.Elapsed.TotalMilliseconds / 60.0;
                Graphics.Blit(Texture2D.whiteTexture, rt); RenderTexture.active = rt; tx.ReadPixels(new Rect(0, 0, 1, 1), 0, 0); tx.Apply(); sw.Stop(); RenderTexture.active = null;
                sb.Append((m == 1 ? "1 face: " : m == 63 ? "6 faces: " : "near-faces: ") + "CPU " + cpu.ToString("0.000") + " ms, CPU+GPU " + (sw.Elapsed.TotalMilliseconds / 60.0).ToString("0.000") + " ms per render; "); }
            h.dcam.RenderToCubemap(h.drt, 63); break; }
        rt.Release(); Object.Destroy(tx); return sb.ToString(); }
    public static void RefEnd() {   // test aid: puts this frame's own distances back, so the next frame continues exactly as without the reference
        foreach (var kv in glass) { var h = kv.Value; RenderTexture sv; if (h == null || h.drt == null || !refSave.TryGetValue(kv.Key, out sv) || sv == null) continue; for (int f = 0; f < 6; f++) Graphics.CopyTexture(sv, f, 0, h.drt, f, 0); } }
    class G { public Renderer r; public int layer0 = -1; public Renderer layer; public MaterialPropertyBlock mpb; public float smooth = 0.95f; public Material orig, mine; public ReflectionProbe probe; public float nextProbe; public int recv0 = -1; public int live = -1; public List<Renderer> scr = new List<Renderer>(); public Transform root; public float nextScr; public Camera dcam; public RenderTexture drt; public int distFrame = -1, distFaces; public Camera bcam, bdcam; public RenderTexture brt, bdrt; public int bgFaces; public List<Renderer> near = new List<Renderer>(), cand = new List<Renderer>(); public float nextNear; }
    // Live reflection: one realtime reflection probe per CAD console, 3 cm in front of its glass (look.txt liveprobe 1 / 0, probesec = seconds
    // between refreshes, proberes = its resolution). Its influence box sits 1000 m below the console, so no other object in the room ever
    // blends it: only our glass samples it, as _LiveCube.
    static Shader glassSh; static bool glassTried; public static float probeMs; static int probeRenders, Lg = -1;
    static bool LoadGlass() {
        if (!glassTried) { glassTried = true; var b = EyeHalf.Bundle(); if (b != null) glassSh = b.LoadAsset<Shader>("Assets/Shader/VectrexGlass.shader");
            MelonLogger.Msg("glass: VectrexStereo/Glass " + (glassSh != null ? "supported " + glassSh.isSupported : "missing - the UGC's glass stays")); if (glassSh != null && !glassSh.isSupported) glassSh = null;
            var cam = Camera.main; var used = new int[32]; foreach (var r in Object.FindObjectsOfType<Renderer>()) if (r.name != "glass_front") used[r.gameObject.layer]++;
            foreach (var c in new[] { 29, 30, 31, 28, 27 }) if (used[c] == 0 && LayerMask.LayerToName(c) == "" && (cam == null || (cam.cullingMask & (1 << c)) != 0)) { Lg = c; break; }
            MelonLogger.Msg("glass: its own layer (lit by every light, left out of its live probe) " + Lg); }
        return glassSh != null;
    }
    static void Live(Transform root, Transform t, Vector3 O, Vector3 N, G g) {
        G h; if (!glass.TryGetValue(root.GetInstanceID(), out h)) return;
        if (h.live < 0) { h.live = 0; foreach (var tr in root.GetComponentsInChildren<Transform>(true)) if (tr.name == "vectrex_variant_live") h.live = 1; MelonLogger.Msg("glass: " + root.name + " - " + (h.live == 1 ? "LIVE reflections (its own probe, every frame)" : "static reflections (EmuVR's room probe)")); }
        bool on = g != null && AbsLook.liveProbe > 0f && AbsLook.liveRefl > 0f && h.live == 1;   // only the console variant marked live; look.txt liveprobe 0 or liverefl 0 = off for all
        if (!on) { if (h.probe != null && h.probe.gameObject.activeSelf) h.probe.gameObject.SetActive(false); if (h.mine != null) h.mine.SetFloat("_Live", 0f);
            if (AbsLook.liveRefl <= 0f) Drop(h, root);   // liverefl 0: the glass shows EmuVR's own room probe (rendered by EmuVR at startup, as for the stock glass); our probe and every live cube are freed, no per-frame cost; 1 builds them again
            return; }
        if (h.probe == null) {
            var go = new GameObject("vectrex_live_probe"); go.transform.SetParent(t, false); go.transform.localPosition = O + N * 0.03f;
            var p = go.AddComponent<ReflectionProbe>(); p.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime; p.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
            p.timeSlicingMode = UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;   // all faces at once on each refresh
            p.resolution = Mathf.ClosestPowerOfTwo(Mathf.Clamp((int) AbsLook.probeRes, 16, 512));
            p.hdr = true; p.boxProjection = false; p.importance = 0; p.nearClipPlane = 0.02f; p.farClipPlane = 50f; p.size = new Vector3(0.01f, 0.01f, 0.01f);
            p.center = go.transform.InverseTransformVector(Vector3.down * 1000f);   // (the influence box far below: no renderer blends it)
            p.cullingMask = ~(1 << h.r.gameObject.layer) & ~(1 << 12); p.clearFlags = UnityEngine.Rendering.ReflectionProbeClearFlags.Skybox;
            h.root = root; if (!probeHooked) { probeHooked = true; Camera.onPreCull += ProbePre; Camera.onPostRender += ProbePost; }
            h.probe = p; h.nextProbe = 0f; MelonLogger.Msg("glass: live reflection probe on " + root.name + " - " + p.resolution + " px, all faces at once, every " + (AbsLook.probeSec <= 0f ? "frame" : AbsLook.probeSec.ToString("0.##") + " s"));
        }
        if (!h.probe.gameObject.activeSelf) h.probe.gameObject.SetActive(true);
        if (Time.unscaledTime >= h.nextScr) { h.nextScr = Time.unscaledTime + 2f; h.scr.Clear(); var lis = new List<string>();
            foreach (var tr in root.GetComponentsInChildren<Transform>(true)) {
                bool l = false; foreach (var c in tr.GetComponents<Component>()) if (c != null && c.GetType().Name == "OnWillRenderObjectListener") l = true;   // (EmuVR's ScreenReceiver blits the picture from it, once a frame)
                if (l) { lis.Add(tr.name + " (layer " + tr.gameObject.layer + ", renderer " + (tr.GetComponent<Renderer>() != null) + ")"); var r0 = tr.GetComponent<Renderer>(); if (r0 != null && !h.scr.Contains(r0)) h.scr.Add(r0); }
                if (tr.name == "screen_mesh") foreach (var r1 in tr.GetComponentsInChildren<Renderer>(true)) if (!h.scr.Contains(r1)) h.scr.Add(r1); }
            if (lisLogs++ < 2) MelonLogger.Msg("glass: " + root.name + " - EmuVR's screen listeners: " + (lis.Count > 0 ? string.Join(", ", lis.ToArray()) : "none on the console") + "; the live probe skips " + h.scr.Count + " renderers"); }
        if (Time.unscaledTime >= h.nextProbe) {
            h.nextProbe = Time.unscaledTime + Mathf.Max(0f, AbsLook.probeSec);   // probesec 0 = every frame (the default)
            var sw = System.Diagnostics.Stopwatch.StartNew(); h.probe.RenderProbe(); sw.Stop(); probeMs = (float) sw.Elapsed.TotalMilliseconds;
            if (probeRenders++ < 2) MelonLogger.Msg("glass: live probe refresh started (" + probeMs.ToString("0.00") + " ms on the CPU to start it)");
        }
        LiveDist(h);
        var tex = h.probe.realtimeTexture; if (tex != null && h.mine != null) { h.mine.SetTexture("_LiveCube", tex); h.mine.SetVector("_LiveHDR", h.probe.textureHDRDecodeValues); h.mine.SetFloat("_Live", 1f);
            h.mine.SetFloat("_LivePar", h.drt != null && AbsLook.livePar > 0f ? (AbsLook.livePar > 2.5f ? 3f : AbsLook.livePar > 1.5f ? 2f : 1f) : 0f); /* (2: debug - the distances drawn) */ if (h.drt != null) { h.mine.SetTexture("_LiveDist", h.drt); h.mine.SetVector("_LivePos", h.probe.transform.position); }
            bool bgOn = h.brt != null && h.bdrt != null && h.bgFaces >= 6 && AbsLook.liveBg > 0f; h.mine.SetFloat("_BgOn", bgOn ? 1f : 0f); if (bgOn) { h.mine.SetTexture("_BgCube", h.brt); h.mine.SetTexture("_BgDist", h.bdrt); } }
    }

    // A probe rendering screen_mesh triggers EmuVR's screen handling (its OnWillRenderObject listener), which then blanks the picture and its
    // screen light. So the probe's camera skips the phosphor: screen_mesh and the mod's layers on it move to layer 12, which the probe culls,
    // while it renders. The probe sits in front of the glass and reflects the room; the phosphor lies behind it. Only our probe's camera is affected.
    static bool probeHooked; static int probeSkips, lisLogs; static readonly List<GameObject> hidden = new List<GameObject>(); static readonly List<int> hiddenLayer = new List<int>();
    static void ProbePre(Camera c) {
        bool dist = false, bg = false; foreach (var h0 in glass.Values) { if (h0.dcam != null && h0.dcam == c) dist = true; if (c != null && (h0.bcam == c || h0.bdcam == c)) { dist = true; bg = true; } }
        if (c == null || c.cameraType != CameraType.Reflection && !dist) { if (hidden.Count > 0) ProbePost(c); return; }   // (a safety: any other camera draws the phosphor)
        foreach (var h in glass.Values) {
            if (h.probe == null || !h.probe.gameObject.activeInHierarchy || (c.transform.position - h.probe.transform.position).sqrMagnitude > 1e-6f) continue;
            foreach (var r in h.scr) if (r != null && r.gameObject.layer != 12) { hidden.Add(r.gameObject); hiddenLayer.Add(r.gameObject.layer); r.gameObject.layer = 12; }   // (12: the layer the probe culls; the eyes draw it)
            // the near objects are not hidden here: LiveBg hides and restores them itself, around its two renders
            if (!dist) ourCam = c; if (probeSkips++ == 0) MelonLogger.Msg("glass: the live probe's camera skips the phosphor (" + h.scr.Count + " renderers on screen_mesh) - EmuVR's screen never sees it");
        }
    }
    // EmuVR's ReflectionProbeManager.PlayerCameraPreCull, for EVERY reflection camera, sets each screen's _EmissionColor black and its light to 0
    // (ScreenController.DisableLights; LightEmitter.SaveAndDisableLights) and restores them only when the player's camera culls next. Our probe
    // renders every frame, so every other camera would see the screen black. After OUR probe's camera has drawn, the mod calls EmuVR's own
    // restore, as EmuVR does for the player's camera; EmuVR's room probes are left to EmuVR.
    static Camera ourCam; static System.Reflection.MethodInfo scrRestore, lightRestore; static bool restoreTried; static int restores;
    static void ProbePost(Camera c) {
        if (hidden.Count > 0) { for (int i = 0; i < hidden.Count; i++) if (hidden[i] != null) hidden[i].layer = hiddenLayer[i]; hidden.Clear(); hiddenLayer.Clear(); }
        if (c == null || c != ourCam) return; ourCam = null;
        if (!restoreTried) { restoreTried = true;
            foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) { if (a.GetName().Name != "Assembly-CSharp") continue;
                var sc = a.GetType("ScreenController"); var le = a.GetType("LightEmitter"); var bf = System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
                if (sc != null) scrRestore = sc.GetMethod("RestoreLights", bf, null, System.Type.EmptyTypes, null); if (le != null) lightRestore = le.GetMethod("RestoreLights", bf, null, System.Type.EmptyTypes, null); }
            MelonLogger.Msg("glass: EmuVR's screen / light restore after the live probe - ScreenController.RestoreLights " + (scrRestore != null ? "found" : "MISSING") + ", LightEmitter.RestoreLights " + (lightRestore != null ? "found" : "MISSING")); }
        try { if (scrRestore != null) scrRestore.Invoke(null, null); if (lightRestore != null) lightRestore.Invoke(null, null); } catch (System.Exception e) { if (restores < 3) MelonLogger.Msg("glass: restore failed - " + e.Message); }
        if (restores++ == 0) MelonLogger.Msg("glass: the live probe has drawn - EmuVR's screens and lights restored (its reflection cameras turn them off)");
    }
    // The live probe's cubemap alone reads as if everything were at infinity: a lamp 250 mm away shows at its size seen from the glass, about
    // 1.8x too large for an eye 400 mm out. So a distance cubemap (RHalf, VectrexStereo/Distance as replacement shader) is rendered from the
    // probe's position with every probe refresh, and VectrexStereo/Glass marches each reflected ray to its true distance: the convex R700 glass
    // minifies near objects like a real convex mirror (f = -350 mm). look.txt livepar 0 = the plain infinite-distance lookup.
    static Shader distSh; static bool distTried; static int distLogs;
    static int dropLogs;
    static void Drop(G h, Transform root) {
        bool any = h.probe != null || h.drt != null || h.brt != null || h.bdrt != null; if (!any) return;
        if (h.probe != null) Object.Destroy(h.probe.gameObject); h.probe = null; h.dcam = null; h.bcam = null; h.bdcam = null;   // (the three cameras are the probe's children)
        foreach (var rt in new[] { h.drt, h.brt, h.bdrt }) if (rt != null) { rt.Release(); Object.Destroy(rt); }
        h.drt = null; h.brt = null; h.bdrt = null; h.distFaces = 0; h.distFrame = -1; h.bgFaces = 0; h.nextProbe = 0f;
        if (dropLogs++ < 6) MelonLogger.Msg("glass: " + root.name + " - liverefl 0: the live reflection off, its probe and cubes freed; the glass shows EmuVR's room probe");
    }
    static void LiveDist(G h) {
        if (AbsLook.livePar <= 0f) return;
        if (!distTried) { distTried = true; var b = EyeHalf.Bundle(); if (b != null) distSh = b.LoadAsset<Shader>("Assets/Shader/VectrexDistance.shader");
            MelonLogger.Msg("glass: the distance shader " + (distSh != null ? "loaded, supported " + distSh.isSupported : "missing - the live reflection as at infinity")); if (distSh != null && !distSh.isSupported) distSh = null; }
        if (distSh == null || h.probe == null) return;
        if (h.dcam == null) {
            var go = new GameObject("vectrex_live_dist"); go.transform.SetParent(h.probe.transform, false); h.dcam = go.AddComponent<Camera>(); h.dcam.enabled = false;
            h.dcam.nearClipPlane = 0.02f; h.dcam.farClipPlane = 50f; h.dcam.cullingMask = h.probe.cullingMask; h.dcam.clearFlags = CameraClearFlags.SolidColor;
            h.dcam.backgroundColor = new Color(50f, 0f, 0f, 1f); h.dcam.allowHDR = false; h.dcam.allowMSAA = false; h.dcam.renderingPath = RenderingPath.Forward; h.dcam.SetReplacementShader(distSh, "");   /* every object, whatever its RenderType: an object whose shader has none (e.g. a lava lamp's lava) would be missing from the distances and reflect as if at the wall behind, as a second, oversized image */
            int dres = Mathf.ClosestPowerOfTwo(Mathf.Clamp((int) AbsLook.distRes, 64, 1024)); h.drt = new RenderTexture(dres, dres, 16, RenderTextureFormat.RHalf) { dimension = UnityEngine.Rendering.TextureDimension.Cube, name = "vectrex_live_dist", filterMode = FilterMode.Point };   // (point: a blended distance at a silhouette would be a surface that is not there) h.drt.Create();
            int m0 = DistSlice ? 1 : DistMode >= 0 ? DistMode : (AbsLook.reflSync > 0.5f ? 2 : 1);   // the same mode choice as the per-frame code below
            MelonLogger.Msg("glass: live reflection distances - a " + dres + " px distance cubemap from the probe's place, " + (m0 == 2 ? "all six faces every frame" : m0 == 1 ? "one face a frame (all six every 6 frames)" : "the faces that see a near object") + " (look.txt reflsync " + AbsLook.reflSync.ToString("0") + (DistSlice || DistMode >= 0 ? ", diag override DistMode " + m0 : "") + ")"); }
        if (h.probe.realtimeTexture == null) return;
        if (Time.frameCount == h.distFrame) return; h.distFrame = Time.frameCount;
        Shader.SetGlobalVector("_VxProbeWS", h.probe.transform.position); Shader.SetGlobalFloat("_VxDistTexel", 2f / h.drt.width); Shader.SetGlobalFloat("_VxEdgeAA", AbsLook.edgeAA); var sw = System.Diagnostics.Stopwatch.StartNew(); int mode = DistSlice ? 1 : DistMode >= 0 ? DistMode : (AbsLook.reflSync > 0.5f ? 2 : 1), mk;
        if (h.distFaces == 0 || mode == 2) mk = 63; else if (mode == 1) mk = 1 << (h.distFrame % 6);
        else { int key = h.GetHashCode(), nf = NearFaces(h, h.probe.transform.position), pv; prevNear.TryGetValue(key, out pv); prevNear[key] = nf; mk = nf | pv | (1 << (h.distFrame % 6)); }
        LastDistMask = mk; h.dcam.RenderToCubemap(h.drt, mk); h.distFaces++; sw.Stop();   // all six faces the first time, then the faces the mode picks
        if (distLogs++ < 2) MelonLogger.Msg("glass: distance cubemap rendered (" + sw.Elapsed.TotalMilliseconds.ToString("0.00") + " ms on the CPU)");
        LiveBg(h);
    }
    // One cubemap from one point cannot show what a near object hides from that point: the probe sits 3 cm in front of the glass, but the eye's
    // mirror rays leave the whole glass, so beside a near object they reach background the probe never saw. A second pair of cubemaps from the
    // same point therefore holds the colour and the distances of the room WITHOUT the small near objects (renderers under 1.2 m across within
    // 0.9 m of the probe, the console itself kept; moved to layer 12, which these cameras cull, only while they draw), and those rays are marched
    // against it: the true background behind / beside the near object. One face of each a frame. look.txt livebg 0 = an averaged fill instead.
    static int dres2() { return Mathf.ClosestPowerOfTwo(Mathf.Clamp((int) AbsLook.distRes, 64, 1024)); }   // the background distances use the live distances' size
    static int bgLogs;
    static void LiveBg(G h) {
        if (AbsLook.liveBg <= 0f || h.dcam == null) return;
        if (h.bcam == null) {
            var go = new GameObject("vectrex_live_bg"); go.transform.SetParent(h.probe.transform, false); h.bcam = go.AddComponent<Camera>(); h.bcam.enabled = false;
            h.bcam.nearClipPlane = 0.02f; h.bcam.farClipPlane = 50f; h.bcam.cullingMask = h.probe.cullingMask; h.bcam.clearFlags = CameraClearFlags.Skybox; h.bcam.allowHDR = true; h.bcam.allowMSAA = false;
            var go2 = new GameObject("vectrex_live_bg_dist"); go2.transform.SetParent(h.probe.transform, false); h.bdcam = go2.AddComponent<Camera>(); h.bdcam.enabled = false;
            h.bdcam.nearClipPlane = 0.02f; h.bdcam.farClipPlane = 50f; h.bdcam.cullingMask = h.probe.cullingMask; h.bdcam.clearFlags = CameraClearFlags.SolidColor; h.bdcam.backgroundColor = new Color(50f, 0f, 0f, 1f);
            h.bdcam.allowHDR = false; h.bdcam.allowMSAA = false; h.bdcam.renderingPath = RenderingPath.Forward; h.bdcam.SetReplacementShader(distSh, "");
            int bres = Mathf.ClosestPowerOfTwo(Mathf.Clamp((int) AbsLook.bgRes, 64, 1024)); h.brt = new RenderTexture(bres, bres, 24, RenderTextureFormat.ARGBHalf) { dimension = UnityEngine.Rendering.TextureDimension.Cube, name = "vectrex_live_bg", filterMode = FilterMode.Bilinear }; h.brt.Create();
            h.bdrt = new RenderTexture(dres2(), dres2(), 16, RenderTextureFormat.RHalf) { dimension = UnityEngine.Rendering.TextureDimension.Cube, name = "vectrex_live_bg_dist", filterMode = FilterMode.Point }; h.bdrt.Create();
            MelonLogger.Msg("glass: the background cubemaps (the room without the small near objects, " + h.brt.width + " px, one face of each a frame) for the rays the live probe cannot see"); }
        // An object that appears near the console (switched on, spawned, dropped in) must leave the background at once, or the background cubes
        // draw it and its reflection shows a second, oversized image. So every second the CANDIDATES are gathered (scene renderers within 2 m of
        // the probe, INACTIVE ones included - Resources.FindObjectsOfTypeAll), and every frame those active, enabled, small and within 0.9 m form
        // the near list.
        var P = h.probe.transform.position;
        if (Time.unscaledTime >= h.nextNear) { h.nextNear = Time.unscaledTime + 1f; h.cand.Clear();
            foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>()) {
                if (r == null || !r.gameObject.scene.IsValid() || r.transform.root == h.root) continue;
                var b = r.bounds; if (b.size.magnitude > 1.2f && b.size.magnitude < 1e4f) continue; if (b.size.sqrMagnitude > 0f && (b.ClosestPoint(P) - P).magnitude > 2.0f) continue;
                h.cand.Add(r); } }
        h.near.Clear(); var names = new List<string>();
        foreach (var r in h.cand) {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || (h.probe.cullingMask & (1 << r.gameObject.layer)) == 0) continue;
            var b = r.bounds; if (b.size.magnitude > 1.2f || (b.ClosestPoint(P) - P).magnitude > 0.9f) continue;
            h.near.Add(r); if (bgLogs < 3 && names.Count < 8 && !names.Contains(r.transform.root.name)) names.Add(r.transform.root.name); }
        if (bgLogs < 3 && names.Count > 0) { bgLogs++; MelonLogger.Msg("glass: the background cubemaps leave out " + h.near.Count + " near renderers (" + string.Join(", ", names.ToArray()) + ") - checked every frame"); }
        int mask = h.bgFaces < 6 ? 63 : 1 << (Time.frameCount % 6); var sw = System.Diagnostics.Stopwatch.StartNew();
        Shader.SetGlobalVector("_VxProbeWS", h.probe.transform.position); var nearGo = new List<GameObject>(); var nearLayer = new List<int>();   // hide the small near objects on layer 12 right here, render both background faces, restore right after: always in step with the near list
        foreach (var r in h.near) if (r != null && r.gameObject.layer != 12) { nearGo.Add(r.gameObject); nearLayer.Add(r.gameObject.layer); r.gameObject.layer = 12; }
        try { h.bdcam.RenderToCubemap(h.bdrt, mask); h.bcam.RenderToCubemap(h.brt, mask); }
        finally { for (int i = 0; i < nearGo.Count; i++) if (nearGo[i] != null) nearGo[i].layer = nearLayer[i]; } h.bgFaces += h.bgFaces < 6 ? 6 : 1; sw.Stop();
        if (bgLogs < 5) { bgLogs++; MelonLogger.Msg("glass: background cubemaps rendered (" + sw.Elapsed.TotalMilliseconds.ToString("0.00") + " ms on the CPU)"); }
    }
    static Shader spec; static bool tried, hooked, active; static Material specMat; static int logs, L = -1; static float nextLights;
    static void PreCull(Camera c) { if (active && L >= 0) try { Lights(true); } catch { } }
    static readonly Dictionary<int, G> glass = new Dictionary<int, G>();
    static readonly Dictionary<Light, int> maskOrig = new Dictionary<Light, int>();
    static bool Load() {
        if (!tried) { tried = true; var b = EyeHalf.Bundle();
            if (b != null) spec = b.LoadAsset<Shader>("Assets/Shader/VectrexGlassSpec.shader");
            MelonLogger.Msg("glass: GlassSpec " + (spec != null ? "supported " + spec.isSupported : "missing"));
            if (spec != null && spec.isSupported) specMat = new Material(spec) { name = "vectrex_glass_spec" };
            var cam = Camera.main; var used = new int[32]; foreach (var r in Object.FindObjectsOfType<Renderer>()) used[r.gameObject.layer]++;
            foreach (var c in new[] { 29, 30, 31, 28, 27 }) if (used[c] == 0 && LayerMask.LayerToName(c) == "" && (cam == null || (cam.cullingMask & (1 << c)) != 0)) { L = c; break; }
            MelonLogger.Msg("glass: the unlit layer " + (L >= 0 ? L.ToString() : "NONE free - the glass stays as the UGC has it")); }
        return specMat != null && L >= 0;
    }
    static void Lights(bool on) {
        foreach (var l in Object.FindObjectsOfType<Light>()) {
            if (l == null) continue; int bit = 1 << L;
            if (on && (l.cullingMask & bit) != 0) { if (!maskOrig.ContainsKey(l)) maskOrig[l] = l.cullingMask; l.cullingMask &= ~bit; }
        }
        if (!on) { foreach (var kv in maskOrig) if (kv.Key != null && (kv.Value & (1 << L)) != 0) kv.Key.cullingMask |= 1 << L; maskOrig.Clear(); }
    }
    public static void Tick(Transform root, Transform t, Vector3 O, Vector3 X, Vector3 Y, Vector3 N) {
        if (root == null) return; int id = root.GetInstanceID(); G g;
        if (!glass.TryGetValue(id, out g) || g.r == null) { g = new G(); foreach (var r in root.GetComponentsInChildren<Renderer>(true)) if (r.name == "glass_front") g.r = r; if (g.r == null) return;
            var m = g.r.sharedMaterial; if (m != null && m.HasProperty("_Glossiness")) g.smooth = m.GetFloat("_Glossiness"); glass[id] = g; }
        if (AbsLook.simple > 0f) {   // simple mode: no extra layers, no light masks; the glass by look.txt glassmode:
            //  0 = our ONE glass material VectrexStereo/Glass (lit and shadowed like any object, the room's probes or the console's live probe);
            //  1 = the UGC's own Standard on EmuVR's glass layer ReflectiveGlass (as the room's window: the sun leaves it out);
            //  2 = the stock-TV way: no separate glass (glass_front hidden), the phosphor's EmuVR screen material glossy with EmuVR's own specular map)
            active = false; if (g.layer0 < 0) g.layer0 = g.r.gameObject.layer; if (g.orig == null) g.orig = g.r.sharedMaterial;
            if (maskOrig.Count > 0 && L >= 0) Lights(false); if (g.layer != null && g.layer.enabled) g.layer.enabled = false;
            int mode = (int) AbsLook.glassMode; bool vis = mode != 2;
            if (mode == 0 && LoadGlass()) {
                if (g.mine == null) { g.mine = new Material(glassSh) { name = "vectrex_glass" }; g.mine.SetFloat("_Smooth", g.smooth);
                    if (logs++ < 6) MelonLogger.Msg("glass: " + root.name + " glass_front - VectrexStereo/Glass (one material: lit, shadowed, smoothness " + g.smooth.ToString("0.###") + ")"); }
                int gl = Lg >= 0 ? Lg : g.layer0; if (g.r.sharedMaterial != g.mine) g.r.sharedMaterial = g.mine; if (g.r.gameObject.layer != gl) g.r.gameObject.layer = gl;
                g.mine.SetFloat("_Apt", AbsLook.shade > 0f ? 1f : 0f); g.mine.SetVector("_GO", t.TransformPoint(O)); g.mine.SetVector("_GX", t.TransformDirection(X).normalized); g.mine.SetVector("_GY", t.TransformDirection(Y).normalized); g.mine.SetVector("_GN", t.TransformDirection(N).normalized);   // the bezel tunnel also shades the glass's light highlights at the glass's own point (Unity's screen-space sun shadow there would be the tube's behind it); look.txt shade 0 = off, as for the phosphor
                if (g.recv0 < 0) g.recv0 = g.r.receiveShadows ? 1 : 0; if (!g.r.receiveShadows) g.r.receiveShadows = true;   // (the UGC has the glass not receive shadows: ours must, like any object)
                Live(root, t, O, N, g);
            } else {
                if (g.r.sharedMaterial != g.orig) g.r.sharedMaterial = g.orig; Live(root, t, O, N, null); if (g.recv0 >= 0 && g.r.receiveShadows != (g.recv0 == 1)) g.r.receiveShadows = g.recv0 == 1;
                int rg = LayerMask.NameToLayer("ReflectiveGlass"); int want = mode == 1 && rg >= 0 ? rg : g.layer0;
                if (g.r.gameObject.layer != want) { g.r.gameObject.layer = want; if (logs++ < 6) MelonLogger.Msg("glass: " + root.name + " glass_front - its own Standard material on layer " + want + (mode == 2 ? " (hidden: the stock-TV way)" : "")); }
            }
            if (g.r.enabled != vis) g.r.enabled = vis;
            return;
        }
        if (g.orig != null && g.r.sharedMaterial != g.orig) g.r.sharedMaterial = g.orig; if (!g.r.enabled) g.r.enabled = true; Live(root, t, O, N, null);
        bool on = AbsLook.shade > 0f && Load(); active = on;
        if (on && !hooked) { hooked = true; Camera.onPreCull += PreCull; MelonLogger.Msg("glass: the lights' masks set before every camera culls"); }
        if (!on) {
            if (g.layer0 >= 0 && g.r.gameObject.layer != g.layer0) { g.r.gameObject.layer = g.layer0; if (L >= 0) Lights(false); }
            if (g.layer != null && g.layer.enabled) g.layer.enabled = false; return;
        }
        if (g.layer0 < 0) g.layer0 = g.r.gameObject.layer;
        if (g.layer == null) { var mf = g.r.GetComponent<MeshFilter>(); if (mf == null) return;
            var go = new GameObject("vectrex_glass_spec"); go.layer = g.layer0; go.transform.SetParent(g.r.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh; g.layer = go.AddComponent<MeshRenderer>(); g.layer.sharedMaterial = specMat;
            g.layer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; g.layer.receiveShadows = true; g.layer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            if (logs++ < 4) MelonLogger.Msg("glass: " + root.name + " glass_front - its own Standard material, lit by no light (layer " + L + "); its highlights from the lights on vectrex_glass_spec (layer " + g.layer0 + ": shadows, the bezel), smoothness " + g.smooth.ToString("0.###")); }
        if (g.r.gameObject.layer != L) g.r.gameObject.layer = L;
        if (Time.unscaledTime > nextLights) { nextLights = Time.unscaledTime + 1f; Lights(true); }
        if (g.layer.enabled != g.r.enabled) g.layer.enabled = g.r.enabled;
        if (g.mpb == null) g.mpb = new MaterialPropertyBlock(); g.layer.GetPropertyBlock(g.mpb);
        g.mpb.SetFloat("_Apt", 1f); g.mpb.SetFloat("_Smooth", g.smooth);
        g.mpb.SetVector("_GO", t.TransformPoint(O)); g.mpb.SetVector("_GX", t.TransformDirection(X).normalized); g.mpb.SetVector("_GY", t.TransformDirection(Y).normalized); g.mpb.SetVector("_GN", t.TransformDirection(N).normalized);
        g.layer.SetPropertyBlock(g.mpb);
    }
}
}
