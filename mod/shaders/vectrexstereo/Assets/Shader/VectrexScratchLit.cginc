// VectrexStereo - scratch glint on the overlay sheet for one of the room's lights (Vectrex_EMU's SCR_SHADE, lit by real lamps).
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// The overlay's scratches respond to any light that falls on the sheet, wherever it lies or is held. The scratch maps
// (_SA _SB _SC, made by VectrexStereo/ScratchGen) hold each texel's scratches by their angle harmonics.
// A scratch is a little groove: it throws a lamp's light back to the eye only where the eye is near that lamp's reflection
// in the sheet, and there the grooves lying across the half-way direction (between the lamp and the eye) shine. Around the
// lamp's reflection they light up in every direction (the star you see round a lamp on scratched plastic); away from it the
// sheet stays smooth. A lamp behind the sheet works the same way with the light coming through.
#ifndef VECTREX_SCRATCH_LIT
#define VECTREX_SCRATCH_LIT
sampler2D _SA, _SB, _SC;
float _ScrOn, _Ref, _Glint, _Scrk, _A2, _A4, _Gk, _ScrLamp, _ScrCone;
float4 _PU, _PV, _PN;
struct ScrS { float4 a, b, c; };
ScrS ScrSample (float2 uv) {
    ScrS s; s.a = tex2D (_SA, uv) * _ScrOn; s.b = tex2D (_SB, uv) * _ScrOn; s.c = tex2D (_SC, uv) * _ScrOn; return s;
}
// L: towards the light (world), lc: its colour here (attenuation, shadow), v: towards the eye, trans: what the sheet lets
// through here (a lamp behind the sheet is tinted by it; one on the eye's side gives a white glint off the surface).
float3 ScrLight (ScrS s, float3 L, float3 lc, float3 v, float3 trans) {
    if (_ScrOn < 0.5 || _ScrLamp <= 0) return 0;
    float3 n = normalize (_PN.xyz); if (dot (v, n) < 0) n = -n;            // (the eye's side)
    float ln = dot (L, n), same = step (0.0, ln);
    float3 Lm = L - 2.0 * min (ln, 0.0) * n;                                // (a lamp behind: as if mirrored to the eye's side)
    float3 H = normalize (Lm + v);
    float th = acos (saturate (dot (H, n)));                                 // (how far from the lamp's reflection)
    float w = saturate (1.0 - th / _ScrCone); w *= w;
    if (w <= 0) return 0;
    float3 hp = H - n * dot (H, n); float len = length (hp);
    float c2 = 1, s2 = 0, c4 = 1, s4 = 0;
    if (len > 1e-4) {
        float x = dot (hp, _PU.xyz) / len, y = dot (hp, _PV.xyz) / len;
        c2 = x * x - y * y; s2 = 2 * x * y; c4 = c2 * c2 - s2 * s2; s4 = 2 * s2 * c2;
        float iso = saturate (1.0 - len * 8.0);                              // (right at the reflection: no one direction)
        c2 *= 1 - iso; s2 *= 1 - iso; c4 *= 1 - iso; s4 *= 1 - iso;
    }
    float D = max (s.a.x, 0.0);
    float m = D > 0.0 ? (1.0 - exp (-1.5 * D / _Ref)) / (1.0 - exp (-1.5)) : 0.0;
    float dd = clamp (s.b.y * 0.6, 0.0, 1.4);
    float Gf = D - _A2 * (s.a.y * c2 + s.a.z * s2) + _A4 * (s.a.w * c4 + s.b.x * s4);
    float Gs = s.b.y - _A2 * (s.b.z * c2 + s.b.w * s2) + _A4 * (s.c.x * c4 + s.c.y * s4);
    float df = D > 0.0 ? clamp (Gf / max (D, 1e-7), 0.0, 4.0) : 0.0;
    float ds = s.b.y > 0.0 ? clamp (Gs / max (s.b.y, 1e-7), 0.0, 4.0) : 0.0;
    float3 tint = lerp (trans, float3 (1, 1, 1), same);
    float k = w * abs (ln) * _ScrLamp;
    return (m * df * df + 2.0 * dd * ds * ds) * _Gk * _Glint * k * lc * tint;
}
#endif
