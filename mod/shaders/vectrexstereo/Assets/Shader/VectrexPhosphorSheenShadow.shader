// VectrexStereo - VectrexStereo/PhosphorSheenShadow: a variant of PhosphorSheen whose light specular takes the lights' shadows.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// Same as VectrexStereo/PhosphorSheen without the frame hood and the bezel test, but with fullforwardshadows, so the case shades its specular.
// The matte phosphor's light as a separate, non-emissive layer. EmuVR's own EmuVR/Screen stays on the phosphor (screen_mesh) with all its
// keywords (LCD_MODE, SUBPIXEL_MODE, _EMISSION, _SPECGLOSSMAP): the picture is EmuVR's own path, untouched. The mod gives EmuVR's material a
// black _SpecGlossMap (no specular of its own: the face is EmuVR's grey diffuse + its picture) and draws this over the same mesh, added
// (Blend One One, no depth write): only the specular of a matte face - perceptual roughness 0.55, F0 0.04 - with the fine orange peel
// (a smooth value-noise bump, cell _BumpMM mm, RMS tilt _BumpDeg deg; the noise's RMS gradient is 0.546 per cell).
// Filtered against streaks along the edges and glitter in steep close-ups:
//  - the peel fades to flat where a cell gets smaller than _AAPx screen pixels (its normal is no longer resolved: a mip to flat),
//  - and at grazing views (N.V below _Graze),
//  - the whole layer fades out within _EdgeUV of the phosphor's UV border (its curled edge under the frame).
Shader "VectrexStereo/PhosphorSheenShadow" {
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
    }
    SubShader {
        Tags { "RenderType" = "Transparent" "Queue" = "Geometry+1" "IgnoreProjector" = "True" "ForceNoShadowCasting" = "True" }
        ZWrite Off
        Offset -1, -1
        CGPROGRAM
        #pragma surface surf StandardSpecular decal:add vertex:vert finalcolor:fade nometa fullforwardshadows
        #pragma target 3.5
        half _Roughness, _F0, _Occl, _Graze, _EdgeUV, _NoEdge; float _BumpMM, _BumpDeg, _AAPx; float4 _WinMM;
        struct Input { float2 puv; float3 viewDir; };   // puv is filled in vert; viewDir is in tangent space, since o.Normal is written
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
        void surf (Input IN, inout SurfaceOutputStandardSpecular o) {
            float2 p = IN.puv * _WinMM.xy / max (_BumpMM, 0.05);   // in cells
            float cpp = max (length (ddx (p)), length (ddy (p)));   // cells per pixel, the worse direction
            float aa = 1 - smoothstep (1 / _AAPx, 2 / _AAPx, cpp);   // full at >= _AAPx px per cell, flat at <= _AAPx / 2
            float nv = saturate (safeN (IN.viewDir).z);
            float gz = smoothstep (_Graze * 0.5, _Graze, nv);
            float2 gr = vnoiseGrad (p) * (tan (radians (_BumpDeg)) / 0.546) * (aa * gz);
            o.Normal = safeN (float3 (-gr, 1));
            o.Albedo = 0; o.Specular = _F0; o.Smoothness = 1 - _Roughness; o.Occlusion = _Occl; o.Alpha = 1; o.Emission = 0;
        }
        void fade (Input IN, SurfaceOutputStandardSpecular o, inout fixed4 color) { color.rgb *= edgeFade (IN.puv); }
        ENDCG
    }
}
