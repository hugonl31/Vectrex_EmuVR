// VectrexStereo - the case's shadow on the phosphor, computed exactly for the console's own bezel opening.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// A light reaches a phosphor point only through the bezel tunnel in front of the tube. Its binding outlines (window frame, mm) are
// the ledge (z 10.3: half 78.15 x 100.58, corner radius 5.5) and the front opening (z 57.4: half 107.2 x 111.44, corner radius 10.5).
// Every section between them is convex, so a ray inside both outlines is inside the tunnel, and this two-plane test agrees closely with
// a ray-cast against every case mesh. Unity's shadow maps lose this shadow: the point light's near plane (0.2 m) drops a case closer
// than that, and a light metres away resolves a 10..20 mm deep recess only coarsely (bias, resolution). Used only for lights that
// cast shadows (in Unity a light without shadows passes through every object, the case included).
// The result multiplies Unity's own shadow (it is never used alone) and gets the soft edge of Unity's soft shadows: for directional
// lights _AptSoftDir mm (matching the sun's shadow cascades, about 8 mm); for point / spot lights the distance to the light times
// _AptSoftAng (their shadow-map texels grow with distance), at least _AptSoft mm.
#ifndef VECTREX_APERTURE_INCLUDED
#define VECTREX_APERTURE_INCLUDED
float _Apt;   // 1 = on (set per console via the property block, with the frame _GO .. _GN), 0 = off
float4 _AptL, _AptF;   // the ledge and the front outline: half width, half height, corner radius, frame z (mm)
float _AptSoft, _AptSoftDir, _AptSoftAng;   // the outline's soft edge: minimum mm, directional mm, point / spot factor times distance
float4 _GO, _GX, _GY, _GN;
#if defined (SHADOWS_SCREEN) || defined (SHADOWS_DEPTH) || defined (SHADOWS_CUBE)
    #define VECTREX_APT_LIGHT 1
#endif
float aptRect (float2 q, float4 R) { float2 e = abs (q) - (R.xy - R.z); return length (max (e, 0.0)) + min (max (e.x, e.y), 0.0) - R.z; }
float aptOne (float3 p, float3 d, float4 R, float soft) {
    if (d.z <= 1e-4) return 0.0;
    float2 q = p.xy + d.xy * ((R.w - p.z) / d.z); return 1.0 - smoothstep (-soft, soft, aptRect (q, R));
}
float aptSoftFor (float3 wp) {
#if defined (POINT) || defined (SPOT) || defined (POINT_COOKIE)
    return max (_AptSoft, length (_WorldSpaceLightPos0.xyz - wp) * 1000.0 * _AptSoftAng);
#else
    return max (_AptSoft, _AptSoftDir);
#endif
}
// The share of the light (toLight: unit world direction to it) that reaches the world point wp through the bezel: 1 = all, 0 = none.
float aptVis (float3 wp, float3 toLight) {
    if (_Apt < 0.5) return 1.0;
    float3 dp = wp - _GO.xyz; float3 p = float3 (dot (dp, _GX.xyz), dot (dp, _GY.xyz), dot (dp, _GN.xyz)) * 1000.0;
    float3 d = float3 (dot (toLight, _GX.xyz), dot (toLight, _GY.xyz), dot (toLight, _GN.xyz));
    float soft = aptSoftFor (wp); return aptOne (p, d, _AptL, soft) * aptOne (p, d, _AptF, soft);
}
#endif
