// VectrexStereo - VectrexStereo/Distance: replacement shader that renders a distance cubemap for the screen glass reflection.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// Used by the mod's distance camera: each object is drawn as its distance (metres) from the live probe's position _VxProbeWS, giving a
// distance cubemap beside the live probe's colour cubemap. VectrexStereo/Glass marches the reflected ray to that distance, so near objects
// reflect at their true place and size (a convex R700 mirror minifies them: f = -350 mm), not as if they were at infinity.
// Handles opaque, cutout and transparent objects alike.
Shader "VectrexStereo/Distance" {
    Properties { _MainTex ("", 2D) = "white" {} _Cutoff ("", Float) = 0.5 _Color ("", Color) = (1, 1, 1, 1) }
    CGINCLUDE
    #include "UnityCG.cginc"
    float4 _VxProbeWS; sampler2D _MainTex; float4 _MainTex_ST; half _Cutoff; fixed4 _Color;
    struct v2f { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float2 uv : TEXCOORD1; };
    v2f vert (appdata_base v) { v2f o; o.pos = UnityObjectToClipPos (v.vertex); o.wp = mul (unity_ObjectToWorld, v.vertex).xyz; o.uv = TRANSFORM_TEX (v.texcoord, _MainTex); return o; }
    float4 frag (v2f i) : SV_Target { return float4 (length (i.wp - _VxProbeWS.xyz), 0, 0, 1); }
    float4 fragCut (v2f i) : SV_Target { clip (tex2D (_MainTex, i.uv).a * _Color.a - _Cutoff); return frag (i); }
    ENDCG
    SubShader { Tags { "RenderType" = "Opaque" } Pass { CGPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        ENDCG } }
    SubShader { Tags { "RenderType" = "TransparentCutout" } Pass { CGPROGRAM
        #pragma vertex vert
        #pragma fragment fragCut
        ENDCG } }
    SubShader { Tags { "RenderType" = "Transparent" } Pass { CGPROGRAM
        #pragma vertex vert
        #pragma fragment frag
        ENDCG } }
}
