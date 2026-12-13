// VectrexStereo - surface wear for the console case, the glass, the controller and the Vectrex cartridge.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// The wear is modelled on the character of a Sega Genesis UGC's wear (none of its files are used): a tileable 64 mm tile of fine micro-scratches
// and a faint mottled grunge. The tile and the wear shaders live in their own bundle, UserData/VectrexStereo/vectrexwear.bundle, compiled in
// Linear color space like the UGCs (the main bundle's project is Gamma, where a surface shader gets the Gamma BRDF). The tile is the global
// _VxWearTex. Each target material keeps all its values; only its shader is swapped for the same shader plus the wear, and the strength
// comes from look.txt:
//   the CAD console (ugc_Vectrex_CAD_*): Vectrex/CasePlastic -> Vectrex/CasePlasticWear - casewear (the matte parts, default 3) and
//     casewearglossy (the glossy ABS zones, default 1.5); its name strip Vectrex/CaseVinyl -> Vectrex/CaseVinylWear, casewear;
//   the glass (VectrexStereo/Glass, main bundle): glasswear (default 0.5 - the least worn part, barely visible);
//   the controller (ugc_Vectrex_Controller_Hugo_*): the body ctl_case* (Vectrex/CasePlasticCtl -> ...CtlWear) and its upper / red / blue prints
//     (Vectrex/CaseVinyl -> ...VinylWear): ctlwear (default 4); the buttons and the joystick flange ctl_buttons (Standard -> Vectrex/StandardWear):
//     ctlwearglossy (default 2);
//   the Vectrex cartridge (the Vectrex_Cartridge_Hugo UGC: materials cartridge_plastic, cartridge_insert_mark - Standard / EmuVR's Instancing/Standard
//     -> Vectrex/StandardWear): cartwear (default 6), cartdensity (default 2.5: a dense, even scratch net; 1 = the case's). Its label draws with
//     EmuVR/Label Metallic (the game's label) and is left alone.
//   Any key at 0 puts that target's own shader back. The look.txt key "wear" is different: it is the overlay's scratch wear.
using System.Collections.Generic; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class Wear {
    static Shader shCase, shCtl, shVinyl, shStd, shStdFade, shStdExact, shCautionAbs; static Texture2D tex; static bool tried; static float next; static int logs;
    // Per-part wear maps: a part may have its own unique wear map over its UV2 (Assets/Tex/w5/<mesh name>.png in the wear bundle, generated from
    // statistics measured on a worn Mega Drive). It replaces the tiled wear on that renderer and is set per renderer (a property block, every frame),
    // since one material (ctl_buttons) is shared by meshes with different maps. Parts without a map keep the tile.
    // The glossy CAUTION label wears like the control panel's glossy plastic: its map uses the panel's generator settings (3.95 px/mm) and its strength
    // follows casewearglossy alone (CAUTION = casewearglossy x CautionPath). CautionPath is not a look.txt key: it is the fixed path factor between
    // Unity's Standard label path and the panel's own case shader, measured in the same light.
    // CAUTION's material is drawn at queue 2000. Its shader (the panel's glossy ABS with a fade blend and the relief letters) declares Queue Transparent,
    // and in the transparent queue a blended shader gets no shadows in EmuVR's deferred path: the label, shaded by the console itself, would be drawn
    // as if in full light and read grey instead of case black. In the opaque range it is shadowed as the case is.
    public const int CautionQueue = 2000;
    const float CautionPath = 1.0f;   // CAUTION and the panel share the shader math (Vectrex/CasePlasticDecalWear = CasePlasticWear's ABS path: _AbsRough, _AbsF0, mw = (R - 128) x 1.65 / 4080 from _VxWearMap on UV2), the generator and the map density, so 1.0 = the panel's wear exactly
    // Cartridge wear variants: CartVariants maps from the same generator and settings (cartridge_mesh_w5, _v1 .. _v7), each level-matched per face to
    // the first; the insert mark's map is cut from the same variant under its quad. Each cart OBJECT takes a random variant when it is added to the world
    // (the cart already in the console at start too) from a shuffle bag - every variant once per round in random order, never the same as the pick
    // before it - and keeps it for as long as that object lives. EmuVR moves the same object into and out of the console (NetworkPlayer.AttachMediumLocal),
    // so a seated cart keeps its map. A cart that comes back from EmuVR's media pool (GamesManager.pooledContainer) or whose game changes counts as
    // a new add and gets a new pick. Every pick is logged.
    // Hand-rest polish: the controller is slightly glossier where the hands rest. Zones in the controller's own frame (mm; +z is the player's edge,
    // the joystick at +x = the player's left). PolC / PolR: ellipsoid centre / radii in mm, w = the zone's weight. Zones 0 / 1 (the palms) have
    // weight 0 and are replaced by the strip below; zones 2 / 3 cover the upper surfaces at both ends (where the hands wrap round) at half weight.
    // The strip zone (_VxPolS0..2) covers the whole front ABS strip (vinyl front edge at z 28.3 mm) and the rounded front edge down to the front face:
    // x full over -84 .. +84 mm with a 12 mm smoothstep at the ends; in the (y, z) section the chord (29.6, 28.3) -> (25.8, 37.4) mm, full within 2 mm
    // of it, smoothstep over 4 mm; grunge 0.3 on the falloff only. VectrexCasePlasticCtlWear lowers roughness by 0.15 x ctlpolish at full weight.
    static readonly Vector4[] PolC = { new Vector4(-35f, 29f, 34f, 0f), new Vector4(62f, 29f, 34f, 0f), new Vector4(-96f, 36f, 4f, 0.5f), new Vector4(96f, 36f, 4f, 0.5f) };
    static readonly Vector4 PolS0 = new Vector4(-84f, 84f, 12f, 1f), PolS1 = new Vector4(29.6f, 28.3f, 25.8f, 37.4f), PolS2 = new Vector4(2f, 4f, 0.3f, 0f);
    static readonly Vector4[] PolR = { new Vector4(48f, 9f, 10f, 0f), new Vector4(32f, 9f, 10f, 0f), new Vector4(8f, 10f, 30f, 0f), new Vector4(8f, 10f, 30f, 0f) };
    static Vector4[] polC, polR;
    const int CartVariants = 8;   // cartridge_mesh_w5 plus _v1 .. _v7
    class CartPick { public Transform owner; public Component comp; public System.Reflection.FieldInfo fld; public string path; public int k; public bool pooled; public List<Renderer> rs = new List<Renderer>(); }
    static readonly Dictionary<int, CartPick> picks = new Dictionary<int, CartPick>(); static readonly System.Random rng = new System.Random(System.Environment.TickCount); static int lastPick = -1, pickN; static Transform pooledC; static bool pooledLooked;
    static readonly List<int> bag = new List<int>();   // a shuffle bag: each round deals every variant once in random order and never starts with the last pick, so any CartVariants carts in a row all differ
    static int NewPick() { if (CartVariants <= 1) return 0;
        if (bag.Count == 0) { for (int i = 0; i < CartVariants; i++) bag.Add(i); for (int i = bag.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); int x = bag[i]; bag[i] = bag[j]; bag[j] = x; } if (bag[0] == lastPick) { int x = bag[0]; bag[0] = bag[bag.Count - 1]; bag[bag.Count - 1] = x; } }
        int k = bag[0]; bag.RemoveAt(0); lastPick = k; return k; }
    static string Name(string mesh, int k) { return k == 0 ? mesh : mesh + "_v" + k; }
    static string PathOf(Transform t) { var l = new List<string>(); for (; t != null; t = t.parent) l.Add(t.name); l.Reverse(); return string.Join("/", l.ToArray()); }
    static bool InPool(Transform t) {
        if (!pooledLooked) { pooledLooked = true; try { foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies()) { var ty = a.GetType("GamesManager"); var f = ty != null ? ty.GetField("pooledContainer", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic) : null; if (f != null) { pooledC = f.GetValue(null) as Transform; break; } } } catch { } }
        if (pooledC == null) return !t.gameObject.activeInHierarchy; for (var p = t; p != null; p = p.parent) if (p == pooledC) return true; return false; }
    static string CartVariant(string mesh, Renderer r) {
        if (!mesh.StartsWith("cartridge_mesh") && !mesh.StartsWith("insert_mark_mesh")) return mesh;   // the arrow + INSERT TO THIS LINE quad takes its own cart's variant: insert_mark_mesh_w5[_vk] is cut from cartridge_mesh_w5[_vk] under the quad, so the texture is continuous
        Transform owner = null; Component comp = null; System.Reflection.FieldInfo fld = null; string key = null;
        for (var t = r.transform; t != null && key == null; t = t.parent)
            foreach (var c in t.GetComponents<Component>()) { if (c == null || c is Transform || c is Renderer || c is MeshFilter || c is Collider || c is Rigidbody) continue;
                foreach (var f in c.GetType().GetFields(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)) {
                    if (f.FieldType != typeof(string)) continue; string v = null; try { v = f.GetValue(c) as string; } catch { }
                    if (!string.IsNullOrEmpty(v) && (v.IndexOf("Games", System.StringComparison.OrdinalIgnoreCase) >= 0 || v.EndsWith(".bin", System.StringComparison.OrdinalIgnoreCase) || v.EndsWith(".vec", System.StringComparison.OrdinalIgnoreCase) || v.EndsWith(".zip", System.StringComparison.OrdinalIgnoreCase))) { key = v; owner = t; comp = c; fld = f; break; } }
                if (key != null) break; }
        if (owner == null) { owner = r.transform.parent != null ? r.transform.parent : r.transform; key = owner.name.Replace("(Clone)", "").Trim(); }
        CartPick cp; if (!picks.TryGetValue(owner.GetInstanceID(), out cp)) { cp = new CartPick { owner = owner, comp = comp, fld = fld, path = key, k = NewPick(), pooled = InPool(owner) }; picks[owner.GetInstanceID()] = cp;
            MelonLogger.Msg("wear: cart pick #" + (++pickN) + " - variant " + cp.k + " (" + Name(mesh, cp.k) + ") for '" + key + "', cart object " + owner.GetInstanceID() + " at " + PathOf(owner) + (cp.pooled ? " (in the media pool)" : "")); }
        if (!cp.rs.Contains(r)) cp.rs.Add(r);
        return Name(mesh, cp.k);
    }
    static void CartRepick() {   // called every 2 s with the renderer scan: a cart object that left the media pool, or whose game changed, is added again - a new pick, its renderers' maps swapped
        var gone = new List<int>();
        foreach (var kv in picks) { var cp = kv.Value; if (cp.owner == null) { gone.Add(kv.Key); continue; }
            string path = cp.path; try { if (cp.comp != null && cp.fld != null) path = cp.fld.GetValue(cp.comp) as string ?? cp.path; } catch { }
            bool pooled = InPool(cp.owner); bool again = (cp.pooled && !pooled) || path != cp.path; cp.pooled = pooled;
            if (!again) continue; string why = path != cp.path ? "its game changed" : "back from the media pool"; cp.path = path; cp.k = NewPick();
            foreach (var r in cp.rs) { if (r == null) continue; var mf = r.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null || !(mf.sharedMesh.name.StartsWith("cartridge_mesh") || mf.sharedMesh.name.StartsWith("insert_mark_mesh"))) continue; var mt = MapFor(Name(mf.sharedMesh.name, cp.k)); if (mt != null) mapped[r.GetInstanceID()] = new KeyValuePair<Renderer, Texture2D>(r, mt); }
            MelonLogger.Msg("wear: cart pick #" + (++pickN) + " - variant " + cp.k + " for '" + path + "', cart object " + kv.Key + " (" + why + ") at " + PathOf(cp.owner)); }
        foreach (var id in gone) picks.Remove(id);
    }
    static AssetBundle wb; static readonly Dictionary<string, Texture2D> maps = new Dictionary<string, Texture2D>(); static readonly Dictionary<int, KeyValuePair<Renderer, Texture2D>> mapped = new Dictionary<int, KeyValuePair<Renderer, Texture2D>>(); static MaterialPropertyBlock mpb; static readonly Dictionary<int, float> gains = new Dictionary<int, float>(); static readonly HashSet<int> carts = new HashSet<int>(), labels = new HashSet<int>(); const float CartGain = 0.57f * 1.3f;   // CartGain: the cart wear calibrated in the same light against a European cart model (0.57), x 1.3 for a little more wear; it pairs with the full-amplitude cart maps. gains: per-renderer wear gains; labels: renderers scaled by look.txt labelwear; carts: the cartridge renderers
    static Texture2D MapFor(string mesh) { Texture2D t; if (maps.TryGetValue(mesh, out t)) return t; t = wb != null ? wb.LoadAsset<Texture2D>("Assets/Tex/w5/" + mesh + ".png") : null;
        if (t != null) { t.wrapMode = TextureWrapMode.Clamp; MelonLogger.Msg("wear: v2w5 map for " + mesh + " - " + t.width + " px"); } maps[mesh] = t; return t; }
    class T { public Material m; public Shader orig, wear; public int kind; public float g0 = -1f; }   // kind: 0 console case (global strengths), 1 console strip, 2 controller matte, 3 controller glossy, 4 cart, 5 glossy rear labels, 6 CAUTION in the panel's glossy ABS (its shader stays on with the wear off too, since its base is the panel's look; the wear follows casewearglossy). g0: the cart material's own smoothness
    static readonly Dictionary<int, T> targets = new Dictionary<int, T>();
    static bool Load() {
        if (!tried) { tried = true; AssetBundle b = null;
            try { b = AssetBundle.LoadFromFile("UserData/VectrexStereo/vectrexwear.bundle"); } catch (System.Exception e) { MelonLogger.Msg("wear: vectrexwear.bundle - " + e.Message); }
            wb = b; if (b != null) { shCase = b.LoadAsset<Shader>("Assets/Shader/VectrexCasePlasticWear.shader"); shCtl = b.LoadAsset<Shader>("Assets/Shader/VectrexCasePlasticCtlWear.shader");
                shVinyl = b.LoadAsset<Shader>("Assets/Shader/VectrexCaseVinylWear.shader"); shCautionAbs = b.LoadAsset<Shader>("Assets/Shader/VectrexCasePlasticDecalWear.shader"); shStd = b.LoadAsset<Shader>("Assets/Shader/VectrexStandardWear.shader"); shStdFade = b.LoadAsset<Shader>("Assets/Shader/VectrexStandardWearFade.shader"); shStdExact = b.LoadAsset<Shader>("Assets/Shader/VectrexStandardWearExact.shader"); tex = b.LoadAsset<Texture2D>("Assets/Tex/case_wear.png"); }
            MelonLogger.Msg("wear: case " + Ok(shCase) + ", controller " + Ok(shCtl) + ", vinyl " + Ok(shVinyl) + ", standard " + Ok(shStd) + ", the tile " + (tex != null ? tex.width + " px" : "missing"));
            if (tex != null) { tex.wrapMode = TextureWrapMode.Repeat; Shader.SetGlobalTexture("_VxWearTex", tex); } }
        return tex != null;
    }
    public static AssetBundle WearBundle() { Load(); return wb; }   // the reflection-occlusion shaders live in this bundle too
    static string Ok(Shader s) { return s == null ? "MISSING" : s.isSupported ? "ok" : "unsupported"; }
    static float K(int kind) {
        switch (kind) { case 1: return AbsLook.wear; case 2: return AbsLook.ctlWear; case 3: return AbsLook.ctlWearGlossy; case 4: return AbsLook.cartWear; case 5: return AbsLook.wearGlossy; default: return Mathf.Max(AbsLook.wear, AbsLook.wearGlossy); }
    }
    static void Want(Material m, Shader wear, int kind, string where) {
        if (m == null || wear == null || !wear.isSupported) return; int id = m.GetInstanceID(); T t;
        if (!targets.TryGetValue(id, out t)) { if (m.shader == wear) return; t = new T { m = m, orig = m.shader, wear = wear, kind = kind }; targets[id] = t;
            if (logs++ < 30) MelonLogger.Msg("wear: " + where + " / " + m.name + " (" + t.orig.name + ") - a wear target, kind " + kind); }
    }
    static string RootOf(Transform t, string prefix) { for (var x = t; x != null; x = x.parent) if (x.name.StartsWith(prefix)) return x.name; return null; }
    public static void Tick(IEnumerable<MonoBehaviour> screens) {
        try {
            if (!Load()) return;
            Shader.SetGlobalFloat("_VxWear", Mathf.Max(0f, AbsLook.wear)); Shader.SetGlobalFloat("_VxPolish", Mathf.Max(0f, AbsLook.ctlPolish)); if (polC == null) { polC = new Vector4[4]; polR = new Vector4[4]; for (int i = 0; i < 4; i++) { polC[i] = PolC[i] * 0.001f; polC[i].w = PolC[i].w; polR[i] = PolR[i] * 0.001f; } } Shader.SetGlobalVectorArray("_VxPolC", polC); Shader.SetGlobalVectorArray("_VxPolR", polR); Shader.SetGlobalVector("_VxPolS0", new Vector4(PolS0.x * 0.001f, PolS0.y * 0.001f, PolS0.z * 0.001f, PolS0.w)); Shader.SetGlobalVector("_VxPolS1", PolS1 * 0.001f); Shader.SetGlobalVector("_VxPolS2", new Vector4(PolS2.x * 0.001f, PolS2.y * 0.001f, PolS2.z, 0f)); Shader.SetGlobalFloat("_VxWearGlossy", Mathf.Max(0f, AbsLook.wearGlossy)); Shader.SetGlobalFloat("_VxWearGlass", Mathf.Max(0f, AbsLook.wearGlass));
            foreach (var t in targets.Values) {   // every frame: the strength, and the shader by its key
                if (t.m == null) continue; float k = Mathf.Max(0f, K(t.kind)); bool on = k > 0f || AbsLook.wearSwap > 0f || t.kind == 6 || (t.kind == 4 && AbsLook.cartSmooth > 0f) || (t.kind == 0 && (AbsLook.reflOcc > 0f || AbsLook.spotSpec > 0f)) || (t.kind == 2 && t.wear == shCtl && AbsLook.ctlPolish > 0f);   // at a key of 0 some targets keep their wear shader: the controller body for the hand-rest polish, the case for the reflection-occlusion and spot-specular hooks (_VxWear 0 adds nothing), the satin cart for its flat-face shading (_WearK 0: no wear)
                if (on && t.m.shader != t.wear) t.m.shader = t.wear; else if (!on && t.m.shader != t.orig) t.m.shader = t.orig;
                if (t.kind == 6 && t.m.renderQueue != CautionQueue) t.m.renderQueue = CautionQueue;   // CAUTION in the opaque range - see CautionQueue
                if (on && t.kind > 0) t.m.SetFloat("_WearK", k);   // k is 0 with the key at 0: the wear and its lift add nothing
                if (t.kind == 4 && t.m.HasProperty("_Glossiness")) { if (t.g0 < 0f) t.g0 = t.m.GetFloat("_Glossiness"); float gs = AbsLook.cartSmooth > 0f ? Mathf.Min(AbsLook.cartSmooth, 1f) : t.g0; if (t.m.GetFloat("_Glossiness") != gs) t.m.SetFloat("_Glossiness", gs); }   // the cart plastic as smooth satin ABS: look.txt cartsmooth, with the wear on or off; 0 = the UGC's own 0.35
                if (on && (t.wear == shStd || t.wear == shStdFade || t.wear == shStdExact)) t.m.SetFloat("_WearDensity", t.kind == 4 ? Mathf.Max(1f, AbsLook.cartDensity) : 1f);   // the cart's denser net
            }
            if (mpb == null) mpb = new MaterialPropertyBlock();
            foreach (var kv in mapped.Values) { var r = kv.Key; if (r == null) continue; r.GetPropertyBlock(mpb); mpb.SetTexture("_VxWearMap", kv.Value); mpb.SetFloat("_VxWearMapOn", 1f); mpb.SetFloat("_UVSec", 1f); float gn; mpb.SetFloat("_VxWearGain", (gains.TryGetValue(r.GetInstanceID(), out gn) ? gn : 1f) * (labels.Contains(r.GetInstanceID()) ? Mathf.Max(0f, AbsLook.labelGain) : 1f)); bool isCart = carts.Contains(r.GetInstanceID()); mpb.SetFloat("_VxWearSplit", isCart ? 1f : 0f); mpb.SetFloat("_VxWearNet", isCart ? Mathf.Max(0f, AbsLook.cartDensity) / 2.5f : 1f); mpb.SetFloat("_VxWearWhite", isCart ? Mathf.Max(0f, AbsLook.cartWhite) : 0f); mpb.SetFloat("_VxFlat", isCart ? 1f : 0f); if (isCart) mpb.SetMatrix("_VxCartW2L", r.transform.worldToLocalMatrix);   /* _VxCartW2L: the cart's frame, so its flat faces shade flat; _VxWearWhite: the carts' light scratches; _UVSec 1: the exact Standard wear shader reads UV2 through Standard's detail texcoord (no target uses a detail map) */ r.SetPropertyBlock(mpb); }   // every frame
            if (Time.unscaledTime < next) return; next = Time.unscaledTime + 2f; CartRepick();
            { var gone = new List<int>(); foreach (var kv in mapped) if (kv.Value.Key == null) gone.Add(kv.Key); foreach (var id in gone) { mapped.Remove(id); gains.Remove(id); carts.Remove(id); labels.Remove(id); } }   // loose carts come and go: drop destroyed renderers
            foreach (var r in Object.FindObjectsOfType<Renderer>()) {
                if (r == null) continue; string cad = null, ctl = null;
                if (!mapped.ContainsKey(r.GetInstanceID())) { var mf0 = r.GetComponent<MeshFilter>();   // a worn part of ours with its own map (the console's or the controller's), found by its mesh name
                    if (mf0 != null && mf0.sharedMesh != null && mf0.sharedMesh.name.EndsWith("_w5")) { string own = RootOf(r.transform, "ugc_Vectrex_CAD_") ?? RootOf(r.transform, "ugc_Vectrex_Controller_Hugo") ?? RootOf(r.transform, "ugc_Vectrex_Cartridge_Hugo");
                        if (own == null && (mf0.sharedMesh.name.StartsWith("cartridge_mesh") || mf0.sharedMesh.name.StartsWith("insert_mark_mesh"))) own = "cart " + r.transform.root.name;   // a loose cart is EmuVR media (root "Games" etc.), never under our UGC roots, so our cart meshes (their own _w5 names) get their map wherever they are
                        var mt0 = own != null ? MapFor(CartVariant(mf0.sharedMesh.name, r)) : null;
                        if (mt0 != null) { mapped[r.GetInstanceID()] = new KeyValuePair<Renderer, Texture2D>(r, mt0); string mn0 = mf0.sharedMesh.name; if (mn0.StartsWith("decal_sticker_vorsicht") || mn0.StartsWith("decal_plate_model")) labels.Add(r.GetInstanceID());   /* the VORSICHT sticker and the model plate scale with look.txt labelwear; CAUTION does not (see CautionPath) */ if (mn0.StartsWith("decal_sticker_vorsicht")) gains[r.GetInstanceID()] = 0.758f; else if (mn0.StartsWith("decal_plate_model")) gains[r.GetInstanceID()] = 0.707f; else if (mn0.StartsWith("decal_caution")) gains[r.GetInstanceID()] = CautionPath;   /* the 6 px/mm label maps scaled to read like the glossy panel */ else if (mn0.StartsWith("case_walls")) gains[r.GetInstanceID()] = 1.33f;   /* the glossy frame walls raised to the glossy panel's same-light wear signal */ else if (mn0.StartsWith("cartridge_mesh") || mn0.StartsWith("insert_mark_mesh")) { gains[r.GetInstanceID()] = CartGain; carts.Add(r.GetInstanceID()); } MelonLogger.Msg("wear: v2w5 map on " + own + " / " + r.name + " (" + mf0.sharedMesh.name + ")"); } } }
                foreach (var m in r.sharedMaterials) {
                    if (m == null || m.shader == null) continue; string sn = m.shader.name, mn = m.name;
                    if ((sn == "Standard" || sn == "Instancing/Standard") && (mn.StartsWith("decal_sticker_vorsicht") || mn.StartsWith("decal_caution") || mn.StartsWith("decal_plate_model")))   /* EmuVR draws the opaque labels with its Instancing/Standard; the fade CAUTION stays Standard */ { if (cad == null) cad = RootOf(r.transform, "ugc_Vectrex_CAD_") ?? ""; if (cad != "") { if (mn.StartsWith("decal_caution") && shCautionAbs != null) Want(m, shCautionAbs, 6, cad + " / " + r.name); else Want(m, shStdExact, 5, cad + " / " + r.name); continue; }   /* CAUTION gets the control panel's own glossy ABS shader */ }   // the three glossy rear labels (the VORSICHT sticker, the moulded CAUTION panel, the VECTREX model plate) wear with casewearglossy, on Unity's own Standard path plus the wear (exact at 0)
                    if (sn == "Vectrex/CasePlastic" || sn == "Vectrex/CaseVinyl") { if (cad == null) cad = RootOf(r.transform, "ugc_Vectrex_CAD_") ?? ""; if (cad != "") { Want(m, sn == "Vectrex/CasePlastic" ? shCase : shVinyl, sn == "Vectrex/CasePlastic" ? 0 : 1, cad + " / " + r.name); continue; } }
                    if (ctl == null) { ctl = RootOf(r.transform, "ugc_Vectrex_Controller_Hugo") ?? "";
                        if (ctl != "" && !mapped.ContainsKey(r.GetInstanceID())) { var mf = r.GetComponent<MeshFilter>(); var mt = mf != null && mf.sharedMesh != null ? MapFor(mf.sharedMesh.name) : null;
                            if (mt != null) { mapped[r.GetInstanceID()] = new KeyValuePair<Renderer, Texture2D>(r, mt); MelonLogger.Msg("wear: v2w5 map on " + ctl + " / " + r.name + " (" + mf.sharedMesh.name + ")"); } } }
                    if (ctl != "") {
                        if (sn == "Vectrex/CasePlasticCtl") Want(m, shCtl, 2, ctl);
                        else if (sn == "Vectrex/CaseVinyl" && (mn.StartsWith("ctl_top") || mn.StartsWith("ctl_red") || mn.StartsWith("ctl_blue"))) Want(m, shVinyl, 2, ctl);
                        else if (sn == "Standard" && mn.StartsWith("ctl_buttons")) Want(m, shStd, 3, ctl);
                        continue;
                    }
                    if ((mn.StartsWith("cartridge_plastic") || mn.StartsWith("cartridge_insert_mark")) && (sn == "Standard" || sn == "Instancing/Standard")) Want(m, shStdExact != null ? shStdExact : shStd, 4, "cartridge " + r.transform.root.name + " (" + sn + ")");   // EmuVR draws media with its own Instancing/Standard; the label is EmuVR/Label Metallic (the game's label) and is never swapped, as it would lose the label
                }
            }
        } catch (System.Exception e) { if (logs++ < 40) MelonLogger.Msg("wear: " + e.Message); }
    }
}
}
