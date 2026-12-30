Shader "GRIDROAM/Coachwork"
{
    Properties
    {
        [MainColor] _BaseColor("Tint", Color)=(1,1,1,1)
        _Metallic("Metallic", Range(0,1))=0.5
        _Smoothness("Gloss", Range(0,1))=0.85
        _RoadDust("Dust",Range(0,1))=0
        _Pearl("Pearl", Range(0,1))=0
        [HDR] _EmissionColor("Light", Color)=(0,0,0,1)
        _Surface("Glass",Float)=0
        _SrcBlend("Src",Float)=1
        _DstBlend("Dst",Float)=0
        _ZWrite("Depth",Float)=1
        _Cull("Cull",Float)=2
        _Cutoff("Cut",Float)=0
        _BaseMap("Base",2D)="white"{}
    }

    // =========================================================================
    // SUBSHADER LOD 250 — MEDIUM / HIGH / ULTRA (Full Clearcoat + Probes + Flake)
    // =========================================================================
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        LOD 250

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _EmissionColor;
            half _Metallic, _Smoothness, _Pearl, _Surface, _RoadDust;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half _WorldKitNight;
            half _WorldQualityTier;
            half _GlobalWetness;
            half _WorldIndoor;

            struct A
            {
                float4 p : POSITION;
                float3 n : NORMAL;
                half4 c : COLOR;
                float4 spec : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct V
            {
                float4 p : SV_POSITION;
                float3 w : TEXCOORD0;
                half3 n : TEXCOORD1;
                half4 c : COLOR;
                half4 spec : TEXCOORD2;
                float3 local : TEXCOORD3;
                half fog : TEXCOORD4;
                nointerpolation half4 paintTint : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            V Vert(A a)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_TRANSFER_INSTANCE_ID(a, o);
                o.w = TransformObjectToWorld(a.p.xyz);
                o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(a.n);
                o.c = a.c;
                o.spec = a.spec;
                o.local = a.p.xyz;
                o.fog = ComputeFogFactor(o.p.z);
                uint user = unity_RendererUserValue;
                o.paintTint = (user & 0x01000000u) != 0u
                    ? half4(SRGBToLinear(half3(user & 255u, (user >> 8) & 255u, (user >> 16) & 255u) / 255.0h), 1.0h)
                    : half4(0.0h, 0.0h, 0.0h, 0.0h);
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                InputData d = (InputData)0;
                d.positionWS = i.w;
                d.positionCS = i.p;
                d.normalWS = normalize(i.n);
                d.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.w);
                if (_Surface > 0.5h && dot(d.normalWS, d.viewDirectionWS) < 0.0h)
                    d.normalWS = -d.normalWS;
                d.shadowCoord = TransformWorldToShadowCoord(i.w);
                d.bakedGI = SampleSH(d.normalWS);
                d.shadowMask = 1.0h;
                d.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.p);

                half ndv = saturate(dot(d.normalWS, d.viewDirectionWS));
                half edge = 1.0h - ndv;
                half3 paint = i.paintTint.a > 0.5h ? i.paintTint.rgb : _BaseColor.rgb;
                paint = lerp(paint, paint.brg, edge * edge * _Pearl);

                SurfaceData s = (SurfaceData)0;
                s.albedo = i.c.rgb * paint;
                s.occlusion = i.c.a;
                s.metallic = i.spec.x * _Metallic;
                s.smoothness = i.spec.y * lerp(_Smoothness, 0.30h, _RoadDust);
                s.normalTS = half3(0.0h, 0.0h, 1.0h);
                s.alpha = 1.0h;
                s.emission = _EmissionColor.rgb + i.spec.z * i.c.rgb;

                // Micro metallic flake & interior fabric weave
                float2 uv = (i.local.xy + i.local.z * float2(0.64, -0.81)) * 235.0;
                half fade = 1.0h - saturate(length(fwidth(uv)) * 0.45h);
                half grain = frac(52.982 * frac(dot(floor(uv), float2(0.06711, 0.00584)))) - 0.5h;
                half weave = sin(uv.x + uv.y) * sin(uv.x - uv.y);
                s.smoothness = saturate(s.smoothness + fade * (grain * 0.055h + i.spec.w * weave * 0.15h));
                s.albedo *= 1.0h + fade * i.spec.w * weave * 0.23h;

                // Rain wetness increases clearcoat sheen on upward panels outdoors
                half rainWet = saturate(_GlobalWetness) * (1.0h - saturate(_WorldIndoor));
                if (rainWet > 0.01h)
                {
                    half upRain = saturate(d.normalWS.y * 0.7h + 0.3h) * rainWet;
                    s.smoothness = lerp(s.smoothness, max(s.smoothness, 0.92h), upRain * 0.65h);
                }

                half4 result = UniversalFragmentPBR(d, s);

                // Time-of-day physically believable Clearcoat reflection (replaces hardcoded daytime blue band!)
                half3 reflected = reflect(-d.viewDirectionWS, d.normalWS);
                half coat = pow(saturate(s.smoothness), 3.6h) * (1.0h - saturate(i.spec.z));
                half fres = 0.04h + 0.96h * pow(edge, 4.5h);

                // Reflection probe capture blended with physically accurate day/sunset/night sky horizon
                half3 probeRefl = GlossyEnvironmentReflection(reflected, max(0.04h, 1.0h - s.smoothness) * 0.65h, s.occlusion);
                half dayMask = 1.0h - saturate(_WorldKitNight);
                Light sun = GetMainLight(d.shadowCoord);
                half skyGrad = smoothstep(-0.10h, 0.28h, reflected.y);
                half3 horizonCol = lerp(half3(0.025h, 0.032h, 0.055h), max(unity_AmbientSky.rgb * 1.15h, sun.color * 0.42h), dayMask);
                half3 zenithCol = lerp(half3(0.010h, 0.016h, 0.035h), half3(0.24h, 0.42h, 0.68h) * max(0.35h, dot(sun.color, half3(0.3h, 0.59h, 0.11h))), dayMask);
                half3 skyRefl = lerp(horizonCol, zenithCol, skyGrad);
                half3 envCoat = lerp(skyRefl, min(probeRefl, 2.2h), 0.72h);

                // High/Ultra dual-lobe sharp Clearcoat sun highlight + subtle metallic paint sparkle
                half3 coatHighlight = 0;
                if (_WorldQualityTier >= 1.5h && coat > 0.05h)
                {
                    half3 hVec = normalize(sun.direction + d.viewDirectionWS);
                    half ndh = saturate(dot(d.normalWS, hVec));
                    half ndl = saturate(dot(d.normalWS, sun.direction));
                    half clearSpec = pow(ndh, 180.0h) * 1.35h * ndl * sun.shadowAttenuation;
                    half flake = saturate(grain * 2.2h) * fade * s.metallic * pow(ndh, 36.0h) * 0.35h * ndl * sun.shadowAttenuation;
                    coatHighlight = sun.color * (clearSpec + flake);
                }

                result.rgb += coat * (envCoat * (0.04h + 0.36h * fres) + coatHighlight) * s.occlusion;
                result.rgb = MixFog(result.rgb, i.fog);
                result.a = lerp(1.0h, saturate(_BaseColor.a + edge * edge * 0.45h), _Surface);
                return result;
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float3 p : POSITION; half3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 ShadowVert(A v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.p);
                float3 nws = TransformObjectToWorldNormal(v.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 dir = normalize(_LightPosition - ws);
                #else
                float3 dir = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, nws, dir)));
            }
            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            struct A { float3 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 DepthVert(A v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformObjectToHClip(v.p); }
            half4 DepthFrag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }

    // =========================================================================
    // SUBSHADER LOD 100 — LOW (Fast Mobile Vehicle Shader, No Clearcoat/Flake)
    // =========================================================================
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        LOD 100


        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend [_SrcBlend] [_DstBlend]
            ZWrite [_ZWrite]
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; float4 spec : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; half3 n : TEXCOORD1; half4 c : COLOR; half4 spec : TEXCOORD2; half fog : TEXCOORD3; nointerpolation half4 paintTint : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };

            V Vert(A a)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_TRANSFER_INSTANCE_ID(a, o);
                o.w = TransformObjectToWorld(a.p.xyz);
                o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(a.n);
                o.c = a.c;
                o.spec = a.spec;
                o.fog = ComputeFogFactor(o.p.z);
                uint user = unity_RendererUserValue;
                o.paintTint = (user & 0x01000000u) != 0u
                    ? half4(SRGBToLinear(half3(user & 255u, (user >> 8) & 255u, (user >> 16) & 255u) / 255.0h), 1.0h)
                    : half4(0.0h, 0.0h, 0.0h, 0.0h);
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 n = normalize(i.n);
                half3 v = GetWorldSpaceNormalizeViewDir(i.w);
                if (_Surface > 0.5h && dot(n, v) < 0.0h) n = -n;
                half edge = 1.0h - saturate(dot(n, v));

                half3 paint = i.paintTint.a > 0.5h ? i.paintTint.rgb : _BaseColor.rgb;
                half3 albedo = i.c.rgb * paint;
                half met = i.spec.x * _Metallic;
                half sm = i.spec.y * lerp(_Smoothness, 0.30h, _RoadDust);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.w));
                half ndl = saturate(dot(n, sun.direction));
                half3 gi = SampleSH(n) * i.c.a;
                half3 col = albedo * (1.0h - met * 0.7h) * (gi + sun.color * ndl * sun.shadowAttenuation);

                half3 h = normalize(sun.direction + v);
                half pw = exp2(sm * 7.5h + 1.0h);
                half3 f0 = lerp(0.04h, albedo, met);
                col += sun.color * f0 * pow(saturate(dot(n, h)), pw) * (pw * 0.06h) * ndl * sun.shadowAttenuation;
                col += _EmissionColor.rgb + i.spec.z * i.c.rgb;

                half alpha = lerp(1.0h, saturate(_BaseColor.a + edge * edge * 0.45h), _Surface);
                return half4(MixFog(col, i.fog), alpha);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float3 p : POSITION; half3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 ShadowVert(A v) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(v);
                float3 ws = TransformObjectToWorld(v.p);
                float3 nws = TransformObjectToWorldNormal(v.n);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 dir = normalize(_LightPosition - ws);
                #else
                float3 dir = _LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(ws, nws, dir)));
            }
            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            struct A { float3 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 DepthVert(A v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformObjectToHClip(v.p); }
            half4 DepthFrag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
    }
}
