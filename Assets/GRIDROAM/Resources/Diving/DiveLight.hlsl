#ifndef GRIDROAM_DIVE_LIGHT
#define GRIDROAM_DIVE_LIGHT
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

float4 _DiveTorchPos;    // xyz, w = intensity
float4 _DiveTorchDir;    // xyz, w = range
float _DiveSurfaceY;
float _DiveDay;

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
    return (half)pow(saturate(1.0 - v * .42), 3.0) * 2.1h;
}

// Depth-stratified Beer-Lambert absorption: red drops quickly, green next, blue reaches deepest.
half3 DiveLit(half3 albedo, half3 n, float3 world)
{
    float depth = max(0, _DiveSurfaceY - world.y);
    half day = saturate(_DiveDay);
    half3 through = exp(-depth * half3(.082h, .032h, .018h));
    Light sun = GetMainLight();
    half up = saturate(n.y * .5h + .5h);
    half3 sky = SampleSH(half3(0, 1, 0)) * lerp(.65h, 1.25h, up) * lerp(.12h, 1.0h, day);
    half caustic = DiveCaustics(world.xz + world.y * .35) * saturate(n.y * 1.4h + .1h) * exp(-depth * .085) * (day * .95h);
    half3 sunTerm = sun.color * (.18h + .56h * saturate(n.y) + caustic) * lerp(.08h, 1.0h, day);
    half3 ambientDeep = half3(.032h, .072h, .105h) * lerp(.18h, 1.0h, day);
    half3 light = (sky + sunTerm) * through + ambientDeep;
    float3 d = world - _DiveTorchPos.xyz;
    float dist = max(.05, length(d));
    half cone = smoothstep(.62h, .92h, (half)dot(d / dist, _DiveTorchDir.xyz));
    half reach = saturate(1 - dist / max(.1, _DiveTorchDir.w));
    half atten = reach * (.45h + .55h * reach);
    light += half3(1.0h, .93h, .76h) * (_DiveTorchPos.w * cone * atten * (.55h + .45h * saturate(dot(n, (half3)(-d / dist)))));
    return albedo * light;
}
#endif
