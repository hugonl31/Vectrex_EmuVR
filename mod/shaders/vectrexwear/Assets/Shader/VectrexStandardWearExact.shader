// VectrexStereo - Vectrex/StandardWearExact: Unity's own Standard shader with per-part wear in the BRDF setup.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// Used on glossy parts such as the moulded CAUTION panel (one of the three glossy rear labels, worn with look.txt casewearglossy)
// and the cartridge. The same passes, includes (UnityStandardCoreForward / UnityStandardShadow) and blend / z-write
// from the material - with one change: the BRDF input setup (UNITY_SETUP_BRDF_INPUT, the hook Standard itself uses) subtracts the part's wear
// from the smoothness. At _WearK 0 the subtraction is 0, so the look is exactly the original. The wear map comes in on UV2 through
// Standard's detail texcoord (i_tex.zw = uv1 when _UVSec = 1 - set by the mod's property block; the CAUTION material uses no detail map).
// _NORMALMAP is multi_compile here: a bundle without a material using it would strip shader_feature variants.
// Compiled in a Linear colour-space project, like every wear shader.
Shader "Vectrex/StandardWearExact" {
  Properties {
    _Color ("Color", Color) = (1, 1, 1, 1)
    _MainTex ("Albedo", 2D) = "white" {}
    _Cutoff ("Alpha Cutoff", Range(0.0, 1.0)) = 0.5
    _Glossiness ("Smoothness", Range(0.0, 1.0)) = 0.5
    _GlossMapScale ("Smoothness Scale", Range(0.0, 1.0)) = 1.0
    [Enum(Metallic Alpha,0,Albedo Alpha,1)] _SmoothnessTextureChannel ("Smoothness texture channel", Float) = 0
    [Gamma] _Metallic ("Metallic", Range(0.0, 1.0)) = 0.0
    _MetallicGlossMap ("Metallic", 2D) = "white" {}
    [ToggleOff] _SpecularHighlights ("Specular Highlights", Float) = 1.0
    [ToggleOff] _GlossyReflections ("Glossy Reflections", Float) = 1.0
    _BumpScale ("Scale", Float) = 1.0
    _BumpMap ("Normal Map", 2D) = "bump" {}
    _Parallax ("Height Scale", Range (0.005, 0.08)) = 0.02
    _ParallaxMap ("Height Map", 2D) = "black" {}
    _OcclusionStrength ("Strength", Range(0.0, 1.0)) = 1.0
    _OcclusionMap ("Occlusion", 2D) = "white" {}
    _EmissionColor ("Color", Color) = (0, 0, 0)
    _EmissionMap ("Emission", 2D) = "white" {}
    _DetailMask ("Detail Mask", 2D) = "white" {}
    _DetailAlbedoMap ("Detail Albedo x2", 2D) = "grey" {}
    _DetailNormalMapScale ("Scale", Float) = 1.0
    _DetailNormalMap ("Normal Map", 2D) = "bump" {}
    [Enum(UV0,0,UV1,1)] _UVSec ("UV Set for secondary textures", Float) = 0
    [HideInInspector] _Mode ("__mode", Float) = 0.0
    [HideInInspector] _SrcBlend ("__src", Float) = 1.0
    [HideInInspector] _DstBlend ("__dst", Float) = 0.0
    [HideInInspector] _ZWrite ("__zw", Float) = 1.0
    _VxWearMap ("v2w5 wear map (UV2; set per renderer by the mod)", 2D) = "gray" {}
    _VxWearMapOn ("v2w5 wear map on (the mod)", Float) = 0
    _WearK ("v2w5 wear strength (set by the mod)", Float) = 0
    _VxWearGain ("v2w5 per-label wear gain (the mod, T1045)", Float) = 1
    _VxWearSplit ("v2w5 split map: G = the scratch net (the cart, T1049)", Float) = 0
    _VxWearNet ("v2w5 the net's scale = cartdensity / 2.5 (the mod)", Float) = 1
    _VxFlat ("T1176 the cart's flat faces shade flat (the mod; 0 = off)", Float) = 0
    _VxWearWhite ("T1173 the cart's light scratches: albedo lift per unit of rough wear (the mod; 0 = none)", Float) = 0
  }
  CGINCLUDE
    sampler2D _VxWearMap; half _VxWearMapOn, _WearK, _VxWearGain, _VxWearSplit, _VxWearNet, _VxWearWhite, _VxFlat; float4x4 _VxCartW2L;
    // Wear map R (and, for split maps, the scratch net in G) is a signed smoothness offset around 128, scaled to the console's calibration.
    // t.zw = UV2, Standard's detail texcoord with _UVSec 1.
    half VxWearDelta (float4 t) { if (_VxWearMapOn < 0.5) return 0; half4 w = tex2D (_VxWearMap, t.zw); half m = w.r * 255.0 - 128.0; if (_VxWearSplit > 0.5) m += _VxWearNet * (w.g * 255.0 - 128.0); return _VxWearGain * _WearK * m * (1.65 / 4080.0); }
    // A scratch or scuff on black ABS reads light, because its torn surface scatters. The rough part of the wear (R and the net G above
    // 128 only, never the polish) lifts the linear albedo by _VxWearWhite x its smoothness loss. _VxWearWhite is 0 except on the cartridges.
    half VxWearLift (float4 t) { if (_VxWearMapOn < 0.5 || _VxWearWhite <= 0) return 0; half4 w = tex2D (_VxWearMap, t.zw); half m = max (w.r * 255.0 - 128.0, 0); if (_VxWearSplit > 0.5) m += _VxWearNet * max (w.g * 255.0 - 128.0, 0); return _VxWearWhite * _VxWearGain * _WearK * m * (1.65 / 4080.0); }
    // Flat-face shading for the cartridge: its mesh shades flat faces with smoothed vertex normals bent up to 14 degrees, and some flat
    // triangles lie 0.6 degrees off; at satin gloss these show straight-edged highlights. As a split-normal export would, a triangle
    // (normal from the screen derivatives of the world position, turned toward the camera) within about 1 degree of one of
    // the cartridge's six local axis directions shades with that exact axis (none beyond 2.5 degrees); rounded edges keep their smooth normals.
    // On those faces the normal map's near-flat part (BC7 noise turned by each UV chart's tangent frame) is faded out; the moulded relief is kept.
    void VxFlatFace (inout float4 ttw[3], float3 wp, half3 nt) { if (_VxFlat < 0.5) return; float3 ng = cross (ddy (wp), ddx (wp)); float lg = length (ng); if (lg < 1e-12) return; ng /= lg;
        if (dot (ng, _WorldSpaceCameraPos - wp) < 0) ng = -ng; float3 no = mul ((float3x3) _VxCartW2L, ng); no /= max (length (no), 1e-6); float3 an = abs (no);
        int k = an.x > an.y ? (an.x > an.z ? 0 : 2) : (an.y > an.z ? 1 : 2); float3 ax = normalize (float3 (_VxCartW2L[k][0], _VxCartW2L[k][1], _VxCartW2L[k][2])); if (dot (ax, ng) < 0) ax = -ax;
        float w = smoothstep (0.99905, 0.99985, an[k]); ttw[2].xyz = normalize (lerp (normalize (ttw[2].xyz), ax, w));
        float kk = 1 - w * (1 - smoothstep (0.03, 0.08, length (nt.xy))); ttw[0].xyz *= kk; ttw[1].xyz *= kk; }
    #ifdef _NORMALMAP
      #define VxNT(t) NormalInTangentSpace (t)
    #else
      #define VxNT(t) half3 (0, 0, 1)
    #endif
    #define UNITY_SETUP_BRDF_INPUT(t) MetallicSetup (t); o.smoothness = saturate (o.smoothness - VxWearDelta (t)); o.diffColor += VxWearLift (t); VxFlatFace (tangentToWorld, i_posWorld, VxNT (t))
  ENDCG
  SubShader {
    Tags { "RenderType" = "Opaque" "PerformanceChecks" = "False" }
    LOD 300
    Pass {
      Name "FORWARD"
      Tags { "LightMode" = "ForwardBase" }
      Blend [_SrcBlend] [_DstBlend]
      ZWrite [_ZWrite]
      CGPROGRAM
      #pragma target 3.0
      #pragma multi_compile __ _NORMALMAP
      #pragma multi_compile _ _ALPHATEST_ON _ALPHABLEND_ON _ALPHAPREMULTIPLY_ON
      #pragma shader_feature _EMISSION
      #pragma shader_feature _METALLICGLOSSMAP
      #pragma shader_feature ___ _DETAIL_MULX2
      #pragma shader_feature _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
      #pragma shader_feature _ _SPECULARHIGHLIGHTS_OFF
      #pragma shader_feature _ _GLOSSYREFLECTIONS_OFF
      #pragma shader_feature _PARALLAXMAP
      #pragma multi_compile_fwdbase
      #pragma multi_compile_fog
      #pragma multi_compile_instancing
      #pragma vertex vertBase
      #pragma fragment fragBase
      #include "UnityStandardCoreForward.cginc"
      ENDCG
    }
    Pass {
      Name "FORWARD_DELTA"
      Tags { "LightMode" = "ForwardAdd" }
      Blend [_SrcBlend] One
      Fog { Color (0, 0, 0, 0) }
      ZWrite Off
      ZTest LEqual
      CGPROGRAM
      #pragma target 3.0
      #pragma multi_compile __ _NORMALMAP
      #pragma multi_compile _ _ALPHATEST_ON _ALPHABLEND_ON _ALPHAPREMULTIPLY_ON
      #pragma shader_feature _METALLICGLOSSMAP
      #pragma shader_feature _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
      #pragma shader_feature _ _SPECULARHIGHLIGHTS_OFF
      #pragma shader_feature ___ _DETAIL_MULX2
      #pragma shader_feature _PARALLAXMAP
      #pragma multi_compile_fwdadd_fullshadows
      #pragma multi_compile_fog
      #pragma vertex vertAdd
      #pragma fragment fragAdd
      #include "UnityStandardCoreForward.cginc"
      ENDCG
    }
    Pass {
      Name "ShadowCaster"
      Tags { "LightMode" = "ShadowCaster" }
      ZWrite On ZTest LEqual
      CGPROGRAM
      #pragma target 3.0
      #pragma multi_compile _ _ALPHATEST_ON _ALPHABLEND_ON _ALPHAPREMULTIPLY_ON
      #pragma shader_feature _METALLICGLOSSMAP
      #pragma shader_feature _PARALLAXMAP
      #pragma multi_compile_shadowcaster
      #pragma multi_compile_instancing
      #pragma vertex vertShadowCaster
      #pragma fragment fragShadowCaster
      #undef UNITY_SETUP_BRDF_INPUT   // The shadow include pastes this name into ..._ShadowGetOneMinusReflectivity, so use Standard's own setup here: shadows carry no wear.
      #define UNITY_SETUP_BRDF_INPUT MetallicSetup
      #include "UnityStandardShadow.cginc"
      ENDCG
    }
    Pass {
      Name "DEFERRED"
      Tags { "LightMode" = "Deferred" }
      CGPROGRAM
      #pragma target 3.0
      #pragma exclude_renderers nomrt
      #pragma multi_compile __ _NORMALMAP
      #pragma multi_compile _ _ALPHATEST_ON _ALPHABLEND_ON _ALPHAPREMULTIPLY_ON
      #pragma shader_feature _EMISSION
      #pragma shader_feature _METALLICGLOSSMAP
      #pragma shader_feature _SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A
      #pragma shader_feature _ _SPECULARHIGHLIGHTS_OFF
      #pragma shader_feature ___ _DETAIL_MULX2
      #pragma shader_feature _PARALLAXMAP
      #pragma multi_compile_prepassfinal
      #pragma multi_compile_instancing
      #pragma vertex vertDeferred
      #pragma fragment fragDeferred
      #include "UnityStandardCore.cginc"
      ENDCG
    }
  }
  FallBack "VertexLit"
}
