Shader "GRIDROAM/FishBody"
{
    // Vertex-coloured fish that swims by bending in the vertex shader. Drawn just after the water surface (which
    // writes no depth), fading out with depth so it reads as a shape under water and solid once lifted out.
    Properties
    {
        _WaterY ("Water height", Float) = 0
        _Fade ("Underwater opacity", Float) = 1
        _Swim ("Phase, amplitude, bend, gold", Vector) = (0,0.05,0,0)
        _Murk ("Water tint", Color) = (0.08,0.22,0.22,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-9" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Swim;
                half4 _Murk;
                float _WaterY;
                float _Fade;
            CBUFFER_END
            struct Varyings
            {
                float4 clip : SV_POSITION;
                half4 tintFog : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float along = uv.x;                                  // 0 nose, 1 tail
                float wave = sin(along * 5.2 - _Swim.x) * _Swim.y * (.12 + along * along);
                position.x += wave + _Swim.z * (along - .35) * (along - .35);
                o.world = TransformObjectToWorld(position);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                half3 gold = dot(color.rgb, half3(.35,.5,.15)) * half3(1.9,1.15,.28);
                o.tintFog = half4(lerp(color.rgb, gold, _Swim.w), ComputeFogFactor(o.clip.z));
                return o;
            }
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(i.normal) * (front ? 1 : -1);
                Light sun = GetMainLight();
                half3 view = normalize(GetWorldSpaceViewDir(i.world));
                half3 light = max(.06h, SampleSH(n)) + sun.color * (.14h + .62h * saturate(dot(n, sun.direction)));
                half shine = pow(saturate(dot(n, normalize(sun.direction + view))), 34) * .55h;
                half3 lit = i.tintFog.rgb * light + shine * sun.color;
                float under = smoothstep(.01, -.05, i.world.y - _WaterY);
                half3 wet = lerp(lit, _Murk.rgb * (SampleSH(half3(0,1,0)) + sun.color * .5h), .38h * under);
                return half4(MixFog(wet, i.tintFog.w), lerp(1, _Fade, under));
            }
            ENDHLSL
        }
    }
}
