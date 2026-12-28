// Grass and asphalt. Projected from above in world metres, so every ground mesh lines up and no mesh needs its own UVs.
// Two scales plus slow noise hide the tiling; the noise is the plaster channel of the WorldKit detail texture (no new texture).
Shader "GRIDROAM/Ground"
{
    Properties
    {
        _BaseMap("Albedo", 2D) = "white" {}
        [NoScaleOffset] _SecondMap("Dry / worn albedo", 2D) = "white" {}
        [NoScaleOffset] _BumpMap("Normal", 2D) = "bump" {}
        [NoScaleOffset] _NoiseMap("Noise (R)", 2D) = "gray" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
        _SecondColor("Second tint", Color) = (1,1,1,1)
        _BumpScale("Normal strength", Float) = 0.6
        _Smoothness("Smoothness", Range(0,1)) = 0.12
        _Metallic("Metallic", Range(0,1)) = 0
        _Metres("Metres per tile", Float) = 3
        _Asphalt("Asphalt", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor, _SecondColor;
            half _BumpScale, _Smoothness, _Metallic, _Asphalt;
            float _Metres;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "../GridroamLit.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_SecondMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_NoiseMap); SAMPLER(sampler_NoiseMap);
            struct Attributes { float3 p : POSITION; half3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; half4 nFog : TEXCOORD1; };

            Varyings Vert(Attributes v)
            {
                Varyings o; UNITY_SETUP_INSTANCE_ID(v);
                o.ws = TransformObjectToWorld(v.p);
                o.cs = TransformWorldToHClip(o.ws);
                o.nFog = half4(TransformObjectToWorldNormal(v.n), ComputeFogFactor(o.cs.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float2 uv = i.ws.xz / _Metres;
                float3 toEye = GetCameraPositionWS() - i.ws;
                half dist = length(toEye);
                half3 view = toEye / max(dist, 1e-3);
                half3 geo = normalize(i.nFog.xyz);

                half slow = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, i.ws.xz * .0057).r;
                half mid = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, i.ws.zx * .041 + .37).r;
                half3 a = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                half3 col; half smooth = _Smoothness; half bump = _BumpScale;
                half rainWet = _WorldRich > .5h ? saturate(_GlobalWetness) : 0.0h;
                if (_Asphalt < .5h)
                {
                    // Turned second scale for the dry layer, so the two patterns never repeat together.
                    float2 uv2 = float2(uv.x * .809 - uv.y * .588, uv.x * .588 + uv.y * .809) * .43;
                    half3 b = SAMPLE_TEXTURE2D(_SecondMap, sampler_BaseMap, uv2).rgb;
                    half dry = smoothstep(.40h, .72h, slow * .55h + mid * .45h);
                    col = lerp(a * _BaseColor.rgb, b * _SecondColor.rgb, .22h + .56h * dry);
                    col *= .80h + .42h * mid;
                    // Blades seen from the side catch more light than soil seen from above.
                    half graze = 1.0h - saturate(dot(geo, view));
                    col *= 1.0h + .22h * graze * graze;
                    if (rainWet > .01h)
                    {
                        col *= 1.0h - .16h * rainWet;
                        smooth = max(smooth, .44h * rainWet);
                    }
                }
                else
                {
                    col = a * _BaseColor.rgb;
                    col *= .84h + .20h * mid + .12h * slow;                 // sun-bleached and patched areas
                    if (_WorldRich > .5h && dist < 60.0h)
                    {
                        // Hairline cracks along the ridge of the noise, only in worn areas; tar-filled ones shine a little.
                        half c1 = SAMPLE_TEXTURE2D(_NoiseMap, sampler_NoiseMap, i.ws.xz * .083).r;
                        half fade = saturate(1.6h - dist * .03h);
                        half crack = (1.0h - smoothstep(.0h, .014h, abs(c1 - .5h))) * smoothstep(.50h, .66h, slow) * fade;
                        col *= 1.0h - .45h * crack;
                        smooth += .12h * crack;
                    }
                    smooth += (.5h - mid) * .10h;
                    if (rainWet > .01h)
                    {
                        half puddle = smoothstep(.38h, .68h, slow * .62h + (1.0h - mid) * .38h) * rainWet;
                        col *= 1.0h - (.30h * rainWet + .12h * puddle);
                        smooth = lerp(smooth, .90h, .46h * rainWet + .44h * puddle);
                        bump *= 1.0h - .58h * puddle;
                    }
                }

                half3 t = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), bump);
                half3 n = normalize(geo + half3(t.x, 0, t.y));

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.ws));
                half ndl = saturate(dot(n, sun.direction));
                half3 light = SampleSH(n) + sun.color * (ndl * sun.shadowAttenuation) + LampLight(i.ws, i.cs, n, view);
                half3 o = col * light;
                half gloss = exp2(smooth * 9.0h + 1.0h);
                o += sun.color * (.04h * gloss * .08h * pow(saturate(dot(n, normalize(sun.direction + view))), gloss) * ndl * sun.shadowAttenuation);
                half wet = saturate(smooth * 3.0h - 1.0h);
                if (wet > .0h)
                {
                    half fres = .04h + .96h * pow(1.0h - saturate(dot(geo, view)), 5.0h);
                    o += GlossyEnvironmentReflection(reflect(-view, n), 1.0h - smooth, 1.0h) * (fres * wet);
                }
                return half4(MixFog(o, i.nFog.w), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 V(float3 p : POSITION, half3 n : NORMAL) : SV_POSITION
            { return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(p), TransformObjectToWorldNormal(n), _LightDirection))); }
            half4 F() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex V
            #pragma fragment F
            float4 V(float3 p : POSITION) : SV_POSITION { return TransformObjectToHClip(p); }
            half4 F(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
}
