// VectrexStereo - VectrexStereo/ScratchGen: generates an overlay's scratch maps on the GPU from a seed.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// A port of Vectrex_EMU's SCR_GEN_VS (vecrender.py) to Unity. A template mesh of lines
// (vertex x = the scratch's number in the batch, y = the place along it 0..1) is drawn once per batch of 4096 into
// float targets in the sheet's own space (162 x 207 mm), added up (One One): A = fine wear (d, d cos 2t, d sin 2t,
// d cos 4t), B = (fine d sin 4t, the steps' d, d cos 2t, d sin 2t), C = (the steps' d cos 4t, d sin 4t, the damage's
// cut). The mod sets the uniforms exactly as Vectrex_EMU's _scr_make does.
Shader "VectrexStereo/ScratchGen" {
    SubShader {
        Pass {
            ZTest Always ZWrite Off Cull Off Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Batch, _Limit, _Seed, _StepId, _Mode, _Place, _L0, _L1, _D0, _D1, _Wv, _Off, _Chan, _Dmax;
            float4 _Scrib;                  // x: the share of scribbles, y: how strongly they turn
            float4 _Llen;                   // the length tiers: 15 mm, 35 mm, the share 15-35, the share 35-80
            static const float SW = 162.0, SH = 207.0, PI = 3.14159265;
            struct v2f { float4 pos : SV_POSITION; float4 val : TEXCOORD0; };
            float h (float j, float k) {
                float3 p = frac (float3 (j, _Batch, _Seed + 13.0 * k + 97.0 * _StepId) * 0.1031);
                p += dot (p, p.zyx + 31.32);
                return frac ((p.x + p.y) * p.z);
            }
            float dens (float2 q) {         // where hands hold the sheet: the middle, the lower half, the edges
                float x = q.x, y = q.y, ex = min (x, 1.0 - x), ey = min (y, 1.0 - y);
                float mid = exp (-((x - 0.5) * (x - 0.5) / 0.08 + (y - 0.62) * (y - 0.62) / 0.12));
                float edge = exp (-ex / 0.06) * 0.6;
                float corner = 1.0 - 0.7 * exp (-(ex * ex + ey * ey) / 0.02);
                return (0.25 + mid + edge) * corner;
            }
            v2f vert (float4 vertex : POSITION) {
                v2f o;
                float j = vertex.x, s = vertex.y;
                float u = h (j, 0.0), v = h (j, 1.0);
                bool keep = j < _Limit;
                if (_Place > 0.5) keep = keep && h (j, 2.0) < dens (float2 (u, v)) / _Dmax;
                float hl = h (j, 3.0), pl = _Llen.w, pm = _Llen.z;
                float L = hl < pl ? exp (lerp (log (_Llen.y), log (_L1), hl / pl))
                        : hl < pl + pm ? exp (lerp (log (_Llen.x), log (_Llen.y), (hl - pl) / pm))
                        : exp (lerp (log (_L0), log (_Llen.x), (hl - pl - pm) / (1.0 - pl - pm)));
                L = min (L, 100.0);
                float th0 = h (j, 4.0) * 2.0 * PI;
                float bend = _Mode > 0.5 ? sqrt (-2.0 * log (max (h (j, 5.0), 1e-6))) * cos (2.0 * PI * h (j, 6.0)) * 0.35 : 0.0;
                float d = lerp (_D0, _D1, h (j, 7.0));
                float taper = sqrt (max (sin (PI * s), 0.0));
                if (_Mode > 0.5) taper *= 0.75 + 0.25 * sin (7.0 * s + h (j, 8.0) * 6.2832);
                float th = th0 + bend * (s - 0.5), a0 = th0 - 0.5 * bend;
                float2 p = abs (bend) > 1e-4 ? float2 (sin (th) - sin (a0), cos (a0) - cos (th)) * (L / bend) : float2 (cos (th0), sin (th0)) * s * L;
                p -= 0.5 * L * float2 (cos (th0), sin (th0));
                float sc = h (j, 9.0) < _Scrib.x ? _Scrib.y : 0.0;
                if (sc > 0.0) {             // a scribble: a sand grain dragged under the sheet - a sweep ending in a curl
                    L = 6.0 + 18.0 * h (j, 10.0);
                    float K = sc * (1.2 + 1.9 * h (j, 11.0)) * (h (j, 12.0) < 0.5 ? -1.0 : 1.0);
                    float C = sc * (0.8 + 2.2 * h (j, 13.0)) * (h (j, 14.0) < 0.5 ? -1.0 : 1.0);
                    float2 acc = 0, tot = 0;
                    [loop] for (int i = 0; i < 32; i++) {
                        float t = (i + 0.5) / 32.0, ts = t * s;
                        float ea = saturate ((t - 0.7) / 0.3), eb = saturate ((ts - 0.7) / 0.3);
                        float ha = th0 + K * (t - 0.5) + C * ea * ea, hb = th0 + K * (ts - 0.5) + C * eb * eb;
                        tot += float2 (cos (ha), sin (ha)); acc += float2 (cos (hb), sin (hb)) * s;
                    }
                    p = (acc - 0.5 * tot) * (L / 32.0);
                    float es = saturate ((s - 0.7) / 0.3);
                    th = th0 + K * (s - 0.5) + C * es * es;
                }
                p += float2 (u * SW, v * SH) + _Off * float2 (-sin (th), cos (th));
                o.pos = keep ? float4 (p / float2 (SW, SH) * 2.0 - 1.0, 0.0, 1.0) : float4 (-9.0, -9.0, 0.0, 1.0);
                o.pos.y *= _ProjectionParams.x;     // into a render target: sampled with v up, as in GL
                float w = d * taper * _Wv / max (abs (cos (th)), abs (sin (th)));   // an aliased line: per length, not per texel
                float c2 = cos (2.0 * th), s2 = sin (2.0 * th);
                if (_Chan < 0.5) o.val = w * float4 (1.0, c2, s2, cos (4.0 * th));
                else if (_Chan < 1.5) o.val = float4 (w * sin (4.0 * th), 0.0, 0.0, 0.0);
                else if (_Chan < 2.5) o.val = float4 (0.0, w, w * c2, w * s2);
                else {
                    float cut = _StepId > 6.5 ? pow (max (sin (PI * s), 0.0), 3.0) * d / 1.25 / max (abs (cos (th)), abs (sin (th))) : 0.0;
                    o.val = float4 (w * cos (4.0 * th), w * sin (4.0 * th), cut, 0.0);
                }
                return o;
            }
            float4 frag (v2f i) : SV_Target { return i.val; }
            ENDCG
        }
    }
}
