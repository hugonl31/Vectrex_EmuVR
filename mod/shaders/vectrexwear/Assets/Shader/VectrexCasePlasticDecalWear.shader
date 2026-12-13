// VectrexStereo - Vectrex/CasePlasticDecalWear: the console's rear CAUTION label drawn as glossy injection-moulded ABS, with wear.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// The CAUTION panel gets the same glossy-ABS look and wear as the control panel and every other glossy plastic part.
// It uses Vectrex/CasePlasticWear's ABS path exactly: the blur _AbsRough, F0 _AbsF0, the base black _AbsBase, the moulding
// waviness _AbsWave / _AbsL1 / _AbsL2 / _AbsMix in object mm (triplanar), and the wear: roughness + _VxWearGlossy (look.txt casewearglossy)
// x the wear-map level, at the same 1.65 / 4080 scale. It keeps the label's own relief letters (its normal map, UV0). The mod sets the
// _Abs* values from look.txt on every Vectrex/CasePlastic* material, this one included, so the panel and CAUTION label always match;
// _VxWearGain is a fixed per-path factor (VectrexWear.CautionPath).
Shader "Vectrex/CasePlasticDecalWear" {
  Properties {
    _Color ("Colour (alpha)", Color) = (1, 1, 1, 1)
    _MainTex ("Albedo (alpha)", 2D) = "white" {}
    _BumpMap ("The relief letters (normal map)", 2D) = "bump" {}
    _BumpScale ("Normal scale", Float) = 1
    _VxWearMap ("v2w5 wear map (UV2; set per renderer by the mod)", 2D) = "gray" {}
    _VxWearMapOn ("v2w5 wear map on (the mod)", Float) = 0
    _VxWearGain ("the path factor (the mod)", Float) = 1
    _AbsRough ("glossy ABS: perceptual roughness (the blur)", Range(0, 1)) = 0.06
    _AbsWave ("glossy ABS: waviness, RMS tilt (deg)", Range(0, 3)) = 0.3
    _AbsL1 ("glossy ABS: the long wavelength (mm)", Float) = 60
    _AbsL2 ("glossy ABS: the second wavelength (mm)", Float) = 20
    _AbsMix ("glossy ABS: the second's weight", Range(0, 1)) = 0.5
    _AbsF0 ("glossy ABS: F0 (grey)", Range(0, 0.2)) = 0.045
    _AbsBase ("glossy ABS: the base black (sRGB grey)", Range(0, 1)) = 0.15
  }
  SubShader {
    // Drawn opaque, in EmuVR's deferred path like the panel's own case shader, so it receives the console's shadows. As a
    // transparent (alpha:fade) surface shader it received none and read light grey instead of black.
    // Its texture is opaque everywhere (alpha 255, white; the letters are relief),
    // so fade blending never showed anything through and drawing it opaque changes only the lighting. Offset: the decal lies just above the recess floor and wins the depth test.
    Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
    LOD 300
    Offset -1, -1
    CGPROGRAM
    #pragma surface surf StandardSpecular vertex:vert
    #pragma target 3.5
    sampler2D _MainTex, _BumpMap, _VxWearMap; fixed4 _Color; half _BumpScale, _VxWearMapOn, _VxWearGain; float _VxWearGlossy;
    half _AbsRough, _AbsF0, _AbsBase; float _AbsWave, _AbsL1, _AbsL2, _AbsMix;
    float2 hash22(float2 p) {
      float3 q = frac(float3(p.x * 0.1031, p.y * 0.1030, p.x * 0.0973)); q += dot(q, q.yzx + 33.33);
      float2 h = frac((q.xx + q.yz) * q.zy); float a = h.x * 6.2831853; return float2(cos(a), sin(a));
    }
    float perlin(float2 p) {
      float2 i = floor(p), f = p - i; float2 u = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
      float a = dot(hash22(i), f), b = dot(hash22(i + float2(1, 0)), f - float2(1, 0)), c = dot(hash22(i + float2(0, 1)), f - float2(0, 1)), d = dot(hash22(i + float2(1, 1)), f - float2(1, 1));
      return a + (b - a) * u.x + (c - a) * u.y + (a - b - c + d) * u.x * u.y;
    }
    float2 absSlope(float2 pm) {   // Vectrex/CasePlasticWear's, unchanged
      float2 g = 0; const float e = 0.002;
      float2 q1 = pm / max(_AbsL1, 1), q2 = pm / max(_AbsL2, 1) + 57.0;
      g += float2(perlin(q1 + float2(e, 0)) - perlin(q1 - float2(e, 0)), perlin(q1 + float2(0, e)) - perlin(q1 - float2(0, e))) / (2 * e);
      g += _AbsMix * float2(perlin(q2 + float2(e, 0)) - perlin(q2 - float2(e, 0)), perlin(q2 + float2(0, e)) - perlin(q2 - float2(0, e))) / (2 * e);
      return g * (tan(radians(_AbsWave)) / (0.883 * sqrt(1.0 + _AbsMix * _AbsMix)));
    }
    struct Input { float2 uv_MainTex; float2 uv2_VxWearMap; float3 op; float3 on; float3 ot; float3 ob; };
    float3 safeN(float3 v) { return v * rsqrt(max(dot(v, v), 1e-12)); }
    void vert(inout appdata_full v, out Input o) {
      UNITY_INITIALIZE_OUTPUT(Input, o);
      o.op = v.vertex.xyz; o.on = safeN(v.normal); o.ot = safeN(v.tangent.xyz); o.ob = cross(o.on, o.ot) * v.tangent.w;   // the label's own tangent frame; its normal map is in it
    }
    void surf(Input IN, inout SurfaceOutputStandardSpecular o) {
      fixed4 c = tex2D(_MainTex, IN.uv_MainTex);   // White: the label's colour was its _Color grey, which the panel's base black replaces; only _Color's alpha is kept.
      float3 nT = UnpackScaleNormal(tex2D(_BumpMap, IN.uv_MainTex), _BumpScale);   // the relief letters, tangent space
      // Moulding waviness: the panel's tilt in object mm with the grain's triplanar weights, expressed in this tangent frame and added to the letters' normal.
      float3 n = safeN(IN.on); float3 w = pow(abs(n), 4); w /= max(w.x + w.y + w.z, 1e-5); float3 pmm = IN.op * 1000.0;
      float2 ax = absSlope(pmm.zy), ay = absSlope(pmm.xz + 101.0), az = absSlope(pmm.xy + 211.0);
      float3 tilt = w.x * float3(0, ax.y, ax.x) + w.y * float3(ay.x, 0, ay.y) + w.z * float3(az.x, az.y, 0); tilt -= n * dot(tilt, n);
      float3 tT = float3(dot(tilt, safeN(IN.ot)), dot(tilt, safeN(IN.ob)), 0);
      o.Normal = safeN(nT - tT);
      float mw = (tex2D(_VxWearMap, IN.uv2_VxWearMap).r * 255.0 - 128.0) * (1.65 / 4080.0);   // the part's own wear map, at the panel's scale
      o.Smoothness = 1 - saturate(max(_AbsRough + _VxWearGlossy * _VxWearGain * (_VxWearMapOn > 0.5 ? mw : 0), 0.02));
      o.Albedo = GammaToLinearSpace(_AbsBase.xxx) * c.rgb;   // the panel's base black; the label's albedo texture is white (its letters are relief)
      o.Specular = (half3) _AbsF0.xxx;
      o.Alpha = c.a * _Color.a;
    }
    ENDCG
  }
  FallBack "Standard"
}
