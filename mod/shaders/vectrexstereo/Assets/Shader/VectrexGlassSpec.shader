// VectrexStereo - VectrexStereo/GlassSpec: the screen glass's highlights from the lights, shadowed the way any opaque object is.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// The glass material itself is transparent and Unity gives transparent objects no shadows, so its direct highlights are drawn here: a layer on
// the glass mesh in the opaque queue (Geometry+4: after the phosphor and its layers, before the glass), added (Blend One One), Unity's own Standard
// BRDF1 direct term with the glass's values (F0 = Unity's dielectric 0.04, its smoothness _Smooth, no diffuse, no room reflection - the glass draws
// that itself), each light with its own attenuation and shadow (multi_compile_fwdbase / fwdadd_fullshadows) x the bezel's visibility for lights that
// cast shadows (VectrexAperture.cginc). The passes are hand-written because a surface shader's forward base pass gets no sun in EmuVR's deferred camera.
Shader "VectrexStereo/GlassSpec" {
    Properties {
        _Smooth ("The glass's smoothness (its Standard _Glossiness)", Range(0, 1)) = 0.95
        _Dbg ("Test: an emission (0 = none)", Color) = (0, 0, 0, 0)
        _Apt ("The bezel shades the lights (set per console with the frame)", Float) = 0
        _AptL ("The bezel's ledge outline: half w, half h, corner r, frame z (mm)", Vector) = (78.15, 100.58, 5.5, 10.3)
        _AptF ("The bezel's front outline: half w, half h, corner r, frame z (mm)", Vector) = (107.2, 111.44, 10.5, 57.4)
        _AptSoft ("The bezel edge's soft width: the floor, mm", Float) = 1.0
        _AptSoftDir ("... for directional lights (the sun's cascades), mm", Float) = 8
        _AptSoftAng ("... for point / spot lights: x the distance to the light", Float) = 0.006
    }
    SubShader {
        Tags { "RenderType" = "Transparent" "Queue" = "Geometry+4" "IgnoreProjector" = "True" "ForceNoShadowCasting" = "True" }
        CGINCLUDE
        #undef UNITY_COLORSPACE_GAMMA   // this bundle's project is Gamma but EmuVR is Linear: compute as Standard does in Linear - F0 0.04, no gamma branch
        #include "UnityCG.cginc"
        #include "AutoLight.cginc"
        #include "UnityStandardBRDF.cginc"
        #include "VectrexAperture.cginc"
        half _Smooth; fixed4 _Dbg;
        struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 wn : TEXCOORD1; SHADOW_COORDS (2) UNITY_VERTEX_OUTPUT_STEREO };
        v2f vert (appdata_base v) {
            v2f o; UNITY_SETUP_INSTANCE_ID (v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO (o);
            o.pos = UnityObjectToClipPos (v.vertex); o.wp = mul (unity_ObjectToWorld, v.vertex).xyz; o.wn = UnityObjectToWorldNormal (v.normal);
            TRANSFER_SHADOW (o); return o;
        }
        half3 spec (v2f i, float3 L, half atten) {
            float3 n = normalize (i.wn), V = normalize (UnityWorldSpaceViewDir (i.wp));
        #if defined (VECTREX_APT_LIGHT)
            atten *= aptVis (i.wp, L);
        #endif
            UnityLight light; light.color = _LightColor0.rgb * atten; light.dir = L; light.ndotl = 0;
            UnityIndirect ind; ind.diffuse = 0; ind.specular = 0;
            half3 sc = unity_ColorSpaceDielectricSpec.rgb;
            return BRDF1_Unity_PBS (half3 (0, 0, 0), sc, 1 - sc.r, _Smooth, n, V, light, ind).rgb;   // Standard's direct term: diffuse colour 0, F0 0.04
        }
        ENDCG
        Pass {
            Tags { "LightMode" = "ForwardBase" }
            Blend One One
            ZWrite Off
            Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma target 3.0
            half4 frag (v2f i) : SV_Target { UNITY_LIGHT_ATTENUATION (atten, i, i.wp); return half4 (spec (i, normalize (_WorldSpaceLightPos0.xyz), atten) + _Dbg.rgb, 0); }
            ENDCG
        }
        Pass {
            Tags { "LightMode" = "ForwardAdd" }
            Blend One One
            ZWrite Off
            Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd_fullshadows
            #pragma target 3.0
            half4 frag (v2f i) : SV_Target { UNITY_LIGHT_ATTENUATION (atten, i, i.wp); return half4 (spec (i, normalize (UnityWorldSpaceLightDir (i.wp)), atten), 0); }
            ENDCG
        }
    }
}
