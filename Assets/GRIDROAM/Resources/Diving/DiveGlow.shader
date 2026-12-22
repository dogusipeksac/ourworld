Shader "GRIDROAM/DiveGlow"
{
    // Additive light shafts, drifting particles and bubbles (vertex colour alpha, soft edge from uv).
    Properties { _Soft ("0 shaft, 1 dot, 2 bubble", Float) = 0 _Gain ("Gain", Float) = 1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent+20" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha One
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Soft, _Gain;
            CBUFFER_END
            float _DiveSurfaceY;
            struct Varyings { float4 clip : SV_POSITION; half4 tint : COLOR; float2 uv : TEXCOORD0; float3 world : TEXCOORD1; };
            Varyings Vert(float3 position : POSITION, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.clip = TransformWorldToHClip(o.world);
                o.tint = color; o.uv = uv;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                clip(_DiveSurfaceY - i.world.y);     // nothing of this exists above the water
                half a;
                if (_Soft < .5) { half e = sin(i.uv.x * 3.14159); a = e * e * i.uv.y * smoothstep(1, .9, i.uv.y); }
                else
                {
                    half r = length(i.uv - .5) * 2;
                    a = _Soft < 1.5 ? saturate(1 - r) : smoothstep(1, .86, r) * (.18h + smoothstep(.55, .95, r)) + smoothstep(.22, .05, length(i.uv - float2(.34, .68)));
                }
                return half4(i.tint.rgb * _Gain, i.tint.a * a);
            }
            ENDHLSL
        }
    }
}
