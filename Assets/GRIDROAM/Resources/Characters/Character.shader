// People: one photo-textured atlas per character, but skin, cloth, leather and hair each answer to light in their own way.
// Renderer user value: bits 0-23 colour (sRGB), 24-26 part (0 unknown, 1 skin, 2 cloth, 3 leather, 4 hair), 27-30 strength of the colour, 31 only warm parts.
Shader "GRIDROAM/Character"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Tint", Color) = (1,1,1,1)
        [Normal] _BumpMap("Normal", 2D) = "bump" {}
        _BumpScale("Normal strength", Float) = 1
        _Cutoff("Alpha cutoff", Range(0,1)) = .42
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [Toggle] _AlphaToMask("Alpha to mask", Float) = 0
        [ToggleOff(_)] _AlphaClip("Alpha clip", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 300
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale, _Cutoff, _Cull, _AlphaToMask, _AlphaClip;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        void Clip(float2 uv)
        {
            #if defined(_ALPHATEST_ON)
            clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a - _Cutoff);
            #endif
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            AlphaToMask [_AlphaToMask]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local _NORMALMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            half _WorldRich;      // 0 on the Low tier
            half _GlobalWetness;  // 0..1 rain wetness from NeighborhoodWeatherSystem
            half _WorldIndoor;    // 1 indoors so rain never wets people inside buildings

            struct Attributes
            {
                float3 positionOS : POSITION; half3 normalOS : NORMAL; half4 tangentOS : TANGENT; float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
                float2 uv : TEXCOORD3;
                nointerpolation half4 dye : TEXCOORD4;      // linear colour, strength
                nointerpolation half2 part : TEXCOORD5;     // part, only warm
                half4 fogLight : TEXCOORD6;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                uint user = unity_RendererUserValue;
                o.dye = half4(SRGBToLinear(half3(user & 255u, (user >> 8) & 255u, (user >> 16) & 255u) / 255.0h), ((user >> 27) & 15u) / 15.0h);
                o.part = half2((user >> 24) & 7u, user >> 31);
                half3 vertexLight = 0;
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                vertexLight = VertexLighting(o.positionWS, o.normalWS);
                #endif
                o.fogLight = half4(vertexLight, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            // Light that has travelled a little way under the skin comes out redder and past the shadow line.
            half3 Wrapped(half ndl, half3 wrap) { return saturate((ndl + wrap) / ((1.0h + wrap) * (1.0h + wrap))); }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                #if defined(_ALPHATEST_ON)
                half cover = saturate((tex.a - _Cutoff) / max(fwidth(tex.a), .0001h) + .5h);
                clip(cover - .02h);
                #else
                half cover = 1;
                #endif
                half3 albedo = tex.rgb;
                half hi = max(albedo.r, max(albedo.g, albedo.b)), lo = min(albedo.r, min(albedo.g, albedo.b));
                half chroma = (hi - lo) / max(hi, .004h), lum = dot(albedo, half3(.30h, .59h, .11h));
                bool hair = i.part.x > 3.5h;
                #if defined(_ALPHATEST_ON)
                hair = true;
                #endif
                bool skin = i.part.x > .5h && i.part.x < 1.5h;
                half flesh = skin ? smoothstep(.12h, .30h, chroma) * step(albedo.b, albedo.r) : 0;

                half3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half3 n = normalize(i.normalWS);
                #if defined(_ALPHATEST_ON)
                if (dot(n, view) < 0) n = -n; // strands seen from behind; no facing input, GLES3 rejects it here
                #endif
                half3 t = normalize(i.tangentWS.xyz), b = cross(normalize(i.normalWS), t) * i.tangentWS.w;
                half cavity = 1;
                #if defined(_NORMALMAP)
                half3 nt = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale * (skin ? 1.0h : 1.35h));
                n = normalize(t * nt.x + b * nt.y + n * nt.z);
                cavity = lerp(.62h, 1.0h, saturate(nt.z * nt.z));
                #endif
                half ndv = saturate(dot(n, view));

                // Somebody painted this part through _BaseColor (team shirt, passenger): that wins over the person's own dye.
                if (!skin && !hair && dot(abs(_BaseColor.rgb - 1.0h), half3(1, 1, 1)) > .03h) i.dye.w = 0;
                // Dye: keep folds, seams and prints of the photograph, change what colour the thing is.
                if (i.dye.w > .01h)
                {
                    if (skin) albedo = lerp(albedo, i.dye.rgb * (lum * 1.9h + .02h), flesh * i.dye.w);
                    else
                    {
                        half mean = dot(SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, i.uv, hair ? 5 : 4).rgb, half3(.30h, .59h, .11h));
                        half detail = clamp((lum + .012h) / (mean + .012h), .35h, 1.75h);
                        half warm = i.part.y > .5h ? smoothstep(.10h, .30h, (albedo.r - albedo.b) / max(hi, .004h)) : 1.0h;
                        albedo = lerp(albedo, i.dye.rgb * detail, warm * i.dye.w);
                    }
                }
                albedo *= _BaseColor.rgb;

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = dot(n, sun.direction);
                half3 h = normalize(sun.direction + view);
                half ndh = saturate(dot(n, h));
                half3 lit = sun.color * sun.shadowAttenuation, ambient = SampleSH(n) * cavity;
                half3 wrap = 0, spec = 0; half gloss = .1h, mirror = 0;
                half rain = _WorldRich > .5h ? saturate(_GlobalWetness) * (1.0h - saturate(_WorldIndoor)) : 0.0h;

                if (hair)
                {
                    // Two bands of shine across the strands: a pale one on the surface, a coloured one from inside.
                    wrap = .30h;
                    albedo *= 1.0h - .10h * rain;
                    half shift = (lum - .12h) * .6h;
                    half3 s1 = normalize(b + n * (.10h + shift)), s2 = normalize(b + n * (-.14h + shift));
                    half a1 = dot(s1, h), a2 = dot(s2, h);
                    half edge = saturate(ndl * 2.0h + .4h);
                    spec = (.045h * pow(saturate(1.0h - a1 * a1), 42.0h) + (albedo * 1.4h + .008h) * pow(saturate(1.0h - a2 * a2), 14.0h) * .45h) * edge * (1.0h + .45h * rain);
                    ambient *= .80h;
                }
                else if (skin)
                {
                    half wet = (1.0h - smoothstep(.08h, .20h, chroma)) * smoothstep(.02h, .10h, lum); // eyes
                    half skinWet = saturate(wet + rain * .42h);
                    wrap = half3(.42h, .20h, .12h) * flesh;
                    half fres = .028h + .55h * pow(1.0h - saturate(dot(h, view)), 5.0h);
                    spec = fres * saturate(ndl) * (1.9h * pow(ndh, 22.0h) + (3.2h + 2.8h * rain) * pow(ndh, 64.0h) + wet * 60.0h * pow(ndh, 420.0h));
                    ambient += SampleSH(-n) * half3(.10h, .035h, .02h) * flesh;
                    gloss = lerp(.42h, .92h, skinWet); mirror = .05h + .25h * wet + .09h * rain;
                }
                else if (i.part.x > 2.5h)
                {
                    albedo *= 1.0h - .08h * rain;
                    spec = (.05h + .035h * rain) * saturate(ndl) * (3.0h * pow(ndh, 28.0h) + 9.0h * pow(ndh, 120.0h));
                    gloss = lerp(.55h, .84h, rain); mirror = lerp(.16h, .30h, rain);
                }
                else
                {
                    // Weave close up, and the soft bright edge that loose fibres give to cloth.
                    wrap = .12h;
                    if (_WorldRich > .5h)
                    {
                        float2 th = i.uv * 1500.0; half fade = saturate(1.2h - (half)max(fwidth(th.x), fwidth(th.y)) * .45h);
                        albedo *= 1.0h + .16h * fade * (half)(sin(th.x) * sin(th.y));
                    }
                    albedo *= 1.0h - .16h * rain;
                    half fuzz = pow(1.0h - ndv, 3.0h) * (1.0h - .35h * rain);
                    ambient *= 1.0h + .55h * fuzz;
                    spec = (albedo * .5h + .02h) * fuzz * saturate(ndl + .35h) * .6h + (.035h * rain) * saturate(ndl) * pow(ndh, 42.0h);
                    gloss = lerp(.10h, .48h, rain); mirror = .065h * rain;
                }

                half3 col = albedo * (ambient + lit * Wrapped(ndl, wrap) + i.fogLight.rgb) + lit * spec;
                if (_WorldRich > .5h && mirror > 0)
                {
                    half rim = .04h + .96h * pow(1.0h - ndv, 5.0h);
                    col += GlossyEnvironmentReflection(reflect(-view, n), 1.0h - gloss, cavity) * mirror * (.25h + rim);
                }

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS; inputData.normalWS = n; inputData.viewDirectionWS = view;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                    col += albedo * l.color * l.distanceAttenuation * Wrapped(dot(n, l.direction), wrap);
                LIGHT_LOOP_END
                #endif
                return half4(MixFog(col, i.fogLight.w), cover);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            struct A { float3 p : POSITION; half3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V ShadowVert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.p), nws = TransformObjectToWorldNormal(v.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 dir = normalize(_LightPosition - ws);
                #else
                float3 dir = _LightDirection;
                #endif
                o.p = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, nws, dir))); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o;
            }
            half4 ShadowFrag(V i) : SV_Target { Clip(i.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V DepthVert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); o.p = TransformObjectToHClip(v.p); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o; }
            half4 DepthFrag(V i) : SV_Target { Clip(i.uv); return i.p.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            struct A { float3 p : POSITION; half3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; half3 n : TEXCOORD0; float2 uv : TEXCOORD1; };
            V DNVert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); o.p = TransformObjectToHClip(v.p); o.n = TransformObjectToWorldNormal(v.n); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o; }
            half4 DNFrag(V i) : SV_Target { Clip(i.uv); return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }

    // =========================================================================
    // SUBSHADER LOD 150 — LOW (Fast Mobile Character Shader, Skips Weave/Probes)
    // =========================================================================
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 150


        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]
            AlphaToMask [_AlphaToMask]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float3 positionOS : POSITION; half3 normalOS : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; half3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; nointerpolation half4 dye : TEXCOORD3; nointerpolation half2 part : TEXCOORD4; half fog : TEXCOORD5; };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                uint user = unity_RendererUserValue;
                o.dye = half4(SRGBToLinear(half3(user & 255u, (user >> 8) & 255u, (user >> 16) & 255u) / 255.0h), ((user >> 27) & 15u) / 15.0h);
                o.part = half2((user >> 24) & 7u, user >> 31);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                #if defined(_ALPHATEST_ON)
                clip(tex.a - _Cutoff);
                #endif
                half3 albedo = tex.rgb;
                half hi = max(albedo.r, max(albedo.g, albedo.b)), lo = min(albedo.r, min(albedo.g, albedo.b));
                half chroma = (hi - lo) / max(hi, 0.004h);
                half lum = dot(albedo, half3(0.30h, 0.59h, 0.11h));
                bool hair = i.part.x > 3.5h;
                #if defined(_ALPHATEST_ON)
                hair = true;
                #endif
                bool skin = i.part.x > 0.5h && i.part.x < 1.5h;
                half flesh = skin ? smoothstep(0.12h, 0.30h, chroma) * step(albedo.b, albedo.r) : 0.0h;
                if (!skin && !hair && dot(abs(_BaseColor.rgb - 1.0h), half3(1, 1, 1)) > 0.03h) i.dye.w = 0.0h;
                if (i.dye.w > 0.01h)
                {
                    if (skin) albedo = lerp(albedo, i.dye.rgb * (lum * 1.9h + 0.02h), flesh * i.dye.w);
                    else
                    {
                        half mean = dot(SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, i.uv, hair ? 5 : 4).rgb, half3(0.30h, 0.59h, 0.11h));
                        half detail = clamp((lum + 0.012h) / (mean + 0.012h), 0.35h, 1.75h);
                        half warm = i.part.y > 0.5h ? smoothstep(0.10h, 0.30h, (albedo.r - albedo.b) / max(hi, 0.004h)) : 1.0h;
                        albedo = lerp(albedo, i.dye.rgb * detail, warm * i.dye.w);
                    }
                }
                albedo *= _BaseColor.rgb;
                half3 n = normalize(i.normalWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half wrap = skin ? 0.25h : 0.10h;
                half ndl = saturate((dot(n, sun.direction) + wrap) / (1.0h + wrap));
                half3 col = albedo * (SampleSH(n) + sun.color * ndl * sun.shadowAttenuation);
                return half4(MixFog(col, i.fog), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            struct A { float3 p : POSITION; half3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V ShadowVert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.p), nws = TransformObjectToWorldNormal(v.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 dir = normalize(_LightPosition - ws);
                #else
                float3 dir = _LightDirection;
                #endif
                o.p = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, nws, dir))); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o;
            }
            half4 ShadowFrag(V i) : SV_Target { Clip(i.uv); return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };
            V DepthVert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); o.p = TransformObjectToHClip(v.p); o.uv = TRANSFORM_TEX(v.uv, _BaseMap); return o; }
            half4 DepthFrag(V i) : SV_Target { Clip(i.uv); return i.p.z; }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Simple Lit"
}
