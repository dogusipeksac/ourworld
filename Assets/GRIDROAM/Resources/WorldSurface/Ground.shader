// Grass and asphalt. Projected from above in world metres, so every ground mesh lines up and no mesh needs its own UVs.
// Two scales plus slow noise hide the tiling; the noise is the plaster channel of the WorldKit detail texture (no new texture).
Shader "GRIDROAM/Ground"
{
    Properties
    {
        _BaseMap("Albedo", 2D) = "white" {}
        [NoScaleOffset] _SecondMap("Dry / worn albedo", 2D) = "white" {}
        [NoScaleOffset] _BumpMap("Normal", 2D) = "bump" {}
        [NoScaleOffset] _NoiseMap("Noise (R)", 2D) = "gray" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _SecondColor("Second tint", Color) = (1,1,1,1)
        _BumpScale("Normal strength", Float) = 0.6
        _Smoothness("Smoothness", Range(0,1)) = 0.12
        _Metallic("Metallic", Range(0,1)) = 0
        _Metres("Metres per tile", Float) = 3
        _Asphalt("Asphalt", Range(0,1)) = 0
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST;
        half4 _BaseColor, _SecondColor;
        half _BumpScale, _Smoothness, _Metallic, _Asphalt;
        float _Metres;
    CBUFFER_END
    ENDHLSL

    // =========================================================================
    // SUBSHADER LOD 200 — MEDIUM / HIGH / ULTRA
    // =========================================================================
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "../GridroamLit.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_SecondMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);

            struct Attributes { float3 p : POSITION; half3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(v);
                o.ws = TransformObjectToWorld(v.p);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.n);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.ws.xz / _Metres;
                float3 toEye = GetCameraPositionWS() - i.ws;
                half dist = length(toEye);
                half3 view = toEye / max(dist, 1e-3);
                half3 geo = normalize(i.n);

                half slow = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, i.ws.xz * 0.0057).r;
                half mid = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, i.ws.zx * 0.041 + 0.37).r;
                half3 a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                half3 col; half smooth = _Smoothness; half bump = _BumpScale;
                half rainWet = _WorldRich > 0.5h ? saturate(_GlobalWetness) : 0.0h;

                if (_Asphalt < 0.5h)
                {
                    float2 uv2 = float2(uv.x * 0.809 - uv.y * 0.588, uv.x * 0.588 + uv.y * 0.809) * 0.43;
                    half3 b = SAMPLE_TEXTURE2D(_SecondMap, sampler_BaseMap, uv2).rgb;
                    half dry = smoothstep(0.38h, 0.72h, slow * 0.55h + mid * 0.45h);
                    col = lerp(a * _BaseColor.rgb, b * _SecondColor.rgb, 0.22h + 0.56h * dry);
                    col *= 0.80h + 0.42h * mid;
                    half graze = 1.0h - saturate(dot(geo, view));
                    col *= 1.0h + 0.22h * graze * graze;
                    if (rainWet > 0.01h)
                    {
                        col *= 1.0h - 0.16h * rainWet;
                        smooth = max(smooth, 0.44h * rainWet);
                    }

                    // Natural damp shoreline darkening & subtle glossy wet sand/stone near Bosphorus banks & Sultanbeyli Lake
                    if (_WorldRich > 0.5h)
                    {
                        float dBosphorus = min(abs(i.ws.x - (-575.0)), abs(i.ws.x - (-745.0)));
                        float dLake = abs(length((i.ws.xz - float2(-198.0, 0.0)) * float2(1.0, 1.3)) - 26.0);
                        half shoreBand = max(1.0h - smoothstep(0.0h, 4.2h, (half)dBosphorus), 1.0h - smoothstep(0.0h, 3.2h, (half)dLake));
                        shoreBand *= saturate(1.0h - (half)max(i.ws.y - 0.12, 0.0) * 1.4h);
                        if (shoreBand > 0.01h)
                        {
                            col *= 1.0h - 0.28h * shoreBand;
                            smooth = max(smooth, 0.62h * shoreBand);
                        }
                    }
                }
                else
                {
                    col = a * _BaseColor.rgb;
                    // Macro sun-bleaching, asphalt repair patches, and oil/tire-track tonal breakup
                    half patchMask = smoothstep(0.66h, 0.74h, slow * 0.75h + mid * 0.25h);
                    col *= 0.83h + 0.20h * mid + 0.12h * slow;
                    col = lerp(col, col * half3(0.82h, 0.83h, 0.85h), patchMask * 0.35h);

                    if (_WorldRich > 0.5h && dist < 60.0h)
                    {
                        // Hairline tar-sealed cracks in worn sections
                        half c1 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, i.ws.xz * 0.083).r;
                        half fade = saturate(1.6h - dist * 0.03h);
                        half crack = (1.0h - smoothstep(0.0h, 0.014h, abs(c1 - 0.5h))) * smoothstep(0.48h, 0.66h, slow) * fade;
                        col *= 1.0h - 0.42h * crack;
                        smooth += 0.14h * crack;

                        // Close-up fine mineral aggregate micro-relief & asphalt sparkle (High/Ultra within 22m)
                        if (_WorldQualityTier >= 1.5h && dist < 22.0h)
                        {
                            half nearFade = saturate(1.0h - dist / 22.0h);
                            half grit = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, i.ws.xz * 0.85 + 0.17).r;
                            col *= 1.0h + (grit - 0.5h) * 0.14h * nearFade;
                            smooth = saturate(smooth + (grit - 0.45h) * 0.16h * nearFade);
                            bump *= 1.0h + 0.32h * nearFade;
                        }
                    }

                    smooth = saturate(smooth + (0.5h - mid) * 0.12h + patchMask * 0.08h);
                    if (rainWet > 0.01h)
                    {
                        half puddle = smoothstep(0.38h, 0.68h, slow * 0.62h + (1.0h - mid) * 0.38h) * rainWet;
                        col *= 1.0h - (0.30h * rainWet + 0.14h * puddle);
                        smooth = lerp(smooth, 0.92h, 0.46h * rainWet + 0.46h * puddle);
                        bump *= 1.0h - 0.60h * puddle;
                    }
                }

                half3 t = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), bump);
                half3 n = normalize(geo + half3(t.x, 0.0h, t.y));

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half ndl = saturate(dot(n, sun.direction));
                half3 light = SampleSH(n) + sun.color * (ndl * sun.shadowAttenuation) + LampLight(i.ws, i.cs, n, view);
                half3 o = col * light;
                half gloss = exp2(smooth * 9.0h + 1.0h);
                o += sun.color * (0.04h * gloss * 0.08h * pow(saturate(dot(n, normalize(sun.direction + view))), gloss) * ndl * sun.shadowAttenuation);

                half wet = saturate(smooth * 3.0h - 1.0h);
                if (wet > 0.0h)
                {
                    half fres = 0.04h + 0.96h * pow(1.0h - saturate(dot(geo, view)), 5.0h);
                    o += GlossyEnvironmentReflection(reflect(-view, n), 1.0h - smooth, 1.0h) * (fres * wet);
                }
                // Fog per pixel: a slab can be 750 m long, and fog read at its far corners greyed the grass at the player's feet.
                return half4(MixFog(o, ComputeFogFactorZ0ToFar(max(-TransformWorldToView(i.ws).z - _ProjectionParams.y, 0.0))), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 V(float3 p : POSITION, half3 n : NORMAL) : SV_POSITION
            { return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(p), TransformObjectToWorldNormal(n), _LightDirection))); }
            half4 F() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            float4 V(float3 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p); }
            half4 F(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }

    // =========================================================================
    // SUBSHADER LOD 100 — LOW (Single Albedo Sample, Fast Mobile Ground)
    // =========================================================================
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 100


        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

            struct Attributes { float3 p : POSITION; half3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(v);
                o.ws = TransformObjectToWorld(v.p);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.n);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.ws.xz / _Metres;
                half3 col = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb * _BaseColor.rgb;
                half3 n = normalize(i.n);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 lit = SampleSH(n) + sun.color * (saturate(dot(n, sun.direction)) * sun.shadowAttenuation);
                return half4(MixFog(col * lit, ComputeFogFactorZ0ToFar(max(-TransformWorldToView(i.ws).z - _ProjectionParams.y, 0.0))), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct A { float3 p : POSITION; half3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 V(A v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(v.p), TransformObjectToWorldNormal(v.n), _LightDirection)));
            }
            half4 F() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #pragma multi_compile_instancing
            struct A { float3 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 V(A v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformObjectToHClip(v.p); }
            half4 F(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
}
