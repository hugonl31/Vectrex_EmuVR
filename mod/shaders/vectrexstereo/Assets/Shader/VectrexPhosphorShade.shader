// VectrexStereo - VectrexStereo/PhosphorShade: the case's shadow on EmuVR's phosphor diffuse lighting.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// EmuVR's own EmuVR/Screen stays on the phosphor untouched (its picture, its grey); this layer, drawn after it and the sheen (the same mesh,
// Queue Geometry+2), SUBTRACTS (BlendOp RevSub) the part of each shadow-casting light's diffuse that the bezel blocks (VectrexAperture.cginc):
// EmuVR's direct diffuse for that light (Lambert, albedo _Grey = EmuVR's _Color - its specular map is black - with the light's own attenuation
// and shadow map; a full-subtraction check matches Lambert, not Standard BRDF1's Disney diffuse) x (1 - the bezel's visibility).
// Lights without shadows, the ambient and the reflections are left alone.
// _AptForce 1 (test aid): visibility 0 for every shadow-casting light - removes the whole of EmuVR's direct diffuse, to check the match.
Shader "VectrexStereo/PhosphorShade" {
    Properties {
        _Grey ("EmuVR's phosphor albedo (its _Color, set per console)", Color) = (0.294, 0.304, 0.32, 1)
        _AptL ("The bezel's ledge outline: half w, half h, corner r, frame z (mm)", Vector) = (78.15, 100.58, 5.5, 10.3)
        _AptF ("The bezel's front outline: half w, half h, corner r, frame z (mm)", Vector) = (107.2, 111.44, 10.5, 57.4)
        _AptSoft ("The bezel edge's soft width: the floor, mm", Float) = 1.0
        _AptSoftDir ("... for directional lights (the sun's cascades), mm", Float) = 8
        _AptSoftAng ("... for point / spot lights: x the distance to the light", Float) = 0.006
        _Apt ("The bezel test on (set per console with the frame)", Float) = 0
        _AptForce ("Test: the whole direct diffuse of shadow-casting lights removed", Float) = 0
        _Disney ("The diffuse law: 0 Lambert (EmuVR/Screen, measured T932), 1 Standard BRDF1 Disney", Float) = 0
    }
    SubShader {
        Tags { "RenderType" = "Transparent" "Queue" = "Geometry+2" "IgnoreProjector" = "True" "ForceNoShadowCasting" = "True" }
        CGINCLUDE
        #include "UnityCG.cginc"
        #include "AutoLight.cginc"
        #include "UnityStandardBRDF.cginc"
        #include "VectrexAperture.cginc"
        fixed4 _Grey; float _AptForce, _Disney;
        struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 wn : TEXCOORD1; SHADOW_COORDS (2) UNITY_VERTEX_OUTPUT_STEREO };
        v2f vert (appdata_base v) {
            v2f o; UNITY_SETUP_INSTANCE_ID (v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO (o);
            o.pos = UnityObjectToClipPos (v.vertex); o.wp = mul (unity_ObjectToWorld, v.vertex).xyz; o.wn = UnityObjectToWorldNormal (v.normal);
            TRANSFER_SHADOW (o); return o;
        }
        half4 blocked (v2f i, float3 L, half atten) {
            float3 n = normalize (i.wn), V = normalize (UnityWorldSpaceViewDir (i.wp));
            float vis = _AptForce > 0.5 ? 0.0 : aptVis (i.wp, L); if (vis >= 1.0) return 0;
            float nl = saturate (dot (n, L)); float nv = abs (dot (n, V)); float3 h = Unity_SafeNormalize (L + V); float lh = saturate (dot (L, h));
            half diffuseTerm = _Disney > 0.5 ? DisneyDiffuse (nv, nl, lh, 1.0) * nl : nl;   // EmuVR/Screen's direct diffuse is Lambert; _Disney 1 = BRDF1 Disney
            return half4 (_Grey.rgb * _LightColor0.rgb * (diffuseTerm * atten * (1.0 - vis)), 0);
        }
        ENDCG
        Pass {
            Tags { "LightMode" = "ForwardBase" }
            BlendOp RevSub
            Blend One One
            ZWrite Off
            Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma target 3.0
            half4 frag (v2f i) : SV_Target {
            #if defined (VECTREX_APT_LIGHT)
                UNITY_LIGHT_ATTENUATION (atten, i, i.wp); return blocked (i, normalize (_WorldSpaceLightPos0.xyz), atten);
            #else
                return 0;
            #endif
            }
            ENDCG
        }
        Pass {
            Tags { "LightMode" = "ForwardAdd" }
            BlendOp RevSub
            Blend One One
            ZWrite Off
            Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd_fullshadows
            #pragma target 3.0
            half4 frag (v2f i) : SV_Target {
            #if defined (VECTREX_APT_LIGHT)
                UNITY_LIGHT_ATTENUATION (atten, i, i.wp); return blocked (i, normalize (UnityWorldSpaceLightDir (i.wp)), atten);
            #else
                return 0;
            #endif
            }
            ENDCG
        }
    }
}
