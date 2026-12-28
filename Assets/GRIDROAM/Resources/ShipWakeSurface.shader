Shader "GRIDROAM/ShipWakeSurface"
{
    Properties
    {
        _FoamTint ("Foam Tint", Color) = (0.94, 0.98, 1.0, 1.0)
        _AeratedTint ("Aerated Water Tint", Color) = (0.48, 0.80, 0.86, 1.0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+5" }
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
            #include "GridroamSea.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _FoamTint;
                half4 _AeratedTint;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                float2 uv0        : TEXCOORD0; // x = 0..1 across wake width, y = world distance (m)
                float2 uv1        : TEXCOORD1; // x = normalized age 0..1, y = propWashIntensity 0..1.4
                half4  color      : COLOR;     // r = intensity, g = bowCollarFlag, b = crestSharpness, a = alphaEnv
            };

            struct Varyings
            {
                float4 clip  : SV_POSITION;
                float3 world : TEXCOORD0;
                float2 uv0   : TEXCOORD1;
                float2 uv1   : TEXCOORD2;
                half4  col   : TEXCOORD3;
                half   fog   : TEXCOORD4;
            };

            float WakeHash(float2 p)
            {
                p = frac(p * float2(127.1, 311.7));
                p += dot(p, p + 34.23);
                return frac(p.x * p.y);
            }

            half WakeNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = WakeHash(i);
                float b = WakeHash(i + float2(1.0, 0.0));
                float c = WakeHash(i + float2(0.0, 1.0));
                float d = WakeHash(i + float2(1.0, 1.0));
                return (half)lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings Vert(Attributes i)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(i.positionOS);
                float3 sw = Swell(world.xz, 1.25, 0.048);
                world.y += sw.x;
                o.world = world;
                o.clip  = TransformWorldToHClip(world);
                o.uv0   = i.uv0;
                o.uv1   = i.uv1;
                o.col   = i.color;
                o.fog   = (half)ComputeFogFactor(o.clip.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // Never draw surface wake ribbons across the underwater diving camera
                float3 camPos = GetCameraPositionWS();
                if (camPos.y < i.world.y - 0.14) discard;

                half env = i.col.a;
                if (env <= 0.004h) discard;

                half age = saturate((half)i.uv1.x);
                half propStr = (half)i.uv1.y;
                half intensity = i.col.r;
                half isBow = i.col.g;
                half sharp = i.col.b;

                // Domain-warped multi-octave world-locked seafoam lace (breaks up flat edges organically!)
                float t = _Time.y;
                float2 wp = i.world.xz;
                half warpX = WakeNoise(wp * 0.55 + float2(t * 0.14, -t * 0.19)) - 0.5h;
                half warpY = WakeNoise(wp * 0.55 + float2(-t * 0.17, t * 0.15) + 19.3) - 0.5h;
                float2 wpw = wp + float2(warpX, warpY) * 1.15;

                half nCoarse = WakeNoise(wpw * 0.48 + float2(t * 0.16, -t * 0.22));
                half nMid    = WakeNoise(wpw * 1.45 + float2(-t * 0.36, t * 0.28));
                half nFine   = WakeNoise(wpw * 3.80 + float2(t * 0.55, t * 0.44));
                half nMicro  = WakeNoise(wp * 7.20 - float2(t * 0.48, -t * 0.62));
                half lace    = nCoarse * 0.36h + nMid * 0.32h + nFine * 0.20h + nMicro * 0.12h;
                half web     = smoothstep(0.32h, 0.72h, lace + (nFine - 0.5h) * 0.26h);

                half foamMask = 0.0h;
                half aeratedMask = 0.0h;

                if (isBow > 0.5h)
                {
                    // Seamless curved bow wave & forward waterline foam moustache
                    half u = (half)i.uv0.x; // 0 = hull contact, 1 = outer feathered crest
                    half v = (half)i.uv0.y; // 0 = bow stem tip, 1 = aft shoulder taper
                    half wobble = (nMid - 0.5h) * 0.28h;
                    half crest = exp(-pow((u - 0.28h + wobble * 0.4h) / 0.24h, 2.0h)) * (0.55h + 0.65h * web);
                    half feather = 1.0h - smoothstep(0.32h, 0.96h, u + wobble);
                    half stemFade = smoothstep(0.0h, 0.10h, v) * (1.0h - smoothstep(0.68h, 1.0h, v));
                    foamMask = saturate(crest * feather * stemFade * 1.25h);
                    aeratedMask = saturate(feather * stemFade * (0.28h + 0.42h * nCoarse));
                }
                else
                {
                    // World-space Kelvin V-wake ribbon with organic lacy whitewater crests & aerated turquoise wash
                    half sRaw = abs((half)i.uv0.x * 2.0h - 1.0h);
                    half s = saturate(sRaw + (nMid - 0.5h) * (0.09h + age * 0.10h));

                    // 1. Scalloped diverging Kelvin V-wave crests along port & starboard outer edges
                    half armCenter = lerp(0.74h, 0.82h, sharp);
                    half armWidth  = lerp(0.16h, 0.095h, sharp) + age * 0.065h;
                    half vArm = exp(-pow((s - armCenter) / max(0.045h, armWidth), 2.0h));
                    half chevron = 0.66h + 0.34h * sin(i.uv0.y * 1.65 - sRaw * 6.4 - t * 2.2);
                    half armBreakup = smoothstep(0.26h + age * 0.34h, 0.72h + age * 0.18h, lace + vArm * 0.40h);
                    half armFoam = vArm * chevron * armBreakup * (1.05h - age * 0.58h);

                    // 2. Secondary lacy divergent wavelets inside the V
                    half midRip = exp(-pow((s - 0.48h) / 0.15h, 2.0h)) * smoothstep(0.42h + age * 0.24h, 0.78h, lace) * (0.42h * (1.0h - age * 0.72h));

                    // 3. Churning aerated stern prop wash (dense frothy lace near stern, breaking into filaments aft)
                    half propWidth = lerp(0.28h, 0.46h, age);
                    half propCore = 1.0h - smoothstep(0.04h, propWidth, s);
                    half propWeb = smoothstep(0.24h + age * 0.38h, 0.68h + age * 0.22h, lace + (1.0h - age) * 0.32h);
                    half propFoam = propCore * propWeb * propStr * (0.86h - age * 0.55h);

                    half edgeSoft = 1.0h - smoothstep(0.82h, 0.99h, sRaw);
                    aeratedMask = saturate((propCore * propStr * 0.58h + vArm * 0.46h) * edgeSoft * (0.85h - age * 0.68h));
                    foamMask = saturate((armFoam + midRip + propFoam) * edgeSoft);
                }

                // Authentic Day / Sunset / Night lighting matched to BosphorusSurface & IslandOceanSurface
                Light sun = GetMainLight();
                half3 amb = max(unity_AmbientSky.rgb, half3(0.04h, 0.06h, 0.11h));
                half3 seaLight = SeaLight(saturate(0.14h + sun.color * 0.76h + amb * 0.68h));

                half3 baseCol = lerp(_AeratedTint.rgb, _FoamTint.rgb, saturate(foamMask * 1.10h));
                half3 litCol  = baseCol * seaLight;

                half alpha = saturate((foamMask * 0.76h + aeratedMask * 0.34h) * env * intensity);
                if (alpha <= 0.008h) discard;

                return half4(MixFog(litCol, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
