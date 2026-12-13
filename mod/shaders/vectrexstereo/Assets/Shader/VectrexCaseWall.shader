// VectrexStereo - VectrexStereo/CaseWall: the inside of the screen bezel, shiny black ABS that reflects the vectors, with wear.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// The four walls between the glass and the overlay (VectrexCaseBuild), with the reflectiveness Vectrex_EMU uses for its case.
// Lit like any prop (the room's lamps, probes, reflections: glossy black plastic, not a mirror) and, as Vectrex_EMU's case
// (vecrender CURVE_SHADER plastic()):
//  - the picture mirrored in it: the eye's ray off the wall onto the glass, the screen's light there a little blurred,
//    strength x crefl 1.5 (0.85 side^1.5 + 0.40 bottom + 0.35 upper), falling off with the distance to that point, tinted
//    (0.85, 0.92, 1.0); dark where it meets the glass (its first mm);
//  - its scratches (a scratch map over these walls: R catches the tube's light - lying across the direction to the glass,
//    G the room's light from above - lying level), times the wear setting.
// The mesh: uv = the point in mm round the glass window's middle, uv2.x its depth (mm), uv2.y its height above the glass
// (mm; the skirt below it: < 0).
Shader "VectrexStereo/CaseWall" {
    Properties {
        _MainTex ("unused", 2D) = "white" {}
        _Screen ("The screen's picture", 2D) = "black" {}
        _Scratch ("Scratches (R tube, G room)", 2D) = "black" {}
        _Wear2 ("The moulding (RG tilt x10, B haze)", 2D) = "gray" {}
        _HasWear2 ("Has the moulding map", Float) = 0
        _Bounds ("Scratch map's bounds mm (x0, x1, y0, y1)", Vector) = (-81.8, 81.8, -102.2, 102.2)
        _Gain ("The screen's light", Float) = 2
        _Refl ("Reflections (case_refl)", Float) = 1
        _Wear ("Wear (case_wear)", Float) = 1
        _Lit ("The screen on", Float) = 0
        _GlassZ ("The glass's plane for the mirror, mm", Float) = -1
        _Win ("The glass window, mm (route A: the CAD console its own)", Vector) = (145.7, 188.5, 0, 0)
        _Gloss ("Smoothness", Range (0, 1)) = 0.78
        _Base ("Its own black", Float) = 0.012
        _Model ("1: Vectrex_EMU v1.8.8 bezel (T660), 0: the 2026-11-07 one", Float) = 1
        _WallH ("The wall's height above the glass, mm (u = height / this)", Float) = 12
        _V2O ("v2o: the mirror against the phosphor sphere, no glare / tube-lit scratches (the mod sets 1)", Float) = 0
        _PhS ("v2o: the phosphor sphere in the frame, mm (centre xyz, R)", Vector) = (0, 0, -510.168, 512.603)
        _UA ("v2o: the picture u from the frame mm (a x + b y + c)", Vector) = (0.006736, 0.0000046, 0.499976, 0)
        _VA ("v2o: the picture v from the frame mm (a x + b y + c)", Vector) = (-0.0000036, 0.005223, 0.499986, 0)
        _Mask ("v2o: the picture's mask (1 inside the +3 outline), over uv _MaskR.x .. + _MaskR.y", 2D) = "white" {}
        _MaskR ("v2o: the mask's uv origin, span", Vector) = (0, 1, 0, 0)
    }
    SubShader {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows
        #pragma target 3.0
        sampler2D _MainTex, _Screen, _Scratch, _Wear2, _Mask; float4 _MaskR;
        float _HasWear2;
        float4 _Bounds, _GO, _GX, _GY, _GN;
        float _Gain, _Refl, _Wear, _Lit, _GlassZ, _Gloss, _Base, _Model, _WallH; float4 _Win; float _V2O; float4 _PhS, _UA, _VA;
        float hash12 (float2 p) { float3 q = frac (float3 (p.xyx) * 0.1031); q += dot (q, q.yzx + 33.33); return frac ((q.x + q.y) * q.z); }
        // Injection-moulded ABS is slightly wavy and slightly blurry, never a perfect mirror. As Vectrex_EMU's vecrender.py plastic():
        // value noise over the wall (mm), the normal tilted ~0.3-0.5 deg at ~13 / 5 / 8.5 / 3 mm with ~1.7 mm moulding flow lines;
        // the flow also modulates the reflection's strength and the gloss.
        float vnoise (float2 p) { float2 i = floor (p), f = frac (p); f = f * f * (3.0 - 2.0 * f);
            return lerp (lerp (hash12 (i), hash12 (i + float2 (1, 0)), f.x), lerp (hash12 (i + float2 (0, 1)), hash12 (i + float2 (1, 1)), f.x), f.y); }
        struct Input { float2 uv_MainTex; float2 uv2_Scratch; float3 worldPos; float3 worldNormal; INTERNAL_DATA };
        float3 scr (float2 mm) {   // the screen's light at a point of the glass (mm), 0 off the glass window
            float2 uv = mm / _Win.xy + 0.5;
            float in_ = step (0.0, uv.x) * step (uv.x, 1.0) * step (0.0, uv.y) * step (uv.y, 1.0);
            return tex2Dlod (_Screen, float4 (uv, 0, 0)).rgb * in_;
        }
        float3 scrUV (float2 uv) {   // the picture at a uv, 0 off the picture
            float in_ = step (0.0, uv.x) * step (uv.x, 1.0) * step (0.0, uv.y) * step (uv.y, 1.0);
            in_ = lerp (in_, tex2Dlod (_Mask, float4 ((uv - _MaskR.xx) / _MaskR.y, 0, 0)).r, step (0.5, _V2O));   // with _V2O the picture ends on the +3 outline, as on the phosphor
            return tex2Dlod (_Screen, float4 (saturate (uv), 0, 0)).rgb * in_;
        }
        float3 blurUV (float2 uv, float r) {   // the same small disc, r mm -> uv by the picture's own scale
            float2 k = float2 (abs (_UA.x), abs (_VA.y)) * r;
            float3 c = scrUV (uv) * 2;
            c += scrUV (uv + float2 (k.x, 0)) + scrUV (uv - float2 (k.x, 0)) + scrUV (uv + float2 (0, k.y)) + scrUV (uv - float2 (0, k.y));
            c += scrUV (uv + 0.7 * k) + scrUV (uv - 0.7 * k) + scrUV (uv + 0.7 * float2 (k.x, -k.y)) + scrUV (uv - 0.7 * float2 (k.x, -k.y));
            return c / 10.0;
        }
        float3 blur (float2 mm, float r) {   // a small disc (Vectrex_EMU's disc 6 - 9 px: ~0.9 mm)
            float3 c = scr (mm) * 2;
            c += scr (mm + float2 (r, 0)) + scr (mm - float2 (r, 0)) + scr (mm + float2 (0, r)) + scr (mm - float2 (0, r));
            c += scr (mm + float2 (0.7 * r, 0.7 * r)) + scr (mm - float2 (0.7 * r, 0.7 * r)) + scr (mm + float2 (0.7 * r, -0.7 * r)) + scr (mm - float2 (0.7 * r, -0.7 * r));
            return c / 10.0;
        }
        void surf (Input IN, inout SurfaceOutputStandard o) {
            float2 pm = IN.uv_MainTex; float above = IN.uv2_Scratch.y, isWall = step (-0.3, above);
            float pc = step (0.5, _Model);   // 1 = the bezel of the standalone PC Vectrex_EMU v1.8.8 (its vecrender.py case shader numbers)
            o.Albedo = lerp (_Base, 0.006 * (1.0 + 0.33 * (hash12 (IN.uv_MainTex * 0.8) * 2.0 - 1.0)), pc); o.Metallic = 0; o.Smoothness = _Gloss * isWall; o.Occlusion = 1; o.Alpha = 1;
            float3 P = IN.worldPos;
            float3 N0 = normalize (WorldNormalVector (IN, float3 (0, 0, 1))); float3 V = normalize (_WorldSpaceCameraPos - P); if (dot (N0, V) < 0) N0 = -N0;
            // Plastic moulding is never mirror flat, and the console is decades old: the moulding's waves and its haze, one
            // unique map over the whole frame - the vectors' and the room's reflections both bend with it.
            float2 wuv = float2 ((pm.x - _Bounds.x) / (_Bounds.y - _Bounds.x), (pm.y - _Bounds.z) / (_Bounds.w - _Bounds.z));
            float4 wr = _HasWear2 > 0.5 ? tex2D (_Wear2, wuv) : float4 (0.5, 0.5, 0, 1);
            float2 tl = (wr.rg * 2.0 - 1.0) * lerp (0.1, 0.009, pc); float haze = wr.b * (1.0 - pc);   // PC model: the moulding barely wavy, +-0.006 +- 0.003 - the mirrored lines stay nearly straight
            float3 Tx = normalize (_GX.xyz - N0 * dot (_GX.xyz, N0)), Ty = normalize (_GY.xyz - N0 * dot (_GY.xyz, N0));
            // the PC model's procedural moulding waves (always on there): wave ~13 + 5 mm, wave2 ~8.5 + 3 mm, flow ~1.7 mm
            float wave = 2.0 * vnoise (pm / 13.2) - 1.0 + 0.5 * (2.0 * vnoise (pm / 4.8 + 17.0) - 1.0);
            float wave2 = 2.0 * vnoise (pm / 8.4 + 31.0) - 1.0 + 0.2 * (2.0 * vnoise (pm / 3.1 + 7.0) - 1.0);
            float flow = 2.0 * vnoise (pm / 1.7 + 5.0) - 1.0;
            tl += pc * float2 (0.006 * wave + 0.003 * flow, 0.006 * wave2 + 0.003 * flow);
            float3 N = normalize (N0 + Tx * tl.x + Ty * tl.y);
            float3 Tt = normalize (WorldNormalVector (IN, float3 (1, 0, 0))), Tb = normalize (WorldNormalVector (IN, float3 (0, 1, 0)));
            o.Normal = normalize (float3 (dot (N, Tt), dot (N, Tb), dot (N, N0)));
            o.Smoothness *= 1.0 - 0.35 * haze;
            o.Smoothness *= 1.0 - pc * 0.03 * (flow * 0.5 + 0.5);   // the flow lines a touch less glossy
            o.Occlusion = lerp (1.0, 0.22, pc * isWall);   // the room's reflection capped at ~22 % as in the PC version (no Fresnel mirror at grazing angles)
            float3 em = 0;
            float2 n2 = normalize (pm + 1e-4);
            if (isWall > 0.5 && _Lit > 0.5) {
                float3 Rr = reflect (-V, N);
                float3 G0 = _GO.xyz + _GN.xyz * (_GlassZ / 1000.0);
                float dn = dot (Rr, _GN.xyz);
                // _V2O 1 (the physical reflection): the eye ray off the wall meets the phosphor (the R ~513 mm sphere the picture lies on,
                // fitted to the phosphor mesh in the frame) and takes the picture there by its own uv. _V2O 0: a flat plane 1 mm behind
                // the window frame instead.
                float hit = 0; float2 qm = 0, quv = 0;
                if (_V2O > 0.5) {
                    float3 p = float3 (dot (P - _GO.xyz, _GX.xyz), dot (P - _GO.xyz, _GY.xyz), dot (P - _GO.xyz, _GN.xyz)) * 1000.0;
                    float3 d = float3 (dot (Rr, _GX.xyz), dot (Rr, _GY.xyz), dot (Rr, _GN.xyz));
                    float3 oc = p - _PhS.xyz; float bq = dot (oc, d); float cq = dot (oc, oc) - _PhS.w * _PhS.w; float disc = bq * bq - cq;
                    if (disc > 0) { float tq = -bq - sqrt (disc); if (tq > 0) { float3 q = p + d * tq; qm = q.xy; quv = float2 (dot (_UA.xyz, float3 (q.xy, 1)), dot (_VA.xyz, float3 (q.xy, 1))); hit = 1; } }
                } else if (dn < -0.02) {
                    float t = dot (G0 - P, _GN.xyz) / dn; float3 Q = P + Rr * t;
                    qm = float2 (dot (Q - _GO.xyz, _GX.xyz), dot (Q - _GO.xyz, _GY.xyz)) * 1000.0; quv = qm / _Win.xy + 0.5; hit = 1;
                }
                if (hit > 0.5) {
                    float back = length (qm - pm);
                    float fall = 1.0 / (1.0 + pow (back / 15.8, 2.0));                 // Vectrex_EMU: 130 px at its 8.2 px / mm
                    float side = abs (n2.x), bot = max (-n2.y, 0.0), top = max (n2.y, 0.0);
                    float strength = _Refl * 1.5 * lerp (0.85 * pow (side, 1.5) + 0.40 * bot + 0.35 * top, 0.14 * pow (side, 1.5) + 0.15 * bot + 0.14 * top, pc) * fall;
                    strength *= lerp (1.0, 1.0 + 0.06 * flow, pc);   // PC model: x 1 +- 0.06 along the flow lines
                    strength *= lerp (1.0, 1.0 - smoothstep (0.84, 0.94, above / _WallH), pc);   // PC model: none on the rounded outer edge
                    float3 refl = max (blurUV (quv, lerp (0.9 + 5.0 * haze, 0.2, pc)) - 0.02, 0.0);   // PC model: nearly sharp - a 0.2 mm disc of the glowing picture
                    em += refl * strength * (1.0 - 0.45 * haze) * _Gain * float3 (0.85, 0.92, 1.0);   // the same tint as vecrender.py plastic()
                }
                // the scratches: the tube's light near the edge (the picture just inside the glass's edge, widely blurred)
                float2 suv = float2 ((pm.x - _Bounds.x) / (_Bounds.y - _Bounds.x), (pm.y - _Bounds.z) / (_Bounds.w - _Bounds.z));
                float2 sc = tex2D (_Scratch, suv).rg;
                float rr = length (pm); float2 inner = pm * saturate ((rr - 8.0) / max (rr, 1e-3));
                float lv = saturate (3.0 * dot (blur (inner, 3.7), float3 (0.333, 0.333, 0.333)) * _Gain);
                float oldTerms = 1.0 - step (0.5, _V2O);   // with _V2O no picture is painted onto the wall from inside the glass - neither these scratches' tube light nor the glare
                em += oldTerms * 0.35 * _Wear * 0.9 * 0.5 * sc.r * lv * float3 (0.95, 0.97, 1.0);
                // PC model: the glass's glare on the plastic near it - 0.03 .. 0.035, falling off over 6.7 mm and 2.0 mm
                { float dp = 0.435 * max (above, 0.0), tp = pow (max (n2.y, 0.0), 0.7);   // distance from the glass's edge in the picture plane (the wall is at ~66.5 deg)
                  em += oldTerms * pc * lv * (0.03 * exp (-dp / 6.7) * (0.25 + 0.75 * tp) + 0.035 * exp (-dp / 2.0) * tp) * float3 (0.97, 0.98, 1.0); }   // PC model: the glass's glare, mostly on the upper wall
                // and the room's light on the scratches lying level: light from above, the room's average light
                float room = max (max (unity_SHAr.w, unity_SHAg.w), unity_SHAb.w);
                em += 0.35 * _Wear * 0.9 * sc.g * 0.6 * room * float3 (0.95, 0.97, 1.0);
            }
            // the dark gap where it meets the glass: its first mm darker (Vectrex_EMU: x0.2 .. 1 over 6 % of the wall)
            float gap = lerp (0.2, 1.0, smoothstep (0.0, lerp (1.0, 0.06 * _WallH, pc), above));   // the wall's first mm above the glass; PC model: 6 % of it
            o.Emission = em * gap;
            o.Albedo *= gap; o.Smoothness *= lerp (0.5, 1.0, gap);
        }
        ENDCG
    }
}
