// VectrexStereo - Vectrex/StandardRO: Unity's own Standard shader with reflection occlusion in the deferred pass.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// The passes, includes and keywords of Vectrex/StandardWearExact without its wear, for the CAD
// console's DE-9 plugs (EmuVR's ctl_buttons / ctl_case / ctl_stick, Standard): the mod gives each plug renderer its own copies of its materials on this
// shader. The deferred pass wraps Unity's vertDeferred / fragDeferred: the G-buffer's occlusion x the bake's visibility of the reflected direction
// (VxReflOcc.cginc) and the spot flag. Forward and shadow caster: Standard exactly. Compiled in a Linear colour-space project.
Shader "Vectrex/StandardRO" {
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
    _VxROOn ("T1174b the bake is on this renderer (the mod)", Float) = 0
  }
  CGINCLUDE
    #define UNITY_SETUP_BRDF_INPUT MetallicSetup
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
      #include "UnityStandardShadow.cginc"
      ENDCG
    }
    Pass {
      Name "DEFERRED"
      Tags { "LightMode" = "Deferred" }
      CGPROGRAM
      #pragma target 3.5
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
      #pragma vertex vxVertDeferred
      #pragma fragment vxFragDeferred
      #include "UnityStandardCore.cginc"
      #include "VxReflOcc.cginc"
      // Unity's own vertDeferred / fragDeferred, wrapped. The vertex passes the 16 SH visibility coefficients (TEXCOORD3..6) through; after Unity's G-buffer
      // setup, the occlusion (RT0.a, read by the deferred reflections pass alone) is multiplied by the visibility of the reflected direction, and RT2.a gets the spot flag.
      struct VxVIn { VertexInput v; float4 sh0 : TEXCOORD3; float4 sh1 : TEXCOORD4; float4 sh2 : TEXCOORD5; float4 sh3 : TEXCOORD6; };
      struct VxVOut { VertexOutputDeferred o; float4 sh0 : TEXCOORD8; float4 sh1 : TEXCOORD9; float4 sh2 : TEXCOORD10; float4 sh3 : TEXCOORD11; };
      VxVOut vxVertDeferred (VxVIn v) { VxVOut r; r.o = vertDeferred (v.v); r.sh0 = v.sh0; r.sh1 = v.sh1; r.sh2 = v.sh2; r.sh3 = v.sh3; return r; }
      void vxFragDeferred (VxVOut i, out half4 outGBuffer0 : SV_Target0, out half4 outGBuffer1 : SV_Target1, out half4 outGBuffer2 : SV_Target2, out half4 outEmission : SV_Target3
      #if defined(SHADOWS_SHADOWMASK) && (UNITY_ALLOWED_MRT_COUNT > 4)
        , out half4 outShadowMask : SV_Target4
      #endif
      ) {
        fragDeferred (i.o, outGBuffer0, outGBuffer1, outGBuffer2, outEmission
      #if defined(SHADOWS_SHADOWMASK) && (UNITY_ALLOWED_MRT_COUNT > 4)
          , outShadowMask
      #endif
        );
        UNITY_SETUP_INSTANCE_ID (i.o);
        float3 nW = outGBuffer2.xyz * 2 - 1; float3 vW = -normalize ((float3) i.o.eyeVec.xyz);
        outGBuffer0.a *= VxSHVis (i.sh0, i.sh1, i.sh2, i.sh3, nW, vW);
        if (_VxSpotSpec > 0.5) outGBuffer2.a = 2.0 / 3.0;
      }
      ENDCG
    }
  }
  FallBack "VertexLit"
}
