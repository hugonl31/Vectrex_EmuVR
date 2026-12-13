// VectrexStereo - VectrexStereo/PhosphorSheen: the matte phosphor's specular sheen with its fine orange peel, as a separate layer.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// A non-emissive layer. EmuVR's own EmuVR/Screen stays on the phosphor (screen_mesh) with all its keywords (LCD_MODE, SUBPIXEL_MODE,
// _EMISSION, _SPECGLOSSMAP): the picture is EmuVR's own path, untouched. The mod gives EmuVR's material a black _SpecGlossMap (no
// specular of its own: the face is EmuVR's grey diffuse + its picture) and draws this over the same mesh, added (Blend One One, no
// depth write): only the specular of a matte face - perceptual roughness 0.55, F0 0.04 - with the fine orange peel (a smooth
// value-noise bump, cell _BumpMM mm, RMS tilt _BumpDeg deg; the noise's RMS gradient is 0.546 per cell).
// Filtered against streaks along the edges and glitter in steep close-ups:
//  - the peel fades to flat where a cell gets smaller than _AAPx screen pixels (its normal is no longer resolved: a mip to flat),
//  - and at grazing views (N.V below _Graze),
//  - the whole layer fades out within _EdgeUV of the phosphor's UV border (its curled edge under the frame).
// Shielding by the case, so that light does not seem to pass through it:
//  - the lights' specular takes their shadows (fullforwardshadows): the case shades it;
//  - the room's reflection (probes / ambient specular) is occluded by the frame hood: a reflected ray that does not leave through the ledge's
//    opening (frame z _HoodZ, a superellipse _HoodA x _HoodB, exponent _HoodN) sees the dark frame walls - x _HoodFloor. Per console
//    (_Hood 1 and the frame _GO .. _GN from the mod, a MaterialPropertyBlock on the CAD console's layer; 0 = off);
//  - each shadow-casting light's specular x the bezel's visibility (VectrexAperture.cginc, _Apt per console): the case's shadow is exact,
//    whatever the light's shadow map resolves (lighting model Apt = StandardSpecular x that).
Shader "VectrexStereo/PhosphorSheen" {
    Properties {
        _Roughness ("Perceptual roughness", Range(0, 1)) = 0.55
        _F0 ("Specular reflectance at normal incidence", Range(0, 0.2)) = 0.04
        _Occl ("The room's reflection x this (Standard occlusion)", Range(0, 1)) = 1
        _BumpMM ("Orange peel: the bump cell, mm", Float) = 0.4
        _BumpDeg ("Orange peel: the RMS tilt, deg", Float) = 1.0
        _AAPx ("The peel fades out below this many pixels per cell (2x .. 1x)", Float) = 4
        _Graze ("The peel fades out below this N.V (to 0 at half of it)", Range(0.01, 1)) = 0.35
        _EdgeUV ("The layer fades out within this UV distance of the border", Range(0.001, 0.2)) = 0.03
        _NoEdge ("v2o: 1 = no fade at the uv border (the phosphor runs on past it, T873)", Float) = 0
        _WinMM ("The phosphor UV span mm (x, y)", Vector) = (157.8, 201.5, 0, 0)
        _Hood ("v2q: the frame hood occludes the room reflection (1 on, 0 off)", Float) = 0
        _HoodZ ("The ledge's plane, frame z mm", Float) = 10.43
        _HoodA ("The ledge opening half width, mm", Float) = 78.3
        _HoodB ("The ledge opening half height, mm", Float) = 104.1
        _HoodN ("The opening's superellipse exponent", Float) = 6.85
        _HoodFloor ("What the walls give back (x the room reflection)", Range(0, 1)) = 0.12
        _Apt ("v2r: the bezel shades the lights (set per console with the frame)", Float) = 0
        _AptL ("The bezel's ledge outline: half w, half h, corner r, frame z (mm)", Vector) = (78.15, 100.58, 5.5, 10.3)
        _AptF ("The bezel's front outline: half w, half h, corner r, frame z (mm)", Vector) = (107.2, 111.44, 10.5, 57.4)
        _AptSoft ("The bezel edge's soft width: the floor, mm", Float) = 1.0
        _AptSoftDir ("... for directional lights (the sun's cascades), mm", Float) = 8
        _AptSoftAng ("... for point / spot lights: x the distance to the light", Float) = 0.006
    }
    SubShader {
        Tags { "RenderType" = "Transparent" "Queue" = "Geometry+1" "IgnoreProjector" = "True" "ForceNoShadowCasting" = "True" }
        ZWrite Off
        Offset -1, -1
        CGPROGRAM
        #pragma surface surf Apt decal:add vertex:vert finalcolor:fade nometa fullforwardshadows
        #pragma target 3.5
        #include "UnityPBSLighting.cginc"
        #include "VectrexAperture.cginc"
        struct SurfaceOutputApt { fixed3 Albedo; fixed3 Specular; float3 Normal; half3 Emission; half Smoothness; half Occlusion; fixed Alpha; float3 Wpos; };
        SurfaceOutputStandardSpecular aptStd (SurfaceOutputApt s) { SurfaceOutputStandardSpecular o; o.Albedo = s.Albedo; o.Specular = s.Specular; o.Normal = s.Normal; o.Emission = s.Emission; o.Smoothness = s.Smoothness; o.Occlusion = s.Occlusion; o.Alpha = s.Alpha; return o; }
        inline half4 LightingApt (SurfaceOutputApt s, float3 viewDir, UnityGI gi) {
        #if defined (VECTREX_APT_LIGHT)
            gi.light.color *= aptVis (s.Wpos, gi.light.dir);   // the bezel's shadow on this shadow-casting light
        #endif
            return LightingStandardSpecular (aptStd (s), viewDir, gi);
        }
        inline void LightingApt_GI (SurfaceOutputApt s, UnityGIInput data, inout UnityGI gi) { LightingStandardSpecular_GI (aptStd (s), data, gi); }
        half _Roughness, _F0, _Occl, _Graze, _EdgeUV, _NoEdge; float _BumpMM, _BumpDeg, _AAPx; float4 _WinMM;
        float _Hood, _HoodZ, _HoodA, _HoodB, _HoodN, _HoodFloor;   // the frame _GO .. _GN is declared in VectrexAperture.cginc
        struct Input { float2 puv; float3 viewDir; float3 worldPos; float3 worldRefl; INTERNAL_DATA };   // puv is filled in vert; viewDir is in tangent space, since o.Normal is written
        float3 safeN (float3 v) { return v * rsqrt (max (dot (v, v), 1e-12)); }
        float hash12 (float2 p) { float3 q = frac (float3 (p.xyx) * 0.1031); q += dot (q, q.yzx + 33.33); return frac ((q.x + q.y) * q.z); }
        float2 vnoiseGrad (float2 p) {   // the value noise's gradient, per cell - smoothstep interpolation, analytic
            float2 i = floor (p), f = frac (p); float2 u = f * f * (3.0 - 2.0 * f), du = 6.0 * f * (1.0 - f);
            float a = hash12 (i), b = hash12 (i + float2 (1, 0)), c = hash12 (i + float2 (0, 1)), d = hash12 (i + float2 (1, 1));
            return float2 (du.x * ((b - a) + (a - b - c + d) * u.y), du.y * ((c - a) + (a - b - c + d) * u.x));
        }
        float edgeFade (float2 uv) { float e = min (min (uv.x, 1 - uv.x), min (uv.y, 1 - uv.y)); return max (smoothstep (0, _EdgeUV, e), step (0.5, _NoEdge)); }
        void vert (inout appdata_full v, out Input o) {
            UNITY_INITIALIZE_OUTPUT (Input, o);
            float3 n = safeN (v.normal);   // a tangent frame from the normal: the bumps are isotropic
            v.tangent = float4 (abs (n.y) < 0.99 ? safeN (cross (float3 (0, 1, 0), n)) : safeN (cross (float3 (1, 0, 0), n)), 1);
            o.puv = v.texcoord.xy;
        }
        void surf (Input IN, inout SurfaceOutputApt o) {
            float2 p = IN.puv * _WinMM.xy / max (_BumpMM, 0.05);   // in cells
            float cpp = max (length (ddx (p)), length (ddy (p)));   // cells per pixel, the worse direction
            float aa = 1 - smoothstep (1 / _AAPx, 2 / _AAPx, cpp);   // full at >= _AAPx px per cell, flat at <= _AAPx / 2
            float nv = saturate (safeN (IN.viewDir).z);
            float gz = smoothstep (_Graze * 0.5, _Graze, nv);
            float2 gr = vnoiseGrad (p) * (tan (radians (_BumpDeg)) / 0.546) * (aa * gz);
            o.Normal = safeN (float3 (-gr, 1));
            o.Albedo = 0; o.Specular = _F0; o.Smoothness = 1 - _Roughness; o.Occlusion = _Occl; o.Alpha = 1; o.Emission = 0; o.Wpos = IN.worldPos;
            if (_Hood > 0.5) {   // the frame hood: does the reflected ray leave through the ledge's opening?
                float3 Rw = WorldReflectionVector (IN, o.Normal); float3 dp = IN.worldPos - _GO.xyz;
                float3 p = float3 (dot (dp, _GX.xyz), dot (dp, _GY.xyz), dot (dp, _GN.xyz)) * 1000.0, d = float3 (dot (Rw, _GX.xyz), dot (Rw, _GY.xyz), dot (Rw, _GN.xyz));
                float vis = 0;
                if (d.z > 1e-4) { float2 q = p.xy + d.xy * ((_HoodZ - p.z) / d.z); float e = pow (pow (abs (q.x) / _HoodA, _HoodN) + pow (abs (q.y) / _HoodB, _HoodN), 1.0 / _HoodN); vis = 1 - smoothstep (0.96, 1.06, e); }
                o.Occlusion = _Occl * lerp (_HoodFloor, 1.0, vis);
            }
        }
        void fade (Input IN, SurfaceOutputApt o, inout fixed4 color) { color.rgb *= edgeFade (IN.puv); }
        ENDCG
    }
}
