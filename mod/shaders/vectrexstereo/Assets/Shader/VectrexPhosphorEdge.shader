// VectrexStereo - VectrexStereo/PhosphorEdge: the soft, refracted edge of the phosphor layer as seen through the thick glass.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// The grey phosphor layer ends almost exactly on the outline of the glass tube; seen from an angle, the glass's thickness shows as a black
// band and refraction shifts the edge as one looks round the corner. The phosphor's inner surface is aspheric (the faceplate is thicker at its
// edge, see innerHit). A layer on the CAD console's phosphor (the same mesh: EmuVR's screen, which runs on under the frame), drawn after the phosphor, its matte
// sheen and the 3D picture, multiplying them all (Blend DstColor Zero): 1 well inside, 0 past the edge - the grey, the sheen and the picture
// end together on the glass-edge trace with its soft thin blur (the mask, sigma 0.30 mm, from a photo of a real tube's corner). Where each eye sees that
// edge is refraction's: the eye's ray meets the glass front (its R 700 sphere), bends into it (Snell, _IOR) and goes on to the phosphor
// (its R 512 sphere, the inner surface); the mask is read THERE. Straight on that is the point under the pixel - the edge lies on the
// trace; from an angle the true point sits further out than the drawn one, so the edge shows nearer the frame, the black band between them
// (the glass's thickness) as narrow as the real glass makes it, and it moves as one looks round the corner. The phosphor's own colour stays
// EmuVR's under the pixel (one material, the grey and the peel to the cut). Per eye: the stereo camera position.
Shader "VectrexStereo/PhosphorEdge" {
    Properties {
        _Mask ("The trace's mask (1 inside), over the picture's uv _MaskR.x .. + _MaskR.y", 2D) = "white" {}
        _MaskR ("The mask's uv origin, span", Vector) = (-0.1, 1.2, 0, 0)
        _IOR ("The glass's refractive index (0: no refraction)", Float) = 1.5
        _PhS ("The phosphor sphere in the frame, mm (centre xyz, R)", Vector) = (0.072, 0.086, -509.553, 512.033)
        _GlS ("The glass front's sphere in the frame, mm (centre xyz, R)", Vector) = (0.026, 0.008, -693.575, 700.0)
        _UA ("The picture u from the frame mm", Vector) = (0.006736, 0.0000046, 0.499976, 0)
        _VA ("The picture v from the frame mm", Vector) = (-0.0000036, 0.005223, 0.499986, 0)
    }
    SubShader {
        Tags { "RenderType" = "Transparent" "Queue" = "Geometry+3" "IgnoreProjector" = "True" "ForceNoShadowCasting" = "True" }
        Pass {
            Blend DstColor Zero
            ZWrite Off
            ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Mask; float4 _MaskR; float _IOR; float4 _PhS, _GlS, _UA, _VA, _GO, _GX, _GY, _GN;
            struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert (appdata_base v) {
                v2f o; UNITY_SETUP_INSTANCE_ID (v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO (o);
                o.pos = UnityObjectToClipPos (v.vertex); o.wp = mul (unity_ObjectToWorld, v.vertex).xyz; return o;
            }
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
            float3 toFrame (float3 w) { float3 d = w - _GO.xyz; return float3 (dot (d, _GX.xyz), dot (d, _GY.xyz), dot (d, _GN.xyz)) * 1000.0; }
            float hitNear (float3 o, float3 d, float4 S) {   // the ray's first hit on the sphere's near (front) side; -1 if none
                float3 oc = o - S.xyz; float b = dot (oc, d), c = dot (oc, oc) - S.w * S.w, disc = b * b - c;
                if (disc < 0) return -1; float sq = sqrt (disc), t0 = -b - sq, t1 = -b + sq; return t0 > 0 ? t0 : t1;
            }
            fixed4 frag (v2f i) : SV_Target {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX (i);
                float3 p = toFrame (i.wp), c = toFrame (_WorldSpaceCameraPos);   // _WorldSpaceCameraPos: this eye's, in single-pass stereo
                float2 q = p.xy;
                if (_IOR > 1.0) {
                    float3 v = normalize (p - c); float te = hitNear (c, v, _GlS);
                    if (te > 0) {
                        float3 E = c + v * te; float3 ng = normalize (E - _GlS.xyz);                 // the glass's outward normal there
                        float3 r = refract (v, ng, 1.0 / _IOR);
                        if (dot (r, r) > 0.5) {
                            float tp = innerHit (E, r); if (tp > 0) q = (E + r * tp).xy;   // on to the aspheric inner surface
                        }
                    }
                }
                float2 uv = float2 (dot (_UA.xyz, float3 (q, 1)), dot (_VA.xyz, float3 (q, 1)));
                float m = tex2Dlod (_Mask, float4 ((uv - _MaskR.xx) / _MaskR.y, 0, 0)).r;
                // The mask is ALSO read at the phosphor point itself (p, where the eye sees it), so the soft edge survives at every angle.
                // Straight on p = q and nothing changes; from an angle the refracted q is still ~8 mm inside the trace where the phosphor
                // mesh (ending on the trace, 4..15 mm behind the glass) already ends, which would leave a hard edge against the black
                // surround. With p the fade runs out on the mesh's own edge.
                float2 uvp = float2 (dot (_UA.xyz, float3 (p.xy, 1)), dot (_VA.xyz, float3 (p.xy, 1)));
                // The p read is used only where p and q really differ: straight on (|p - q| ~0.5-0.7 mm at the upper / lower edge: the sphere's
                // tilt x the phosphor's depth) the fade is the q read exactly; from an angle (q ~8 mm inside) the minimum of both. Blend over 1.5 .. 3.5 mm.
                float mp = tex2Dlod (_Mask, float4 ((uvp - _MaskR.xx) / _MaskR.y, 0, 0)).r;
                m = lerp (m, min (m, mp), smoothstep (1.5, 3.5, length (p.xy - q)));
                return fixed4 (m, m, m, 1);
            }
            ENDCG
        }
    }
}
