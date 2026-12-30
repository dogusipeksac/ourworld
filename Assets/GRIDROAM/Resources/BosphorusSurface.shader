Shader "GRIDROAM/BosphorusSurface"
{
    Properties
    {
        _Waves ("Ripple slopes", 2D) = "gray" {}
        _Basin ("Closed basin: centre xz, half size xz (0 = the strait)", Vector) = (0, 0, 0, 0)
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
            CBUFFER_START(UnityPerMaterial)
                float4 _Basin;
            CBUFFER_END

            struct Varyings
            {
                float4 clip  : SV_POSITION;
                float3 world : TEXCOORD0;
                half   fog   : TEXCOORD1;
                half3 swell : TEXCOORD2;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                float2 edge = min(uv,1-uv);
                float weight = smoothstep(0,.07,min(edge.x,edge.y));
                o.swell = Swell(o.world.xz,1.5,weight*(_Basin.z>0 ? .016 : .037));
                o.world.y += o.swell.x;
                o.clip  = TransformWorldToHClip(o.world);
                o.fog   = (half)ComputeFogFactor(o.clip.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.world.xz;

                // Dual-layer animated wave slopes with gentle Bosphorus north-to-south current (-Z)
                float2 uvA = float2(p.x * 0.055 + p.y * 0.018, p.y * 0.042 - p.x * 0.014);
                float2 uvB = float2(p.y * 0.135 - p.x * 0.045, p.x * 0.110 + p.y * 0.032);
                half2 a = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, uvA + _Time.y * float2(0.011, -0.026)).rg;
                half2 b = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, uvB + _Time.y * float2(-0.024, -0.019)).gr;
                half2 slope = (a - 0.5h) * 0.58h + (b - 0.5h) * 0.42h;
                slope *= _Basin.z > 0 ? .64h : 1.h;
                slope += i.swell.yz + SwimRipples(p);
                half3 n = normalize(half3(slope.x, 1.0h, slope.y));

                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                half3 r = reflect(-v, n);

                // Schlick Fresnel for realistic grazing-angle sky & city reflections
                half ndotv = saturate(dot(n, v));
                half fresnel = pow(1.0h - ndotv, 3.2h);

                // Distance to Asian shore (-575), European shore (-745), Maiden's Tower islet (-625, -170), and Bosphorus Bridge granite caissons (-610 & -710)
                float distEast  = abs(p.x - (-575.0));
                float distWest  = abs(p.x - (-745.0));
                float distBank  = min(distEast, distWest);
                float distIslet = length(p - float2(-625.0, -170.0)) - 10.5;
                float2 pPylonE1 = float2((p.x - (-610.0)) * 0.72, p.y - 8.45);
                float2 pPylonE2 = float2((p.x - (-610.0)) * 0.72, p.y + 8.45);
                float2 pPylonW1 = float2((p.x - (-710.0)) * 0.72, p.y - 8.45);
                float2 pPylonW2 = float2((p.x - (-710.0)) * 0.72, p.y + 8.45);
                float distPylon = min(min(length(pPylonE1), length(pPylonE2)), min(length(pPylonW1), length(pPylonW2))) - 2.65;
                float edgeDist  = min(distBank, min(max(distIslet, 0.0), max(distPylon, 0.0)));

                float shelf     = 16.0;
                float foamWidth = 3.2;

                // A closed basin (Pasakoy cove) has its own four shores; the wobble hides the straight outline.
                if (_Basin.z > 0.0)
                {
                    float2 inside = _Basin.zw - abs(p - _Basin.xy);
                    float corner  = length(max(9.0 - inside, 0.0));
                    edgeDist = max(9.0 - corner, min(inside.x, inside.y) - 9.0);
                    edgeDist += 1.1 * sin(p.x * 0.31 + sin(p.y * 0.23)) + 0.9 * sin(p.y * 0.37 + p.x * 0.17) + 0.6;
                    edgeDist = max(edgeDist, 0.0);
                    distBank = edgeDist;
                    shelf    = 8.0;
                    foamWidth = 1.7;
                }

                half shallow = saturate(1.0h - smoothstep(0.0h, (half)shelf, (half)edgeDist) + slope.y * 0.25h);
                half foam    = (1.0h - smoothstep(0.0h, (half)foamWidth, (half)edgeDist + slope.x * 1.4h)) * saturate(0.55h + slope.y * 1.2h);

                // Deep Bosphorus navy-teal in channel -> translucent emerald-turquoise near stone quays
                half patches = SeaPatches(TEXTURE2D_ARGS(_Waves, sampler_Waves), p);
                half3 water  = SeaBody(shallow, smoothstep(20.0h, 80.0h, (half)edgeDist) * 0.35h, patches);

                // Lighting adapts naturally to Day, Sunset & Night cycles
                Light sun = GetMainLight();
                half sunLum = dot(sun.color, half3(0.3h, 0.59h, 0.11h));
                half3 amb   = max(unity_AmbientSky.rgb, half3(0.04h, 0.06h, 0.11h));
                half3 light = SeaLight(saturate(0.08h + sun.color * 0.72h + amb * 0.65h));

                // Horizon-to-zenith sky reflection
                half dayFactor   = saturate(sunLum * 1.4h);
                half3 sky        = WaterReflection(r, dayFactor);
                if (v.y < 0) return WaterUnderside(n,v,water,dayFactor,i.fog);

                // Subtle silhouette reflection of Istanbul shoreline buildings
                half shoreRefl = (1.0h - smoothstep(0.08h, 0.36h, r.y + slope.x * 0.25h)) * saturate(1.0h - (half)distBank / 42.0h);
                sky = lerp(sky, half3(0.05h, 0.08h, 0.12h) * (0.4h + dayFactor), shoreRefl * 0.55h);

                half3 col = lerp(water * light, sky * lerp(half3(1,1,1), light, 0.35h), 0.09h + 0.76h * fresnel);

                // Sun / Moon directional specular sparkle across ripples
                col += WaterGlint(r,sun);

                // Warm architectural bridge-light & shoreline reflection shimmer at dusk/night
                float bridgeZ = abs(p.y + slope.y * 7.5);
                half bridgeShimmer = exp(-bridgeZ * 0.055h) * (0.35h + 0.65h * saturate(slope.x * 2.2h + 0.45h));
                half nightBoost = _Basin.z > 0 ? 0 : _WorldKitNight;
                col += half3(0.95h, 0.68h, 0.28h) * bridgeShimmer * 0.22h * nightBoost;

                // Subtle soft shadow cast directly underneath the Bosphorus Bridge deck (Z in [-7.5, +7.5])
                half underBridge = 1.0h - smoothstep(5.5h, 11.5h, (half)abs(p.y + slope.y * 1.2));
                col *= lerp(1.0h, 0.52h, _Basin.z > 0 ? 0 : underBridge * 0.75h);

                // Crisp shoreline foam along seawalls & Maiden's Tower rocks
                col = lerp(col, half3(0.76h, 0.85h, 0.90h) * light, foam * 0.55h);

                half alpha = saturate(.975h - .39h*shallow + .38h*fresnel + .46h*foam);
                return half4(MixFog(col, i.fog), alpha);
            }
            ENDHLSL
        }
    }

    // =========================================================================
    // SUBSHADER LOD 100 — LOW (Single Wave Lookup, Fast Mobile Bosphorus Water)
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
            CBUFFER_START(UnityPerMaterial)
                float4 _Basin;
            CBUFFER_END

            struct VaryingsLow
            {
                float4 clip  : SV_POSITION;
                float3 world : TEXCOORD0;
                half2  fresFog : TEXCOORD1;
            };

            VaryingsLow VertLow(float3 position : POSITION)
            {
                VaryingsLow o;
                o.world = TransformObjectToWorld(position);
                o.clip  = TransformWorldToHClip(o.world);
                half3 v = GetWorldSpaceNormalizeViewDir(o.world);
                half fres = pow(1.0h - saturate(v.y), 3.0h);
                o.fresFog = half2(fres, (half)ComputeFogFactor(o.clip.z));
                return o;
            }

            half4 FragLow(VaryingsLow i) : SV_Target
            {
                float2 p = i.world.xz;
                half2 a = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, p * 0.055 + _Time.y * float2(0.011, -0.026)).rg;
                half2 slope = (a - 0.5h) * 0.52h;
                half3 n = normalize(half3(slope.x, 1.0h, slope.y));
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);

                float distBank = min(abs(p.x - (-575.0)), abs(p.x - (-745.0)));
                if (_Basin.z > 0.0)
                {
                    float2 inside = _Basin.zw - abs(p - _Basin.xy);
                    distBank = max(min(inside.x, inside.y), 0.0);
                }
                half shallow = saturate(1.0h - smoothstep(0.0h, 14.0h, (half)distBank));
                half3 water = lerp(SeaMid, SeaShallow, shallow);
                Light sun = GetMainLight();
                half dayFactor = saturate(dot(sun.color, half3(0.3h, 0.59h, 0.11h)) * 1.4h);
                if (v.y < 0) return WaterUnderside(n, v, water, dayFactor, i.fresFog.y);

                half3 amb = max(unity_AmbientSky.rgb, half3(0.04h, 0.06h, 0.11h));
                half3 light = SeaLight(saturate(0.10h + sun.color * 0.72h + amb * 0.65h));
                half3 r = reflect(-v, n);
                half3 sky = SeaSky(r.y, dayFactor);
                half3 col = lerp(water * light, sky, 0.10h + 0.70h * i.fresFog.x);
                col += SeaLight(sun.color) * (0.28h * pow(saturate(dot(r, (half3)sun.direction)), 48.0h));
                half foam = 1.0h - smoothstep(0.0h, 2.2h, (half)distBank);
                col = lerp(col, half3(0.76h, 0.85h, 0.90h) * light, foam * 0.45h);
                half alpha = saturate(0.95h - 0.32h * shallow + 0.35h * i.fresFog.x + 0.35h * foam);
                return half4(MixFog(col, i.fresFog.y), alpha);
            }
            ENDHLSL
        }
    }
}
