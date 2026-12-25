Shader "OurWorld/Skybox/PanoramicBlend"
{
    Properties
    {
        [NoScaleOffset] _TexA ("Panorama A", 2D) = "black" {}
        [NoScaleOffset] _TexB ("Panorama B", 2D) = "black" {}
        _Blend ("Blend", Range(0.0, 1.0)) = 0.0
        _Exposure ("Exposure", Range(0.0, 8.0)) = 1.0
        _Tint ("Tint Color", Color) = (1, 1, 1, 1)
        _Rotation ("Rotation", Range(0.0, 360.0)) = 0.0
        _HorizonColor ("Horizon Color", Color) = (0.5, 0.55, 0.65, 1)
        _HorizonStrength ("Horizon Strength", Range(0.0, 1.0)) = 0.0
        _Overcast ("Rain Clouds", Range(0.0, 1.0)) = 0.0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_TexA);
            SAMPLER(sampler_TexA);
            TEXTURE2D(_TexB);
            SAMPLER(sampler_TexB);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _HorizonColor;
                float _Blend;
                float _Exposure;
                float _Rotation;
                float _HorizonStrength;
                float _Overcast;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 dir : TEXCOORD0;
                float3 rawDir : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float rad = _Rotation * 0.01745329252; // deg to rad
                float s, c;
                sincos(rad, s, c);

                float3 p = IN.positionOS.xyz;
                // Rotate object-space direction around Y axis by _Rotation so azimuth = _Rotation maps to (0, y, +1) -> u = 0.5
                OUT.dir = float3(p.x * c - p.z * s, p.y, p.x * s + p.z * c);
                OUT.rawDir = p;
                OUT.positionCS = TransformObjectToHClip(p);
                return OUT;
            }

            half SkyHash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half SkyNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                half a = SkyHash21(i);
                half b = SkyHash21(i + float2(1.0, 0.0));
                half c = SkyHash21(i + float2(0.0, 1.0));
                half d = SkyHash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, (half)f.x), lerp(c, d, (half)f.x), (half)f.y);
            }

            half SkyFbm(float2 p)
            {
                half v = 0.0h;
                half amp = 0.54h;
                v += amp * SkyNoise(p); p = p * 2.07 + float2(13.7, -9.2); amp *= 0.50h;
                v += amp * SkyNoise(p); p = p * 2.11 + float2(-7.3, 17.4); amp *= 0.50h;
                v += amp * SkyNoise(p);
                return v;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                float3 d = normalize(IN.dir);
                float u = 0.5 + atan2(d.x, d.z) * 0.15915494309; // 1 / (2 * PI)
                float v = 0.5 + asin(clamp(d.y, -1.0, 1.0)) * 0.31830988618; // 1 / PI
                float2 uv = float2(u, v);

                half3 colA = SAMPLE_TEXTURE2D_LOD(_TexA, sampler_TexA, uv, 0).rgb;
                half3 colB = SAMPLE_TEXTURE2D_LOD(_TexB, sampler_TexB, uv, 0).rgb;
                half3 col = lerp(colA, colB, (half)_Blend) * _Tint.rgb * (half)_Exposure;

                // Subtle high-altitude drifting cirrus wisps projected on the upper sky dome (mobile-safe 3-octave FBM)
                if (d.y > 0.025)
                {
                    float2 skyPlane = d.xz / (d.y + 0.22);
                    float drift = _Time.y * 0.0085;
                    half n1 = SkyFbm(skyPlane * 0.65 + float2(drift, drift * 0.35));
                    half n2 = SkyNoise(skyPlane * 1.65 - float2(drift * 1.4, -drift * 0.5));
                    half wisp = smoothstep(0.56h, 0.86h, n1 * 0.72h + n2 * 0.28h);
                    half horizonFade = smoothstep(0.025h, 0.26h, (half)d.y);
                    half skyLum = dot(col, half3(0.299h, 0.587h, 0.114h));
                    half3 cloudTint = lerp(col * 1.18h + half3(0.03h, 0.035h, 0.045h), half3(1.0h, 0.96h, 0.90h), saturate(skyLum * 0.65h));
                    col = lerp(col, cloudTint, wisp * horizonFade * 0.24h);
                }

                // Rain: the blue disappears behind one grey, slowly drifting layer of cloud
                if (_Overcast > 0.001)
                {
                    float2 deck = d.xz / (abs(d.y) + 0.34);
                    half body = SkyFbm(deck * 0.9 + _Time.y * float2(0.014, 0.006));
                    half lum = dot(col, half3(0.299h, 0.587h, 0.114h));
                    half3 grey = lum * half3(0.97h, 1.0h, 1.05h) * (0.72h + 0.62h * body);
                    col = lerp(col, grey, (half)_Overcast * 0.92h);
                }

                // Soft atmospheric Mie sun scatter & horizon haze synced to URP Main Light (un-rotated world direction!)
                float3 rawD = normalize(IN.rawDir);
                float3 sunDir = normalize(_MainLightPosition.xyz);
                half sunAbove = smoothstep(-0.08h, 0.18h, (half)sunDir.y);
                half sunDot = saturate((half)dot(rawD, sunDir));
                half mieHalo = pow(sunDot, 10.0h) * 0.18h + pow(sunDot, 48.0h) * 0.22h;
                half goldenW = saturate(1.0h - (half)sunDir.y * 2.4h);
                half3 scatterCol = lerp(half3(1.0h, 0.97h, 0.90h), half3(1.0h, 0.62h, 0.32h), goldenW);
                col += scatterCol * mieHalo * sunAbove * (1.0h - (half)_Overcast * 0.9h);

                // Smooth natural horizon aerial perspective blend
                half h = pow(1.0h - saturate(abs((half)d.y) * 3.8h), 2.2h);
                col = lerp(col, _HorizonColor.rgb, h * (half)_HorizonStrength);

                return half4(col, 1.0h);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
