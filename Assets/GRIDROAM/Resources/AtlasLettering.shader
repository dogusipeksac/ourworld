Shader "GRIDROAM/AtlasLettering"
{
    Properties { _MainTex ("Font",2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            struct Varyings { float4 clip:SV_POSITION; float2 uv:TEXCOORD0; half4 color:COLOR; };
            Varyings Vert(float3 p:POSITION, float2 uv:TEXCOORD0, half4 color:COLOR)
            {
                Varyings o;
                o.clip=TransformObjectToHClip(p);
                o.color=half4(SRGBToLinear(color.rgb),color.a);
                o.uv=uv;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                return half4(i.color.rgb,i.color.a*SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv).a);
            }
            ENDHLSL
        }
    }
}
