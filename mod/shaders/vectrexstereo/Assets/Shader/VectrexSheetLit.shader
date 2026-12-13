// VectrexStereo - VectrexStereo/SheetLit: a Vectrex overlay lit like any prop in EmuVR's room.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// Drawn over VectrexStereo/Sheet (which tints the light through the film and adds the scratches' glow). Unity's Standard lighting
// (the room's light probes, its lamps, its reflections), premultiplied: the opaque print is a coloured matte surface
// (alpha 1); the clear plastic keeps only a trace of colour (_FiltA) and its gloss - the room's lights glint on it where
// they shine on it, at full strength whatever the alpha (alpha:premul).
// EmuVR gives every screen a light of its own, right at the glass, which would light the overlay on it flat and too bright
// day and night. A light closer than _OwnLight (m) to the sheet is that light and is left out.
Shader "VectrexStereo/SheetLit" {
    Properties {
        _MainTex ("Overlay (RGBA)", 2D) = "white" {}
        _Gloss ("Plastic smoothness", Range (0, 1)) = 0.85
        _PrintGloss ("Print smoothness", Range (0, 1)) = 0.35
        _FiltA ("Filters: their own colour's share", Range (0, 1)) = 0.06
        _Sheet ("Sheet size mm", Vector) = (162, 207, 0, 0)
        _Radius ("Corner radius mm", Float) = 9.5
        _OwnLight ("Its own screen's light: nearer than m", Float) = 0.35
        _ReflLight ("Reflections at full strength from this room light on", Float) = 0.3
        _ScrLamp ("Scratches: the room's lamps x (the mod sets it)", Float) = 0.3
        _ScrCone ("Scratches: shine this far from a lamp's reflection, radians", Float) = 0.6
    }
    SubShader {
        Tags { "Queue" = "Transparent+60" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off Cull Off
        CGPROGRAM
        #pragma surface surf Overlay alpha:premul novertexlights
        #pragma target 3.0
        #include "UnityPBSLighting.cginc"
        #include "VectrexScratchLit.cginc"
        sampler2D _MainTex; half _Gloss, _PrintGloss, _FiltA, _Radius, _OwnLight, _ReflLight; float4 _Sheet;
        struct SurfaceOutputOv { fixed3 Albedo; float3 Normal; half3 Emission; half Metallic; half Smoothness; half Occlusion; fixed Alpha; float3 WP;
                                 half Print; float4 SA; float4 SB; float4 SC; half3 Trans; };
        SurfaceOutputStandard Std (SurfaceOutputOv s) {
            SurfaceOutputStandard o; o.Albedo = s.Albedo * s.Alpha;   // premultiplied here: the surface-shader generator includes UnityPBSLighting before any define
            o.Normal = s.Normal; o.Emission = s.Emission; o.Metallic = s.Metallic;
            o.Smoothness = s.Smoothness; o.Occlusion = s.Occlusion; o.Alpha = s.Alpha; return o;
        }
        bool OwnLight (float3 wp) { return _WorldSpaceLightPos0.w > 0.5 && distance (_WorldSpaceLightPos0.xyz, wp) < _OwnLight; }
        inline half4 LightingOverlay (SurfaceOutputOv s, float3 viewDir, UnityGI gi) {
            if (OwnLight (s.WP)) gi.light.color = 0;
            // on the print only the scratches - the print itself is drawn by VectrexStereo/SheetPrint
            half4 c = s.Print > 0.5 ? half4 (0, 0, 0, 0) : LightingStandard (Std (s), viewDir, gi);
            ScrS sc; sc.a = s.SA; sc.b = s.SB; sc.c = s.SC;
            c.rgb += ScrLight (sc, gi.light.dir, gi.light.color, viewDir, s.Trans);   // the scratches catch the room's lights
            return c;
        }
        inline void LightingOverlay_GI (SurfaceOutputOv s, UnityGIInput data, inout UnityGI gi) {
            LightingStandard_GI (Std (s), data, gi);
            if (OwnLight (data.worldPos)) gi.light.color = 0;
            // The probes' light without its direction - the room's average light here, as on a wall or a poster - so an
            // overlay tilted upwards does not take the sky's light indoors.
            float3 avg = max (float3 (unity_SHAr.w, unity_SHAg.w, unity_SHAb.w), 0);
            gi.indirect.diffuse = avg * s.Occlusion;
            // Unity's reflections come from a fixed picture of the surroundings (the daytime sky), bright whatever the hour, so
            // the glossy plastic would shine in a dark room. Its reflections follow the light that really reaches it (the room's
            // probes): dark at night.
            float amb = max (max (avg.r, avg.g), avg.b);
            gi.indirect.specular *= saturate (amb / _ReflLight);
        }
        struct Input { float2 uv_MainTex; float3 worldPos; };
        void surf (Input IN, inout SurfaceOutputOv o) {
            float2 p = (IN.uv_MainTex - 0.5) * _Sheet.xy;
            float2 q = abs (p) - (_Sheet.xy * 0.5 - _Radius);
            clip (_Radius - length (max (q, 0)));
            fixed4 c = tex2D (_MainTex, IN.uv_MainTex);
            float opq = step (0.996, c.a), filt = step (0.004, c.a) * (1 - opq);
            o.Print = opq;                                      // the print is drawn by VectrexStereo/SheetPrint; its scratches here
            ScrS sc = ScrSample (IN.uv_MainTex); o.SA = sc.a; o.SB = sc.b; o.SC = sc.c;
            float3 hue = c.rgb / max (max (max (c.r, c.g), c.b), 0.02);
            o.Trans = lerp (lerp (float3 (1, 1, 1), hue, filt), float3 (0, 0, 0), opq);
            o.Albedo = c.rgb * (1 - opq);
            o.Alpha = filt * _FiltA;
            o.Metallic = 0; o.Occlusion = 1; o.Emission = 0;
            o.Smoothness = lerp (_Gloss, _PrintGloss, opq);
            o.WP = IN.worldPos;
        }
        ENDCG
    }
}
