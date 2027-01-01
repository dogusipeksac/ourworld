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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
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
                half3 sun : TEXCOORD2;
                float3 world : TEXCOORD3;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(position);
                Light sun = GetMainLight();
                half3 n = TransformObjectToWorldNormal(normal);
                half3 fill = max(.055h, SampleSH(n)) + sun.color*.16h;
                // Same palette rule as the world kit: strong hues fade towards grey.
                half3 c = color.rgb; half hi = max(c.r,max(c.g,c.b)), lo = min(c.r,min(c.g,c.b));
                c = lerp(c,dot(c,half3(.2126h,.7152h,.0722h)).xxx,.42h*smoothstep(.30h,.85h,(hi-lo)/max(hi,.001h)))*.94h;
                o.tintFog = half4(c*fill,ComputeFogFactor(o.clip.z));
                o.sun = c*sun.color*(saturate(dot(n,sun.direction))*.65h);
                o.world = TransformObjectToWorld(position);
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
                half shade = 1;
                #if defined(_MAIN_LIGHT_SHADOWS) || defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                shade = GetMainLight(TransformWorldToShadowCoord(i.world)).shadowAttenuation;
                #endif
                return half4(MixFog(tex*(i.tintFog.rgb+i.sun*shade),i.tintFog.w),1);
            }
            ENDHLSL
        }
    }
}
