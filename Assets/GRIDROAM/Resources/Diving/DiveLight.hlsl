#ifndef GRIDROAM_DIVE_LIGHT
#define GRIDROAM_DIVE_LIGHT
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float4 _DiveTorchPos;    // xyz, w = intensity
float4 _DiveTorchDir;    // xyz, w = range
float _DiveSurfaceY;

// Two rotated warped cell layers: bright filaments like light focused by ripples.
half DiveCaustics(float2 p)
{
    float t = _Time.y * .55;
    float2 q = p * .55;
    float v = 0;
    [unroll] for (int k = 0; k < 2; k++)
    {
        q = float2(q.x * .8 - q.y * .6, q.x * .6 + q.y * .8) * 1.35 + 3.1;
        float2 w = q + float2(sin(q.y * 1.9 + t), cos(q.x * 1.7 - t * 1.13)) * .55;
        v += abs(sin(w.x * 2.1 + t * .7) + cos(w.y * 2.3 - t));
    }
    return (half)pow(saturate(1.0 - v * .42), 3.0) * 2.2h;
}

// Red goes first, then green; blue travels furthest.
half3 DiveLit(half3 albedo, half3 n, float3 world)
{
    float depth = max(0, _DiveSurfaceY - world.y);
    half3 through = exp(-depth * half3(.062h, .024h, .015h));
    Light sun = GetMainLight();
    half up = saturate(n.y * .5h + .5h);
    half3 sky = SampleSH(half3(0, 1, 0)) * lerp(.6h, 1.25h, up);
    half caustic = DiveCaustics(world.xz + world.y * .35) * saturate(n.y * 1.4h + .1h) * exp(-depth * .085);
    half3 light = (sky + sun.color * (.18h + .55h * saturate(n.y) + caustic)) * through;
    float3 d = world - _DiveTorchPos.xyz;
    float dist = max(.05, length(d));
    half cone = smoothstep(.82h, .95h, (half)dot(d / dist, _DiveTorchDir.xyz));
    half reach = saturate(1 - dist / max(.1, _DiveTorchDir.w));
    light += half3(1.0h, .95h, .84h) * (_DiveTorchPos.w * cone * reach * reach * (.35h + .65h * saturate(dot(n, (half3)(-d / dist)))));
    return albedo * light;
}
#endif
