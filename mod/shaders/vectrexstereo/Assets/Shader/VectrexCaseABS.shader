// VectrexStereo - VectrexStereo/CaseABS: the glossy frame walls round the screen as plain moulded black ABS plastic.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// The frame walls (case_walls) get their reflectiveness from the material alone: StandardSpecular with perceptual roughness _Roughness
// (the blur, default 0.06), F0 _F0 (grey), the near-neutral black _Base, and a long two-wave waviness (gradient noise at _WaveL1 /
// _WaveL2 mm in object space, triplanar, the second weighted _WaveMix, RMS tilt _WaveDeg, default 0.3 degrees). Its reflections are
// Unity's: the room's lamps and reflection probes through the material, nothing painted on (_Mirror 0, the shipped setting).
// _Mirror 1 (an alternative kept for testing): the vectors mirrored in the walls as Vectrex_EMU draws its case's reflections
// (vecrender.py plastic()): the eye's ray off the wall - its normal tilted by Vectrex_EMU's moulding waves (0.006 x the 13 / 5 mm wave,
// 0.006 x the 8.5 / 3 mm wave2, 0.003 x the 1.7 mm flow, times _MirWave) - onto the phosphor surface, the picture there (cut on the
// glass-edge trace, the mask) averaged over a disc of _MirBlur mm (Vectrex_EMU: 1.6 px = 0.2 mm; here more blurred), strength
// crefl x 1.5 x (0.14 side^1.5 + 0.15 bottom + 0.14 upper) x 1 / (1 + (d / 15.8 mm)^2) x (1 +- 0.06 flow), none on the rounded outer
// edge, tinted (0.85, 0.92, 1.0), added as emission.
Shader "VectrexStereo/CaseABS" {
    Properties {
        _MainTex ("unused (uv: mm round the window; uv2.y: height above the glass, mm)", 2D) = "white" {}
        _Above ("unused (its uv2: uv2.y the height above the glass)", 2D) = "white" {}
        _Base ("Base black (sRGB grey)", Range(0, 1)) = 0.15
        _Roughness ("Perceptual roughness (the blur)", Range(0, 1)) = 0.06
        _F0 ("F0 (grey)", Range(0, 0.2)) = 0.045
        _WaveDeg ("Waviness: RMS tilt (deg)", Range(0, 3)) = 0.3
        _WaveL1 ("Waviness: the long wavelength (mm)", Float) = 60
        _WaveL2 ("Waviness: the second wavelength (mm)", Float) = 20
        _WaveMix ("Waviness: the second's weight", Range(0, 1)) = 0.5
        _Mirror ("T881 fallback: the vectors mirrored (0 / 1)", Float) = 0
        _MirBlur ("T881: the mirrored picture's blur disc radius, mm", Float) = 1.0
        _MirWave ("T881: Vectrex_EMU's moulding waves on the mirror, x", Float) = 1.0
        _Screen ("The screen's picture", 2D) = "black" {}
        _Gain ("The screen's light", Float) = 1
        _Refl ("Reflections (crefl)", Float) = 1
        _Lit ("The screen on", Float) = 0
        _WallH ("The wall's height above the glass, mm", Float) = 12
        _PhS ("The phosphor sphere in the frame, mm (centre xyz, R)", Vector) = (0.072, 0.086, -509.553, 512.033)
        _GlS ("v2p: the glass front sphere in the frame, mm", Vector) = (0.026, 0.008, -693.575, 700.0)
        _UA ("The picture u from the frame mm", Vector) = (0.006736, 0.0000046, 0.499976, 0)
        _VA ("The picture v from the frame mm", Vector) = (-0.0000036, 0.005223, 0.499986, 0)
        _Mask ("The picture's mask (the trace)", 2D) = "white" {}
        _MaskR ("The mask's uv origin, span", Vector) = (0, 1, 0, 0)
    }
    SubShader {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        CGPROGRAM
        #pragma surface surf VxSpec fullforwardshadows vertex:vert
        #pragma target 3.5
        #include "VxReflOcc.cginc"
    // Lighting model VxSpec (VxReflOcc.cginc) = StandardSpecular + the baked SH visibility on the probe term and the spot flag.
        sampler2D _MainTex, _Above, _Screen, _Mask;
        half _Base, _Roughness, _F0; float _WaveDeg, _WaveL1, _WaveL2, _WaveMix;
        float _Mirror, _MirBlur, _MirWave, _Gain, _Refl, _Lit, _WallH; float4 _PhS, _GlS, _UA, _VA, _MaskR, _GO, _GX, _GY, _GN;
        // The phosphor is the glass's INNER surface, aspheric: the glass's thickness t = T0 + (T1 - T0) rho^2, rho = r / r_trace(theta)
        // in the outline frame (the picture's uv back to mm), _RT = the trace's r over theta 0 .. pi/2 (65 samples); surface z = glass front - t.
        // The ray's hit on it starts from the hit on the sphere _PhS and is refined by secant steps. _Inner.x = 0: the sphere alone.
        float4 _Inner; float _RT[65];
        float innerZ (float2 xy) {
            float u = dot (_UA.xyz, float3 (xy, 1)), v = dot (_VA.xyz, float3 (xy, 1)); float ox = (u - 0.5) / 0.006736, oy = (v - 0.5) / 0.005223;
            float th = atan2 (abs (oy), abs (ox)); float f = clamp (th / 1.5707963 * 64.0, 0.0, 63.999); int i = (int) floor (f); float r = lerp (_RT[i], _RT[i + 1], f - i);
            float t = _Inner.x + (_Inner.y - _Inner.x) * (ox * ox + oy * oy) / (r * r);
            float2 dg = xy - _GlS.xy; return _GlS.z + sqrt (max (_GlS.w * _GlS.w - dot (dg, dg), 0.0)) - t;
        }
        float innerHit (float3 o, float3 d) {   // distance to the first hit along d (unit) from o, in front of the surface; -1 if none
            float3 oc = o - _PhS.xyz; float b = dot (oc, d), cc = dot (oc, oc) - _PhS.w * _PhS.w, disc = b * b - cc;
            if (disc < 0) return -1; float t0 = -b - sqrt (disc); if (t0 <= 0) return -1;
            if (_Inner.x <= 0) return t0;
            float ta = t0, fa = (o + d * ta).z - innerZ ((o + d * ta).xy); float tb = t0 + 2.0, fb = (o + d * tb).z - innerZ ((o + d * tb).xy);
            [unroll] for (int k = 0; k < 6; k++) { float den = fb - fa; if (abs (den) < 1e-5) break; float tc = tb - fb * (tb - ta) / den; ta = tb; fa = fb; tb = clamp (tc, 0.0, t0 + 80.0); fb = (o + d * tb).z - innerZ ((o + d * tb).xy); }
            return abs (fb) < 0.05 ? tb : -1;
        }
        struct Input { float2 uv_MainTex; float2 uv2_Above; float3 op; float3 on; float3 worldPos; float2 wuv; };
        sampler2D _VxWearMap; half _VxWearMapOn, _VxWearGain; float _VxWearGlossy;   // the walls' own wear map (UV3, set per renderer by the mod); _VxWearGlossy = look.txt casewearglossy, the glossy ABS parts' wear term
        float3 safeN (float3 v) { return v * rsqrt (max (dot (v, v), 1e-12)); }
        float3 frameT (float3 n) { return abs (n.y) < 0.99 ? safeN (cross (float3 (0, 1, 0), n)) : safeN (cross (float3 (1, 0, 0), n)); }
        float2 hash22 (float2 p) { float3 q = frac (float3 (p.x * 0.1031, p.y * 0.1030, p.x * 0.0973)); q += dot (q, q.yzx + 33.33);
            float2 h = frac ((q.xx + q.yz) * q.zy); float a = h.x * 6.2831853; return float2 (cos (a), sin (a)); }
        float perlin (float2 p) { float2 i = floor (p), f = p - i; float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
            float a = dot (hash22 (i), f), b = dot (hash22 (i + float2 (1, 0)), f - float2 (1, 0)), c = dot (hash22 (i + float2 (0, 1)), f - float2 (0, 1)), d = dot (hash22 (i + float2 (1, 1)), f - float2 (1, 1));
            return a + (b - a) * u.x + (c - a) * u.y + (a - b - c + d) * u.x * u.y; }
        float2 slope (float2 pm) {
            float2 g = 0; const float e = 0.002; float2 q1 = pm / max (_WaveL1, 1), q2 = pm / max (_WaveL2, 1) + 57.0;
            g += float2 (perlin (q1 + float2 (e, 0)) - perlin (q1 - float2 (e, 0)), perlin (q1 + float2 (0, e)) - perlin (q1 - float2 (0, e))) / (2 * e);
            g += _WaveMix * float2 (perlin (q2 + float2 (e, 0)) - perlin (q2 - float2 (e, 0)), perlin (q2 + float2 (0, e)) - perlin (q2 - float2 (0, e))) / (2 * e);
            return g * (tan (radians (_WaveDeg)) / (0.883 * sqrt (1.0 + _WaveMix * _WaveMix))); }
        float hash12 (float2 p) { float3 q = frac (float3 (p.xyx) * 0.1031); q += dot (q, q.yzx + 33.33); return frac ((q.x + q.y) * q.z); }
        float vnoise (float2 p) { float2 i = floor (p), f = frac (p); f = f * f * (3.0 - 2.0 * f);
            return lerp (lerp (hash12 (i), hash12 (i + float2 (1, 0)), f.x), lerp (hash12 (i + float2 (0, 1)), hash12 (i + float2 (1, 1)), f.x), f.y); }
        float3 scrUV (float2 uv) {
            float m = tex2Dlod (_Mask, float4 ((uv - _MaskR.xx) / _MaskR.y, 0, 0)).r;
            return tex2Dlod (_Screen, float4 (saturate (uv), 0, 0)).rgb * m; }
        float3 discUV (float2 uv, float rmm, float rot) {   // a disc of rmm mm on the picture: 16 taps on a rotated spiral, as Vectrex_EMU's disc()
            float2 k = float2 (abs (_UA.x), abs (_VA.y)) * rmm; float3 a = 0; float ws = 0;
            for (int i = 0; i < 16; i++) { float f = (i + 0.5) / 16.0, r = sqrt (f), an = rot + 2.39996 * i, w = exp (-1.5 * f);
                a += w * scrUV (uv + float2 (cos (an), sin (an)) * r * k); ws += w; }
            return a / ws; }
        void vert (inout appdata_full v, out Input o) {
            UNITY_INITIALIZE_OUTPUT (Input, o); o.wuv = v.texcoord2.xy; float3 n = safeN (v.normal); v.tangent = float4 (frameT (n), 1); o.op = v.vertex.xyz; o.on = n; }
        void surf (Input IN, inout SurfaceOutputVx o) {
            float3 n = safeN (IN.on); float3 t = frameT (n); float3 b = cross (n, t);
            float3 w = pow (abs (n), 4); w /= max (w.x + w.y + w.z, 1e-5); float3 pmm = IN.op * 1000.0;
            float2 sx = slope (pmm.zy), sy = slope (pmm.xz + 101.0), sz = slope (pmm.xy + 211.0);
            float3 tilt = w.x * float3 (0, sx.y, sx.x) + w.y * float3 (sy.x, 0, sy.y) + w.z * float3 (sz.x, sz.y, 0); tilt -= n * dot (tilt, n);
            float3 nObj = safeN (n - tilt);
            o.Normal = safeN (float3 (dot (nObj, t), dot (nObj, b), dot (nObj, n)));
            o.Albedo = GammaToLinearSpace (_Base.xxx); o.Specular = _F0.xxx; o.Smoothness = 1.0 - saturate (max (_Roughness + (_VxWearMapOn > 0.5 ? _VxWearGlossy * _VxWearGain * (tex2D (_VxWearMap, IN.wuv).r * 255.0 - 128.0) * (1.65 / 4080.0) : 0.0), 0.02)); o.Occlusion = 1; o.Alpha = 1;   // roughness + the wear map as in CasePlasticWear's glossy zones (_VxWearGlossy x wear); unchanged at casewearglossy 0
            o.Emission = 0; VxSetSH (o, VxSHData (IN.wuv, IN.op, 0, 0, 0, 0));   /* SH visibility textures in the walls' wear-map chart, TEXCOORD2 */
            if (_Mirror > 0.5 && _Lit > 0.5) {   // the _Mirror alternative only
                float2 pm = IN.uv_MainTex; float above = IN.uv2_Above.y;
                if (above > -0.3) {
                    float3 P = IN.worldPos; float3 N0 = safeN (mul ((float3x3) unity_ObjectToWorld, nObj)); float3 V = safeN (_WorldSpaceCameraPos - P); if (dot (N0, V) < 0) N0 = -N0;
                    float3 Tx = safeN (_GX.xyz - N0 * dot (_GX.xyz, N0)), Ty = safeN (_GY.xyz - N0 * dot (_GY.xyz, N0));
                    float wave = 2.0 * vnoise (pm / 13.2) - 1.0 + 0.5 * (2.0 * vnoise (pm / 4.8 + 17.0) - 1.0);
                    float wave2 = 2.0 * vnoise (pm / 8.4 + 31.0) - 1.0 + 0.4 * (2.0 * vnoise (pm / 3.1 + 9.0) - 1.0);
                    float flow = 2.0 * vnoise (pm / 1.7 + 5.0) - 1.0;
                    float3 N = safeN (N0 + _MirWave * (Tx * (0.006 * wave + 0.003 * flow) + Ty * (0.006 * wave2 + 0.003 * flow)));
                    float3 Rr = reflect (-V, N);
                    float3 p = float3 (dot (P - _GO.xyz, _GX.xyz), dot (P - _GO.xyz, _GY.xyz), dot (P - _GO.xyz, _GN.xyz)) * 1000.0;
                    float3 d = float3 (dot (Rr, _GX.xyz), dot (Rr, _GY.xyz), dot (Rr, _GN.xyz));
                    { float tq = innerHit (p, d);   // hit on the aspheric inner surface
                        if (tq > 0) { float3 q = p + d * tq; float2 quv = float2 (dot (_UA.xyz, float3 (q.xy, 1)), dot (_VA.xyz, float3 (q.xy, 1)));
                            float back = length (q.xy - p.xy); float fall = 1.0 / (1.0 + pow (back / 15.8, 2.0));
                            float2 n2 = safeN (float3 (pm, 0)).xy; float side = abs (n2.x), bot = max (-n2.y, 0.0), top = max (n2.y, 0.0);
                            float strength = _Refl * 1.5 * (0.14 * pow (side, 1.5) + 0.15 * bot + 0.14 * top) * fall * (1.0 + 0.06 * flow) * (1.0 - smoothstep (0.84, 0.94, above / _WallH));
                            float3 refl = max (discUV (quv, _MirBlur, 6.2832 * hash12 (pm * 37.0)) - 0.02, 0.0);
                            o.Emission = refl * strength * _Gain * float3 (0.85, 0.92, 1.0); } }
                }
            }
        }
        ENDCG
    }
    FallBack "Standard"
}
