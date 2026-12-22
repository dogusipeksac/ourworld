Shader "OurWorld/AgroCrop"
{
    // Instanced plants. Vertex colour: r bend weight, g part (0 leaf, .5 ear or bark, 1 fruit), b shade.
    Properties { _Leaf ("Leaf", Color) = (.3,.5,.2,1) _Ripe ("Ripe", Color) = (.8,.7,.3,1) _Fruit ("Fruit", Color) = (.8,.1,.1,1) _Ripen ("Ripeness", Range(0,1)) = 0 _Wind ("Wind", Float) = .3 _Bark ("Second part is bark", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+10" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Leaf, _Ripe, _Fruit; float _Ripen, _Wind, _Bark;
        CBUFFER_END
        struct A { float4 v : POSITION; float3 n : NORMAL; float4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        struct V { float4 p : SV_POSITION; float3 n : TEXCOORD0; float3 wp : TEXCOORD1; float4 c : COLOR; float fog : TEXCOORD2; };
        float3 bend(float3 wp, float w)
        {
            float t = _Time.y, gust = sin(t * 1.1 + wp.x * .11 + wp.z * .07) * .5 + .5, a = sin(t * 2.6 + wp.x * .9 + wp.z * 1.3) * .5 + sin(t * 4.3 + wp.z * 2.1) * .25;
            wp.xz += float2(.9, .45) * (gust * .55 + a * .35) * _Wind * w * w * .28; return wp;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); o.wp = bend(TransformObjectToWorld(i.v.xyz), i.c.r); o.p = TransformWorldToHClip(o.wp); o.n = TransformObjectToWorldNormal(i.n); o.c = i.c; o.fog = ComputeFogFactor(o.p.z);
                if (i.c.g > .8 && _Ripen < .45) o.p = float4(0, 0, -10, 1); // no fruit yet
                return o;
            }
            half4 frag(V i, bool face : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.n); if (!face) n = -n; n = normalize(n + float3(0, .5, 0));
                float ripe = smoothstep(.6, 1, _Ripen); float3 col = lerp(_Leaf.rgb, _Ripe.rgb, ripe * (.75 + .25 * i.c.b));
                if (i.c.g > .8) col = lerp(_Leaf.rgb * 1.1, _Fruit.rgb, smoothstep(.5, .92, _Ripen)); else if (i.c.g > .3) col = _Bark > .5 ? float3(.22, .16, .11) : lerp(_Leaf.rgb * 1.1, _Ripe.rgb * 1.12, smoothstep(.45, .9, _Ripen));
                col *= .62 + .5 * i.c.b; if (_Bark < .5) col *= lerp(.55, 1.05, saturate(i.c.r * 1.3 + .1));
                Light l = GetMainLight(TransformWorldToShadowCoord(i.wp)); float nl = dot(n, l.direction), back = saturate(-nl) * .35 * step(i.c.g, .3);
                float3 c = col * (l.color * (saturate(nl * .75 + .25) + back) * l.shadowAttenuation + SampleSH(n));
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" } ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            float3 _LightDirection;
            float4 vert(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i); float3 wp = bend(TransformObjectToWorld(i.v.xyz), i.c.r); float4 p = TransformWorldToHClip(ApplyShadowBias(wp, TransformObjectToWorldNormal(i.n), _LightDirection));
                #if UNITY_REVERSED_Z
                p.z = min(p.z, UNITY_NEAR_CLIP_VALUE);
                #else
                p.z = max(p.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return p;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" } ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            float4 vert(A i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); return TransformWorldToHClip(bend(TransformObjectToWorld(i.v.xyz), i.c.r)); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
