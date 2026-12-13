// VectrexStereo - VectrexStereo/PhosphorBake: the phosphor's "orange peel" texture, baked from Vectrex_EMU's model.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// Vectrex_EMU's phosphor peel, exactly its model (vecrender.py bumps()) - a BRIGHTNESS
// modulation, no normal tilt: gr = (vnoise(p - 0.35) - vnoise(p + 0.35)) * 4 in cells of 3.2 px of a 1834 px picture (0.391 mm on the CAD
// phosphor), baked by the mod into _Bake (R8: gr * 32 + 128, mipmapped - no shimmer at a distance).
//  - the phosphor grey x (1 + 0.005 k gr): a multiply pass over the phosphor (2x multiply: dst * 2 * 0.5 (1 + s));
//  - the light falling on it x (1 + 0.018 k gr): the 0.005 of the multiply plus 0.013 k gr x each light's own direct diffuse on the phosphor
//    (_Grey x light x N.L x attenuation with its shadow - EmuVR/Screen's diffuse is Lambert), signed: an add pass and a reverse-subtract pass.
// k = look.txt peelbake (1 = Vectrex_EMU's values). Drawn after the phosphor (forward, layered over it).
Shader "VectrexStereo/PhosphorBake" {
    Properties {
        _Bake ("The baked peel field gr (R8: gr * 32 + 128)", 2D) = "gray" {}
        _K ("Strength (look.txt peelbake)", Float) = 2
        _U0 ("v2w4: the bake's first uv", Float) = -0.05
        _US ("v2w4: the bake's uv span", Float) = 1.10
        _GreyF ("Vectrex_EMU's grey factor", Float) = 0.005
        _LightF ("The light's extra factor (0.018 - 0.005)", Float) = 0.013
        _Grey ("The phosphor's albedo (EmuVR/Screen _Color, set by the mod)", Color) = (0.3, 0.3, 0.3, 1)
    }
    SubShader {
        Tags { "RenderType" = "Transparent" "Queue" = "Geometry+2" "IgnoreProjector" = "True" "ForceNoShadowCasting" = "True" }
        CGINCLUDE
        #undef UNITY_COLORSPACE_GAMMA
        #include "UnityCG.cginc"
        #include "AutoLight.cginc"
        #include "UnityLightingCommon.cginc"
        sampler2D _Bake; float _K, _GreyF, _LightF, _U0, _US; fixed4 _Grey;
        struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 wp : TEXCOORD1; float3 wn : TEXCOORD2; SHADOW_COORDS (3) UNITY_VERTEX_OUTPUT_STEREO };
        v2f vert (appdata_base v) {
            v2f o; UNITY_SETUP_INSTANCE_ID (v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO (o);
            o.pos = UnityObjectToClipPos (v.vertex); o.uv = v.texcoord.xy; o.wp = mul (unity_ObjectToWorld, v.vertex).xyz; o.wn = UnityObjectToWorldNormal (v.normal);
            TRANSFER_SHADOW (o); return o;
        }
        float gr (float2 uv) { return (tex2D (_Bake, (uv - _U0) / _US).r * 255.0 - 128.0) / 32.0; }   // the bake covers uv _U0 .. _U0 + _US
        float3 lightExtra (v2f i, float3 L, float atten) { float3 n = normalize (i.wn); return _Grey.rgb * _LightColor0.rgb * atten * saturate (dot (n, L)) * (_K * _LightF * gr (i.uv)); }
        ENDCG
        Pass {   // the grey: x (1 + 0.005 k gr), a 2x multiply
            Tags { "LightMode" = "ForwardBase" }
            Blend DstColor SrcColor
            ZWrite Off Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            fixed4 frag (v2f i) : SV_Target { return fixed4 ((0.5 * (1.0 + _K * _GreyF * gr (i.uv))).xxx, 1); }
            ENDCG
        }
        Pass {   // the main light's extra: + where gr > 0
            Tags { "LightMode" = "ForwardBase" }
            Blend One One
            ZWrite Off Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            fixed4 frag (v2f i) : SV_Target { UNITY_LIGHT_ATTENUATION (atten, i, i.wp); return fixed4 (max (lightExtra (i, normalize (_WorldSpaceLightPos0.xyz), atten), 0), 0); }
            ENDCG
        }
        Pass {   // ... and - where gr < 0
            Tags { "LightMode" = "ForwardBase" }
            BlendOp RevSub
            Blend One One
            ZWrite Off Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            fixed4 frag (v2f i) : SV_Target { UNITY_LIGHT_ATTENUATION (atten, i, i.wp); return fixed4 (max (-lightExtra (i, normalize (_WorldSpaceLightPos0.xyz), atten), 0), 0); }
            ENDCG
        }
        Pass {   // every other light: +
            Tags { "LightMode" = "ForwardAdd" }
            Blend One One
            ZWrite Off Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd_fullshadows
            fixed4 frag (v2f i) : SV_Target { UNITY_LIGHT_ATTENUATION (atten, i, i.wp); return fixed4 (max (lightExtra (i, normalize (UnityWorldSpaceLightDir (i.wp)), atten), 0), 0); }
            ENDCG
        }
        Pass {   // ... and -
            Tags { "LightMode" = "ForwardAdd" }
            BlendOp RevSub
            Blend One One
            ZWrite Off Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd_fullshadows
            fixed4 frag (v2f i) : SV_Target { UNITY_LIGHT_ATTENUATION (atten, i, i.wp); return fixed4 (max (-lightExtra (i, normalize (UnityWorldSpaceLightDir (i.wp)), atten), 0), 0); }
            ENDCG
        }
    }
}
