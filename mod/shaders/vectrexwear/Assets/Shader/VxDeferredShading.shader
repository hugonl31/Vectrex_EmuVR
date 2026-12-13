// VectrexStereo - Hidden/VxDeferredShading: deferred light shader that gives the mod's pixels full-strength specular shadows.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
// Modified copy of Unity 2018.4's built-in deferred light shader, Hidden/Internal-DeferredShading.
// Based on Unity built-in shader source, (c) Unity Technologies, MIT licence.
// Why: EmuVR's Window Light spot has shadow strength 0.6, so 40 % of its light, specular included, passes through any blocker.
// On the mod's objects the light's shadow is applied at full strength to the specular term only; the diffuse keeps the light's
// own shadow strength. Same passes, includes, keywords and math as Unity's shader. The mod sets it
// through GraphicsSettings (look.txt spotspec 1; 0 = Unity's own shader). One change: a pixel whose normal buffer alpha is 2/3 (the mod's flag,
// VxReflOcc.cginc; Unity's shaders write 1) is lit as the sum of its diffuse with the light's shadow as is and its specular with the same shadow at
// full strength - the realtime shadow r = lerp(1 - strength, 1, s) taken back to s. Every other pixel: Unity's own CalculateLight exactly.
Shader "Hidden/VxDeferredShading" {
Properties {
    _LightTexture0 ("", any) = "" {}
    _LightTextureB0 ("", 2D) = "" {}
    _ShadowMapTexture ("", any) = "" {}
    _SrcBlend ("", Float) = 1
    _DstBlend ("", Float) = 1
}
SubShader {

// Pass 1: Lighting pass
//  LDR case - Lighting encoded into a subtractive ARGB8 buffer
//  HDR case - Lighting additively blended into floating point buffer
Pass {
    ZWrite Off
    Blend [_SrcBlend] [_DstBlend]

CGPROGRAM
#pragma target 3.0
#pragma vertex vert_deferred
#pragma fragment frag
#pragma multi_compile_lightpass
#pragma multi_compile ___ UNITY_HDR_ON

#pragma exclude_renderers nomrt

#include "UnityCG.cginc"
#include "UnityDeferredLibrary.cginc"
#include "UnityPBSLighting.cginc"
#include "UnityStandardUtils.cginc"
#include "UnityGBuffer.cginc"
#include "UnityStandardBRDF.cginc"

sampler2D _CameraGBufferTexture0;
sampler2D _CameraGBufferTexture1;
sampler2D _CameraGBufferTexture2;

// UnityDeferredLibrary's UnityDeferredCalculateLightParams line for line, plus the shadow's two parts: atten = attenNS x shadow, as Unity multiplies them;
// shadowFull = the same with the realtime shadow at full strength.
void VxCalculateLightParams (unity_v2f_deferred i, out float3 outWorldPos, out float2 outUV, out half3 outLightDir, out float outAtten, out float outAttenNS, out float outShadow, out float outShadowFull)
{
    i.ray = i.ray * (_ProjectionParams.z / i.ray.z);
    float2 uv = i.uv.xy / i.uv.w;

    float depth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
    depth = Linear01Depth (depth);
    float4 vpos = float4(i.ray * depth,1);
    float3 wpos = mul (unity_CameraToWorld, vpos).xyz;

    float fadeDist = UnityComputeShadowFadeDistance(wpos, vpos.z);
    float3 shVec = wpos;

    #if defined (SPOT)
        float3 tolight = _LightPos.xyz - wpos;
        half3 lightDir = normalize (tolight);
        float4 uvCookie = mul (unity_WorldToLight, float4(wpos,1));
        float atten = tex2Dbias (_LightTexture0, float4(uvCookie.xy / uvCookie.w, 0, -8)).w;
        atten *= uvCookie.w < 0;
        float att = dot(tolight, tolight) * _LightPos.w;
        atten *= tex2D (_LightTextureB0, att.rr).r;
        float attenNS = atten;
    #elif defined (DIRECTIONAL) || defined (DIRECTIONAL_COOKIE)
        half3 lightDir = -_LightDir.xyz;
        float atten = 1.0;
        float attenNS = atten;
    #elif defined (POINT) || defined (POINT_COOKIE)
        float3 tolight = wpos - _LightPos.xyz;
        half3 lightDir = -normalize (tolight);
        float att = dot(tolight, tolight) * _LightPos.w;
        float atten = tex2D (_LightTextureB0, att.rr).r;
        float attenNS = atten;
        shVec = tolight;
    #else
        half3 lightDir = 0;
        float atten = 0;
        float attenNS = 0;
    #endif

    half fade = UnityComputeShadowFade(fadeDist);
    half mask = UnityDeferredSampleShadowMask(uv);
    half rt = UnityDeferredSampleRealtimeShadow(fade, shVec, uv);
    half shadow = UnityMixRealtimeAndBakedShadows(rt, mask, fade);
    half rs = _LightShadowData.r;
    half rtFull = rs < 0.999 ? saturate ((rt - rs) / (1 - rs)) : rt;
    #if !defined (SHADOWS_SCREEN) && !defined (SHADOWS_DEPTH) && !defined (SHADOWS_CUBE)
        rtFull = rt;
    #endif
    half shadowFull = UnityMixRealtimeAndBakedShadows(rtFull, mask, fade);

    #if defined (SPOT) || defined (DIRECTIONAL) || defined (DIRECTIONAL_COOKIE) || defined (POINT) || defined (POINT_COOKIE)
        atten *= shadow;
    #endif
    #if defined (DIRECTIONAL_COOKIE)
        float ck = tex2Dbias (_LightTexture0, float4(mul(unity_WorldToLight, half4(wpos,1)).xy, 0, -8)).w;
        atten *= ck; attenNS *= ck;
    #endif
    #if defined (POINT_COOKIE)
        float ck = texCUBEbias(_LightTexture0, float4(mul(unity_WorldToLight, half4(wpos,1)).xyz, -8)).w;
        atten *= ck; attenNS *= ck;
    #endif

    outWorldPos = wpos;
    outUV = uv;
    outLightDir = lightDir;
    outAtten = atten;
    outAttenNS = attenNS;
    outShadow = shadow;
    outShadowFull = shadowFull;
}

half4 CalculateLight (unity_v2f_deferred i)
{
    float3 wpos;
    float2 uv;
    float atten, attenNS, shadow, shadowFull;
    UnityLight light;
    UNITY_INITIALIZE_OUTPUT(UnityLight, light);
    VxCalculateLightParams (i, wpos, uv, light.dir, atten, attenNS, shadow, shadowFull);

    light.color = _LightColor.rgb * atten;

    // unpack Gbuffer
    half4 gbuffer0 = tex2D (_CameraGBufferTexture0, uv);
    half4 gbuffer1 = tex2D (_CameraGBufferTexture1, uv);
    half4 gbuffer2 = tex2D (_CameraGBufferTexture2, uv);
    UnityStandardData data = UnityStandardDataFromGbuffer(gbuffer0, gbuffer1, gbuffer2);

    float3 eyeVec = normalize(wpos-_WorldSpaceCameraPos);
    half oneMinusReflectivity = 1 - SpecularStrength(data.specularColor.rgb);

    UnityIndirect ind;
    UNITY_INITIALIZE_OUTPUT(UnityIndirect, ind);
    ind.diffuse = 0;
    ind.specular = 0;

    half4 res;
    UNITY_BRANCH
    if (abs (gbuffer2.a - 2.0 / 3.0) < 0.17 && shadowFull < shadow)   // The mod's pixel, in a shadow weaker than full: the specular gets it at full strength.
    {
        UnityLight ls = light; ls.color = _LightColor.rgb * (attenNS * shadowFull);
        res = UNITY_BRDF_PBS (data.diffuseColor, half3 (0, 0, 0), oneMinusReflectivity, data.smoothness, data.normalWorld, -eyeVec, light, ind)
            + UNITY_BRDF_PBS (half3 (0, 0, 0), data.specularColor, oneMinusReflectivity, data.smoothness, data.normalWorld, -eyeVec, ls, ind);
    }
    else
        res = UNITY_BRDF_PBS (data.diffuseColor, data.specularColor, oneMinusReflectivity, data.smoothness, data.normalWorld, -eyeVec, light, ind);

    return res;
}

#ifdef UNITY_HDR_ON
half4
#else
fixed4
#endif
frag (unity_v2f_deferred i) : SV_Target
{
    half4 c = CalculateLight(i);
    #ifdef UNITY_HDR_ON
    return c;
    #else
    return exp2(-c);
    #endif
}

ENDCG
}


// Pass 2: Final decode pass.
// Used only with HDR off, to decode the logarithmic buffer into the main RT
Pass {
    ZTest Always Cull Off ZWrite Off
    Stencil {
        ref [_StencilNonBackground]
        readmask [_StencilNonBackground]
        // Normally just comp would be sufficient, but there's a bug and only front face stencil state is set (case 583207)
        compback equal
        compfront equal
    }

CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#pragma exclude_renderers nomrt

#include "UnityCG.cginc"

sampler2D _LightBuffer;
struct v2f {
    float4 vertex : SV_POSITION;
    float2 texcoord : TEXCOORD0;
};

v2f vert (float4 vertex : POSITION, float2 texcoord : TEXCOORD0)
{
    v2f o;
    o.vertex = UnityObjectToClipPos(vertex);
    o.texcoord = texcoord.xy;
#ifdef UNITY_SINGLE_PASS_STEREO
    o.texcoord = TransformStereoScreenSpaceTex(o.texcoord, 1.0f);
#endif
    return o;
}

fixed4 frag (v2f i) : SV_Target
{
    return -log2(tex2D(_LightBuffer, i.texcoord));
}
ENDCG
}

}
Fallback Off
}
