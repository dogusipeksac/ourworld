// GRIDROAM Unified Mobile PBR Shader (URP 17 / Unity 6.x)
// 3-Texture Channel-Packed Contract:
//   _BaseMap : RGB = Albedo (sRGB), A = Opacity / Cutout
//   _BumpMap : Tangent-Space Normal Map (optional via _NORMALMAP)
//   _MaskMap : Linear (sRGB Off) MAES Packed Mask (optional via _MASKMAP):
//              R = Metallic
//              G = Ambient Occlusion
//              B = Emission Mask
//              A = Smoothness (1 - Roughness)
//
// Features: SRP Batcher, GPU Instancing, Half-Precision Mobile ALU, Fog, Baked Lightmaps,
//           Light Probes, Reflection Probes, Night-Aware Emission, Rain Wetness, Dual-Lobe Clearcoat,
//           ShadowCaster / DepthOnly / DepthNormals / Meta passes, and 3 SubShader LODs (300 / 200 / 100).
Shader "GRIDROAM/MobilePBR"
{
    Properties
    {
        [MainTexture] _BaseMap("Base Map (RGB Albedo, A Alpha)", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)

        [Toggle(_NORMALMAP)] _UseNormalMap("Use Normal Map", Float) = 0
        [Normal] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Range(0, 2)) = 1.0

        [Toggle(_MASKMAP)] _UseMaskMap("Use Packed MAES Mask (R:Met G:AO B:Emis A:Smooth)", Float) = 0
        _MaskMap("Packed Mask Map (MAES, Linear)", 2D) = "white" {}

        _Metallic("Metallic", Range(0, 1)) = 0.0
        _Smoothness("Smoothness", Range(0, 1)) = 0.45
        _OcclusionStrength("AO Strength", Range(0, 1)) = 0.85

        [Toggle(_EMISSION_ON)] _UseEmission("Enable Emission", Float) = 0
        [HDR] _EmissionColor("Emission Color", Color) = (0, 0, 0, 1)
        _EmissionNightBoost("Night Emission Multiplier", Range(0, 4)) = 1.5

        [Toggle(_CLEARCOAT_ON)] _UseClearcoat("Enable Clearcoat (High/Ultra)", Float) = 0
        _ClearCoatMask("Clearcoat Strength", Range(0, 1)) = 0.0
        _ClearCoatSmoothness("Clearcoat Smoothness", Range(0, 1)) = 0.92

        [Toggle(_WEATHERING_ON)] _UseWeathering("Enable Weathering & Rain Wetness", Float) = 1
        _Porosity("Rain Porosity Darkening", Range(0, 1)) = 0.35
        _WearStrength("Subtle Surface Wear", Range(0, 0.35)) = 0.08

        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clipping", Float) = 0
        _Cutoff("Alpha Cutoff", Range(0, 1)) = 0.5

        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull Mode", Float) = 2
    }

    // =========================================================================
    // SUBSHADER LOD 300 — HIGH / ULTRA (Full Mobile PBR + Clearcoat + Wetness)
    // =========================================================================
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 300

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half _BumpScale;
            half _Metallic;
            half _Smoothness;
            half _OcclusionStrength;
            half _EmissionNightBoost;
            half _ClearCoatMask;
            half _ClearCoatSmoothness;
            half _Porosity;
            half _WearStrength;
            half _Cutoff;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);

        half _WorldKitNight;
        half _WorldRich;
        half _WorldQualityTier; // 0=Low, 1=Medium, 2=High, 3=Ultra
        half _WorldIndoor;
        half _GlobalWetness;
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _MASKMAP
            #pragma shader_feature_local _ _EMISSION _EMISSION_ON
            #pragma shader_feature_local _CLEARCOAT_ON
            #pragma shader_feature_local _WEATHERING_ON
            #pragma shader_feature_local _ALPHATEST_ON

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Attributes
            {
                float3 positionOS : POSITION;
                half3 normalOS : NORMAL;
                half4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 staticLightmapUV : TEXCOORD1;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                #if defined(_NORMALMAP)
                half4 tangentWS : TEXCOORD2;
                #endif
                float2 uv : TEXCOORD3;
                half4 color : TEXCOORD4;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 5);
                half4 fogAndVertexLight : TEXCOORD6;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);

                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if defined(_NORMALMAP)
                o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
                #endif
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color;

                OUTPUT_LIGHTMAP_UV(v.staticLightmapUV, unity_LightmapST, o.staticLightmapUV);
                OUTPUT_SH(o.normalWS, o.vertexSH);

                half3 vLight = 0;
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                vLight = VertexLighting(o.positionWS, o.normalWS);
                #endif
                o.fogAndVertexLight = half4(vLight, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(i.positionCS);
                #endif

                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                #if defined(_ALPHATEST_ON)
                clip(baseSample.a * _BaseColor.a - _Cutoff);
                #endif

                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                half metallic = _Metallic;
                half ao = 1.0h;
                half emissionMask = 1.0h;
                half smoothness = _Smoothness;

                #if defined(_MASKMAP)
                half4 maes = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv);
                // If _Metallic slider is set > 0 use as multiplier; if 0 on dielectric still respect map R when material expects map
                metallic = _Metallic > 0.01h ? saturate(maes.r * _Metallic) : maes.r;
                ao = lerp(1.0h, maes.g, _OcclusionStrength);
                emissionMask = maes.b > 0.004h ? maes.b : 1.0h;
                smoothness = saturate(maes.a * _Smoothness);
                #endif

                half3 n = normalize(i.normalWS);
                #if defined(_NORMALMAP)
                half3 tangentWS = normalize(i.tangentWS.xyz);
                half3 bitangentWS = cross(n, tangentWS) * i.tangentWS.w;
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                n = normalize(tangentWS * normalTS.x + bitangentWS * normalTS.y + n * normalTS.z);
                #endif

                half3 viewDirWS = GetWorldSpaceNormalizeViewDir(i.positionWS);

                #if defined(_WEATHERING_ON)
                if (_WorldRich > 0.5h)
                {
                    // Subtle macro wear variation in world space (breaks flat uniformity without extra texture)
                    half macro = sin(i.positionWS.x * 0.37 + i.positionWS.z * 0.29) * cos(i.positionWS.z * 0.43 - i.positionWS.y * 0.51);
                    albedo *= 1.0h + macro * _WearStrength;
                    smoothness = saturate(smoothness - macro * (_WearStrength * 0.35h));

                    // Dynamic rain wetness (darkens porous materials & raises specular on upward-facing surfaces)
                    half rainWet = saturate(_GlobalWetness) * (1.0h - saturate(_WorldIndoor));
                    if (rainWet > 0.01h)
                    {
                        half upFilm = saturate(n.y * 0.75h + 0.25h) * rainWet;
                        albedo *= 1.0h - rainWet * _Porosity * 0.32h;
                        smoothness = lerp(smoothness, max(smoothness, 0.88h), upFilm * 0.72h);
                    }
                }
                #endif

                // Populate URP InputData + SurfaceData for full Lighting/GI/Probes/Shadows
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = viewDirWS;
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = i.fogAndVertexLight.w;
                inputData.vertexLighting = i.fogAndVertexLight.rgb;
                inputData.bakedGI = SAMPLE_GI(i.staticLightmapUV, i.vertexSH, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = 1.0h;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = metallic;
                surfaceData.smoothness = smoothness;
                surfaceData.occlusion = ao;
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.alpha = 1.0h;

                #if defined(_EMISSION_ON) || defined(_EMISSION)
                half nightFactor = lerp(1.0h, max(1.0h, _EmissionNightBoost), saturate(_WorldKitNight));
                surfaceData.emission = _EmissionColor.rgb * emissionMask * nightFactor;
                #endif

                half4 col = UniversalFragmentPBR(inputData, surfaceData);

                #if defined(_CLEARCOAT_ON)
                // Dual-lobe clearcoat highlight & grazing probe reflection (active on High/Ultra tiers)
                if (_ClearCoatMask > 0.01h && _WorldQualityTier >= 1.5h)
                {
                    Light mainLight = GetMainLight(inputData.shadowCoord);
                    half3 halfVec = normalize(mainLight.direction + viewDirWS);
                    half ndh = saturate(dot(n, halfVec));
                    half ndl = saturate(dot(n, mainLight.direction));
                    half coatPower = exp2(_ClearCoatSmoothness * 10.0h + 2.0h);
                    half coatSpec = pow(ndh, coatPower) * (coatPower * 0.04h) * ndl * mainLight.shadowAttenuation;
                    half coatFres = 0.04h + 0.96h * pow(1.0h - saturate(dot(n, viewDirWS)), 5.0h);
                    half3 coatEnv = GlossyEnvironmentReflection(reflect(-viewDirWS, n), 1.0h - _ClearCoatSmoothness, ao);
                    col.rgb += _ClearCoatMask * (mainLight.color * coatSpec * 0.42h + coatEnv * coatFres * 0.34h);
                }
                #endif

                col.rgb = MixFog(col.rgb, inputData.fogCoord);
                return col;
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

            float3 _LightDirection;
            float3 _LightPosition;

            struct A { float3 p : POSITION; half3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };

            V ShadowVert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.p);
                float3 nws = TransformObjectToWorldNormal(v.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 dir = normalize(_LightPosition - ws);
                #else
                float3 dir = _LightDirection;
                #endif
                o.p = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, nws, dir)));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 ShadowFrag(V i) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return 0;
            }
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

            V DepthVert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.p = TransformObjectToHClip(v.p);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 DepthFrag(V i) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return i.p.z;
            }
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

            V DNVert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.p = TransformObjectToHClip(v.p);
                o.n = TransformObjectToWorldNormal(v.n);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 DNFrag(V i) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return half4(normalize(i.n), 0.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Meta"
            Tags { "LightMode"="Meta" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex MetaVert
            #pragma fragment MetaFrag
            #pragma shader_feature_local _ _EMISSION _EMISSION_ON
            #pragma shader_feature_local _MASKMAP
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

            struct A { float3 p : POSITION; float2 uv0 : TEXCOORD0; float2 uv1 : TEXCOORD1; float2 uv2 : TEXCOORD2; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };

            V MetaVert(A v)
            {
                V o;
                o.p = UnityMetaVertexPosition(v.p, v.uv1, v.uv2, unity_LightmapST, unity_DynamicLightmapST);
                o.uv = TRANSFORM_TEX(v.uv0, _BaseMap);
                return o;
            }

            half4 MetaFrag(V i) : SV_Target
            {
                UnityMetaInput meta = (UnityMetaInput)0;
                meta.Albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                #if defined(_EMISSION_ON) || defined(_EMISSION)
                half eMask = 1.0h;
                #if defined(_MASKMAP)
                half mb = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv).b;
                eMask = mb > 0.004h ? mb : 1.0h;
                #endif
                meta.Emission = _EmissionColor.rgb * eMask;
                #endif
                return UnityMetaFragment(meta);
            }
            ENDHLSL
        }
    }

    // =========================================================================
    // SUBSHADER LOD 200 — MEDIUM (Packed MAES + Normal, no Clearcoat/Wear ALU)
    // =========================================================================
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200


        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _MASKMAP
            #pragma shader_feature_local _ _EMISSION _EMISSION_ON
            #pragma shader_feature_local _ALPHATEST_ON

            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                half3 normalOS : NORMAL;
                half4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
                float2 staticLightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                #if defined(_NORMALMAP)
                half4 tangentWS : TEXCOORD2;
                #endif
                float2 uv : TEXCOORD3;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 4);
                half fog : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if defined(_NORMALMAP)
                o.tangentWS = half4(TransformObjectToWorldDir(v.tangentOS.xyz), v.tangentOS.w * GetOddNegativeScale());
                #endif
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                OUTPUT_LIGHTMAP_UV(v.staticLightmapUV, unity_LightmapST, o.staticLightmapUV);
                OUTPUT_SH(o.normalWS, o.vertexSH);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                #if defined(_ALPHATEST_ON)
                clip(baseSample.a * _BaseColor.a - _Cutoff);
                #endif

                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                half metallic = _Metallic;
                half ao = 1.0h;
                half emissionMask = 1.0h;
                half smoothness = _Smoothness;

                #if defined(_MASKMAP)
                half4 maes = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv);
                metallic = _Metallic > 0.01h ? saturate(maes.r * _Metallic) : maes.r;
                ao = lerp(1.0h, maes.g, _OcclusionStrength);
                emissionMask = maes.b > 0.004h ? maes.b : 1.0h;
                smoothness = saturate(maes.a * _Smoothness);
                #endif

                half3 n = normalize(i.normalWS);
                #if defined(_NORMALMAP)
                half3 tangentWS = normalize(i.tangentWS.xyz);
                half3 bitangentWS = cross(n, tangentWS) * i.tangentWS.w;
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                n = normalize(tangentWS * normalTS.x + bitangentWS * normalTS.y + n * normalTS.z);
                #endif

                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.positionCS = i.positionCS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.fogCoord = i.fog;
                inputData.bakedGI = SAMPLE_GI(i.staticLightmapUV, i.vertexSH, n);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowMask = 1.0h;

                SurfaceData surfaceData = (SurfaceData)0;
                surfaceData.albedo = albedo;
                surfaceData.metallic = metallic;
                surfaceData.smoothness = smoothness;
                surfaceData.occlusion = ao;
                surfaceData.normalTS = half3(0.0h, 0.0h, 1.0h);
                surfaceData.alpha = 1.0h;
                #if defined(_EMISSION_ON) || defined(_EMISSION)
                surfaceData.emission = _EmissionColor.rgb * emissionMask * lerp(1.0h, max(1.0h, _EmissionNightBoost), saturate(_WorldKitNight));
                #endif

                half4 col = UniversalFragmentPBR(inputData, surfaceData);
                col.rgb = MixFog(col.rgb, i.fog);
                return col;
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

            float3 _LightDirection;
            float3 _LightPosition;

            struct A { float3 p : POSITION; half3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };

            V ShadowVert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.p);
                float3 nws = TransformObjectToWorldNormal(v.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 dir = normalize(_LightPosition - ws);
                #else
                float3 dir = _LightDirection;
                #endif
                o.p = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, nws, dir)));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 ShadowFrag(V i) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return 0;
            }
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

            V DepthVert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.p = TransformObjectToHClip(v.p);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 DepthFrag(V i) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return i.p.z;
            }
            ENDHLSL
        }
    }

    // =========================================================================
    // SUBSHADER LOD 100 — LOW (Ultra-Fast Mobile: Albedo + Constant PBR + AO)
    // Skips normal map sample & reflection probes for maximum low-end FPS.
    // =========================================================================
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 100


        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag

            #pragma shader_feature_local _ _EMISSION _EMISSION_ON
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float3 positionOS : POSITION;
                half3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                float2 staticLightmapUV : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 3);
                half fog : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                OUTPUT_LIGHTMAP_UV(v.staticLightmapUV, unity_LightmapST, o.staticLightmapUV);
                OUTPUT_SH(o.normalWS, o.vertexSH);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 baseSample = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                #if defined(_ALPHATEST_ON)
                clip(baseSample.a * _BaseColor.a - _Cutoff);
                #endif

                half3 albedo = baseSample.rgb * _BaseColor.rgb;
                half3 n = normalize(i.normalWS);
                half3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = saturate(dot(n, sun.direction));
                half3 gi = SAMPLE_GI(i.staticLightmapUV, i.vertexSH, n);
                half3 diffuse = albedo * (1.0h - _Metallic * 0.72h);
                half3 col = diffuse * (gi + sun.color * (ndl * sun.shadowAttenuation));

                // Cheap Blinn-Phong highlight for specular readability on Low tier
                half3 h = normalize(sun.direction + viewDir);
                half power = exp2(_Smoothness * 7.0h + 1.0h);
                half3 f0 = lerp(0.04h, albedo, _Metallic);
                col += sun.color * f0 * pow(saturate(dot(n, h)), power) * (power * 0.05h) * ndl * sun.shadowAttenuation;

                #if defined(_EMISSION_ON) || defined(_EMISSION)
                col += _EmissionColor.rgb * lerp(1.0h, max(1.0h, _EmissionNightBoost), saturate(_WorldKitNight));
                #endif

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

            float3 _LightDirection;
            float3 _LightPosition;

            struct A { float3 p : POSITION; half3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; };

            V ShadowVert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.p);
                float3 nws = TransformObjectToWorldNormal(v.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 dir = normalize(_LightPosition - ws);
                #else
                float3 dir = _LightDirection;
                #endif
                o.p = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, nws, dir)));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 ShadowFrag(V i) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return 0;
            }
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

            V DepthVert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.p = TransformObjectToHClip(v.p);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half4 DepthFrag(V i) : SV_Target
            {
                #if defined(_ALPHATEST_ON)
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a * _BaseColor.a - _Cutoff);
                #endif
                return i.p.z;
            }
            ENDHLSL
        }
    }

    Fallback "Universal Render Pipeline/Simple Lit"
}
