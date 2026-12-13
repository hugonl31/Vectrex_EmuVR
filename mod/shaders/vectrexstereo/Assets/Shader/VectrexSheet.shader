// VectrexStereo - VectrexStereo/Sheet: a Vectrex overlay as a see-through plastic sheet, with its print, colour filters and scratches.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// The sheet sits in front of the glass (the game's own overlay, or one put on by hand) or lies in the room (an overlay object).
// The sheet: the overlay at 162 x 207 mm as in the emulator (real ones measure 163.3 x 208.5), the PNG over
// all of it, rounded corners _Radius mm. PNG alpha = how much colour is printed there.
// Pass 1 limits what lies behind to 1 (EmuVR draws the glowing picture brighter than 1: a filter would not tint it);
// pass 2 colours it as Vectrex_EMU does (vecrender ART_SHADER): every coloured part of the PNG (0 < alpha < 1) is a
// filter at full strength, its hue (rgb / max) x 1.15; the opaque print (alpha ~1) blocks the light (and the
// matte of the scratches keeps a little of the line's light, as SCR_SHADE's first pass); pass 3 adds the print lit by
// the room and the scratches - Vectrex_EMU's SCR_SHADE: their matte, the halo of the tube's light they scatter,
// the glints of the scratches lying across from the light (the light's angle harmonics _V1 / _V2), the plastic's glow
// and the damage's cut - in the room's light only when the sheet is not on a running screen (_Lit 0).
Shader "VectrexStereo/Sheet" {
    Properties {
        _MainTex ("Overlay (RGBA)", 2D) = "white" {}
        _Print ("Print brightness in room light", Float) = 0.35
        _MinLight ("Least light on the print", Float) = 0.12
        _Sheet ("Sheet size mm", Vector) = (162, 207, 0, 0)
        _Art ("Overlay size mm", Vector) = (162, 207, 0, 0)
        _ArtOff ("Overlay's middle from the sheet's, mm", Vector) = (0, 0, 0, 0)
        _Radius ("Corner radius mm", Float) = 9.5
        _Limit ("Brightness behind the sheet at most", Float) = 1.0
        _Tint ("Filter strength", Float) = 1.0
        _Room ("The filters' own colour in room light", Float) = 0.12
        _ScrOn ("Scratches", Float) = 0
        _Lit ("On a running screen", Float) = 0
        _RoomScr ("Scratches: the room's light x", Float) = 0.1
        _Depth ("The picture behind the sheet, mm", Float) = 10
        _GlowK ("The overlay's glow x", Float) = 0.2
        _LMax ("EmuVR's room light at its brightest (= Vectrex_EMU's Daylight)", Float) = 0.5
        _LumKeep ("v2w8g: the film keeps the line's brightness, 0..1 (look.txt overlaylum)", Float) = 0
        _LumCap ("v2w8g: the film's gain at most, per colour", Float) = 2
        _LumThr ("v2w8g: picture level where the full gain starts", Float) = 0.12
        _LumOn ("v2w8g: the picture bound for the film alone (a CAD console - no lit pass)", Float) = 0
    }
    SubShader {
        Tags { "Queue" = "Transparent+50" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off Cull Off
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _SA, _SB, _SC, _Screen, _M, _F, _V1, _V2;
        float _Print, _MinLight, _Radius, _Limit, _Tint, _Room, _ScrOn, _Lit, _RoomScr;
        float _Ref, _Glint, _Scrk, _A2, _A4, _Gk, _Glow, _GlowK;
        float4 _Sheet, _Art, _ArtOff, _Pen, _PicK, _PicOff, _ScrPx, _PU, _PV, _PN; float _Depth, _LMax, _LumKeep, _LumCap, _LumThr, _LumOn;
        // The room's light on the sheet, mapped to Vectrex_EMU's Room light setting: EmuVR's light here (its probes, either side
        // of the sheet) against its brightest (_LMax, e.g. morning sun in a room: 0.5) = Vectrex_EMU's Daylight (art_room 0.1296);
        // half of it is Evening (0.0648, the default), a quarter Dark.
        float artRoom (float3 n) {   // the probes' average light, not the light from one direction - no sky indoors
            float a = max (max (unity_SHAr.w, unity_SHAg.w), unity_SHAb.w);
            return 0.1296 * saturate (a / _LMax);
        }
        struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 wp : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
        v2f vert (appdata_base v) {
            v2f o; UNITY_SETUP_INSTANCE_ID (v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO (o);
            o.pos = UnityObjectToClipPos (v.vertex); o.uv = v.texcoord.xy; o.n = UnityObjectToWorldNormal (v.normal);
            o.wp = mul (unity_ObjectToWorld, v.vertex).xyz; return o;
        }
        // Where this eye sees the picture through this point, so the glow shifts with head movement (parallax): the picture
        // lies _Depth mm behind the sheet, so the light under the sheet (in the sheet's own mm, taken straight on) is read
        // along the eye's own line of sight (_PU / _PV: the sheet's u / v directions, _PN: its normal towards the viewer, world).
        float2 seen (float3 wp) {
            float3 vd = normalize (wp - _WorldSpaceCameraPos);
            float s = _Depth / max (dot (vd, -_PN.xyz), 0.25);
            return float2 (dot (vd, _PU.xyz), dot (vd, _PV.xyz)) * s;
        }
        // the point in mm from the sheet's middle; outside the rounded corners: not drawn
        float2 mm (float2 uv) {
            float2 p = (uv - 0.5) * _Sheet.xy;
            float2 q = abs (p) - (_Sheet.xy * 0.5 - _Radius);
            clip (_Radius - length (max (q, 0)));
            return p;
        }
        fixed4 art (float2 p) { return tex2D (_MainTex, saturate ((p - _ArtOff.xy) / _Art.xy + 0.5)); }
        float lum (float3 c) { return max (max (c.r, c.g), c.b); }
        // the matte the scratches make here (0..1) - SCR_SHADE's m
        float matte (float2 sv, out float4 a, out float4 b, out float4 cc) {
            a = tex2D (_SA, sv) * _ScrOn; b = tex2D (_SB, sv) * _ScrOn; cc = tex2D (_SC, sv) * _ScrOn;
            float D = max (a.x, 0.0);
            return D > 0.0 ? (1.0 - exp (-1.5 * D / _Ref)) / (1.0 - exp (-1.5)) : 0.0;
        }
        ENDCG
        Pass {   // what lies behind: at most _Limit
            BlendOp Min
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            fixed4 frag (v2f i) : SV_Target { mm (i.uv); return fixed4 (_Limit, _Limit, _Limit, 1); }
            ENDCG
        }
        Pass {   // the film: light through it takes its colour (x2 blend: the 1.15 can brighten a little)
            Blend DstColor SrcColor
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            fixed4 frag (v2f i) : SV_Target {
                float2 p = mm (i.uv);
                fixed4 o = art (p);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX (i);   // for seen () below: this eye
                float filt = step (0.004, o.a) * (1 - step (0.996, o.a)), opq = step (0.996, o.a);
                float3 hue = o.rgb / max (max (max (o.r, o.g), o.b), 0.02);
                float3 hk = hue * lerp (1.0, 1.15, _Lit);
                // Luminance-keeping film, so coloured overlays do not dim the vectors too much while still colouring them. Where this eye sees
                // light of the picture behind the film (the screen picture _Screen read along its line of sight, as the halo does), the film's
                // colour is scaled up so a white line keeps up to its own luminance (Rec.709 weights): x min (1 / L(film), _LumCap) at full
                // strength (_LumKeep, look.txt overlaylum), clipped per colour at _LumCap - the hue is kept, the bloom bounded. Where the picture
                // is dark (the grey face in room light, the print) the film filters as a plain filter; _LumKeep 0 turns this off.
                if (_LumKeep > 0.0 && (_Lit > 0.5 || _LumOn > 0.5)) {
                    float2 su = 0.5 + (p + seen (i.wp) - _PicOff.xy) * _PicK.xy;
                    float pl = lum (tex2D (_Screen, su).rgb);
                    float L = dot (hk, float3 (0.2126, 0.7152, 0.0722));
                    float g = lerp (1.0, min (1.0 / max (L, 0.05), _LumCap), saturate (_LumKeep) * smoothstep (0.0, _LumThr, pl));
                    hk = min (hk * g, _LumCap);
                }
                float3 m = lerp (float3 (1, 1, 1), hk, _Tint * filt);   // a filter only takes light away;
                                                                                                   // the opaque print is drawn before and left as it is
                float4 a, b, cc; float k = _Scrk * matte (i.uv, a, b, cc);
                m *= 1.0 - 0.25 * saturate (k) * (1 - opq) * _Lit;     // the light the matte scatters leaves the line
                return fixed4 (0.5 * m, 1);
            }
            ENDCG
        }
        Pass {   // the print and the scratches, lit
            Blend One One
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            fixed4 frag (v2f i) : SV_Target {
                float2 p = mm (i.uv);
                fixed4 o = art (p);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX (i);
                float r = artRoom (normalize (i.n));
                float room = 0.075 * (r / 0.075) * (r / 0.075), print_ = 0.36 * (r / 0.075);   // vecrender room_light, art_print
                float filt = step (0.004, o.a) * (1 - step (0.996, o.a)), opq = step (0.996, o.a);
                float3 c = 0;                       // the print and the filters' colour are lit by VectrexStereo/SheetLit
                if (_ScrOn < 0.5) return fixed4 (c, 1);
                // the scratches (SCR_SHADE)
                float3 hue = o.rgb / max (max (max (o.r, o.g), o.b), 0.02);
                float3 trans = lerp (lerp (float3 (1, 1, 1), hue, filt), float3 (0, 0, 0), opq);
                float3 own = lerp (float3 (0.35, 0.35, 0.35), o.rgb, max (filt, opq));
                float4 a, b, cc; float m = matte (i.uv, a, b, cc);
                float D = max (a.x, 0.0);
                float dd = clamp (b.y * 0.6, 0.0, 1.4);
                c += room * 0.6 * m * own + dd * room * 0.9 * own;
                float cut = smoothstep (_Pen.x, _Pen.y, cc.z);                      // the damage's cut
                c += cut * room * 0.5;
                if (_Lit > 0.5) {
                    float2 off = seen (i.wp), luv = i.uv + off / _Sheet.xy;
                    float2 su = 0.5 + (p + off - _PicOff.xy) * _PicK.xy;
                    float3 near = (tex2D (_Screen, su).rgb * 2.0 + tex2D (_Screen, su + _ScrPx.xy).rgb + tex2D (_Screen, su - _ScrPx.xy).rgb
                                 + tex2D (_Screen, su + float2 (_ScrPx.x, -_ScrPx.y)).rgb + tex2D (_Screen, su - float2 (_ScrPx.x, -_ScrPx.y)).rgb) / 6.0;
                    float3 mid = tex2D (_M, luv).rgb, far = tex2D (_F, luv).rgb;
                    float k = _Scrk * m;
                    float3 halo = (0.6 * near + 0.8 * mid + 0.5 * far) * trans;
                    c += halo * k * 0.8 * _Glint * _GlowK;
                    float4 h = tex2D (_V1, luv), h2 = tex2D (_V2, luv);
                    float3 lc = (far + 0.002) / (lum (far) + 0.002);
                    float Rl = max (h.x, 0.0);
                    float Gf = D * Rl - _A2 * (a.y * h.y + a.z * h.z) + _A4 * (a.w * h.w + b.x * h2.x);
                    float Gs = b.y * Rl - _A2 * (b.z * h.y + b.w * h.z) + _A4 * (cc.x * h.w + cc.y * h2.x);
                    float df = D > 0.0 ? clamp (Gf / max (D * Rl, 1e-7), 0.0, 4.0) : 0.0;
                    float ds = b.y > 0.0 ? clamp (Gs / max (b.y * Rl, 1e-7), 0.0, 4.0) : 0.0;
                    c += (m * df * df + 2.0 * dd * ds * ds) * Rl * _Gk * _Glint * lc * trans;
                    c += _Glow * _GlowK * max (h2.y, 0.0) * lc * trans;            // the plastic's own glow
                    c += cut * _Pen.z * (0.5 * near + 0.8 * mid + 0.6 * far) * (float3 (1, 1, 1) - trans * 0.5);   // the tube's light through it, untinted
                }
                return fixed4 (c, 1);
            }
            ENDCG
        }
    }
}
