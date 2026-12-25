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
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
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
            // Slow lean of the whole crown plus a quick flutter that differs from leaf to leaf.
            float t = _Time.y, k = dot(ws.xz, float2(.21, .17));
            float lean = sin(t * .9 + k) * .6 + sin(t * 2.1 + k * 2.7) * .25;
            float quick = sin(t * 5.3 + dot(ws, float3(2.1, 1.7, 2.6))) * .22;
            ws.xz += float2(.82, .57) * ((lean + quick) * _Wind * w * w);
            ws.y += quick * _Wind * .5 * w;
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
                o.aoFogHue = half3(v.c.g, ComputeFogFactor(o.cs.z), frac(dot(root.xz, float2(.173, .419))));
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
                half3 col = t.rgb * _BaseColor.rgb * lerp(half3(.80h, .92h, .86h), half3(1.04h, 1.0h, .86h), i.aoFogHue.z); // no two trees alike
                half3 n = normalize(i.n);
                half3 view = GetWorldSpaceNormalizeViewDir(i.ws);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half shadow = sun.shadowAttenuation;
                half wrap = saturate(dot(n, sun.direction) * .72h + .28h);
                half through = pow(saturate(dot(-view, sun.direction)), 3.0h) * _Through;
                half3 light = SampleSH(n) * ao + sun.color * (wrap * shadow * lerp(.55h, 1.0h, ao)) + LampLight(i.ws, i.cs, n, view);
                half3 o = col * light + col * half3(1.25h, 1.15h, .45h) * sun.color * (through * shadow * ao);
                return half4(MixFog(o, i.aoFogHue.y), 1);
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
}
