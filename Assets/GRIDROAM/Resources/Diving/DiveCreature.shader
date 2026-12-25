Shader "GRIDROAM/DiveCreature"
{
    // Same body as FishBody (bends in the vertex shader) but opaque and lit by the water around it.
    Properties
    {
        _WaterY ("Water height", Float) = 0
        _Fade ("Unused", Float) = 1
        _Swim ("Phase, amplitude, bend, gold", Vector) = (0,0,0,0)
        _Vertical ("Vertical tail motion", Float) = 0
        _Alpha ("Opacity", Float) = 1
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "DiveLight.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Swim;
                half4 _Tint;
                float _WaterY, _Fade, _Alpha, _Vertical;
            CBUFFER_END
            struct Varyings { float4 clip : SV_POSITION; half4 tint : TEXCOORD0; float3 world : TEXCOORD1; half3 normal : TEXCOORD2; };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float along = uv.x;
                float wave = sin(along * 5.2 - _Swim.x) * _Swim.y * (.12 + along * along) + _Swim.z * (along - .35) * (along - .35);
                position.xy += wave * float2(1.0 - _Vertical, _Vertical);
                o.world = TransformObjectToWorld(position);
                o.clip = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(normal);
                half3 gold = dot(color.rgb, half3(.35,.5,.15)) * half3(1.9,1.15,.28);
                o.tint = half4(lerp(color.rgb * _Tint.rgb, gold, _Swim.w), ComputeFogFactor(o.clip.z));
                return o;
            }
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(i.normal) * (front ? 1 : -1);
                half3 v = normalize(GetWorldSpaceViewDir(i.world));
                half sheen = pow(saturate(dot(n, normalize(v + half3(0, 1, 0)))), 18) * .2h;
                half3 col = DiveLit(i.tint.rgb + sheen, n, i.world);
                return half4(MixFog(col, i.tint.w), 1);
            }
            ENDHLSL
        }
    }
}
