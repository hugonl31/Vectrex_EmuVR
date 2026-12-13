// VectrexStereo - VectrexStereo/ScratchLight: the tube's light under an overlay, prepared for lighting its scratches.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// A port of Vectrex_EMU's _scratches / _harmonics (vecrender.py): all in the sheet's own space at quarter size (~2.2 px a mm).
//   pass 0: the screen's picture under the sheet, resampled (every screen pixel of a quarter pixel counted)
//   pass 1: smoothed over time (Q1 = lerp(Q1, new, _A): the light the plastic scatters, ~150 ms)
//   pass 2: SCR_HARM_H - horizontal (part 0 / 1: sigma 1 / 2: g, u g, u^2 g, u^3 g; part 2: u^4 g of both)
//   pass 3: SCR_HARM_V - vertical: part 0 (R, C2, S2, C4), part 1 (S4, glow)
//   pass 4: BLUR_SHADER - the separable Gaussian (M once, F three times)
Shader "VectrexStereo/ScratchLight" {
    Properties { _MainTex ("src", 2D) = "black" {} }
    SubShader {
        ZTest Always ZWrite Off Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Prev, _H1, _H2, _H3;
        float4 _PicK, _PicOff, _Step, _Px, _Dir;
        float _A, _Part, _S1, _S2, _W1, _W2;
        struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
        v2f vert (appdata_img v) { v2f o; o.pos = UnityObjectToClipPos (v.vertex); o.uv = v.texcoord.xy; return o; }
        float lum (float3 c) { return max (max (c.r, c.g), c.b); }
        ENDCG
        Pass {   // 0: resample the screen into sheet space (sheet uv -> mm -> picture uv), 4 x 4 taps a pixel
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            float4 frag (v2f i) : SV_Target {
                float2 p = (i.uv - 0.5) * float2 (162.0, 207.0);
                float2 su = 0.5 + (p - _PicOff.xy) * _PicK.xy;
                float3 c = 0;
                [unroll] for (int y = 0; y < 4; y++) [unroll] for (int x = 0; x < 4; x++) {
                    float2 q = su + (float2 (x, y) - 1.5) * _Step.xy;
                    float inside = step (0.0, q.x) * step (q.x, 1.0) * step (0.0, q.y) * step (q.y, 1.0);
                    c += tex2Dlod (_MainTex, float4 (q, 0, 0)).rgb * inside;
                }
                return float4 (c / 16.0, 1);
            }
            ENDCG
        }
        Pass {   // 1: smoothed over time
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag (v2f i) : SV_Target { return lerp (tex2D (_Prev, i.uv), tex2D (_MainTex, i.uv), _A); }
            ENDCG
        }
        Pass {   // 2: SCR_HARM_H
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            float4 frag (v2f i) : SV_Target {
                float4 o = 0;
                float sg = _Part < 0.5 ? _S1 : _S2;
                int n = (int) ceil (5.0 * max (_S1, _S2));
                [loop] for (int k = -64; k <= 64; k++) {
                    if (k < -n || k > n) continue;
                    float l = lum (tex2Dlod (_MainTex, float4 (i.uv + float2 (k * _Px.x, 0.0), 0, 0)).rgb);
                    if (_Part < 1.5) {
                        float u = k / sg, g = exp (-0.5 * u * u) * l;
                        o += g * float4 (1.0, u, u * u, u * u * u);
                    } else {
                        float u1 = k / _S1, u2 = k / _S2;
                        o.x += exp (-0.5 * u1 * u1) * u1 * u1 * u1 * u1 * l;
                        o.y += exp (-0.5 * u2 * u2) * u2 * u2 * u2 * u2 * l;
                    }
                }
                return o;
            }
            ENDCG
        }
        Pass {   // 3: SCR_HARM_V (v = y / sigma, y down as in Vectrex_EMU: the sign below)
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            float4 frag (v2f i) : SV_Target {
                float4 o = 0;
                int n = (int) ceil (5.0 * max (_S1, _S2));
                float n1 = _W1 / (50.265 * _S1 * _S1), n2 = _W2 / (50.265 * _S2 * _S2);
                [loop] for (int j = -64; j <= 64; j++) {
                    if (j < -n || j > n) continue;
                    float2 q = i.uv + float2 (0.0, j * _Px.y);
                    float4 a = tex2Dlod (_H1, float4 (q, 0, 0)), b = tex2Dlod (_H2, float4 (q, 0, 0)), c = tex2Dlod (_H3, float4 (q, 0, 0));
                    [unroll] for (int k = 0; k < 2; k++) {
                        float sg = k == 0 ? _S1 : _S2, nn = k == 0 ? n1 : n2;
                        float4 hh = k == 0 ? a : b; float h4 = k == 0 ? c.x : c.y;
                        float v = -j / sg, g = exp (-0.5 * v * v);
                        float v1 = g * v, v2 = v1 * v, v3 = v2 * v, v4 = v3 * v;
                        if (_Part < 0.5)
                            o += nn * float4 (h4 * g + 2.0 * hh.z * v2 + hh.x * v4, h4 * g - hh.x * v4,
                                              2.0 * (hh.w * v1 + hh.y * v3), h4 * g - 6.0 * hh.z * v2 + hh.x * v4);
                        else {
                            o.x += nn * 4.0 * (hh.w * v1 - hh.y * v3);
                            if (k == 1) o.y += hh.x * g / (6.2832 * _S2 * _S2);
                        }
                    }
                }
                return o;
            }
            ENDCG
        }
        Pass {   // 4: BLUR_SHADER
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 frag (v2f i) : SV_Target {
                float4 c = tex2D (_MainTex, i.uv) * 0.2270270270;
                c += tex2D (_MainTex, i.uv + _Dir.xy * 1.3846153846) * 0.3162162162;
                c += tex2D (_MainTex, i.uv - _Dir.xy * 1.3846153846) * 0.3162162162;
                c += tex2D (_MainTex, i.uv + _Dir.xy * 3.2307692308) * 0.0702702703;
                c += tex2D (_MainTex, i.uv - _Dir.xy * 3.2307692308) * 0.0702702703;
                return c;
            }
            ENDCG
        }
    }
}
