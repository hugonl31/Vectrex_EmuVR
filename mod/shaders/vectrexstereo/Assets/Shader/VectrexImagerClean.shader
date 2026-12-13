// VectrexStereo - the 3D Imager picture's glow and trails, cleaned before display (3D Imager games only).
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// The core's side-by-side picture carries a soft halo around every line it lights now (its phosphor glow: up to about 0.075 of the line's
// light at the line, falling off over about 36 px) and, behind moving lines, the afterglow: decaying copies of the lines and of their halos (the trail).
// The halo is told apart by where it can be: only near the lines lit now, and no brighter than the halo those lines make. So:
//   line cores   light near the brightest of its own colour nearby (the local peak, about 200 px wide) - 0.6 .. 0.8 of it and up: kept whole.
//                The peak is floored at 0.03 (display), so a dim line in a dim neighbourhood (a status line drawn at 34 / 255) is a core too.
//   halo         h = min(picture, the most halo the cores nearby can make): 0.15 x the core light, falling off as exp(-d / 18 px), up to 40 px
//                (pass 0: the core light at quarter size, pass 1 along x then y: that reach as a max) -> x "glow"
//   trail        the rest of the light that is not a core (old copies and their halos, wherever they are) -> x "trail", faded out below "knee"
//                (0..1 of the local peak: the older part of a trail is the fainter, so a higher knee leaves a shorter trail).
// Values arrive linear (EmuVR renders in linear space); brightness is compared in display values, per colour. With glow = 1, trail = 1, knee = 0
// the output is the picture unchanged. No sample crosses the middle of the picture, so the eyes do not mix.
// Pass 0: the core light, 4 x 4 max down. Pass 1: the halo's reach along _Dir (21 taps). Pass 2: the combine at full size.
// Pass 3: 4 x 4 max down-sample (three times: the local peak at 1/64 size). Pass 4: 3 x 3 max spread of that peak.
// Pass 5: the standing disc - the light of either eye half (the largest channel of the pixel and of its place in the other half) into
// eye _StillEye (0 left, 1 right) in colour _StillCol; the other eye black.
Shader "Hidden/VectrexStereo/ImagerClean" {
    Properties { _MainTex ("picture", 2D) = "black" {} _Base ("halo reach", 2D) = "black" {} _Peak ("local peak", 2D) = "black" {} }
    CGINCLUDE
    #include "UnityCG.cginc"
    sampler2D _MainTex; float4 _MainTex_TexelSize; sampler2D _Base; sampler2D _Peak;
    float4 _Dir; float _Glow, _Trail, _Knee; float _StillEye; float4 _StillCol;
    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
    v2f vert(appdata_img v) { v2f o; o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.texcoord; return o; }
    // keep a sample inside the eye half its centre pixel belongs to
    float2 inHalf(float2 uv, float2 c) { float h = step(0.5, c.x); return float2(clamp(uv.x, h * 0.5 + 0.001, h * 0.5 + 0.499), uv.y); }
    // a pixel's share of line core: its brightness against the local peak of its own colour, both as the screen shows them (EmuVR renders
    // in linear space: back to display values); per colour, so a dim green line beside a bright blue one is still a line
    float coreOf(float3 c, float3 pk, out float g) {
        float3 r3 = pow(max(c, 0.0), 0.4545) / max(pow(max(pk, 0.0), 0.4545), 0.03);
        g = max(r3.r, max(r3.g, r3.b)); return smoothstep(0.6, 0.8, g);
    }
    float4 fragCoreDown(v2f i) : SV_Target {   // the core light (picture x core share) of the 4 x 4 block, its largest
        float2 t = _MainTex_TexelSize.xy; float3 pk = tex2D(_Peak, i.uv).rgb; float3 m = 0; float g;
        for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) { float3 c = tex2D(_MainTex, inHalf(i.uv + t * float2(x - 1.5, y - 1.5), i.uv)).rgb; m = max(m, c * coreOf(c, pk, g)); }
        return float4(m, 1);
    }
    float4 fragReach(v2f i) : SV_Target {      // how far a halo reaches: the largest of the light within 10 texels, x exp(-d / 4.5) (quarter size: 18 px)
        float2 d = _Dir.xy * _MainTex_TexelSize.xy; float3 m = tex2D(_MainTex, i.uv).rgb;
        for (int k = 1; k <= 10; k++) { float f = exp(-k / 4.5); m = max(m, max(tex2D(_MainTex, inHalf(i.uv + d * k, i.uv)).rgb, tex2D(_MainTex, inHalf(i.uv - d * k, i.uv)).rgb) * f); }
        return float4(m, 1);
    }
    float4 fragMaxDown(v2f i) : SV_Target {   // 16 texel centres of the 4 x 4 block
        float2 t = _MainTex_TexelSize.xy; float4 m = 0;
        for (int y = 0; y < 4; y++) for (int x = 0; x < 4; x++) m = max(m, tex2D(_MainTex, inHalf(i.uv + t * float2(x - 1.5, y - 1.5), i.uv)));
        return m;
    }
    float4 fragMaxSpread(v2f i) : SV_Target {
        float2 t = _MainTex_TexelSize.xy; float4 m = 0;
        for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++) m = max(m, tex2D(_MainTex, inHalf(i.uv + t * float2(x, y), i.uv)));
        return m;
    }
    float4 fragStill(v2f i) : SV_Target {
        float4 c = tex2D(_MainTex, i.uv); float3 o = tex2D(_MainTex, float2(i.uv.x < 0.5 ? i.uv.x + 0.5 : i.uv.x - 0.5, i.uv.y)).rgb;
        float v = max(max(c.r, max(c.g, c.b)), max(o.r, max(o.g, o.b)));
        float lit = (i.uv.x < 0.5 ? 0.0 : 1.0) == _StillEye ? 1.0 : 0.0;
        return float4(v * _StillCol.rgb * lit, c.a);
    }
    float4 fragCombine(v2f i) : SV_Target {
        float4 c = tex2D(_MainTex, i.uv); float g; float core = coreOf(c.rgb, tex2D(_Peak, i.uv).rgb, g);   // line cores: kept whole
        float3 halo = min(c.rgb, 0.15 * tex2D(_Base, i.uv).rgb), rest = c.rgb - halo;   // the halo the lines lit now can make; the rest is lines and trail
        float trail = _Trail * smoothstep(_Knee * 0.5, max(_Knee, 0.0001), g);         // the trail: x trail, faded out below the knee
        return float4(rest * lerp(trail, 1.0, core) + halo * lerp(_Glow, 1.0, core), c.a);
    }
    ENDCG
    SubShader {
        Cull Off ZWrite Off ZTest Always
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragCoreDown
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragReach
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragCombine
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragMaxDown
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragMaxSpread
               ENDCG }
        Pass { CGPROGRAM
               #pragma vertex vert
               #pragma fragment fragStill
               ENDCG }
    }
}
