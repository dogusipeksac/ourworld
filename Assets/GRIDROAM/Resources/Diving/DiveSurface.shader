Shader "GRIDROAM/DiveSurface"
{
    // The water surface seen from below: a bright window straight up, a dark mirror toward the horizon.
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+10" }
        Pass
        {
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float _DiveDay;
            struct Varyings { float4 clip : SV_POSITION; float3 world : TEXCOORD0; };
            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                o.clip = TransformWorldToHClip(o.world);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.world.xz; float t = _Time.y;
                float2 s = float2(cos(p.x * .9 + p.y * .35 + t * 1.3) + .6 * cos(p.x * 2.3 - p.y * 1.1 - t * 1.9) + .35 * cos(p.x * 4.9 + p.y * 3.7 + t * 2.7),
                                  sin(p.y * .8 - p.x * .3 - t * 1.1) + .6 * sin(p.y * 2.1 + p.x * 1.4 + t * 1.7) + .35 * sin(p.y * 5.3 - p.x * 3.1 - t * 2.4)) * .075;
                half3 n = normalize(half3(s.x, 1, s.y));
                half3 up = -normalize(GetWorldSpaceViewDir(i.world));
                half c = saturate(dot(up, n));
                half window = smoothstep(.62h, .74h, c);              // Snell: 48.6 degrees from vertical
                Light sun = GetMainLight();
                half3 amb = SampleSH(half3(0, 1, 0));
                half3 sky = amb * .3h + half3(.42h, .82h, .92h) * (.1h + .95h * _DiveDay);
                half3 mirror = unity_FogColor.rgb * .85h;
                half3 col = lerp(mirror, sky, window);
                col += sun.color * (pow(saturate(dot(refract(up, -n, 1.33), sun.direction) * -1), 40) + pow(saturate(dot(up + half3(s.x, 0, s.y) * 2, sun.direction)), 60) * 2.2h) * window;
                col += sun.color * smoothstep(.17, .2, abs(s.x + s.y)) * .22h * saturate(c * 1.5h);
                return half4(MixFog(col, ComputeFogFactor(TransformWorldToHClip(i.world).z)), 1);
            }
            ENDHLSL
        }
    }
}
