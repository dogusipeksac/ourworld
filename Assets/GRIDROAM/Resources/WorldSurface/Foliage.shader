// Leaves and grass on alpha cards. Vertex colour R = how far the wind moves it, G = shade inside the crown.
Shader "GRIDROAM/Foliage"
{
    Properties
    {
        _BaseMap("Albedo", 2D) = "white" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _Cutoff("Cutoff", Range(0,1)) = 0.4
        _Wind("Wind", Float) = 0.12
        _Through("Light through leaves", Range(0,1)) = 0.3
    }

    // =========================================================================
    // SUBSHADER LOD 200 — MEDIUM / HIGH / ULTRA (Wind + SSS + Waxy Specular)
    // =========================================================================
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        LOD 200
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Cutoff, _Wind, _Through;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        float3 Swayed(float3 ws, half w)
        {
            float t = _Time.y, k = dot(ws.xz, float2(0.21, 0.17));
            float lean = sin(t * 0.9 + k) * 0.6 + sin(t * 2.1 + k * 2.7) * 0.25;
            float quick = sin(t * 5.3 + dot(ws, float3(2.1, 1.7, 2.6))) * 0.22;
            ws.xz += float2(0.82, 0.57) * ((lean + quick) * _Wind * w * w);
            ws.y += quick * _Wind * 0.5 * w;
            return ws;
        }
        ENDHLSL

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
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #include "../GridroamLit.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Attributes { float3 p : POSITION; half3 n : NORMAL; half4 c : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; half3 aoFogHue : TEXCOORD3; };

            Varyings Vert(Attributes v)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(v);
                o.ws = Swayed(TransformObjectToWorld(v.p), v.c.r);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.n);
                o.uv = v.uv;
                float3 root = GetObjectToWorldMatrix()._m03_m13_m23;
                o.aoFogHue = half3(v.c.g, ComputeFogFactor(o.cs.z), frac(dot(root.xz, float2(0.173, 0.419))));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(i.cs);
                #endif
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(t.a - _Cutoff);
                half ao = i.aoFogHue.x;
                half3 col = t.rgb * _BaseColor.rgb * lerp(half3(0.78h, 0.93h, 0.84h), half3(1.06h, 0.99h, 0.82h), i.aoFogHue.z);
                half rainWet = _WorldRich > 0.5h ? saturate(_GlobalWetness) : 0.0h;
                col *= 1.0h - 0.14h * rainWet;

                half3 n = normalize(i.n);
                half3 view = GetWorldSpaceNormalizeViewDir(i.ws);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half shadow = sun.shadowAttenuation;
                half wrap = saturate(dot(n, sun.direction) * 0.72h + 0.28h);
                half through = pow(saturate(dot(-view, sun.direction)), 2.8h) * (_Through * 1.18h);
                half3 light = SampleSH(n) * ao + sun.color * (wrap * shadow * lerp(0.52h, 1.0h, ao)) + LampLight(i.ws, i.cs, n, view);
                half3 o = col * light + col * half3(1.28h, 1.18h, 0.42h) * sun.color * (through * shadow * ao);

                // Subtle waxy sunlit leaf specular sheen (boosted during rain)
                if (_WorldRich > 0.5h)
                {
                    half3 hVec = normalize(sun.direction + view);
                    half ndh = saturate(dot(n, hVec));
                    half waxPower = lerp(18.0h, 42.0h, rainWet);
                    half waxStrength = lerp(0.08h, 0.24h, rainWet);
                    o += sun.color * pow(ndh, waxPower) * waxStrength * shadow * ao;
                }

                return half4(MixFog(o, i.aoFogHue.y), 1.0h);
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
            struct A { float3 p : POSITION; half3 n : NORMAL; half4 c : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct O { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            O V(A v)
            {
                O o; UNITY_SETUP_INSTANCE_ID(v);
                o.cs = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(Swayed(TransformObjectToWorld(v.p), v.c.r), TransformObjectToWorldNormal(v.n), _LightDirection)));
                o.uv = v.uv; return o;
            }
            half4 F(O i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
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
            struct A { float3 p : POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct O { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            O V(A v) { O o; UNITY_SETUP_INSTANCE_ID(v); o.cs = TransformWorldToHClip(Swayed(TransformObjectToWorld(v.p), v.c.r)); o.uv = v.uv; return o; }
            half4 F(O i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return i.cs.z; }
            ENDHLSL
        }
    }

    // =========================================================================
    // SUBSHADER LOD 100 — LOW (Static Cutout + Wrapped Sun, Zero SSS/Spec ALU)
    // =========================================================================
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        LOD 100
        Cull Off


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

            struct Attributes { float3 p : POSITION; half3 n : NORMAL; half4 c : COLOR; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half3 n : TEXCOORD1; float2 uv : TEXCOORD2; half2 aoFog : TEXCOORD3; };

            Varyings Vert(Attributes v)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(v);
                o.ws = TransformObjectToWorld(v.p);
                o.cs = TransformWorldToHClip(o.ws);
                o.n = TransformObjectToWorldNormal(v.n);
                o.uv = v.uv;
                o.aoFog = half2(v.c.g, ComputeFogFactor(o.cs.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(t.a - _Cutoff);
                half3 n = normalize(i.n);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half wrap = saturate(dot(n, sun.direction) * 0.72h + 0.28h);
                half3 lit = SampleSH(n) * i.aoFog.x + sun.color * (wrap * sun.shadowAttenuation);
                return half4(MixFog(t.rgb * _BaseColor.rgb * lit, i.aoFog.y), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCasterLow"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct A { float3 p : POSITION; half3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct O { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            O V(A v) { O o; UNITY_SETUP_INSTANCE_ID(v); o.cs = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(v.p), TransformObjectToWorldNormal(v.n), _LightDirection))); o.uv = v.uv; return o; }
            half4 F(O i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnlyLow"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #pragma multi_compile_instancing
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct O { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            O V(A v) { O o; UNITY_SETUP_INSTANCE_ID(v); o.cs = TransformObjectToHClip(v.p); o.uv = v.uv; return o; }
            half4 F(O i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return i.cs.z; }
            ENDHLSL
        }
    }
}
