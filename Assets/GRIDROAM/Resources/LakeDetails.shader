Shader "GRIDROAM/LakeDetails"
{
    Properties { _BaseMap ("Albedo", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 tintFog : TEXCOORD1;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(position);
                Light sun = GetMainLight();
                half3 n = TransformObjectToWorldNormal(normal);
                half3 fill = max(.055h, SampleSH(n)) + sun.color*.16h;
                o.tintFog = half4(color.rgb*(fill+sun.color*saturate(dot(n,sun.direction))*.65h),ComputeFogFactor(o.clip.z));
                o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(i.clip);
                #endif
                half3 tex = SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv).rgb;
                tex = lerp(tex,dot(tex,half3(.3,.58,.12)).xxx,.48h);
                return half4(MixFog(tex*i.tintFog.rgb,i.tintFog.w),1);
            }
            ENDHLSL
        }
    }
}
