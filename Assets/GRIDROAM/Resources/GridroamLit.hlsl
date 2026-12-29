// Lighting shared by the ground and foliage shaders: one sun, its shadow, sky fill and the clustered lamps.
#ifndef GRIDROAM_LIT_INCLUDED
#define GRIDROAM_LIT_INCLUDED
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

half _WorldRich; // 0 on the Low tier: skips the optional samples
half _WorldQualityTier; // 0=Low, 1=Medium, 2=High, 3=Ultra
half _GlobalWetness; // 0..1 physical rain wetness driven by NeighborhoodWeatherSystem

half3 LampLight(float3 positionWS, float4 positionCS, half3 n, half3 view)
{
    half3 sum = 0;
    #if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;
    inputData.positionWS = positionWS;
    inputData.normalWS = n;
    inputData.viewDirectionWS = view;
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(positionCS);
    uint count = GetAdditionalLightsCount();
    LIGHT_LOOP_BEGIN(count)
        Light l = GetAdditionalLight(lightIndex, positionWS);
        sum += l.color * (l.distanceAttenuation * saturate(dot(n, l.direction)));
    LIGHT_LOOP_END
    #endif
    return sum;
}
#endif
