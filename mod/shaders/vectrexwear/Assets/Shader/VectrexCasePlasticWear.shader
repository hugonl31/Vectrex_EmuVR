// VectrexStereo - Vectrex/CasePlasticWear: the console case's textured and glossy plastic, with wear and reflection occlusion.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// The console UGC's Vectrex/CasePlastic plus a procedural wear modelled on EmuVR's Sega Genesis / Mega Drive model, swapped in by the mod
// (VectrexWear.cs) on the CAD console's case parts. The Genesis keeps its wear in its roughness map: a net of fine short micro-scratches in every
// direction (rougher), over a faint mottled grunge. Here: the mod's tileable wear texture (64 mm, 16 px / mm; R the
// scratches, G the grunge) laid triplanar in OBJECT mm with the grain's weights, twice (64 mm, and 41 mm turned 37 deg) so it never repeats visibly:
//   roughness + _VxWear (0.07 scratch + 0.010 (grunge - 0.5)), the albedo x (1 + 0.02 _VxWear scratch); the edge wear (vertex R) and the
//   grain as before. The glossy ABS zones get the same wear scaled by _VxWearGlossy (look.txt casewearglossy; 0 = unworn).
//   A per-part wear map (_VxWearMap over UV2), when the mod sets one, replaces the tile.
// The glossy zones use a moulded-ABS look: gradient-noise waviness, its own blur, F0 and base black (the _Abs* properties).
// Vectrex/CasePlastic, the case plastic:
// - the 0.1-0.2 mm grain as a tileable detail (albedo +-5 % and a normal), triplanar in OBJECT space; the grain normal is laid onto
//   its own object axes and expressed in a tangent frame the vertex stage builds from the normal (the meshes have no UVs, so no
//   tangents; without this frame the grain normal vanished on faces looking along +-x); safe normalisation (no NaN from a zero normal);
// - vertex colour R = wear (roughness only goes DOWN to the worn value, the grain flattens to 25 %), G = cavity (12 mm AO);
// - a region mask (no mesh is split): inside it the material's second look (_RoughB, _DetailB, _NormalAmtB).
//   Mode 1: a box (object metres) and a facing test dot(n, _MaskN.xyz) > _MaskN.w; mode 2: a cylinder along z (centre _MaskC.xy,
//   radius _MaskC.z, the box then only bounds z) and the facing test. Mode 4: a rounded quadrilateral in y/z - its edges the lines
//   y >= QY.x + QY.y z, y <= QY.z + QY.w z, z >= QZ.x + QZ.y y, z <= QZ.z + QZ.w y (the cart slot's insert, rolled 1 deg), corner radius
//   _MaskC.z - and x between _MaskMin.x and _MaskMax.x, with the facing test.
// - the injection-moulded ABS look on the glossy parts: _ABS outside the region mask, _ABSB inside it (0 / 1). The noise runs in
//   OBJECT mm, triplanar with the grain's weights, so its scale is the same everywhere, without seams or stretch on rounds.
//   It only bends the normal (the room's reflection and the light).
Shader "Vectrex/CasePlasticWear" {
  Properties {
    _VxWearMap ("v2w5 wear map (UV2; set per renderer by the mod)", 2D) = "gray" {}
    _VxWearMapOn ("v2w5 wear map on (the mod)", Float) = 0
    _Color ("Base colour (sRGB)", Color) = (0.157, 0.153, 0.153, 1)
    _Roughness ("Perceptual roughness", Range(0, 1)) = 0.55
    _GrainRough ("Grain roughness speckle", Range(0, 0.2)) = 0
    _WornRoughness ("Worn roughness (only lower)", Range(0, 1)) = 0.52
    _GrainKeep ("Grain kept where worn", Range(0, 1)) = 0.25
    _Detail ("Grain amount (0 = glossy zones)", Range(0, 1)) = 1
    _NormalAmt ("Grain normal amount", Range(0, 4)) = 1
    _CavityAlbedo ("Cavity darkening of the albedo", Range(0, 1)) = 0.6
    _CavityAO ("Cavity occlusion of ambient", Range(0, 1)) = 1
    _DetailAlbedoMap ("Grain albedo (x2, sRGB 128 = none)", 2D) = "grey" {}
    _DetailNormalMap ("Grain normal", 2D) = "bump" {}
    _TileM ("Grain tile (m)", Float) = 0.024
    _MaskMode ("Region mask: 0 none, 1 box + facing, 2 cylinder + facing", Float) = 0
    _MaskMin ("Mask box min (object m)", Vector) = (0, 0, 0, 0)
    _MaskMax ("Mask box max (object m)", Vector) = (0, 0, 0, 0)
    _MaskN ("Mask facing: dot(n, xyz) > w", Vector) = (0, 0, 1, -2)
    _MaskC ("Mask cylinder: centre xy, radius z (object m)", Vector) = (0, 0, 0, 0)
    _MaskQY ("Mask quad: y lines (lo a, lo b, hi a, hi b)", Vector) = (0, 0, 0, 0)
    _MaskQZ ("Mask quad: z lines (lo a, lo b, hi a, hi b)", Vector) = (0, 0, 0, 0)
    _RoughB ("Inside the mask: roughness", Range(0, 1)) = 0.22
    _DetailB ("Inside the mask: grain amount", Range(0, 1)) = 0
    _NormalAmtB ("Inside the mask: grain normal", Range(0, 4)) = 0
    _ABS ("ABS moulding ripple outside the mask (0 / 1)", Range(0, 1)) = 0
    _ABSB ("ABS moulding ripple inside the mask (0 / 1)", Range(0, 1)) = 0
    _AbsRough ("v2o glossy ABS: perceptual roughness (the blur)", Range(0, 1)) = 0.06
    _AbsWave ("v2o glossy ABS: waviness, RMS tilt (deg)", Range(0, 3)) = 0.3
    _AbsL1 ("v2o glossy ABS: the long wavelength (mm)", Float) = 60
    _AbsL2 ("v2o glossy ABS: the second wavelength (mm)", Float) = 20
    _AbsMix ("v2o glossy ABS: the second's weight", Range(0, 1)) = 0.5
    _AbsF0 ("v2o glossy ABS: F0 (grey)", Range(0, 0.2)) = 0.045
    _AbsBase ("v2o glossy ABS: the base black (sRGB grey)", Range(0, 1)) = 0.15
  }
  SubShader {
    Tags { "RenderType" = "Opaque" }
    LOD 300
    CGPROGRAM
    #pragma surface surf VxSpec fullforwardshadows vertex:vert
    #pragma target 4.0
    #include "VxReflOcc.cginc"
    // Lighting model VxSpec (VxReflOcc.cginc): StandardSpecular plus the baked reflection visibility on the probe term and the spot flag;
    // the SH visibility comes from the wear-chart UV, the object grid or the vertex streams.
    sampler2D _DetailAlbedoMap, _DetailNormalMap;
    sampler2D _VxWearTex; float _VxWear, _VxWearGlossy; sampler2D _VxWearMap; half _VxWearMapOn;   // globals set by the mod
    float2 wearTap (float3 pmm, float3 w) {   // r: scratches 0..1, g: grunge -0.5..0.5; triplanar, two scales
      float2 px = pmm.zy, py = pmm.xz + 101.0, pz = pmm.xy + 211.0; const float c = 0.7986, s = 0.6018;   // 37 degrees
      float4 a = tex2D (_VxWearTex, px / 64.0) * w.x + tex2D (_VxWearTex, py / 64.0) * w.y + tex2D (_VxWearTex, pz / 64.0) * w.z;
      float4 b = tex2D (_VxWearTex, float2 (c * px.x - s * px.y, s * px.x + c * px.y) / 41.0 + 0.37) * w.x + tex2D (_VxWearTex, float2 (c * py.x - s * py.y, s * py.x + c * py.y) / 41.0 + 0.37) * w.y
               + tex2D (_VxWearTex, float2 (c * pz.x - s * pz.y, s * pz.x + c * pz.y) / 41.0 + 0.37) * w.z;
      return float2 (max (a.r, 0.8 * b.r), 0.5 * (a.g + b.g) - 0.5);
    }
    fixed4 _Color; half _Roughness, _GrainRough, _WornRoughness, _GrainKeep, _Detail, _NormalAmt, _CavityAlbedo, _CavityAO; float _TileM;
    float _MaskMode; float4 _MaskMin, _MaskMax, _MaskN, _MaskC, _MaskQY, _MaskQZ; half _RoughB, _DetailB, _NormalAmtB; half _ABS, _ABSB;
    float hash12(float2 p) { float3 q = frac(float3(p.xyx) * 0.1031); q += dot(q, q.yzx + 33.33); return frac((q.x + q.y) * q.z); }
    float vnoise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3.0 - 2.0 * f);
      return lerp(lerp(hash12(i), hash12(i + float2(1, 0)), f.x), lerp(hash12(i + float2(0, 1)), hash12(i + float2(1, 1)), f.x), f.y); }
    // absWave: the frame walls' value-noise waves for one projection, pm in mm: the tilt along u / v and the flow value (currently unused).
    // absSlope: the moulded-ABS waviness: gradient noise, C2-smooth, two wavelengths.
    half _AbsRough, _AbsF0, _AbsBase; float _AbsWave, _AbsL1, _AbsL2, _AbsMix;
    float2 hash22(float2 p) {
      float3 q = frac(float3(p.x * 0.1031, p.y * 0.1030, p.x * 0.0973)); q += dot(q, q.yzx + 33.33);
      float2 h = frac((q.xx + q.yz) * q.zy); float a = h.x * 6.2831853; return float2(cos(a), sin(a));
    }
    float perlin(float2 p) {
      float2 i = floor(p), f = p - i; float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
      float a = dot(hash22(i), f), b = dot(hash22(i + float2(1, 0)), f - float2(1, 0)), c = dot(hash22(i + float2(0, 1)), f - float2(0, 1)), d = dot(hash22(i + float2(1, 1)), f - float2(1, 1));
      return a + (b - a) * u.x + (c - a) * u.y + (a - b - c + d) * u.x * u.y;
    }
    float2 absSlope(float2 pm) {
      float2 g = 0; const float e = 0.002;
      float2 q1 = pm / max(_AbsL1, 1), q2 = pm / max(_AbsL2, 1) + 57.0;
      g += float2(perlin(q1 + float2(e, 0)) - perlin(q1 - float2(e, 0)), perlin(q1 + float2(0, e)) - perlin(q1 - float2(0, e))) / (2 * e);
      g += _AbsMix * float2(perlin(q2 + float2(e, 0)) - perlin(q2 - float2(e, 0)), perlin(q2 + float2(0, e)) - perlin(q2 - float2(0, e))) / (2 * e);
      return g * (tan(radians(_AbsWave)) / (0.883 * sqrt(1.0 + _AbsMix * _AbsMix)));
    }
    float3 absWave(float2 pm) {
      float wave = 2.0 * vnoise(pm / 13.2) - 1.0 + 0.5 * (2.0 * vnoise(pm / 4.8 + 17.0) - 1.0);
      float wave2 = 2.0 * vnoise(pm / 8.4 + 31.0) - 1.0 + 0.2 * (2.0 * vnoise(pm / 3.1 + 7.0) - 1.0);
      float flow = 2.0 * vnoise(pm / 1.7 + 5.0) - 1.0;
      return float3(0.006 * wave + 0.003 * flow, 0.006 * wave2 + 0.003 * flow, flow);
    }
    struct Input { float3 op; float3 on; float4 color : COLOR; float2 uv2_VxWearMap; float4 sh0; float4 sh1; float4 sh2; float4 sh3; };
    // appdata_full plus the 16 per-vertex SH coefficients on TEXCOORD3..6, for triangles without a wear chart; target 4.0 for the interpolators.
    struct appdata_vx { float4 vertex : POSITION; float4 tangent : TANGENT; float3 normal : NORMAL; float4 texcoord : TEXCOORD0; float4 texcoord1 : TEXCOORD1; float4 texcoord2 : TEXCOORD2;
      float4 texcoord3 : TEXCOORD3; float4 texcoord4 : TEXCOORD4; float4 texcoord5 : TEXCOORD5; float4 texcoord6 : TEXCOORD6; fixed4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
    float3 safeN(float3 v) { return v * rsqrt(max(dot(v, v), 1e-12)); }
    float3 frameT(float3 n) { return abs(n.y) < 0.99 ? safeN(cross(float3(0, 1, 0), n)) : safeN(cross(float3(1, 0, 0), n)); }
    void vert(inout appdata_vx v, out Input o) {
      UNITY_INITIALIZE_OUTPUT(Input, o);
      float3 n = safeN(v.normal);
      v.tangent = float4(frameT(n), 1);   // (a real frame everywhere: the mesh has none)
      o.op = v.vertex.xyz; o.on = n; o.sh0 = v.texcoord3; o.sh1 = v.texcoord4; o.sh2 = v.texcoord5; o.sh3 = v.texcoord6;
    }
    void surf(Input IN, inout SurfaceOutputVx o) {
      float3 n = safeN(IN.on); float3 t = frameT(n); float3 b = cross(n, t);
      // the region mask
      float inside = 0;
      if (_MaskMode > 0.5) {
        float3 p = IN.op; bool inBox;
        if (_MaskMode < 1.5) inBox = all(p >= _MaskMin.xyz) && all(p <= _MaskMax.xyz);
        else if (_MaskMode < 2.5) inBox = p.z >= _MaskMin.z && p.z <= _MaskMax.z && length(p.xy - _MaskC.xy) < _MaskC.z;
        else {
          float dyl = p.y - (_MaskQY.x + _MaskQY.y * p.z), dyh = (_MaskQY.z + _MaskQY.w * p.z) - p.y;
          float dzl = p.z - (_MaskQZ.x + _MaskQZ.y * p.y), dzh = (_MaskQZ.z + _MaskQZ.w * p.y) - p.z;
          float dy = min(dyl, dyh), dz = min(dzl, dzh), r = _MaskC.z;
          inBox = p.x >= _MaskMin.x && p.x <= _MaskMax.x && dy >= 0 && dz >= 0 && (dy >= r || dz >= r || (r - dy) * (r - dy) + (r - dz) * (r - dz) <= r * r);
        }
        inside = (inBox && dot(n, _MaskN.xyz) > _MaskN.w) ? 1 : 0;
      }
      half rough = lerp(_Roughness, _RoughB, inside), detail = lerp(_Detail, _DetailB, inside), namt = lerp(_NormalAmt, _NormalAmtB, inside);
      float3 w = pow(abs(n), 4); w /= max(w.x + w.y + w.z, 1e-5);
      float2 ux = IN.op.zy / _TileM, uy = IN.op.xz / _TileM, uz = IN.op.xy / _TileM;
      half ga = tex2D(_DetailAlbedoMap, ux).r * w.x + tex2D(_DetailAlbedoMap, uy).r * w.y + tex2D(_DetailAlbedoMap, uz).r * w.z;
      half wear = IN.color.r, cav = IN.color.g;
      half amt = detail * (1 - (1 - _GrainKeep) * wear);
      // (x2 detail: the map is linear 0.214 = neutral (sRGB 128); unity_ColorSpaceDouble brings it to 1)
      half dg = lerp(1, ga * unity_ColorSpaceDouble.r, amt);
      o.Albedo = _Color.rgb * dg * (1 - _CavityAlbedo * (1 - cav));
      // the grain slopes per projection onto their own object axes: x-projection (u = z, v = y), y (u = x, v = z), z (u = x, v = y)
      half2 dx = UnpackNormal(tex2D(_DetailNormalMap, ux)).xy, dy = UnpackNormal(tex2D(_DetailNormalMap, uy)).xy, dz = UnpackNormal(tex2D(_DetailNormalMap, uz)).xy;
      float3 pert = w.x * float3(0, dx.y, dx.x) + w.y * float3(dy.x, 0, dy.y) + w.z * float3(dz.x, dz.y, 0);
      pert -= n * dot(pert, n);
      float3 nObj = safeN(n + pert * amt * namt);
      half abs_ = lerp(_ABS, _ABSB, inside); float flowS = 0;
      if (abs_ > 0.5) {   // the moulding ripple, object mm, the grain's triplanar weights; each projection's tilt on its own axes
        float3 pmm = IN.op * 1000.0;
        float2 ax = absSlope(pmm.zy), ay = absSlope(pmm.xz + 101.0), az = absSlope(pmm.xy + 211.0);   // long waves
        float3 tilt = w.x * float3(0, ax.y, ax.x) + w.y * float3(ay.x, 0, ay.y) + w.z * float3(az.x, az.y, 0);
        tilt -= nObj * dot(tilt, nObj);
        nObj = safeN(nObj - tilt);
      }
      o.Normal = safeN(float3(dot(nObj, t), dot(nObj, b), dot(nObj, n)));   // (into the frame vert() gave the mesh)
      half r = rough + _GrainRough * detail * (ga * unity_ColorSpaceDouble.r - 1) * 4;
      r = r + (min(r, _WornRoughness) - r) * wear;
      float2 wt = wearTap (IN.op * 1000.0, w); half wearMatte = _VxWear;   // procedural wear
      float mw = (tex2D (_VxWearMap, IN.uv2_VxWearMap).r * 255.0 - 128.0) * (1.65 / 4080.0);   // the part's own wear map; the x1.65 scale makes look.txt casewear 4 read about as strongly as EmuVR's Mega Drive wear
      if (abs_ < 0.5) { if (_VxWearMapOn > 0.5) r += wearMatte * mw; else { r += wearMatte * (0.07 * wt.x + 0.010 * wt.y); o.Albedo *= 1 + 0.02 * wearMatte * wt.x; } }   // matte parts; roughness spread close to the Genesis shell's (sd about 0.004)
      o.Smoothness = 1 - saturate(max(r, 0.03));
      if (abs_ > 0.5) { o.Smoothness = 1 - saturate(max(_AbsRough + _VxWearGlossy * (_VxWearMapOn > 0.5 ? mw : 0.07 * wt.x + 0.010 * wt.y), 0.02)); o.Albedo = GammaToLinearSpace(_AbsBase.xxx) * (1 - _CavityAlbedo * (1 - cav)); }   // glossy ABS: its own blur and base black
      // No flow lines on the glossy ABS (they read as short-scale blotches).
      o.Specular = abs_ > 0.5 ? (half3) _AbsF0.xxx : unity_ColorSpaceDielectricSpec.rgb;   // F0 0.045 on the glossy ABS; elsewhere Unity's dielectric
      o.Occlusion = lerp(1, cav, _CavityAO);
      VxSetSH(o, VxSHData(IN.uv2_VxWearMap, IN.op, IN.sh0, IN.sh1, IN.sh2, IN.sh3));   // SH visibility textures in the wear map's own UV2 chart
    }
    ENDCG
  }
  FallBack "Standard"
}
