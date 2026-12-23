Shader "GRIDROAM/FountainFlow"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "GridroamSea.hlsl"
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half fog : TEXCOORD2;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.fog = ComputeFogFactor(o.clip.z);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float t = i.world.y*32 + _Time.y*15;
                half3 n = normalize(i.normal);
                n.y += .21*sin(t+n.x*4) + .13*sin(t*2.17+n.z*6);
                n = normalize(n);
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                half3 r = reflect(-v,n);
                Light sun = GetMainLight();
                half edge = 1-saturate(dot(n,v));
                half day = saturate(dot(sun.color,half3(.33,.58,.09)));
                half3 c = WaterReflection(r,day) + WaterGlint(r,sun);
                c += half3(.2,.34,.38)*(.28+day)*edge;
                return half4(MixFog(c,i.fog),.29+.55*edge);
            }
            ENDHLSL
        }
    }
}
