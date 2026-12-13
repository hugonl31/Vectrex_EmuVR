// VectrexStereo - VectrexStereo/Glass: the clear glass in front of the console's screen (glass_front).
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// EmuVR has no glass material for a TV (its TVs' glossy screen material is their glass), so the mod brings one. Clear glass
// lit like any object: Unity's Standard BRDF1 for a dielectric (F0 0.04, smoothness _Smooth), premultiplied transparent like Standard's Transparent
// mode, but drawn in the opaque range of the queue (2490) so that Unity gives it the lights' shadows (Unity never shadows a transparent-queue object):
//  - the room's reflection: the reflection probes as Standard samples them (box projection, blending) - or the console's own live probe (_Live 1:
//    _LiveCube, the mod's per-console realtime probe, refreshed time-sliced);
//  - each light's highlight with its own attenuation and shadow (multi_compile_fwdbase / fwdadd_fullshadows): one glint, one shadow.
// Compiled as Linear (this bundle's project is Gamma; EmuVR and its user content are Linear).
Shader "VectrexStereo/Glass" {
    Properties {
        _Smooth ("Smoothness", Range(0, 1)) = 0.95
        _Apt ("v2w7e: the bezel shades the glass's light highlights (set per console with the frame by the mod)", Float) = 0
        _AptL ("The bezel's ledge outline: half w, half h, corner r, frame z (mm)", Vector) = (78.15, 100.58, 5.5, 10.3)
        _AptF ("The bezel's front outline: half w, half h, corner r, frame z (mm)", Vector) = (107.2, 111.44, 10.5, 57.4)
        _AptSoft ("The bezel edge's soft width: the floor, mm", Float) = 1.0
        _AptSoftDir ("... for directional lights (the sun's cascades), mm", Float) = 8
        _AptSoftAng ("... for point / spot lights: x the distance to the light", Float) = 0.006
        _Live ("1 = the console's live probe (_LiveCube), 0 = the room's probes", Float) = 0
        _LiveCube ("The console's live probe", Cube) = "" {}
        _LiveHDR ("Its HDR decode values", Vector) = (1, 1, 0, 0)
        _LiveDist ("v2w: the live probe's distance cubemap (m)", Cube) = "" {}
        _LivePos ("v2w: the live probe's position (world)", Vector) = (0, 0, 0, 0)
        _LivePar ("v2w: 1 = the reflected ray marched to its true distance, 0 = as if at infinity", Float) = 1
        _BgOn ("v2w3: 1 = the background cubemaps for the rays the live probe cannot see", Float) = 0
        _BgCube ("v2w3: the room without the small near objects (colour, linear HDR)", Cube) = "" {}
        _BgDist ("v2w3: ... its distances (m)", Cube) = "" {}
    }
    SubShader {
        Tags { "RenderType" = "Transparent" "Queue" = "Geometry+490" "IgnoreProjector" = "True" "ForceNoShadowCasting" = "True" }
        CGINCLUDE
        #undef UNITY_COLORSPACE_GAMMA
        #undef UNITY_SPECCUBE_BOX_PROJECTION
        #define UNITY_SPECCUBE_BOX_PROJECTION 1
        #undef UNITY_SPECCUBE_BLENDING
        #define UNITY_SPECCUBE_BLENDING 1
        #include "UnityCG.cginc"
        #include "AutoLight.cginc"
        #include "UnityStandardBRDF.cginc"
        #include "UnityImageBasedLighting.cginc"
        #include "UnityStandardUtils.cginc"
        #include "VectrexAperture.cginc"
        // The case must shield the glass from the sun. A forward object in the opaque range (2490) that writes no depth takes the directional
        // light's SCREEN-SPACE shadow of the surface BEHIND it (the tube), so a case-blocked glass point would glint whenever the tube behind it
        // is sunlit. The bezel tunnel test (VectrexAperture.cginc) therefore also multiplies the glass's light highlight - only through the
        // outlines IN FRONT of the glass point (a plane behind it blocks nothing).
        float aptOneG (float3 p, float3 d, float4 R, float soft) { if (p.z >= R.w - 0.01) return 1.0; return aptOne (p, d, R, soft); }
        float aptVisG (float3 wp, float3 toLight) {
            if (_Apt < 0.5) return 1.0;
            float3 dp = wp - _GO.xyz; float3 p = float3 (dot (dp, _GX.xyz), dot (dp, _GY.xyz), dot (dp, _GN.xyz)) * 1000.0;
            float3 d = float3 (dot (toLight, _GX.xyz), dot (toLight, _GY.xyz), dot (toLight, _GN.xyz));
            float soft = aptSoftFor (wp); return aptOneG (p, d, _AptL, soft) * aptOneG (p, d, _AptF, soft);
        }
        half _Smooth, _Live, _LivePar, _BgOn; float4 _LiveHDR, _LivePos;
        sampler2D _VxWearTex; float _VxWearGlass; sampler2D _VxWearMap; half _VxWearMapOn;   // _VxWearTex: the mod's tiling wear texture (light smudges, micro-scratches); _VxWearMap: the glass's own unique map over its UV2, set per renderer
        float2 glassWear (float3 op, float3 on) {   // object mm, triplanar: r = scratches 0..1, g = smudges 0..1 (the upper half of the grunge channel)
            float3 w = pow (abs (on), 4); w /= max (w.x + w.y + w.z, 1e-5); float3 p = op * 1000.0;
            float4 a = tex2D (_VxWearTex, p.zy / 64.0 + 0.53) * w.x + tex2D (_VxWearTex, p.xz / 64.0 + 0.53) * w.y + tex2D (_VxWearTex, p.xy / 64.0 + 0.53) * w.z;
            return float2 (a.r, saturate ((a.g - 0.5) * 2.0));
        }
        float2 glassWearUV (float3 op, float3 on, float2 uv2) {   // the unique map if present, else the tiling texture; the wear stays barely visible and acts on the highlights only
            if (_VxWearMapOn > 0.5) return float2 (abs (tex2D (_VxWearMap, uv2).r * 255.0 - 128.0) * 0.25 * 0.0010 / 0.10, 0);   // scaled down: broad smudges move a sharp highlight more than sparse scratches do
            return glassWear (op, on);
        }
        UNITY_DECLARE_TEXCUBE (_BgCube);
        UNITY_DECLARE_TEXCUBE (_BgDist);
        UNITY_DECLARE_TEXCUBE (_LiveCube);
        UNITY_DECLARE_TEXCUBE (_LiveDist);
        float _VxDistTexel, _VxEdgeAA, _VxOutlineAAOff;   // _VxDistTexel: the distance cube's texel angle (2 / size); _VxEdgeAA: soft edge on / off (set by the mod);
                                                          // _VxOutlineAAOff (global): 0 / unset = outline AA on, 1 = off, 2 = debug, the acting pixels magenta
        SamplerState vx_linear_clamp_sampler;   // bilinear distance reads, used only by the outline AA's own test, never by the march
        float liveDL (float3 d) { return _LiveDist.SampleLevel (vx_linear_clamp_sampler, d, 0).r; }   // distance, bilinear
        float liveD (float3 d) { return UNITY_SAMPLE_TEXCUBE_LOD (_LiveDist, d, 0).r; }
        float bgD (float3 d) { return UNITY_SAMPLE_TEXCUBE_LOD (_BgDist, d, 0).r; }
        float selD (float3 d, bool bg) { return bg ? bgD (d) : liveD (d); }
        float liveNearMin (float3 d) {   // the nearest stored surface within 0.04 rad around d, 8 directions: ~6.5 texels of the 256 px maps, diagonals included
            float3 a = normalize (cross (d, abs (d.y) < 0.9 ? float3 (0, 1, 0) : float3 (1, 0, 0))), b = cross (d, a); float m = liveD (d);
            [unroll] for (int k = 0; k < 8; k++) { float an = 0.7854 * k; m = min (m, liveD (normalize (d + (a * cos (an) + b * sin (an)) * 0.04))); }
            return m;
        }
        half3 liveFill (float3 d) {   // the background beside a near object as the probe sees it: the live colour averaged over 16 directions around d
            // (rings at 0.1 / 0.2 rad) whose stored surface is clearly farther than the occluder - a smooth background, no single bright texel, no rim
            float Docc = liveNearMin (d); float3 eu = normalize (cross (d, abs (d.y) < 0.9 ? float3 (0, 1, 0) : float3 (1, 0, 0))), ev = cross (d, eu); half3 acc = 0; float n = 0;
            [unroll] for (int ri = 1; ri <= 2; ri++) [unroll] for (int ai = 0; ai < 8; ai++) { float an = 0.7854 * ai + 0.39 * ri; float3 dd = normalize (d + (eu * cos (an) + ev * sin (an)) * 0.1 * ri);
                if (liveNearMin (dd) > Docc + 0.2 + 0.5 * Docc) { acc += DecodeHDR (UNITY_SAMPLE_TEXCUBE_LOD (_LiveCube, dd, 0), _LiveHDR); n += 1; } }   // mip 0: a blurred mip carries a bright near object into its surroundings
            return n > 0 ? acc / n : half3 (0, 0, 0);
        }
        float4 marchDirX (float3 P, float3 R, bool bg, out float4 xc, out float2 xs, bool skip1 = false) {   // xc = the FIRST front-to-behind crossing examined (x, y its bracket t; z 1 if there was one; w 1 if it became the hit), for the outline AA
            // The reflected ray P + R t is marched against the distances the probe saw: 32 steps out to ~20 m (x 1.27 each). Where a step goes
            // from in front of the stored surface to behind it, 6 bisection steps find the crossing: if the gap closes there (< 5 mm + 2 %), the
            // ray hit that surface; if not, the crossing is a silhouette (the ray passed BEHIND a near object as the probe sees it) and the march
            // goes on. w = 1: the live cubemap in the returned direction; w = 0: the ray ends where the probe cannot see - the room's probe.
            float3 w = P - _LivePos.xyz; float t0 = 0, t1 = 0.01; bool behind0 = false, hit = false; float3 dHit = R; xc = float4 (0, 0, 0, 0); xs = float2 (0, 0); float Dprev = -1;
            [loop] for (int k = 0; k < 32; k++) {
                float3 q = w + R * t1; float D = selD (normalize (q), bg); bool behind = length (q) >= D; if (!behind && xc.z < 0.5 && Dprev > 0 && D < 0.7 * Dprev - 0.05) xs = float2 (t0, t1); Dprev = D;
                if (behind && !behind0) { float a = t0, b = t1; if (xc.z < 0.5) xc = float4 (t0, t1, 1, 0);
                    [unroll] for (int s2 = 0; s2 < 6; s2++) { float tm = 0.5 * (a + b); float3 qm = w + R * tm; if (length (qm) >= selD (normalize (qm), bg)) b = tm; else a = tm; }
                    float3 qb = w + R * b; float Db = selD (normalize (qb), bg);
                    float Da = selD (normalize (w + R * a), bg);
                    if (!(skip1 && xc.x == t0 && xc.y == t1) && abs (length (qb) - Db) < 0.005 + 0.02 * Db && Da < Db + 0.05 + 0.2 * Db) { hit = true; dHit = normalize (qb); if (xc.x == t0 && xc.y == t1) xc.w = 1; break; } }   // a hit needs the gap closed and an approach from in front of the same surface: a ray that enters across a silhouette, or passes just behind a limb, is no hit
                behind0 = behind; t0 = t1; t1 *= 1.27; }
            float3 d = hit ? dHit : normalize (w + R * t1);
            // A background direction right beside a near object as the probe sees it (a much nearer surface within 2.5 texels) would sample that
            // object's colour into its edge (blocky bright rims). Those, and the rays the probe cannot see at all (still behind a near surface at
            // the end), take the nearest direction around them that is clear of the occluder by that margin: the background beside it, as a mirror shows.
            if (bg) return float4 (d, hit ? 1 : 3);   // the background march: what it found
            float Dd = liveD (d), Dn = liveNearMin (d); bool hidden = !hit && behind0, sil = Dn < 0.7 * Dd - 0.05;
            if (!hidden && !sil) return float4 (d, hit ? 1 : 3);   // w 1: a hit; 3: far, seen; 2: the fill; 4: the background cubemap; 0: the room's probe
            return float4 (d, 2);   // the fill: liveFill averages the background around d
        }
        float4 marchDir (float3 P, float3 R, bool bg) { float4 xc; float2 xs; return marchDirX (P, R, bg, xc, xs); }
        half3 envBeyond (float3 P, float3 R) {   // what the glass would show if the ray's first crossing were no hit: the march goes on past it, resolved as indirect() does
            float4 xc2; float2 xs2; float4 l = marchDirX (P, R, false, xc2, xs2, true);
            if (l.w > 1.5 && l.w < 2.5 && _BgOn > 0.5) return UNITY_SAMPLE_TEXCUBE_LOD (_BgCube, marchDir (P, R, true).xyz, 0).rgb;
            if (l.w > 1.5 && l.w < 2.5) return liveFill (l.xyz);
            if (l.w > 0.5) return DecodeHDR (UNITY_SAMPLE_TEXCUBE_LOD (_LiveCube, l.xyz, 0), _LiveHDR);
            return half3 (0, 0, 0);
        }
        float4 liveDir (float3 P, float3 R) {   // rays the probe cannot see, or beside a near object, are marched again in the room WITHOUT the small near
            // objects (the mod's background cubemaps from the same point): the true background there, not an average (w 4)
            float4 l = marchDir (P, R, false);
            if (l.w > 1.5 && l.w < 2.5 && _BgOn > 0.5) return float4 (marchDir (P, R, true).xyz, 4);
            return l;
        }
        struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 wn : TEXCOORD1; SHADOW_COORDS (2) float3 op : TEXCOORD3; float3 on : TEXCOORD4; float2 uv2 : TEXCOORD5; UNITY_VERTEX_OUTPUT_STEREO };
        v2f vert (appdata_full v) {
            v2f o; UNITY_SETUP_INSTANCE_ID (v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO (o);
            o.pos = UnityObjectToClipPos (v.vertex); o.wp = mul (unity_ObjectToWorld, v.vertex).xyz; o.wn = UnityObjectToWorldNormal (v.normal); o.op = v.vertex.xyz; o.on = v.normal; o.uv2 = v.texcoord1.xy;
            TRANSFER_SHADOW (o); return o;
        }
        static const half3 F0 = half3 (0.04, 0.04, 0.04);
        half3 direct (v2f i, float3 L, half atten, float2 wg) {
            float3 n = normalize (i.wn), V = normalize (UnityWorldSpaceViewDir (i.wp));
            float vis = 1.0;
            #if defined (VECTREX_APT_LIGHT)
            vis = aptVisG (i.wp, L);   // the case's shadow on the glass at the glass's own point, for lights that cast shadows (as on the phosphor)
            #endif
            UnityLight light; light.color = _LightColor0.rgb * atten * vis; light.dir = L; light.ndotl = 0;
            UnityIndirect ind; ind.diffuse = 0; ind.specular = 0;
            return BRDF1_Unity_PBS (half3 (0, 0, 0), F0, 0.96, saturate (_Smooth - _VxWearGlass * (0.04 * wg.y + 0.10 * wg.x)), n, V, light, ind).rgb;   // the highlight a touch wider on smudges and scratches
        }
        half3 indirect (v2f i, float2 wg) {
            float3 n = normalize (i.wn), V = normalize (UnityWorldSpaceViewDir (i.wp)); float3 R = reflect (-V, n);
            Unity_GlossyEnvironmentData g; g.roughness = 1 - _Smooth; g.reflUVW = R; half3 env;
            float4 ld = float4 (R, 1), l0 = float4 (R, 0), xc = float4 (0, 0, 0, 0); float2 xs = float2 (0, 0); if (_Live > 0.5 && _LivePar > 0.5) { l0 = marchDirX (i.wp, R, false, xc, xs); ld = l0; if (l0.w > 1.5 && l0.w < 2.5 && _BgOn > 0.5) ld = float4 (marchDir (i.wp, R, true).xyz, 4); }   // = liveDir, keeping the live march l0 for the soft edge
            if (_Live > 0.5 && ld.w > 3.5) env = UNITY_SAMPLE_TEXCUBE_LOD (_BgCube, ld.xyz, 0).rgb;   // the background cubemap: linear HDR, no decode
            else if (_Live > 0.5 && ld.w > 1.5 && ld.w < 2.5) env = liveFill (ld.xyz);
            else if (_Live > 0.5 && ld.w > 0.5) { g.reflUVW = ld.xyz; if (_LivePar > 0.5) g.roughness = 0;   // marched: the live cubemap unblurred (mip 0, a 256 px probe) - its blur would spread a near bright object's colour into directions where the mirror shows the background
                env = Unity_GlossyEnvironment (UNITY_PASS_TEXCUBE (_LiveCube), _LiveHDR, g); }
            else {
                g.reflUVW = BoxProjectedCubemapDirection (R, i.wp, unity_SpecCube0_ProbePosition, unity_SpecCube0_BoxMin, unity_SpecCube0_BoxMax);
                env = Unity_GlossyEnvironment (UNITY_PASS_TEXCUBE (unity_SpecCube0), unity_SpecCube0_HDR, g);
                float bl = unity_SpecCube0_BoxMin.w;
                if (bl < 0.99999) { g.reflUVW = BoxProjectedCubemapDirection (R, i.wp, unity_SpecCube1_ProbePosition, unity_SpecCube1_BoxMin, unity_SpecCube1_BoxMax);
                    half3 e1 = Unity_GlossyEnvironment (UNITY_PASS_TEXCUBE_SAMPLER (unity_SpecCube1, unity_SpecCube0), unity_SpecCube1_HDR, g); env = lerp (e1, env, bl); }
            }
            // Soft silhouette edge (A), against jagged reflection edges. The live distances are point samples (a texel step at every silhouette);
            // four sub-texel offsets around this pixel's live direction: where a silhouette crosses that footprint (their depths differ), the near
            // surface covers a fraction f, and this pixel blends the occluder's colour and the colour beyond it by f - a smooth ~1-texel ramp.
            bool aActed = false; half3 env0 = env;   // the colour before soft edge A
            if (_Live > 0.5 && _LivePar > 0.5 && _VxEdgeAA > 0.5 && l0.w > 0.5) {
                float3 dd = l0.xyz, ea = normalize (cross (dd, abs (dd.y) < 0.9 ? float3 (0, 1, 0) : float3 (1, 0, 0))), eb = cross (dd, ea); float hh = 0.5 * _VxDistTexel;
                float3 d0 = normalize (dd + (ea + eb) * hh), d1 = normalize (dd + (ea - eb) * hh), d2 = normalize (dd + (eb - ea) * hh), d3 = normalize (dd - (ea + eb) * hh);
                float D0 = liveD (d0), D1 = liveD (d1), D2 = liveD (d2), D3 = liveD (d3); float Dn = min (min (D0, D1), min (D2, D3)), Dx = max (max (D0, D1), max (D2, D3));
                if (Dx - Dn > 0.05 + 0.2 * Dn) aActed = true;   // A's zone (the probe's own silhouette): the outline AA below leaves it to A, either side
                if (Dx - Dn > 0.05 + 0.2 * Dn) { float tol = 0.02 + 0.1 * Dn;
                    float f = 0.25 * ((D0 < Dn + tol ? 1 : 0) + (D1 < Dn + tol ? 1 : 0) + (D2 < Dn + tol ? 1 : 0) + (D3 < Dn + tol ? 1 : 0));
                    float3 dn = D0 <= Dn ? d0 : D1 <= Dn ? d1 : D2 <= Dn ? d2 : d3;
                    bool own = l0.w < 1.5 && liveD (dd) < Dn + tol;   // this pixel shows the near surface itself: blend in what lies beyond it
                    if (own) { half3 beyond = _BgOn > 0.5 ? UNITY_SAMPLE_TEXCUBE_LOD (_BgCube, marchDir (i.wp, R, true).xyz, 0).rgb : liveFill (dd); env = lerp (beyond, env, f); }
                    }   // only the near surface's own pixels blend toward what lies beyond: the drawn edge is the hit rule's, 1-2 texels inside the distance silhouette, so a blend on the outer side would paint a separate sliver
            }

            // Outline AA, so that a near object's reflected outline (e.g. a lava lamp) has no jagged edges.
            // Where the ray from this glass point P just grazes a near object, the march's first crossing decides hit or not against the distance
            // cube's point samples: one constant depth per texel - a terraced surface - so the outline seen from P follows the texel grid (teeth of
            // ~0.18 deg at 512). From the probe that grazing point lies INSIDE the object's silhouette, so soft edge A never sees it.
            // Here the same crossing is bisected again against the distances read bilinearly (a smooth surface instead of terraces) - only where the
            // four texels round it belong to one surface (no blend across a silhouette) - giving the hit test's margin m on a smooth surface. Its
            // sign is the smooth outline; f = 0.5 + m / (m's change over one screen pixel) is this pixel's coverage. A pixel acts when that smooth
            // decision differs from the point-sampled one or lies inside the one-pixel ramp; it then shows lerp (beyond, near, f). Every other pixel
            // keeps the result above exactly.
            float mB = 0; float3 dB = R, dIn = R; bool sameS = false, vB = false; bool hitA = xc.w > 0.5;
            if (_Live > 0.5 && _LivePar > 0.5 && xc.z > 0.5) {
                float3 w = i.wp - _LivePos.xyz;
                // The bracket where the ray's direction (as the probe sees it) enters the near object's silhouette: the first crossing's own bracket
                // when the stored depth drops across it (the entry and, for a hit, the surface crossing in one step); else, for a hit, the last
                // entry the march saw while still in front.
                float Df = liveD (normalize (w + R * xc.x)), Dn = liveD (normalize (w + R * xc.y)); float2 br = xc.xy; vB = Df - Dn > 0.05 + 0.2 * Dn;
                if (!vB && hitA && xs.y > 0) { br = xs; Df = liveD (normalize (w + R * br.x)); Dn = liveD (normalize (w + R * br.y)); vB = Df - Dn > 0.05 + 0.2 * Dn; }
                float a = br.x, b = br.y;
                [unroll] for (int s2 = 0; s2 < 6; s2++) { float tm = 0.5 * (a + b); float c = (Df - liveDL (normalize (w + R * tm))) / max (Df - Dn, 1e-4); if (c >= 0.5) b = tm; else a = tm; }   // the entry on the bilinear silhouette: half covered
                float te = 0.5 * (a + b); float3 qe = w + R * te; float3 de = normalize (qe); dB = normalize (w + R * b);
                float3 ea = normalize (cross (de, abs (de.y) < 0.9 ? float3 (0, 1, 0) : float3 (1, 0, 0))), eb = cross (de, ea); float hh = 0.5 * _VxDistTexel;
                dIn = normalize (de + normalize (normalize (w + R * br.y) - de) * 1.5 * _VxDistTexel); float Dne = liveDL (dIn);   // the near surface's depth just inside the entry, read bilinearly 1.5 texels in - clear of the silhouette's blend: smooth, no terraces
                mB = Dne - length (qe);   // > 0: the ray entered the silhouette in front of the object and hits it; < 0: behind it, it passes
                if (abs (mB) < 0.04) {   // a candidate: the bilinear silhouette still steps with the texel grid (a binary staircase, only its corners rounded);
                    // its coverage averaged over 7 texels ALONG the silhouette (the tangent from the depth gradient there) spreads each step over 7 texels,
                    // and the entry and its margin are found again on that
                    float hg = _VxDistTexel; float gx = liveDL (normalize (de + ea * hg)) - liveDL (normalize (de - ea * hg)), gy = liveDL (normalize (de + eb * hg)) - liveDL (normalize (de - eb * hg));
                    float3 tg = normalize (ea * -gy + eb * gx + 1e-6 * ea);
                    float a2 = br.x, b2 = br.y;
                    [unroll] for (int s3 = 0; s3 < 6; s3++) { float tm = 0.5 * (a2 + b2); float3 dm = normalize (w + R * tm); float cw = 0;
                        [unroll] for (int k = -3; k <= 3; k++) cw += saturate ((Df - liveDL (normalize (dm + tg * (k * _VxDistTexel)))) / max (Df - Dn, 1e-4));
                        if (cw >= 3.5) b2 = tm; else a2 = tm; }
                    te = 0.5 * (a2 + b2); qe = w + R * te; de = normalize (qe); dB = normalize (w + R * b2);
                    dIn = normalize (de + normalize (normalize (w + R * br.y) - de) * 1.5 * _VxDistTexel); Dne = liveDL (dIn); mB = Dne - length (qe);
                }
                sameS = vB;
            }
            if (!vB) mB = hitA ? 1 : -1;
            float fwB = max (fwidth (mB), 1e-5); float fB = saturate (0.5 + mB / fwB);
            if (vB && _VxOutlineAAOff != 1 && abs (mB) < 0.025 && fwB < 0.02) {   // only where the margin is small and smooth across the pixel quad: a real grazing entry, not a jumble of surfaces
                bool hitB = mB > 0;
                if (hitA != hitB || (fB > 0.002 && fB < 0.998) || aActed) {   // also where A blended: A's four taps give f in quarter steps, the smooth f replaces it
                    if (_VxOutlineAAOff > 1.5 && _VxOutlineAAOff < 2.5) env = half3 (40, 0, 40);
                    else if (_VxOutlineAAOff < 0.5) {
                        half3 nearC = hitA ? env0 : DecodeHDR (UNITY_SAMPLE_TEXCUBE_LOD (_LiveCube, dIn, 0), _LiveHDR);
                        half3 beyond = hitA ? envBeyond (i.wp, R) : env0;
                        env = lerp (beyond, nearC, fB);
                    }
                }
            }
            // No smudge blur of the reflection: a blurred live-cube mip carries a near bright object's colour far round it (ghost rims).
            // The glass's light wear (barely visible) acts on the highlights only.
            half pr = 1 - _Smooth; half rough = pr * pr; half surfaceReduction = 1.0 / (rough * rough + 1.0);
            half nv = saturate (dot (n, V)); half grazing = saturate (_Smooth + 0.04);
            return surfaceReduction * env * FresnelLerp (F0, grazing, nv);   // Standard BRDF1's indirect specular for this dielectric
        }
        ENDCG
        Pass {
            Tags { "LightMode" = "ForwardBase" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma target 3.0
            half4 frag (v2f i) : SV_Target {
                UNITY_LIGHT_ATTENUATION (atten, i, i.wp);
                if (_LivePar > 1.5) { float3 n = normalize (i.wn), V = normalize (UnityWorldSpaceViewDir (i.wp)); float3 R = reflect (-V, n); float4 l2 = liveDir (i.wp, R);   // debug view (_LivePar 2): red = the final direction's stored distance / 1 m
                    return half4 (saturate (liveD (l2.xyz)), l2.w / 4, 0, 1); }   // green = the path w / 4
                float2 wg = glassWearUV (i.op, normalize (i.on), i.uv2); return half4 (indirect (i, wg) + direct (i, normalize (_WorldSpaceLightPos0.xyz), atten, wg), 0.04);   // alpha: like Standard's premultiplied glass, keeps 1 - 0.04 of what lies behind
            }
            ENDCG
        }
        Pass {
            Tags { "LightMode" = "ForwardAdd" }
            Blend One One
            ZWrite Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd_fullshadows
            #pragma target 3.0
            half4 frag (v2f i) : SV_Target { UNITY_LIGHT_ATTENUATION (atten, i, i.wp); return half4 (direct (i, normalize (UnityWorldSpaceLightDir (i.wp)), atten, glassWearUV (i.op, normalize (i.on), i.uv2)), 0); }
            ENDCG
        }
    }
}
