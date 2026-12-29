Shader "GRIDROAM/AtlasExterior"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half _WorldKitNight;

            struct Attributes
            {
                float3 p : POSITION;
                float3 normal : NORMAL;
                half4 c : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 tile : TEXCOORD0;
                half4 tint : TEXCOORD1;
                half fog : TEXCOORD2;
                float3 ws : TEXCOORD3;
                half3 n : TEXCOORD4;
            };

            // Vertex alpha selects painted metal, perforated aluminium, glazing or signage.
            Varyings Vert(Attributes a)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(a);
                o.ws = TransformObjectToWorld(a.p);
                o.clip = TransformWorldToHClip(o.ws);
                o.fog = ComputeFogFactor(o.clip.z);
                o.tile = float2(abs(a.normal.x) > 0.7 ? a.p.z : a.p.x, a.p.y);
                half3 n = TransformObjectToWorldNormal(a.normal);
                o.n = n;
                Light sun = GetMainLight();
                half3 fill = max(0.065h, SampleSH(n)) + sun.color * 0.21h;
                half3 lit = min(1.12h, fill + sun.color * saturate(dot(n, sun.direction)) * 0.68h);
                if (a.c.a < 0.15h) lit = max(lit, 0.92h);
                if (a.c.a > 0.75h && a.p.y > 20.0 && n.y < -0.5h)
                    lit *= 0.72h + 0.26h * saturate((-a.p.z - 16.0) * 0.13);
                o.tint = half4(a.c.rgb * lit, a.c.a);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 col = i.tint.rgb;
                half3 n = normalize(i.n);
                half3 v = GetWorldSpaceNormalizeViewDir(i.ws);

                if (i.tint.a > 0.15h && i.tint.a < 0.35h)
                {
                    // Perforated aluminium facade screen
                    float2 uv = i.tile * 5.4;
                    float2 d = frac(uv) - 0.5;
                    float w = clamp(fwidth(uv.x) + fwidth(uv.y), 0.015, 1.0);
                    half holes = 1.0h - smoothstep(0.055 - w * 0.11, 0.055 + w * 0.11, dot(d, d));
                    col *= 1.0h - 0.85h * lerp(holes, 0.17h, smoothstep(0.38, 1.0, w));
                }
                else if (i.tint.a > 0.35h && i.tint.a < 0.65h)
                {
                    // Curtain wall architectural glazing with time-of-day Reflection Probe + subtle warm mall interior glow at night
                    half edge = 1.0h - saturate(dot(n, v));
                    half3 ray = reflect(-v, n);
                    half dayMask = 1.0h - saturate(_WorldKitNight);
                    half sky = smoothstep(0.04h, 0.42h, ray.y + ray.x * 0.12h);
                    half3 fallbackRefl = lerp(half3(0.025h, 0.030h, 0.045h), half3(0.28h, 0.39h, 0.52h) * max(0.18h, dayMask), sky);
                    half3 envRefl = lerp(fallbackRefl, min(GlossyEnvironmentReflection(ray, 0.14h, 1.0h), 2.0h), 0.68h);
                    half fres = 0.14h + 0.58h * edge * edge;
                    col = col * (0.64h + 0.30h * sky * dayMask) + envRefl * fres;

                    // Subtle multi-floor warm mall interior band glow at dusk/night
                    half floorBand = smoothstep(0.22h, 0.48h, frac(i.tile.y * 0.24)) * (1.0h - smoothstep(0.75h, 0.92h, frac(i.tile.y * 0.24)));
                    col += half3(0.95h, 0.72h, 0.42h) * floorBand * saturate(_WorldKitNight) * 0.34h;
                }
                else if (i.tint.a > 0.65h)
                {
                    // Painted structural steel columns & metal fascia: subtle crisp specular highlight
                    Light sun = GetMainLight();
                    half3 h = normalize(sun.direction + v);
                    half spec = pow(saturate(dot(n, h)), 48.0h) * saturate(dot(n, sun.direction)) * 0.24h;
                    col += sun.color * spec;
                }

                return half4(MixFog(col, i.fog), 1.0h);
            }
            ENDHLSL
        }
    }
}
