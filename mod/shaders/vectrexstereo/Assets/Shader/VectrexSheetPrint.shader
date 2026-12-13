// VectrexStereo - VectrexStereo/SheetPrint: the overlay's opaque print as an opaque, shadow-receiving surface.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// The print is cut out to the opaque parts of the overlay. Unity draws shadows only on opaque surfaces, so this way the print
// takes the room's shadows and is lit like a poster: the lamps and the room's average light (its probes without their
// direction: no sky indoors), not its own screen's light (closer than _OwnLight).
// The clear plastic and the filters stay see-through: VectrexStereo/Sheet (the film) and VectrexStereo/SheetLit (gloss).
Shader "VectrexStereo/SheetPrint" {
    Properties {
        _MainTex ("Overlay (RGBA)", 2D) = "white" {}
        _PrintGloss ("Print smoothness", Range (0, 1)) = 0.35
        _Sheet ("Sheet size mm", Vector) = (162, 207, 0, 0)
        _Radius ("Corner radius mm", Float) = 9.5
        _OwnLight ("Its own screen's light: nearer than m", Float) = 0.35
        _ReflLight ("Reflections at full strength from this room light on", Float) = 0.3
    }
    SubShader {
        Tags { "Queue" = "AlphaTest" "RenderType" = "TransparentCutout" "IgnoreProjector" = "True" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Overlay fullforwardshadows novertexlights
        #pragma target 3.0
        #include "UnityPBSLighting.cginc"
        sampler2D _MainTex; half _PrintGloss, _Radius, _OwnLight, _ReflLight; float4 _Sheet;
        struct SurfaceOutputOv { fixed3 Albedo; float3 Normal; half3 Emission; half Metallic; half Smoothness; half Occlusion; fixed Alpha; float3 WP; };
        SurfaceOutputStandard Std (SurfaceOutputOv s) {
            SurfaceOutputStandard o; o.Albedo = s.Albedo; o.Normal = s.Normal; o.Emission = s.Emission; o.Metallic = s.Metallic;
            o.Smoothness = s.Smoothness; o.Occlusion = s.Occlusion; o.Alpha = 1; return o;
        }
        bool OwnLight (float3 wp) { return _WorldSpaceLightPos0.w > 0.5 && distance (_WorldSpaceLightPos0.xyz, wp) < _OwnLight; }
        inline half4 LightingOverlay (SurfaceOutputOv s, float3 viewDir, UnityGI gi) {
            if (OwnLight (s.WP)) gi.light.color = 0;
            half4 c = LightingStandard (Std (s), viewDir, gi); c.a = 1; return c;
        }
        inline void LightingOverlay_GI (SurfaceOutputOv s, UnityGIInput data, inout UnityGI gi) {
            LightingStandard_GI (Std (s), data, gi);
            if (OwnLight (data.worldPos)) gi.light.color = 0;
            float3 avg = max (float3 (unity_SHAr.w, unity_SHAg.w, unity_SHAb.w), 0);
            gi.indirect.diffuse = avg * s.Occlusion;
            gi.indirect.specular *= saturate (max (max (avg.r, avg.g), avg.b) / _ReflLight);
        }
        struct Input { float2 uv_MainTex; float3 worldPos; };
        void surf (Input IN, inout SurfaceOutputOv o) {
            float2 p = (IN.uv_MainTex - 0.5) * _Sheet.xy;
            float2 q = abs (p) - (_Sheet.xy * 0.5 - _Radius);
            clip (_Radius - length (max (q, 0)));
            fixed4 c = tex2D (_MainTex, IN.uv_MainTex);
            clip (c.a - 0.996);                                 // only the opaque print
            o.Albedo = c.rgb; o.Alpha = 1;
            o.Metallic = 0; o.Occlusion = 1; o.Emission = 0; o.Smoothness = _PrintGloss;
            o.WP = IN.worldPos;
        }
        ENDCG
    }
}
