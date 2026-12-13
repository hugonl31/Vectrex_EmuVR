// VectrexStereo - Vectrex/CasePlasticCtlWear: the controller's textured plastic case with wear and hand-rest polish.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// The controller's Vectrex/CasePlasticCtl, unchanged, plus the case's procedural wear: the mod's wear tile, sampled triplanar in
// object millimetres at two scales. Roughness += _WearK * (0.07 scratch + 0.010 grunge), albedo *= 1 + 0.02 * _WearK * scratch.
// The mod swaps it in on the material and sets _WearK (look.txt ctlwear); 0 = the original look. Compiled in a Linear colour-space project.
// Vectrex/CasePlasticCtl: Vectrex/CasePlastic plus a mask colour (_ColorB) and mask mode 3 (a cylinder
// along y), so the disc inside the joystick collar keeps its own look (no grit, its own colour and gloss).
// Vectrex/CasePlastic, the case plastic:
// - the 0.1-0.2 mm grain as a tileable detail (albedo +-5 % and a normal), triplanar in OBJECT space; the grain normal is laid onto
//   its own object axes and expressed in a tangent frame the vertex stage builds from the normal (the meshes have no UVs, so no
//   tangents; without this frame the grain normal vanished on faces looking along +-x); safe normalisation (no NaN from a zero normal);
// - vertex colour R = wear (roughness only goes DOWN to the worn value, the grain flattens to 25 %), G = cavity (12 mm AO);
// - a region mask (no mesh is split): inside it the material's second look (_RoughB, _DetailB, _NormalAmtB).
//   Mode 1: a box (object metres) and a facing test dot(n, _MaskN.xyz) > _MaskN.w; mode 2: a cylinder along z (centre _MaskC.xy,
//   radius _MaskC.z, the box then only bounds z) and the facing test.
Shader "Vectrex/CasePlasticCtlWear" {
  Properties {
    _VxWearMap ("v2w5 wear map (UV2; set per renderer by the mod)", 2D) = "gray" {}
    _VxWearMapOn ("v2w5 wear map on (the mod)", Float) = 0
    _Color ("Base colour (sRGB)", Color) = (0.157, 0.153, 0.153, 1)
    _Roughness ("Perceptual roughness", Range(0, 1)) = 0.55
    _GrainRough ("Grain roughness speckle", Range(0, 0.2)) = 0
    _WornRoughness ("Worn roughness (only lower)", Range(0, 1)) = 0.52
    _GrainKeep ("Grain kept where worn", Range(0, 1)) = 0.25
    _Detail ("Grain amount (0 = glossy zones)", Range(0, 1)) = 1
    _NormalAmt ("Grain normal amount", Range(0, 4)) = 1
    _CavityAlbedo ("Cavity darkening of the albedo", Range(0, 1)) = 0.6
    _CavityAO ("Cavity occlusion of ambient", Range(0, 1)) = 1
    _DetailAlbedoMap ("Grain albedo (x2, sRGB 128 = none)", 2D) = "grey" {}
    _DetailNormalMap ("Grain normal", 2D) = "bump" {}
    _TileM ("Grain tile (m)", Float) = 0.024
    _MaskMode ("Region mask: 0 none, 1 box + facing, 2 cylinder + facing", Float) = 0
    _MaskMin ("Mask box min (object m)", Vector) = (0, 0, 0, 0)
    _MaskMax ("Mask box max (object m)", Vector) = (0, 0, 0, 0)
    _MaskN ("Mask facing: dot(n, xyz) > w", Vector) = (0, 0, 1, -2)
    _MaskC ("Mask cylinder: centre xy, radius z (object m)", Vector) = (0, 0, 0, 0)
    _RoughB ("Inside the mask: roughness", Range(0, 1)) = 0.22
    _DetailB ("Inside the mask: grain amount", Range(0, 1)) = 0
    _NormalAmtB ("Inside the mask: grain normal", Range(0, 4)) = 0
    _ColorB ("Inside the mask: colour (sRGB)", Color) = (0.157, 0.153, 0.153, 1)
    _UseColorB ("Inside the mask: use _ColorB", Float) = 0
  }
  SubShader {
    Tags { "RenderType" = "Opaque" }
    LOD 300
    CGPROGRAM
    #pragma surface surf Standard fullforwardshadows vertex:vert
    #pragma target 3.5
    sampler2D _DetailAlbedoMap, _DetailNormalMap;
    sampler2D _VxWearTex; half _WearK; sampler2D _VxWearMap; half _VxWearMapOn;   // _VxWearMap: the part's own wear map over UV2 (R = 128 + signed roughness offset). _VxWearTex: the mod's wear tile; _WearK: wear strength, 0 = original look.
    float2 wearTap (float3 pmm, float3 w) {   // r: scratches 0..1, g: grunge -0.5..0.5; triplanar in object mm, two scales
      float2 px = pmm.zy, py = pmm.xz + 101.0, pz = pmm.xy + 211.0; const float c = 0.7986, s = 0.6018;
      float4 a = tex2D (_VxWearTex, px / 64.0) * w.x + tex2D (_VxWearTex, py / 64.0) * w.y + tex2D (_VxWearTex, pz / 64.0) * w.z;
      float4 b = tex2D (_VxWearTex, float2 (c * px.x - s * px.y, s * px.x + c * px.y) / 41.0 + 0.37) * w.x + tex2D (_VxWearTex, float2 (c * py.x - s * py.y, s * py.x + c * py.y) / 41.0 + 0.37) * w.y
               + tex2D (_VxWearTex, float2 (c * pz.x - s * pz.y, s * pz.x + c * pz.y) / 41.0 + 0.37) * w.z;
      return float2 (max (a.r, 0.8 * b.r), 0.5 * (a.g + b.g) - 0.5);
    }
    // Hand-rest polish: the case is slightly glossier where the hands naturally rest (the ABS case only, not the vinyl label). Soft ellipsoids in the
    // controller's object frame (the mod's globals _VxPolC: centre xyz m, w the zone's weight; _VxPolR: radii xyz m), their edge broken up by
    // the wear tile's grunge; inside, the roughness drops by up to _VxPolish x 0.15 and the
    // grain flattens by up to half. _VxPolish = look.txt ctlpolish (0 = none). This material only; the vinyl prints keep their own look.
    float4 _VxPolC[4], _VxPolR[4]; half _VxPolish;
    // Hand-rest strip: the ABS strip between the vinyl's front edge and the rounded front edge in front of the buttons and joystick, plus that edge,
    // as one zone: a capsule in the controller's (y, z) section around the segment _VxPolS1 (yA, zA) -> (yB, zB) (the section's chord, object m),
    // full strength within _VxPolS2.x of it, a smoothstep falloff over _VxPolS2.y; along x full from _VxPolS0.x to .y, a smoothstep falloff
    // over _VxPolS0.z at both ends; weight _VxPolS0.w (0 = no strip, the ellipsoid zones alone).
    // Its edge is only lightly broken by the grunge (_VxPolS2.z), so the falloff stays smooth.
    float4 _VxPolS0, _VxPolS1, _VxPolS2;
    half polishAt (float3 op, float3 w) {
      if (_VxPolish <= 0) return 0;
      half pol = 0;
      for (int k = 0; k < 4; k++) { float3 d = (op - _VxPolC[k].xyz) / max (_VxPolR[k].xyz, 1e-5); float q = saturate (1 - dot (d, d)); pol = max (pol, _VxPolC[k].w * q * q * (3 - 2 * q)); }
      half ps = 0;
      if (_VxPolS0.w > 0) {
        float2 a = _VxPolS1.xy, ab = _VxPolS1.zw - _VxPolS1.xy, ap = op.yz - a; float t = saturate (dot (ap, ab) / max (dot (ab, ab), 1e-10)); float dr = length (ap - t * ab);
        float fx = (1 - smoothstep (_VxPolS0.y, _VxPolS0.y + _VxPolS0.z, op.x)) * smoothstep (_VxPolS0.x - _VxPolS0.z, _VxPolS0.x, op.x);
        ps = _VxPolS0.w * fx * (1 - smoothstep (_VxPolS2.x, _VxPolS2.x + _VxPolS2.y, dr));
      }
      if (pol <= 0 && ps <= 0) return 0;
      float2 wt = wearTap (op * 1000.0, w);
      half pe = pol > 0 ? saturate (pol * (1 + 1.2 * wt.y)) : 0;
      return max (pe, saturate (ps * (1 + _VxPolS2.z * wt.y * (1 - ps))));
    }
    fixed4 _Color; half _Roughness, _GrainRough, _WornRoughness, _GrainKeep, _Detail, _NormalAmt, _CavityAlbedo, _CavityAO; float _TileM;
    float _MaskMode; float4 _MaskMin, _MaskMax, _MaskN, _MaskC; half _RoughB, _DetailB, _NormalAmtB; fixed4 _ColorB; half _UseColorB;
    struct Input { float3 op; float3 on; float4 color : COLOR; float2 uv2_VxWearMap; };
    float3 safeN(float3 v) { return v * rsqrt(max(dot(v, v), 1e-12)); }
    float3 frameT(float3 n) { return abs(n.y) < 0.99 ? safeN(cross(float3(0, 1, 0), n)) : safeN(cross(float3(1, 0, 0), n)); }
    void vert(inout appdata_full v, out Input o) {
      UNITY_INITIALIZE_OUTPUT(Input, o);
      float3 n = safeN(v.normal);
      v.tangent = float4(frameT(n), 1);   // (a real frame everywhere: the mesh has none)
      o.op = v.vertex.xyz; o.on = n;
    }
    void surf(Input IN, inout SurfaceOutputStandard o) {
      float3 n = safeN(IN.on); float3 t = frameT(n); float3 b = cross(n, t);
      // the region mask
      float inside = 0;
      if (_MaskMode > 0.5) {
        float3 p = IN.op; bool inBox;
        if (_MaskMode < 1.5) inBox = all(p >= _MaskMin.xyz) && all(p <= _MaskMax.xyz);
        else if (_MaskMode < 2.5) inBox = p.z >= _MaskMin.z && p.z <= _MaskMax.z && length(p.xy - _MaskC.xy) < _MaskC.z;
        else inBox = p.y >= _MaskMin.y && p.y <= _MaskMax.y && length(p.xz - _MaskC.xy) < _MaskC.z;   // (mode 3: a cylinder along y, centre x / z = _MaskC.xy)
        inside = (inBox && dot(n, _MaskN.xyz) > _MaskN.w) ? 1 : 0;
      }
      half rough = lerp(_Roughness, _RoughB, inside), detail = lerp(_Detail, _DetailB, inside), namt = lerp(_NormalAmt, _NormalAmtB, inside);
      float3 w = pow(abs(n), 4); w /= max(w.x + w.y + w.z, 1e-5);
      float2 ux = IN.op.zy / _TileM, uy = IN.op.xz / _TileM, uz = IN.op.xy / _TileM;
      half ga = tex2D(_DetailAlbedoMap, ux).r * w.x + tex2D(_DetailAlbedoMap, uy).r * w.y + tex2D(_DetailAlbedoMap, uz).r * w.z;
      half wear = IN.color.r, cav = IN.color.g;
      half amt = detail * (1 - (1 - _GrainKeep) * wear);
      half pk = polishAt (IN.op, w) * _VxPolish; amt *= 1 - 0.5 * saturate (pk);   // the hands flatten the grain
      // (x2 detail: the map is linear 0.214 = neutral (sRGB 128); unity_ColorSpaceDouble brings it to 1)
      half dg = lerp(1, ga * unity_ColorSpaceDouble.r, amt);
      o.Albedo = lerp(_Color.rgb, _ColorB.rgb, inside * _UseColorB) * dg * (1 - _CavityAlbedo * (1 - cav));
      // the grain slopes per projection onto their own object axes: x-projection (u = z, v = y), y (u = x, v = z), z (u = x, v = y)
      half2 dx = UnpackNormal(tex2D(_DetailNormalMap, ux)).xy, dy = UnpackNormal(tex2D(_DetailNormalMap, uy)).xy, dz = UnpackNormal(tex2D(_DetailNormalMap, uz)).xy;
      float3 pert = w.x * float3(0, dx.y, dx.x) + w.y * float3(dy.x, 0, dy.y) + w.z * float3(dz.x, dz.y, 0);
      pert -= n * dot(pert, n);
      float3 nObj = safeN(n + pert * amt * namt);
      o.Normal = safeN(float3(dot(nObj, t), dot(nObj, b), dot(nObj, n)));   // (into the frame vert() gave the mesh)
      half r = rough + _GrainRough * detail * (ga * unity_ColorSpaceDouble.r - 1) * 4;
      r = r + (min(r, _WornRoughness) - r) * wear;
      if (_VxWearMapOn > 0.5) r += _WearK * (tex2D (_VxWearMap, IN.uv2_VxWearMap).r * 255.0 - 128.0) * (2.9 / 4080.0);   /* Per-part wear map; the x2.9 scale makes it read about as strongly as EmuVR's Mega Drive wear under the same light. */
      else { float2 wt = wearTap (IN.op * 1000.0, w); r += _WearK * (0.07 * wt.x + 0.010 * wt.y); o.Albedo *= 1 + 0.02 * _WearK * wt.x; }   // otherwise the procedural wear tile
      r -= 0.15 * pk;   // and polish: 0.55 -> 0.40 at a zone's centre with ctlpolish 1
      o.Smoothness = 1 - saturate(max(r, 0.03));
      o.Metallic = 0;
      o.Occlusion = lerp(1, cav, _CavityAO);
    }
    ENDCG
  }
  FallBack "Standard"
}
