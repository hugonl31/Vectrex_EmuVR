// VectrexStereo - VectrexStereo/Screen: the Vectrex screen picture, in stereo for the 3D Imager.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// The core sends both eyes side by side (left half = left eye); each eye's pass shows its own half (unity_StereoEyeIndex,
// set per eye in multi-pass stereo). One view (desktop): the left eye. _Swap = 1 swaps the eyes.
// _Stereo 0 shows the whole frame: the 2D games' raw Vectrex_EMU picture, unlit, x _Gain.
Shader "VectrexStereo/Screen" {
    Properties {
        _MainTex ("Picture (both eyes side by side)", 2D) = "black" {}
        _Gain ("Brightness", Float) = 1.0
        _Swap ("Swap eyes", Float) = 0.0
        _Stereo ("1: each eye its half (3D Imager), 0: the whole frame (v2o raw 2D)", Float) = 1.0
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcB ("Blend source (v2o 3D: One - added onto the phosphor)", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstB ("Blend destination (v2o 3D: One; opaque: Zero)", Float) = 0
        _ZW ("Depth write (opaque 1, the added layer 0)", Float) = 1
    }
    SubShader {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass {
            Blend [_SrcB] [_DstB]
            ZWrite [_ZW]
            ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Gain; float _Swap; float _Stereo;
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert (appdata_base v) {
                v2f o; UNITY_SETUP_INSTANCE_ID (v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO (o);
                o.pos = UnityObjectToClipPos (v.vertex); o.uv = v.texcoord.xy; return o;
            }
            fixed4 frag (v2f i) : SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX (i);
                float eye = abs ((float) unity_StereoEyeIndex - _Swap);
                float2 su = saturate (i.uv);   // the phosphor runs 3 mm past the picture's border: repeat its edge texels, never the other eye's half
                fixed4 c = tex2D (_MainTex, float2 (su.x * lerp (1.0, 0.5, _Stereo) + 0.5 * eye * _Stereo, su.y));   // _Stereo 0 = the whole frame, as it is
                return fixed4 (c.rgb * _Gain, 1);
            }
            ENDCG
        }
    }
}
