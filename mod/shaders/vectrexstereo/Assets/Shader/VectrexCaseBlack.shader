// VectrexStereo - VectrexStereo/CaseBlack: a near-black, matte, opaque surface (like black velvet) for the console's black parts.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// Used for case_black (the screw-hole bottoms, the vent and slot floors, the disc behind the knob under P1 / P2) and tube_surround
// (the void round the tube's glass). It is a real, lit, opaque surface: Unity's StandardSpecular, both sides (Cull Off, the back side
// lit as its own front), casting and taking shadows, no emission. The mod sets _Alb (linear, from look.txt blackalb in sRGB 0..255),
// _F0 (blackf0, reflectance straight on; 0 = none) and _Rough (blackrough, perceptual roughness; 1 = no sheen). Defaults: sRGB 8, 0.01, 1.
Shader "VectrexStereo/CaseBlack" {
    Properties {
        _Alb ("Albedo (linear grey)", Range(0, 0.1)) = 0.00243
        _F0 ("Reflectance straight on", Range(0, 0.08)) = 0.01
        _Rough ("Perceptual roughness", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull (0 Off; 1 Front: the inside only - T904, the plugs)", Float) = 0
    }
    SubShader {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Cull [_Cull]
        CGPROGRAM
        #pragma surface surf StandardSpecular fullforwardshadows addshadow
        #pragma target 3.0
        float _Alb, _F0, _Rough;
        struct Input { float3 worldPos; float face : VFACE; };
        void surf (Input IN, inout SurfaceOutputStandardSpecular o) {
            o.Albedo = _Alb.xxx; o.Specular = _F0.xxx; o.Smoothness = 1.0 - saturate (_Rough); o.Occlusion = 1; o.Alpha = 1; o.Emission = 0;
            o.Normal = float3 (0, 0, IN.face > 0 ? 1 : -1);   // back side: flip the tangent-space normal, which also works on meshes without tangents
        }
        ENDCG
    }
    FallBack "Diffuse"
}
