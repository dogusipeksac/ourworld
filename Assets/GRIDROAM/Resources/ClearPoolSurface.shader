// Small clear pools and fountains: tiled floor seen through moving water, light net, sky reflection.
// Decorative basins simulate a floor. Swimming pools reveal the actual tiles and swimmers.
Shader "GRIDROAM/ClearPoolSurface"
{
    Properties
    {
        _Size ("Pool size in metres (u, v)", Vector) = (4, 4, 0, 0)
        _WriteDepth ("Decorative basin", Float) = 1
        _Depth ("Apparent depth", Float) = 0.7
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite [_WriteDepth]
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "GridroamSea.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Size;
            float _Depth;
            CBUFFER_END

            struct Varyings
            {
                float4 clip  : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 uvFog : TEXCOORD1;
                half face : TEXCOORD2;
            };

            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0, float3 normal : NORMAL)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.clip  = TransformWorldToHClip(o.world);
                o.face = TransformObjectToWorldNormal(normal).y;
                o.uvFog = float3(uv, ComputeFogFactor(o.clip.z));
                return o;
            }

            // Thin bright lines where the ripples focus the sun on the floor.
            half LightNet(float2 p, float t)
            {
                p += 0.35 * float2(sin(p.y * 2.1 + t), cos(p.x * 1.9 - t * 0.8));
                half a = abs(sin(p.x * 3.1 + sin(p.y * 2.3 + t * 0.9)));
                half b = abs(sin(p.y * 3.4 + sin(p.x * 2.7 - t * 1.1)));
                half n = 1.0h - min(a, b);
                n *= n; n *= n;
                return n * sqrt(n) * (0.35h + 0.65h * saturate(0.5h + 0.5h * (half)sin(p.x * 1.3 + p.y * 1.7 - t * 0.6)));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (_Size.z > .5) clip(i.face-.5);
                float t = _Time.y;
                float2 p = i.world.xz - floor(unity_ObjectToWorld._m03_m23);
                float2 s = float2(cos(p.x * 3.1 + p.y * 1.3 + t * 1.5) + 0.6 * cos(p.x * 6.7 - p.y * 4.1 - t * 2.1),
                                  cos(p.y * 3.5 - p.x * 1.1 - t * 1.3) + 0.6 * cos(p.y * 7.3 + p.x * 3.7 + t * 1.9)) * 0.035;
                float2 delta = (i.uvFog.xy-.5)*_Size.xy;
                float radius = max(.01,length(delta));
                s += (delta/radius)*(.044*_Size.w*sin(radius*16-t*5.6)/(1+radius*.45));
                s += SwimRipples(i.world.xz);
                half3 n = normalize(half3(s.x, 1.0h, s.y));
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                half3 r = reflect(-v, n);
                half fresnel = 1.0h - saturate(dot(n, v));
                fresnel = fresnel * fresnel * fresnel;

                // Floor, shifted by the refracted view ray.
                float3 ray = refract(-v,n,.7519);
                float2 bend = ray.xz / max(-ray.y,.35) * _Depth + s * .65;
                float2 q = p + bend;
                float2 w = fwidth(q) + 0.012;
                float2 grid = abs(frac(q / 0.4) - 0.5) * 0.4;
                float2 joint = 1.0 - smoothstep(0.0, w, 0.2 - grid);
                half tileFade = saturate(1.0h - (half)max(w.x, w.y) * 7.0h);
                half3 tiles = half3(.16h,.57h,.64h) * (1.0h + 0.22h * (half)max(joint.x, joint.y) * tileFade);

                float2 rim = min(i.uvFog.xy, 1.0 - i.uvFog.xy) * _Size.xy;
                half edge = smoothstep(0.0h, 0.55h, (half)min(rim.x, rim.y));
                half3 body = lerp(half3(.08h,.39h,.45h), tiles * half3(0.62h, 0.94h, 1.0h), edge);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.world));
                half shade = sun.shadowAttenuation;
                half3 amb = max(unity_AmbientSky.rgb, half3(0.04h, 0.06h, 0.11h));
                half3 light = SeaLight(saturate(0.08h + sun.color * (0.62h * shade) + amb * 0.65h));
                body *= light;
                body += sun.color * half3(0.75h, 1.0h, 0.95h) * (LightNet(q, t) * 0.13h * shade * edge);

                half day = saturate(dot(sun.color, half3(0.3h, 0.59h, 0.11h)) * 1.4h);
                if (_Size.z > .5 && v.y < 0) return WaterUnderside(n,v,body,day,i.uvFog.z);
                half3 col = lerp(body, WaterReflection(r,day), .085h + .82h * fresnel);
                half alpha = _Size.z > .5 ? saturate(.36h+.58h*fresnel+.14h*(1-edge)) : 1;
                col += sun.color * (pow(saturate(dot(r, sun.direction)), 300.0h) * 0.9h * shade);
                return half4(MixFog(col, i.uvFog.z), alpha);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Size;
            float _Depth;
            CBUFFER_END
            float4 Vert(float3 position : POSITION) : SV_POSITION { return TransformObjectToHClip(position); }
            half4 Frag(float4 clip : SV_POSITION) : SV_Target { return clip.z; }
            ENDHLSL
        }
    }

    // =========================================================================
    // SUBSHADER LOD 100 — LOW (Fast Mobile Pool Water without Caustic Loop)
    // =========================================================================
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 100
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            ZWrite [_WriteDepth]
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off
            HLSLPROGRAM
            #pragma vertex VertLow
            #pragma fragment FragLow
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "GridroamSea.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float4 _Size;
            float _Depth;
            CBUFFER_END

            struct VaryingsLow
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 fresFogFace : TEXCOORD1;
            };

            VaryingsLow VertLow(float3 position : POSITION, float3 normal : NORMAL)
            {
                VaryingsLow o;
                o.world = TransformObjectToWorld(position);
                o.clip = TransformWorldToHClip(o.world);
                half3 v = GetWorldSpaceNormalizeViewDir(o.world);
                half fres = pow(1.0h - saturate(v.y), 3.0h);
                o.fresFogFace = half3(fres, (half)ComputeFogFactor(o.clip.z), TransformObjectToWorldNormal(normal).y);
                return o;
            }

            half4 FragLow(VaryingsLow i) : SV_Target
            {
                if (_Size.z > 0.5 && i.fresFogFace.z < 0.5h) discard;
                half3 body = half3(0.12h, 0.52h, 0.60h);
                Light sun = GetMainLight();
                half3 amb = max(unity_AmbientSky.rgb, half3(0.04h, 0.06h, 0.11h));
                half3 light = SeaLight(saturate(0.10h + sun.color * 0.65h + amb * 0.65h));
                half day = saturate(dot(sun.color, half3(0.3h, 0.59h, 0.11h)) * 1.4h);
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                if (_Size.z > 0.5 && v.y < 0) return WaterUnderside(half3(0, 1, 0), v, body * light, day, i.fresFogFace.y);
                half3 sky = SeaSky(max(v.y, 0.1h), day);
                half3 col = lerp(body * light, sky, 0.10h + 0.72h * i.fresFogFace.x);
                half alpha = _Size.z > 0.5 ? saturate(0.42h + 0.50h * i.fresFogFace.x) : 1.0h;
                return half4(MixFog(col, i.fresFogFace.y), alpha);
            }
            ENDHLSL
        }
    }
}
