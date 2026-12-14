Shader "GRIDROAM/IslandOceanSurface"
{
    Properties
    {
        _Waves ("Ripple slopes", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Waves);
            SAMPLER(sampler_Waves);

            struct Varyings
            {
                float4 clip  : SV_POSITION;
                float3 world : TEXCOORD0;
                half   fog   : TEXCOORD1;
            };

            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.clip  = TransformWorldToHClip(o.world);
                o.fog   = (half)ComputeFogFactor(o.clip.z);
                return o;
            }

            // Matches IslandDesertedOceanBuilder.SignedDistanceToCoast(x, z)
            float SignedDistToIslandCoast(float2 p)
            {
                float2 d = p - float2(-275.0, 0.0);
                float ang = atan2(d.y, d.x);
                float organic = sin(ang * 3.0 + 0.4) * 9.0 + cos(ang * 5.0 - 0.7) * 5.0;
                float rx = 845.0 + organic;
                float rz = 540.0 + organic * 0.65;
                float nx = abs(d.x) / rx;
                float nz = abs(d.y) / rz;
                float norm = pow(pow(nx, 2.5) + pow(nz, 2.5), 0.4);
                float avgR = lerp(rz, rx, nx / (nx + nz + 0.0001));
                return (norm - 1.0) * avgR;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.world.xz;
                float distCoast = max(SignedDistToIslandCoast(p), 0.0);

                // Multi-scale animated open-ocean swell + wind ripples
                float2 uvSwell = float2(p.x * 0.018 + p.y * 0.008, p.y * 0.016 - p.x * 0.009);
                float2 uvMid   = float2(p.x * 0.052 + p.y * 0.020, p.y * 0.044 - p.x * 0.016);
                float2 uvFine  = float2(p.y * 0.130 - p.x * 0.042, p.x * 0.115 + p.y * 0.035);

                half2 s0 = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, uvSwell + _Time.y * float2(0.007, -0.012)).rg;
                half2 s1 = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, uvMid   + _Time.y * float2(-0.015, -0.022)).rg;
                half2 s2 = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, uvFine  + _Time.y * float2(0.021, 0.017)).gr;

                half2 slope = (s0 - 0.5h) * 0.62h + (s1 - 0.5h) * 0.42h + (s2 - 0.5h) * 0.22h;
                half3 n = normalize(half3(slope.x, 1.0h, slope.y));

                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                half3 r = reflect(-v, n);

                // Schlick Fresnel for realistic grazing-angle horizon sky reflection
                half ndotv = saturate(dot(n, v));
                half fresnel = pow(1.0h - ndotv, 3.4h);

                // Coastal shallow turquoise -> deep deserted open-ocean navy
                half shallow   = saturate(1.0h - smoothstep(0.0h, 38.0h, (half)distCoast) + slope.y * 0.18h);
                half shoreWave = 0.5h + 0.5h * sin((half)distCoast * 0.85h - (half)_Time.y * 2.1h + slope.x * 3.0h);
                half foamEdge  = (1.0h - smoothstep(0.0h, 5.2h, (half)distCoast + slope.x * 1.6h)) * saturate(0.55h + slope.y * 1.1h);
                half foamSurf  = (1.0h - smoothstep(4.5h, 15.0h, (half)distCoast)) * smoothstep(0.68h, 0.96h, shoreWave) * 0.45h;
                half openFoam  = smoothstep(0.36h, 0.52h, abs(slope.x + slope.y)) * smoothstep(28.0h, 90.0h, (half)distCoast) * 0.18h;
                half foam      = saturate(foamEdge + foamSurf + openFoam);

                half3 deepOcean  = half3(0.008h, 0.042h, 0.095h);
                half3 midOcean   = half3(0.014h, 0.072h, 0.130h);
                half3 shallowCol = half3(0.068h, 0.245h, 0.265h);

                half farDepth  = smoothstep(34.0h, 240.0h, (half)distCoast);
                half3 oceanBase = lerp(midOcean, deepOcean, farDepth);
                half3 water     = lerp(oceanBase, shallowCol, shallow);

                // Lighting adapts naturally to Day, Sunset & Night cycles
                Light sun   = GetMainLight();
                half sunLum = dot(sun.color, half3(0.3h, 0.59h, 0.11h));
                half3 amb   = max(unity_AmbientSky.rgb, half3(0.04h, 0.06h, 0.11h));
                half3 light = saturate(0.08h + sun.color * 0.72h + amb * 0.65h);

                // Horizon-to-zenith sky reflection
                half3 dayHoriz   = half3(0.52h, 0.70h, 0.83h);
                half3 dayZenith  = half3(0.09h, 0.28h, 0.58h);
                half3 nightHoriz = half3(0.10h, 0.16h, 0.27h);
                half3 nightZen   = half3(0.02h, 0.05h, 0.12h);
                half dayFactor   = saturate(sunLum * 1.4h);
                half3 horizCol   = lerp(nightHoriz, dayHoriz, dayFactor);
                half3 zenithCol  = lerp(nightZen, dayZenith, dayFactor);
                half3 sky        = lerp(horizCol, zenithCol, saturate(r.y * 1.30h));

                half3 col = lerp(water * light, sky * lerp(half3(1, 1, 1), light, 0.35h), 0.12h + 0.78h * fresnel);

                // Sun / Moon directional specular sparkle across ocean swells
                half glint = saturate(dot(r, sun.direction));
                col += max(sun.color, half3(0.28h, 0.34h, 0.45h)) * (pow(glint, 84.0h) * 0.28h + pow(glint, 360.0h) * 1.15h);

                // Coastal surf & whitecap foam
                col = lerp(col, half3(0.82h, 0.90h, 0.94h) * light, foam * 0.62h);

                half alpha = lerp(0.85h, 0.99h, smoothstep(0.0h, 14.0h, (half)distCoast));
                return half4(MixFog(col, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
