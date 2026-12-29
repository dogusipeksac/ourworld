Shader "GRIDROAM/IslandOceanSurface"
{
    Properties
    {
        _Waves ("Ripple slopes", 2D) = "gray" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        LOD 200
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
            #include "GridroamSea.hlsl"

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

            struct Varyings
            {
                float4 clip  : SV_POSITION;
                float3 world : TEXCOORD0;
                half   fog   : TEXCOORD1;
                half3 swell : TEXCOORD2;
                float coast : TEXCOORD3;
            };

            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.coast = SignedDistToIslandCoast(o.world.xz);
                float weight = smoothstep(0,14,o.coast)*(1-smoothstep(100,245,o.coast));
                o.swell = Swell(o.world.xz,1,.078*weight);
                o.world.y += o.swell.x;
                o.clip  = TransformWorldToHClip(o.world);
                o.fog   = (half)ComputeFogFactor(o.clip.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.world.xz;
                float distCoast = max(i.coast, 0.0);

                // Multi-scale animated open-ocean swell + wind ripples
                float2 uvSwell = float2(p.x * 0.018 + p.y * 0.008, p.y * 0.016 - p.x * 0.009);
                float2 uvFine  = float2(p.y * 0.130 - p.x * 0.042, p.x * 0.115 + p.y * 0.035);

                half2 s0 = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, uvSwell + _Time.y * float2(0.007, -0.012)).rg;
                half2 s2 = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, uvFine  + _Time.y * float2(0.021, 0.017)).gr;

                half2 slope = (s0 - 0.5h) * 0.74h + (s2 - 0.5h) * 0.37h;
                slope += i.swell.yz + SwimRipples(p);
                half3 n = normalize(half3(slope.x, 1.0h, slope.y));

                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                half3 r = reflect(-v, n);

                // Schlick Fresnel for realistic grazing-angle horizon sky reflection
                half ndotv = saturate(dot(n, v));
                half fresnel = pow(1.0h - ndotv, 3.4h);

                // Coastal shallow turquoise -> deep deserted open-ocean navy
                half patches   = SeaPatches(TEXTURE2D_ARGS(_Waves, sampler_Waves), p);
                half shore     = (half)distCoast + (patches - 0.5h) * 9.0h * smoothstep(2.0h, 18.0h, (half)min(distCoast, 500.0));
                half shallow   = 1.0h - smoothstep(0.0h, 40.0h, shore);
                shallow        = saturate(shallow * shallow + slope.y * 0.14h * shallow + 0.35h * shallow);
                float breaker = distCoast + slope.x*2.7 + patches*1.9;
                half shoreWave = .5 + .5*sin(breaker*1.32 + _Time.y*2.15);
                half lace = smoothstep(.32h,.69h,s2.x + slope.y*1.2h + .18h*(s0.y-.5h));
                half foamEdge = (1-smoothstep(.25,3.2,distCoast + slope.x*3.4 - shoreWave))*(.22h+.78h*lace);
                half foamSurf = (1-smoothstep(2,13,distCoast))*smoothstep(.69h,.98h,shoreWave)*lace*.67h;
                half openFoam = smoothstep(.058h,.105h,i.swell.x)*smoothstep(.58h,.73h,s2.y)*.54h;
                half foam = saturate(foamEdge + foamSurf + openFoam);
                half farDepth = smoothstep(34.0h, 240.0h, (half)min(distCoast, 500.0));
                half3 water   = SeaBody(shallow, farDepth, patches);

                // Lighting adapts naturally to Day, Sunset & Night cycles
                Light sun   = GetMainLight();
                half sunLum = dot(sun.color, half3(0.3h, 0.59h, 0.11h));
                half3 amb   = max(unity_AmbientSky.rgb, half3(0.04h, 0.06h, 0.11h));
                half3 light = SeaLight(saturate(0.08h + sun.color * 0.72h + amb * 0.65h));

                // Horizon-to-zenith sky reflection
                half dayFactor   = saturate(sunLum * 1.4h);
                half3 sky        = WaterReflection(r, dayFactor);
                if (v.y < 0) return WaterUnderside(n,v,water,dayFactor,i.fog);

                half3 col = lerp(water * light, sky * lerp(half3(1, 1, 1), light, 0.35h), 0.09h + 0.78h * fresnel);

                // Sun / Moon directional specular sparkle across ocean swells
                col += WaterGlint(r,sun);

                // Coastal surf & whitecap foam
                col = lerp(col, half3(0.82h, 0.90h, 0.94h) * light, foam * 0.62h);

                half alpha = saturate(lerp(.39h,.986h,smoothstep(0.h,21.h,(half)distCoast)) + foam*.49h + fresnel*.46h);
                return half4(MixFog(col, i.fog), alpha);
            }
            ENDHLSL
        }
    }

    // =========================================================================
    // SUBSHADER LOD 100 — LOW (Single Wave Lookup, Fast Mobile Ocean Water)
    // =========================================================================
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        LOD 100
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex VertLow
            #pragma fragment FragLow
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_Waves);
            SAMPLER(sampler_Waves);
            #include "GridroamSea.hlsl"

            float SignedDistToIslandCoastLow(float2 p)
            {
                float2 d = p - float2(-275.0, 0.0);
                float nx = abs(d.x) / 845.0;
                float nz = abs(d.y) / 540.0;
                float norm = pow(pow(nx, 2.5) + pow(nz, 2.5), 0.4);
                float avgR = lerp(540.0, 845.0, nx / (nx + nz + 0.0001));
                return (norm - 1.0) * avgR;
            }

            struct VaryingsLow
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 coastFresFog : TEXCOORD1;
            };

            VaryingsLow VertLow(float3 position : POSITION)
            {
                VaryingsLow o;
                o.world = TransformObjectToWorld(position);
                o.clip = TransformWorldToHClip(o.world);
                half3 v = GetWorldSpaceNormalizeViewDir(o.world);
                half fres = pow(1.0h - saturate(v.y), 3.2h);
                half c = (half)max(SignedDistToIslandCoastLow(o.world.xz), 0.0);
                o.coastFresFog = half3(c, fres, (half)ComputeFogFactor(o.clip.z));
                return o;
            }

            half4 FragLow(VaryingsLow i) : SV_Target
            {
                float2 p = i.world.xz;
                half2 s0 = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, p * 0.025 + _Time.y * float2(0.008, -0.014)).rg;
                half2 slope = (s0 - 0.5h) * 0.55h;
                half3 n = normalize(half3(slope.x, 1.0h, slope.y));
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);

                half distCoast = i.coastFresFog.x;
                half shallow = 1.0h - smoothstep(0.0h, 36.0h, distCoast);
                half farDepth = smoothstep(34.0h, 220.0h, distCoast);
                half3 water = SeaBody(shallow, farDepth, 0.5h);
                Light sun = GetMainLight();
                half dayFactor = saturate(dot(sun.color, half3(0.3h, 0.59h, 0.11h)) * 1.4h);
                if (v.y < 0) return WaterUnderside(n, v, water, dayFactor, i.coastFresFog.z);

                half3 amb = max(unity_AmbientSky.rgb, half3(0.04h, 0.06h, 0.11h));
                half3 light = SeaLight(saturate(0.10h + sun.color * 0.72h + amb * 0.65h));
                half3 r = reflect(-v, n);
                half3 sky = SeaSky(r.y, dayFactor);
                half3 col = lerp(water * light, sky, 0.10h + 0.72h * i.coastFresFog.y);
                col += SeaLight(sun.color) * (0.28h * pow(saturate(dot(r, (half3)sun.direction)), 48.0h));
                half foam = 1.0h - smoothstep(0.0h, 3.0h, distCoast);
                col = lerp(col, half3(0.82h, 0.90h, 0.94h) * light, foam * 0.50h);
                half alpha = saturate(lerp(0.45h, 0.98h, smoothstep(0.0h, 20.0h, distCoast)) + foam * 0.40h + i.coastFresFog.y * 0.40h);
                return half4(MixFog(col, i.coastFresFog.z), alpha);
            }
            ENDHLSL
        }
    }
}
