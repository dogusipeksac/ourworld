#ifndef GRIDROAM_SEA_INCLUDED
#define GRIDROAM_SEA_INCLUDED

// One palette for the open sea and the strait, built around the lake's colours (LakeSurface.shader),
// so all water of the island belongs together when it is seen from above.
static const half3 SeaShallow = half3(0.085h, 0.255h, 0.235h);
static const half3 SeaMid     = half3(0.012h, 0.105h, 0.144h);
static const half3 SeaDeep    = half3(0.008h, 0.070h, 0.116h);

// 0..1: wide drifting patches (sand banks, currents, wind lanes); keeps large water from being one flat tone.
half SeaPatches(TEXTURE2D_PARAM(waves, samplerWaves), float2 p)
{
    half2 a = SAMPLE_TEXTURE2D(waves, samplerWaves, float2(p.x * 0.0026 + p.y * 0.0011, p.y * 0.0021 - p.x * 0.0008) + _Time.y * 0.0004).rg;
    half2 b = SAMPLE_TEXTURE2D(waves, samplerWaves, float2(p.y * 0.0067 - p.x * 0.0023, p.x * 0.0059 + p.y * 0.0019) - _Time.y * 0.0007).gr;
    return saturate(0.5h + (a.r - 0.5h) * 1.5h + (b.r - 0.5h) * 0.9h);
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
#endif
