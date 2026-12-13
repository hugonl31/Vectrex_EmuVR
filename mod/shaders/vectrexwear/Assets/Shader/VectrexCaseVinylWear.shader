// VectrexStereo - Vectrex/CaseVinylWear: the matte grit vinyl print (cartridge and controller labels) with surface wear.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// Vectrex/CaseVinyl from the console UGC, unchanged, plus the case's procedural wear: the mod's wear tile, sampled triplanar in
// object millimetres at two scales. Roughness += _WearK * (0.07 scratch + 0.010 grunge), albedo *= 1 + 0.02 * _WearK * scratch.
// The mod swaps it in on the material and sets _WearK (look.txt casewear on the console's name strip, ctlwear on the controller's
// upper face); 0 = the original look. Compiled in a Linear colour-space project.
// CaseVinyl: the case shader's object-space grain at a finer tile (12 mm: features about 0.075 mm, the same +-5 % albedo and slope),
// roughness 0.55, the print's own colours from _MainTex (UV0), cut out by its alpha for crisp print edges.
Shader "Vectrex/CaseVinylWear" {
  Properties {
    _VxWearMap ("v2w5 wear map (UV2; set per renderer by the mod)", 2D) = "gray" {}
    _VxWearMapOn ("v2w5 wear map on (the mod)", Float) = 0
    _MainTex ("Print (RGBA, UV0)", 2D) = "white" {}
    _Color ("Tint", Color) = (1, 1, 1, 1)
    _Cutoff ("Alpha cut", Range(0, 1)) = 0.5
    _Roughness ("Perceptual roughness", Range(0, 1)) = 0.55
    _Detail ("Grain amount", Range(0, 1)) = 1
    _NormalAmt ("Grain normal amount", Range(0, 4)) = 1
    _DetailAlbedoMap ("Grain albedo (x2, sRGB 128 = none)", 2D) = "grey" {}
    _DetailNormalMap ("Grain normal", 2D) = "bump" {}
    _TileM ("Grain tile (m)", Float) = 0.012
  }
  SubShader {
    Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
    LOD 300
    CGPROGRAM
    #pragma surface surf Standard fullforwardshadows vertex:vert addshadow
    #pragma target 3.5
    sampler2D _MainTex, _DetailAlbedoMap, _DetailNormalMap;
    fixed4 _Color; half _Cutoff, _Roughness, _Detail, _NormalAmt; float _TileM;
    sampler2D _VxWearTex; half _WearK; sampler2D _VxWearMap; half _VxWearMapOn;   // _VxWearMap: the part's own wear map over UV2 (R = 128 + signed roughness offset). _VxWearTex: the mod's wear tile; _WearK: wear strength, 0 = original look.
    float2 wearTap (float3 pmm, float3 w) {   // r: scratches 0..1, g: grunge -0.5..0.5; triplanar in object mm, two scales
      float2 px = pmm.zy, py = pmm.xz + 101.0, pz = pmm.xy + 211.0; const float c = 0.7986, s = 0.6018;
      float4 a = tex2D (_VxWearTex, px / 64.0) * w.x + tex2D (_VxWearTex, py / 64.0) * w.y + tex2D (_VxWearTex, pz / 64.0) * w.z;
      float4 b = tex2D (_VxWearTex, float2 (c * px.x - s * px.y, s * px.x + c * px.y) / 41.0 + 0.37) * w.x + tex2D (_VxWearTex, float2 (c * py.x - s * py.y, s * py.x + c * py.y) / 41.0 + 0.37) * w.y
               + tex2D (_VxWearTex, float2 (c * pz.x - s * pz.y, s * pz.x + c * pz.y) / 41.0 + 0.37) * w.z;
      return float2 (max (a.r, 0.8 * b.r), 0.5 * (a.g + b.g) - 0.5);
    }
    struct Input { float2 uv_MainTex; float3 op; float3 on; float2 uv2_VxWearMap; };
    float3 safeN(float3 v) { return v * rsqrt(max(dot(v, v), 1e-12)); }
    float3 frameT(float3 n) { return abs(n.y) < 0.99 ? safeN(cross(float3(0, 1, 0), n)) : safeN(cross(float3(1, 0, 0), n)); }
    void vert(inout appdata_full v, out Input o) {
      UNITY_INITIALIZE_OUTPUT(Input, o);
      float3 n = safeN(v.normal); v.tangent = float4(frameT(n), 1); o.op = v.vertex.xyz; o.on = n;
    }
    void surf(Input IN, inout SurfaceOutputStandard o) {
      half4 mt = tex2D(_MainTex, IN.uv_MainTex); o.Alpha = mt.a * _Color.a; clip(o.Alpha - _Cutoff);
      float3 n = safeN(IN.on); float3 t = frameT(n); float3 b = cross(n, t);
      float3 w = pow(abs(n), 4); w /= max(w.x + w.y + w.z, 1e-5);
      float2 ux = IN.op.zy / _TileM, uy = IN.op.xz / _TileM, uz = IN.op.xy / _TileM;
      half ga = tex2D(_DetailAlbedoMap, ux).r * w.x + tex2D(_DetailAlbedoMap, uy).r * w.y + tex2D(_DetailAlbedoMap, uz).r * w.z;
      o.Albedo = mt.rgb * _Color.rgb * lerp(1, ga * unity_ColorSpaceDouble.r, _Detail);
      half2 dx = UnpackNormal(tex2D(_DetailNormalMap, ux)).xy, dy = UnpackNormal(tex2D(_DetailNormalMap, uy)).xy, dz = UnpackNormal(tex2D(_DetailNormalMap, uz)).xy;
      float3 pert = w.x * float3(0, dx.y, dx.x) + w.y * float3(dy.x, 0, dy.y) + w.z * float3(dz.x, dz.y, 0);
      pert -= n * dot(pert, n);
      float3 nObj = safeN(n + pert * _Detail * _NormalAmt);
      o.Normal = safeN(float3(dot(nObj, t), dot(nObj, b), dot(nObj, n)));
      float3 wn = pow (abs (normalize (IN.on)), 4); wn /= max (wn.x + wn.y + wn.z, 1e-5); float2 wt = wearTap (IN.op * 1000.0, wn);
      o.Albedo *= 1 + 0.02 * _WearK * wt.x;
      o.Smoothness = 1 - saturate(max(_Roughness + _WearK * (0.07 * wt.x + 0.010 * wt.y), 0.03)); o.Metallic = 0;
      if (_VxWearMapOn > 0.5) { o.Albedo /= 1 + 0.02 * _WearK * wt.x; o.Smoothness = 1 - saturate(max(_Roughness + _WearK * (tex2D (_VxWearMap, IN.uv2_VxWearMap).r * 255.0 - 128.0) * (2.9 / 4080.0), 0.03)); }   // With a per-part wear map, the map replaces the tile.
    }
    ENDCG
  }
  FallBack "Legacy Shaders/Transparent/Cutout/Diffuse"
}
