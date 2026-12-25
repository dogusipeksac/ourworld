Shader "GRIDROAM/DiveScenery"
{
    // Vertex-coloured sea floor, rock, coral and plants. uv.x = sway weight, uv.y = sway phase.
    Properties { _Grain ("Grain", Float) = 1 }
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
                float _Grain;
            CBUFFER_END
            struct Varyings { float4 clip : SV_POSITION; half3 tint : TEXCOORD0; float4 world : TEXCOORD1; half3 normal : TEXCOORD2; };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, half4 color : COLOR, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(position);
                float t = _Time.y;
                world.xz += uv.x * float2(sin(t * 1.1 + uv.y + world.x * .35), .6 * cos(t * .83 + uv.y * 1.7 + world.z * .3));
                o.clip = TransformWorldToHClip(world);
                o.world = float4(world, o.clip.z);          // fog per pixel: the flat sea bed is one huge quad
                o.normal = TransformObjectToWorldNormal(normal);
                o.tint = color.rgb;
                return o;
            }
            float Hash(float2 p) { p = frac(p * float2(123.34, 345.45)); p += dot(p, p + 34.345); return frac(p.x * p.y); }
            float Value(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }
            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(i.normal) * (front ? 1 : -1);
                // Ripples combed into sand, blotches on rock: detail without textures.
                float2 p = i.world.xz + i.world.y * float2(.7, .4);
                half flat01 = smoothstep(.8h, .97h, n.y);
                half blotch = Value(p * 1.6) * .6 + Value(p * 6.3) * .4;
                half ripple = sin(p.x * 7.5 + p.y * 2.2 + Value(p * .7) * 7) * .5 + .5;
                half detail = lerp(.62h + .7h * blotch, .84h + .2h * ripple * blotch + .1h * blotch, flat01);
                half3 col = i.tint * lerp(1, detail, _Grain);
                return half4(MixFog(DiveLit(col, n, i.world.xyz), ComputeFogFactor(i.world.w)), 1);
            }
            ENDHLSL
        }
    }
}
