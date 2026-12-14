Shader "GRIDROAM/BosphorusSurface"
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

            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.world.xz;

                // Dual-layer animated wave slopes with gentle Bosphorus north-to-south current (-Z)
                float2 uvA = float2(p.x * 0.055 + p.y * 0.018, p.y * 0.042 - p.x * 0.014);
                float2 uvB = float2(p.y * 0.135 - p.x * 0.045, p.x * 0.110 + p.y * 0.032);
                half2 a = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, uvA + _Time.y * float2(0.011, -0.026)).rg;
                half2 b = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, uvB + _Time.y * float2(-0.024, -0.019)).gr;
                half2 c = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, p * 0.24 + _Time.y * float2(0.018, -0.031)).rg;
                half2 slope = (a - 0.5h) * 0.58h + (b - 0.5h) * 0.36h + (c - 0.5h) * 0.18h;
                half3 n = normalize(half3(slope.x, 1.0h, slope.y));

                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                half3 r = reflect(-v, n);

                // Schlick Fresnel for realistic grazing-angle sky & city reflections
                half ndotv = saturate(dot(n, v));
                half fresnel = pow(1.0h - ndotv, 3.2h);

                // Distance to Asian shore (-575), European shore (-745), and Maiden's Tower islet (-625, -170)
                float distEast  = abs(p.x - (-575.0));
                float distWest  = abs(p.x - (-745.0));
                float distBank  = min(distEast, distWest);
                float distIslet = length(p - float2(-625.0, -170.0)) - 10.5;
                float edgeDist  = min(distBank, max(distIslet, 0.0));

                half shallow = saturate(1.0h - smoothstep(0.0h, 16.0h, (half)edgeDist) + slope.y * 0.25h);
                half foam    = (1.0h - smoothstep(0.0h, 3.2h, (half)edgeDist + slope.x * 1.4h)) * saturate(0.55h + slope.y * 1.2h);

                // Deep Bosphorus navy-teal in channel -> translucent emerald-turquoise near stone quays
                half3 deepCol    = half3(0.014, 0.072, 0.125);
                half3 shallowCol = half3(0.065, 0.215, 0.235);
                half3 water      = lerp(deepCol, shallowCol, shallow);

                // Lighting adapts naturally to Day, Sunset & Night cycles
                Light sun = GetMainLight();
                half sunLum = dot(sun.color, half3(0.3h, 0.59h, 0.11h));
                half3 amb   = max(unity_AmbientSky.rgb, half3(0.04h, 0.06h, 0.11h));
                half3 light = saturate(0.08h + sun.color * 0.72h + amb * 0.65h);

                // Horizon-to-zenith sky reflection
                half3 dayHoriz   = half3(0.50h, 0.68h, 0.80h);
                half3 dayZenith  = half3(0.10h, 0.30h, 0.58h);
                half3 nightHoriz = half3(0.11h, 0.17h, 0.28h);
                half3 nightZen   = half3(0.03h, 0.06h, 0.13h);
                half dayFactor   = saturate(sunLum * 1.4h);
                half3 horizCol   = lerp(nightHoriz, dayHoriz, dayFactor);
                half3 zenithCol  = lerp(nightZen, dayZenith, dayFactor);
                half3 sky        = lerp(horizCol, zenithCol, saturate(r.y * 1.35h));

                // Subtle silhouette reflection of Istanbul shoreline buildings
                half shoreRefl = (1.0h - smoothstep(0.08h, 0.36h, r.y + slope.x * 0.25h)) * saturate(1.0h - (half)distBank / 42.0h);
                sky = lerp(sky, half3(0.05h, 0.08h, 0.12h) * (0.4h + dayFactor), shoreRefl * 0.55h);

                half3 col = lerp(water * light, sky * lerp(half3(1,1,1), light, 0.35h), 0.10h + 0.76h * fresnel);

                // Sun / Moon directional specular sparkle across ripples
                half glint = saturate(dot(r, sun.direction));
                col += max(sun.color, half3(0.28h, 0.34h, 0.45h)) * (pow(glint, 96.0h) * 0.28h + pow(glint, 380.0h) * 1.15h);

                // Warm architectural bridge-light & shoreline reflection shimmer at dusk/night
                float bridgeZ = abs(p.y + slope.y * 7.5);
                half bridgeShimmer = exp(-bridgeZ * 0.055h) * (0.35h + 0.65h * saturate(slope.x * 2.2h + 0.45h));
                half nightBoost = saturate(1.15h - dayFactor * 0.85h);
                col += half3(0.95h, 0.68h, 0.28h) * bridgeShimmer * 0.22h * nightBoost;

                // Subtle soft shadow cast directly underneath the Bosphorus Bridge deck (Z in [-7.5, +7.5])
                half underBridge = 1.0h - smoothstep(5.5h, 11.5h, (half)abs(p.y + slope.y * 1.2));
                col *= lerp(1.0h, 0.52h, underBridge * 0.75h);

                // Crisp shoreline foam along seawalls & Maiden's Tower rocks
                col = lerp(col, half3(0.76h, 0.85h, 0.90h) * light, foam * 0.55h);

                return half4(MixFog(col, i.fog), 0.97h);
            }
            ENDHLSL
        }
    }
}
