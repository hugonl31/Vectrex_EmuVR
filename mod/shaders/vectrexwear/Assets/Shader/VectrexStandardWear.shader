// VectrexStereo - Vectrex/StandardWear: Unity's Standard shader with the case's surface wear added.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// Unity's Standard (metallic workflow: _Color x _MainTex, _Metallic / _MetallicGlossMap, _Glossiness /
// _GlossMapScale and the albedo-alpha smoothness source, _BumpMap x _BumpScale, _OcclusionMap x _OcclusionStrength, _EmissionColor x _EmissionMap)
// as a surface shader, so a swapped material keeps its values and keywords, plus the case's wear (_WearK, set by the mod: look.txt cartwear
// on the Vectrex cartridge's plastic, ctlwearglossy on the controller's buttons and joystick flange): smoothness -= _WearK * (0.07 scratch + 0.010 grunge).
// Compiled in a Linear colour-space project. multi_compile, not shader_feature: this bundle holds no materials, so feature variants would be stripped.
Shader "Vectrex/StandardWear" {
  Properties {
    _VxWearMap ("v2w5 wear map (UV2; set per renderer by the mod)", 2D) = "gray" {}
    _VxWearMapOn ("v2w5 wear map on (the mod)", Float) = 0
    _Color ("Color", Color) = (1, 1, 1, 1)
    _MainTex ("Albedo", 2D) = "white" {}
    _Glossiness ("Smoothness", Range(0, 1)) = 0.5
    _GlossMapScale ("Smoothness scale", Range(0, 1)) = 1
    [Gamma] _Metallic ("Metallic", Range(0, 1)) = 0
    _MetallicGlossMap ("Metallic", 2D) = "white" {}
    _BumpScale ("Scale", Float) = 1
    _BumpMap ("Normal map", 2D) = "bump" {}
    _OcclusionStrength ("Occlusion strength", Range(0, 1)) = 1
    _OcclusionMap ("Occlusion", 2D) = "white" {}
    _EmissionColor ("Emission colour", Color) = (0, 0, 0)
    _EmissionMap ("Emission", 2D) = "white" {}
    _WearK ("v2w4 wear strength (set by the mod)", Float) = 0
    _WearDensity ("v2w4 scratch density (set by the mod: 1 the case's, 2.5 the cart's)", Float) = 1
  }
  SubShader {
    Tags { "RenderType" = "Opaque" }
    LOD 300
    CGPROGRAM
    #pragma surface surf Standard fullforwardshadows vertex:vert
    #pragma target 3.5
    #pragma multi_compile __ _NORMALMAP
    #pragma multi_compile __ _METALLICGLOSSMAP
    #pragma multi_compile __ _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
    #pragma multi_compile __ _EMISSION
    sampler2D _MainTex, _MetallicGlossMap, _BumpMap, _OcclusionMap, _EmissionMap;
    fixed4 _Color, _EmissionColor; half _Glossiness, _GlossMapScale, _Metallic, _BumpScale, _OcclusionStrength;
    sampler2D _VxWearTex; half _WearK; sampler2D _VxWearMap; half _VxWearMapOn;   // _VxWearMap: the part's own wear map over UV2 (R = 128 + signed roughness offset). _VxWearTex: the mod's wear tile; _WearK: wear strength, 0 = original look.
    float2 wearTap (float3 pmm, float3 w) {   // r: scratches 0..1, g: grunge -0.5..0.5; triplanar in object mm, two scales
      float2 px = pmm.zy, py = pmm.xz + 101.0, pz = pmm.xy + 211.0; const float c = 0.7986, s = 0.6018;
      float4 a = tex2D (_VxWearTex, px / 64.0) * w.x + tex2D (_VxWearTex, py / 64.0) * w.y + tex2D (_VxWearTex, pz / 64.0) * w.z;
      float4 b = tex2D (_VxWearTex, float2 (c * px.x - s * px.y, s * px.x + c * px.y) / 41.0 + 0.37) * w.x + tex2D (_VxWearTex, float2 (c * py.x - s * py.y, s * py.x + c * py.y) / 41.0 + 0.37) * w.y
               + tex2D (_VxWearTex, float2 (c * pz.x - s * pz.y, s * pz.x + c * pz.y) / 41.0 + 0.37) * w.z;
      return float2 (max (a.r, 0.8 * b.r), 0.5 * (a.g + b.g) - 0.5);
    }
    half _WearDensity;   // Denser scratches for the cartridge: 1 = the case's two samples; up to 2.5 adds three more, smaller and rotated, for an even, dense net.
    float wearDense (float3 pmm, float3 w) {
      float2 px = pmm.zy, py = pmm.xz + 101.0, pz = pmm.xy + 211.0; float sc = 0;
      float3 S = float3 (27.0, 17.0, 11.0), A = float3 (1.2392, 1.9722, 2.6354), O = float3 (0.61, 0.83, 0.19); float3 K = saturate ((_WearDensity - float3 (1.0, 1.5, 2.0)) * 2.0);
      [unroll] for (int i = 0; i < 3; i++) { float c = cos (A[i]), s = sin (A[i]);
        float r = tex2D (_VxWearTex, float2 (c * px.x - s * px.y, s * px.x + c * px.y) / S[i] + O[i]).r * w.x + tex2D (_VxWearTex, float2 (c * py.x - s * py.y, s * py.x + c * py.y) / S[i] + O[i]).r * w.y
                + tex2D (_VxWearTex, float2 (c * pz.x - s * pz.y, s * pz.x + c * pz.y) / S[i] + O[i]).r * w.z;
        sc = max (sc, 0.8 * K[i] * r); }
      return sc;
    }
    struct Input { float2 uv_MainTex; float3 op; float3 on; float2 uv2_VxWearMap; };
    void vert (inout appdata_full v, out Input o) { UNITY_INITIALIZE_OUTPUT (Input, o); o.op = v.vertex.xyz; o.on = v.normal; }
    void surf (Input IN, inout SurfaceOutputStandard o) {
      float2 uv = IN.uv_MainTex; fixed4 c = tex2D (_MainTex, uv) * _Color;
      half metal = _Metallic, gloss = _Glossiness;
    #if defined (_METALLICGLOSSMAP)
      half4 mg = tex2D (_MetallicGlossMap, uv); metal = mg.r;
      #if defined (_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A)
        gloss = tex2D (_MainTex, uv).a * _GlossMapScale;
      #else
        gloss = mg.a * _GlossMapScale;
      #endif
    #elif defined (_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A)
      gloss = tex2D (_MainTex, uv).a * _Glossiness;
    #endif
    #if defined (_NORMALMAP)
      o.Normal = UnpackScaleNormal (tex2D (_BumpMap, uv), _BumpScale);
    #endif
      half occ = tex2D (_OcclusionMap, uv).g; o.Occlusion = lerp (1, occ, _OcclusionStrength);
    #if defined (_EMISSION)
      o.Emission = tex2D (_EmissionMap, uv).rgb * _EmissionColor.rgb;
    #endif
      float3 wn = pow (abs (normalize (IN.on)), 4); wn /= max (wn.x + wn.y + wn.z, 1e-5); float2 wt = wearTap (IN.op * 1000.0, wn);
      if (_WearDensity > 1.0) wt.x = max (wt.x, wearDense (IN.op * 1000.0, wn));
      o.Albedo = c.rgb * (1 + 0.02 * _WearK * wt.x); o.Metallic = metal;
      o.Smoothness = saturate (gloss - _WearK * (0.07 * wt.x + 0.010 * wt.y)); o.Alpha = 1;
      if (_VxWearMapOn > 0.5) { o.Albedo = c.rgb; o.Smoothness = saturate (gloss - _WearK * (tex2D (_VxWearMap, IN.uv2_VxWearMap).r * 255.0 - 128.0) * (2.9 / 4080.0)); }   // With a per-part wear map, the map replaces the tile.
    }
    ENDCG
  }
  FallBack "Standard"
}
