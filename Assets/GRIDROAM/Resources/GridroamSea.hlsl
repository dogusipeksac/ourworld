#ifndef GRIDROAM_SEA_INCLUDED
#define GRIDROAM_SEA_INCLUDED

// One palette for the open sea and the strait, built around the lake's colours (LakeSurface.shader),
// so all water of the island belongs together when it is seen from above.
static const half3 SeaShallow = half3(0.048h, 0.333h, 0.294h);
static const half3 SeaMid     = half3(0.012h, 0.105h, 0.144h);
static const half3 SeaDeep    = half3(0.004h, 0.042h, 0.093h);

// 0..1: wide drifting patches (sand banks, currents, wind lanes); keeps large water from being one flat tone.
half SeaPatches(TEXTURE2D_PARAM(waves, samplerWaves), float2 p)
{
    half2 a = SAMPLE_TEXTURE2D(waves, samplerWaves, float2(p.x * 0.0026 + p.y * 0.0011, p.y * 0.0021 - p.x * 0.0008) + _Time.y * 0.0004).rg;
    return saturate(0.5h + (a.r - 0.5h) * 2.2h + (a.g - 0.5h) * 1.1h);
}

// deep: 0 near the coast, 1 far out.
half3 SeaBody(half shallow, half deep, half patches)
{
    half3 open = lerp(SeaMid, SeaDeep, saturate(deep + (patches - 0.5h) * 0.7h));
    open *= lerp(1.16h, 0.86h, patches);
    return lerp(open, SeaShallow, shallow);
}

// Sky seen in the water; at night it fades to dark blue.
half _WorldKitNight; // 0 day, 1 night: set by the day cycle, the moon alone must not turn the sea into a day sea
half3 SeaSky(half up, half day)
{
    day *= 1.0h - _WorldKitNight;
    half3 horizon = lerp(half3(0.038h, 0.058h, 0.115h), half3(0.48h, 0.68h, 0.78h), day);
    half3 zenith  = lerp(half3(0.012h, 0.028h, 0.070h), half3(0.105h, 0.32h, 0.50h), day);
    return lerp(horizon, zenith, saturate(up * 1.15h));
}
// Moonlight lifts the water less than the land.
half3 SeaLight(half3 light) { return light * lerp(1.0h, 0.62h, _WorldKitNight); }
// xy is the swimmer position in the horizontal plane, zw is wake strength and heading angle.
float4 _GridroamSwimmer;
half2 SwimRipples(float2 p)
{
    float2 delta = p - _GridroamSwimmer.xy;
    if (_GridroamSwimmer.z <= 0 || dot(delta,delta) > 25) return 0;
    float2 heading = float2(sin(_GridroamSwimmer.w), cos(_GridroamSwimmer.w));
    delta += heading * (max(0, -dot(heading,delta)) * .42);
    float d = max(.01, length(delta));
    float wave = sin(d*12.6 - _Time.y*8.2) + .42*sin(d*21.5 - _Time.y*10.3);
    return (delta/d) * (wave * .115 * _GridroamSwimmer.z * (1-smoothstep(.28,2.9,d)));
}

// Two intersecting gravity waves. Return height and the matching horizontal normal components.
float3 Swell(float2 p, float scale, float amplitude)
{
    float2 k0 = float2(.144,.082)*scale, k1 = float2(-.092,.22)*scale;
    float2 phase = float2(dot(p,k0),dot(p,k1)) - _Time.y*float2(1.275,1.529)*sqrt(scale);
    float2 sn, cs;
    sincos(phase,sn,cs);
    return amplitude*float3(sn.x+.48*sn.y, -k0*cs.x-.48*k1*cs.y);
}

half _GlobalWetness;
half3 WaterReflection(half3 r, half day)
{
    half3 sky = SeaSky(r.y,day);
    sky = lerp(sky, half3(0.32h, 0.37h, 0.42h) * (0.35h + 0.65h * day), saturate(_GlobalWetness) * 0.45h);
    half3 probe = GlossyEnvironmentReflection(r,.18h,1.h);
    return lerp(sky, min(probe,2.h), .52h * (1.h-.72h*_WorldKitNight));
}

half3 WaterGlint(half3 r, Light sun)
{
    float d = saturate(dot((float3)r, (float3)sun.direction));
    float spread = saturate(fwidth(d)*28);
    return SeaLight(sun.color) * (.21*pow(d,68) + lerp(1.62,.22,spread)*pow(d,lerp(560,105,spread)));
}

// Snell's window seen from below. Beyond the critical angle the surface reflects the water column.
half4 WaterUnderside(half3 n, half3 v, half3 body, half day, half fog)
{
    half window = smoothstep(.635h,.69h,-dot(n,v));
    half3 down = body * lerp(.24h,.8h,day);
    half3 c = lerp(down,SeaSky(-v.y,day)*.72h,window);
    return half4(MixFog(c,fog),lerp(.97h,.26h,window));
}
#endif
