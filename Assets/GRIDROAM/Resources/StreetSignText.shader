Shader "GRIDROAM/StreetSignText"
{
    Properties
    {
        _MainTex ("Font Texture", 2D) = "white" {}
        _Color ("Text Color", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Pass
        {
            Cull Back
            ZTest LEqual
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                half4  color      : COLOR;
                float2 uv         : TEXCOORD0;
            };

            struct Varyings
            {
                float4 clip  : SV_POSITION;
                half4  color : COLOR;
                float2 uv    : TEXCOORD0;
                half   fog   : TEXCOORD1;
            };

            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.clip  = TransformObjectToHClip(i.positionOS);
                o.color = i.color * _Color;
                o.uv    = i.uv;
                o.fog   = (half)ComputeFogFactor(o.clip.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half alpha = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * i.color.a;
                clip(alpha - 0.02h);
                half3 col = MixFog(i.color.rgb, i.fog);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
