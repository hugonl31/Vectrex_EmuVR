// VectrexStereo - Vectrex/CaseBlackRO: the console's matte black parts, with reflection occlusion.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// Based on the console UGC's Vectrex/CaseBlack (compiled into the UGC because Unity's built-in Unlit/Color did not draw in
// single-pass stereo). It is a real, lit, opaque surface that looks as black and non-reflective as possible, like black velvet:
// Unity's StandardSpecular, both sides (Cull Off; the back side is lit as its own front), casting and receiving shadows, no emission.
// The CAD console's black parts use it: case_black (screw-hole bottoms, vent and slot floors, the disc behind the knob under P1 / P2)
// and tube_surround (the void around the tube's glass). The mod sets _Alb (linear, from look.txt blackalb in sRGB 0..255),
// _F0 (blackf0, reflectance straight on; 0 = none) and _Rough (blackrough, perceptual roughness; 1 = no sheen). Defaults: sRGB 8, 0.01, 1.
// This variant adds the reflection-occlusion hooks of VxReflOcc.cginc. The mod swaps it in on the console's case_black and
// tube_surround materials; the plugs' insides keep the UGC's shader.
Shader "Vectrex/CaseBlackRO" {
    Properties {
        _Alb ("Albedo (linear grey)", Range(0, 0.1)) = 0.00243
        _F0 ("Reflectance straight on", Range(0, 0.08)) = 0.01
        _Rough ("Perceptual roughness", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull (0 Off: both sides; 1 Front: the inside only - T904, the plugs)", Float) = 0
    }
    SubShader {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]
        CGPROGRAM
        #pragma surface surf VxSpec fullforwardshadows addshadow vertex:vert
        #pragma target 3.5
        #include "VxReflOcc.cginc"
        // Lighting model VxSpec (VxReflOcc.cginc): StandardSpecular plus the baked reflection visibility on the probe term and the spot flag.
        float _Alb, _F0, _Rough;
        // The 16 SH visibility coefficients per vertex arrive on TEXCOORD3..6 (vertex streams set by the mod).
        struct appdata_vx { float4 vertex : POSITION; float4 tangent : TANGENT; float3 normal : NORMAL; float4 texcoord : TEXCOORD0; float4 texcoord1 : TEXCOORD1; float4 texcoord2 : TEXCOORD2;
            float4 texcoord3 : TEXCOORD3; float4 texcoord4 : TEXCOORD4; float4 texcoord5 : TEXCOORD5; float4 texcoord6 : TEXCOORD6; fixed4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct Input { float3 worldPos; float face : VFACE; float4 sh0; float4 sh1; float4 sh2; float4 sh3; };
        void vert (inout appdata_vx v, out Input o) { UNITY_INITIALIZE_OUTPUT (Input, o); o.sh0 = v.texcoord3; o.sh1 = v.texcoord4; o.sh2 = v.texcoord5; o.sh3 = v.texcoord6; }
        void surf (Input IN, inout SurfaceOutputVx o) {
            o.Albedo = _Alb.xxx; o.Specular = _F0.xxx; o.Smoothness = 1.0 - saturate (_Rough); o.Occlusion = 1; o.Alpha = 1; o.Emission = 0;
            o.Normal = float3 (0, 0, IN.face > 0 ? 1 : -1); VxSetSH (o, VxSHData (0, 0, IN.sh0, IN.sh1, IN.sh2, IN.sh3));   // The back side gets its own normal: a tangent-space flip, which also works on meshes without tangents.
        }
        ENDCG
    }
    FallBack "Diffuse"
}
