// VectrexStereo - reflection occlusion for the case surfaces: keeps the sky / room reflection out of directions the console itself blocks.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// Without it almost every surface reflects the sun even when the sun is behind the console: EmuVR's room reflection probe has no
// occlusion, and EmuVR's Window Light spot leaks 40 % through blockers (its shadow strength is 0.6).
// 1. The probe term: a per-direction visibility of the exact CAD model, stored as real spherical harmonics of order 3 (16 coefficients,
//    Sloan's convention, l-major, m = -l..l) fitted to the mirror visibility, in the mesh's object space. Its source is chosen per
//    renderer by _VxSHMode (set through the mod's property block):
//      1 = four RGBAHalf textures (_VxSH0.._VxSH3) in the mesh's wear-map chart UV (the case meshes: UV2; the frame walls: TEXCOORD2).
//          A triangle without a chart (UV2 exactly (0, 0) at all 3 vertices, e.g. the shell's upper bezel strip and parts of the raisers,
//          panel, slot, back and bay) uses the voxel boxes below if the mesh has them, else its per-vertex coefficients,
//      2 = four float4 vertex streams (TEXCOORD3..6: case_black, tube_surround, the plugs),
//      3 = the four textures over the object x / y grid (_VxSHGridST: origin xy, size xy - the front panel words and the volume arc).
//    vis = saturate(sum_l k_l sum_m c_lm Y_lm(R_obj)), R = reflect(-V, N) taken to object space; k_l = _VxSHK (1 = the mirror, the fit target).
//    It multiplies the probe / environment specular only:
//    - deferred: the G-buffer's occlusion (RT0.a) is read by Unity's deferred reflections pass alone - the ambient diffuse was already lit in the
//      G-buffer pass with the cavity AO (o.Occlusion) - so RT0.a = cavity AO x vis: the probe gets both, the diffuse keeps its cavity AO only;
//    - forward: gi.indirect.specular x vis.
// 2. The spot: our pixels carry a flag in the normal buffer's 2-bit alpha (RT2.a = 2/3; Unity writes 1) when _VxSpotSpec is on; the mod's
//    deferred light shader (VxDeferredShading.shader) gives a flagged pixel each light's shadow at full strength on the SPECULAR term only.
// With no bake on a renderer (_VxROOn 0) or look.txt reflocc 0, vis = 1 and RT0.a = o.Occlusion: Unity's StandardSpecular exactly.
#ifndef VX_REFLOCC_INCLUDED
#define VX_REFLOCC_INCLUDED
#include "UnityPBSLighting.cginc"
half _VxROOn, _VxSHMode; sampler2D _VxSH0, _VxSH1, _VxSH2, _VxSH3; float4 _VxSHGridST, _VxSHK;   // per renderer, from the mod's property block
half _VxSHVolOn, _VxBoxCount; sampler3D _VxSHV0, _VxSHV1, _VxSHV2, _VxSHV3; float4 _VxBoxA, _VxBoxO[12], _VxBoxN[12];   // voxel boxes for a mesh's uncharted triangles,
//   one 3D atlas per mesh: box k = origin xyz + voxel size (_VxBoxO), nx ny nz + its z offset in the atlas (_VxBoxN); _VxBoxA = the atlas size; voxel centres at origin + i voxel
half _VxRefOcc, _VxSpotSpec; float4 _VxSHMap;   // globals from look.txt reflocc / spotspec and reflt0 / reflt1: vis = saturate((f - t0) / (t1 - t0)), _VxSHMap = (t0, 1 / (t1 - t0))
struct SurfaceOutputVx { fixed3 Albedo; fixed3 Specular; float3 Normal; half3 Emission; half Smoothness; half Occlusion; fixed Alpha; float4 S0; float4 S1; float4 S2; float4 S3; };
struct VxSH { float4 s0, s1, s2, s3; };
// The 16 coefficients at this point: from the textures at uv (mode 1) or at the object x / y grid (mode 3), else the interpolated vertex streams (mode 2).
VxSH VxSHData (float2 uv, float3 op, float4 v0, float4 v1, float4 v2, float4 v3) {
    VxSH o; float2 t = _VxSHMode > 2.5 ? (op.xy - _VxSHGridST.xy) / max (abs (_VxSHGridST.zw), 1e-6) : uv;
    float4 a = tex2D (_VxSH0, t), b = tex2D (_VxSH1, t), c = tex2D (_VxSH2, t), d = tex2D (_VxSH3, t);
    bool unch = _VxSHMode > 0.5 && _VxSHMode < 1.5 && uv.x == 0 && uv.y == 0;   // mode 1 on an uncharted triangle: the 3D grid if the mesh has one, else its vertex streams
    bool tx = (_VxSHMode > 0.5 && _VxSHMode < 1.5 && !unch) || _VxSHMode > 2.5;
    bool vol = false; float3 q = 0;
    if (unch && _VxSHVolOn > 0.5) {   // the first box whose voxel-centre range holds the point; trilinear taps stay inside that box
        [loop] for (int k = 0; k < 12; k++) { if (k >= (int) _VxBoxCount || vol) break; float4 bo = _VxBoxO[k], bn = _VxBoxN[k]; float3 g = (op - bo.xyz) / bo.w;
            if (all (g >= -1e-3) && all (g <= bn.xyz - 1 + 1e-3)) { vol = true; q = float3 ((g.x + 0.5) / _VxBoxA.x, (g.y + 0.5) / _VxBoxA.y, (g.z + 0.5 + bn.w) / _VxBoxA.z); } } }
    float4 e0 = tex3Dlod (_VxSHV0, float4 (q, 0)), e1 = tex3Dlod (_VxSHV1, float4 (q, 0)), e2 = tex3Dlod (_VxSHV2, float4 (q, 0)), e3 = tex3Dlod (_VxSHV3, float4 (q, 0));
    o.s0 = tx ? a : vol ? e0 : v0; o.s1 = tx ? b : vol ? e1 : v1; o.s2 = tx ? c : vol ? e2 : v2; o.s3 = tx ? d : vol ? e3 : v3; return o;
}
half VxSHVis (float4 s0, float4 s1, float4 s2, float4 s3, float3 nW, float3 vW) {
    if (_VxRefOcc < 0.5 || _VxROOn < 0.5 || _VxSHMode < 0.5) return 1;
    float3 R = reflect (-vW, normalize (nW)); float3 r = normalize (mul ((float3x3) unity_WorldToObject, R));   // a direction: world -> object by the inverse matrix
    float x = r.x, y = r.y, z = r.z, x2 = x * x, y2 = y * y, z2 = z * z;
    float f0 = s0.x * 0.282095;
    float f1 = 0.488603 * (s0.y * y + s0.z * z + s0.w * x);
    float f2 = s1.x * 1.092548 * x * y + s1.y * 1.092548 * y * z + s1.z * 0.315392 * (3 * z2 - 1) + s1.w * 1.092548 * x * z + s2.x * 0.546274 * (x2 - y2);
    float f3 = s2.y * 0.590044 * y * (3 * x2 - y2) + s2.z * 2.890611 * x * y * z + s2.w * 0.457046 * y * (5 * z2 - 1) + s3.x * 0.373176 * z * (5 * z2 - 3)
             + s3.y * 0.457046 * x * (5 * z2 - 1) + s3.z * 1.445306 * z * (x2 - y2) + s3.w * 0.590044 * x * (x2 - 3 * y2);
    return saturate ((_VxSHK.x * f0 + _VxSHK.y * f1 + _VxSHK.z * f2 + _VxSHK.w * f3 - _VxSHMap.x) * _VxSHMap.y);   // remap around the fit's 0.5 crossing; _VxSHMap (0, 1) = saturate(f)
}
inline SurfaceOutputStandardSpecular VxStd (SurfaceOutputVx s) {
    SurfaceOutputStandardSpecular o; o.Albedo = s.Albedo; o.Specular = s.Specular; o.Normal = s.Normal; o.Emission = s.Emission; o.Smoothness = s.Smoothness; o.Occlusion = s.Occlusion; o.Alpha = s.Alpha; return o;
}
inline void VxSetSH (inout SurfaceOutputVx o, VxSH d) { o.S0 = d.s0; o.S1 = d.s1; o.S2 = d.s2; o.S3 = d.s3; }
inline half4 LightingVxSpec (SurfaceOutputVx s, float3 viewDir, UnityGI gi) { return LightingStandardSpecular (VxStd (s), viewDir, gi); }
inline half4 LightingVxSpec_Deferred (SurfaceOutputVx s, float3 viewDir, UnityGI gi, out half4 outGBuffer0, out half4 outGBuffer1, out half4 outGBuffer2) {
    half4 c = LightingStandardSpecular_Deferred (VxStd (s), viewDir, gi, outGBuffer0, outGBuffer1, outGBuffer2);
    outGBuffer0.a *= VxSHVis (s.S0, s.S1, s.S2, s.S3, s.Normal, viewDir);
    if (_VxSpotSpec > 0.5) outGBuffer2.a = 2.0 / 3.0;
    return c;
}
inline void LightingVxSpec_GI (SurfaceOutputVx s, UnityGIInput data, inout UnityGI gi) {
    SurfaceOutputStandardSpecular o = VxStd (s); LightingStandardSpecular_GI (o, data, gi);
    gi.indirect.specular *= VxSHVis (s.S0, s.S1, s.S2, s.S3, s.Normal, data.worldViewDir);
}
#endif
