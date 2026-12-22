Shader "OurWorld/AgroSoil"
{
    // Field ground. One texel per 2 m cell: soil state, moisture, weeds, canopy cover.
    Properties { [NoScaleOffset] _Cells ("state moisture weeds cover", 2D) = "black" {} _Size ("cells x z", Vector) = (17,14,0,0) _Snow ("Snow", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry+1" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Cells); SAMPLER(sampler_Cells);
            CBUFFER_START(UnityPerMaterial)
                float4 _Size; float _Snow;
            CBUFFER_END
            struct A { float4 v : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; float3 wp : TEXCOORD1; float fog : TEXCOORD2; };
            V vert(A i) { V o; o.wp = TransformObjectToWorld(i.v.xyz); o.p = TransformWorldToHClip(o.wp); o.uv = i.uv; o.fog = ComputeFogFactor(o.p.z); return o; }
            float hash(float2 p) { p = frac(p * float2(123.34, 345.45)); p += dot(p, p + 34.345); return frac(p.x * p.y); }
            float noise(float2 p) { float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f); return lerp(lerp(hash(i), hash(i + float2(1,0)), f.x), lerp(hash(i + float2(0,1)), hash(i + float2(1,1)), f.x), f.y); }
            float state(float2 c, float want) { float2 t = (clamp(floor(c), 0, _Size.xy - 1) + .5) / _Size.xy; return step(abs(SAMPLE_TEXTURE2D_LOD(_Cells, sampler_Cells, t, 0).r * 4 - want), .3); }
            // Soft, ragged border between worked and unworked ground.
            float share(float2 cell, float want) { float2 c = cell - .5, f = smoothstep(.3, .7, frac(c)); c = floor(c) + .5; return lerp(lerp(state(c, want), state(c + float2(1,0), want), f.x), lerp(state(c + float2(0,1), want), state(c + float2(1,1), want), f.x), f.y); }
            float relief(float2 m, float plow, float rows, float clods) { return plow * (sin(m.x * 14.5 + noise(m * 1.3) * 1.2) * .5 + noise(m * 9) * .6) + rows * (sin(m.x * 25.1) * .3 + noise(m * 14) * .18) + clods * noise(m * 6) * .35; }
            half4 frag(V i) : SV_Target
            {
                float2 m = i.wp.xz, cell = i.uv * _Size.xy + (float2(noise(m * 1.7), noise(m * 1.7 + 40)) - .5) * .5;
                float4 d = SAMPLE_TEXTURE2D(_Cells, sampler_Cells, i.uv);
                float plow = share(cell, 1), fine = share(cell, 2), sown = share(cell, 3), swath = share(cell, 4), old = saturate(1 - plow - fine - sown - swath);
                float far = saturate(length(_WorldSpaceCameraPos - i.wp) / 60), rows = (fine * .35 + sown) * (1 - far * .7), pl = plow * (1 - far * .6);
                float e = .03, h = relief(m, pl, rows, old), hx = relief(m + float2(e, 0), pl, rows, old), hz = relief(m + float2(0, e), pl, rows, old);
                float3 n = normalize(float3(-(hx - h) * .9, 1, -(hz - h) * .9) * float3(1, .35 / .35, 1) * float3(1, 1.6, 1));
                float big = noise(m * .23), small = noise(m * 5);
                float3 dirt = lerp(float3(.235, .16, .10), float3(.31, .22, .145), big) * (.82 + .3 * small);
                float3 col = dirt * (plow * .78 + (fine + sown) * 1.02 + swath * 1.02) + lerp(dirt * 1.25, float3(.36, .33, .17), .45 + .3 * small) * old;
                col = lerp(col, float3(.62, .52, .26) * (.75 + .4 * small), swath * .6 * step(.45, noise(m * float2(9, 2))));
                col *= .9 + .25 * h * (plow + rows * .6);
                col = lerp(col, float3(.15, .23, .07) * (.7 + .6 * small), saturate(d.b * 1.5 - .15) * smoothstep(.25, .75, noise(m * 2.6) + d.b * .6));
                float wet = saturate(d.g * 1.25 - .15); col *= lerp(1.12, .52, wet); col *= 1 - .45 * d.a;
                col = lerp(col, float3(.86, .89, .93), _Snow * saturate(.55 + noise(m * 1.1)));
                Light l = GetMainLight(TransformWorldToShadowCoord(i.wp)); float nl = saturate(dot(n, l.direction));
                float3 v = normalize(_WorldSpaceCameraPos - i.wp); float spec = pow(saturate(dot(n, normalize(v + l.direction))), 40) * wet * .22;
                float3 c = col * (l.color * nl * l.shadowAttenuation + SampleSH(n)) + spec * l.color * l.shadowAttenuation;
                return half4(MixFog(c, i.fog), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" } ColorMask 0 Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Size; float _Snow;
            CBUFFER_END
            float4 vert(float4 v : POSITION) : SV_POSITION { return TransformObjectToHClip(v.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
