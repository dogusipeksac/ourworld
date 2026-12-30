Shader "GRIDROAM/LakeSurface"
{
    Properties
    {
        _Waves ("Ripple slopes", 2D) = "gray" {}
        _Stream ("Flowing stream", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        LOD 200
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "GridroamSea.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Stream;
            CBUFFER_END
            TEXTURE2D(_Waves);
            SAMPLER(sampler_Waves);
            float4 _GridroamLakeBoat;
            float _GridroamLakeWake;
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half2 bankFog : TEXCOORD1;
                half2 boat : TEXCOORD2;
                half2 tilt : TEXCOORD3;
            };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
                float3 wave = Swell(o.world.xz,3.6,.016*(1-uv.x));
                o.world.y += wave.x;
                o.tilt = wave.yz;
                o.clip = TransformWorldToHClip(o.world);
                o.bankFog = half2(uv.x, ComputeFogFactor(o.clip.z));
                float2 delta = o.world.xz - _GridroamLakeBoat.xy;
                float2 f = _GridroamLakeBoat.zw;
                o.boat = half2(dot(delta,float2(f.y,-f.x))*.71,dot(delta,f)*.32);
                // Keep the contact shadow outside the surface when no boat is present.
                o.boat.x += dot(f,f) < .5 ? 100 : 0;
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p = i.world.xz + float2(198,0);
                float2 flow = p - float2(_Stream*_Time.y*.86,0);
                float2 uv = float2(flow.x + .32*flow.y,flow.y - .32*flow.x);
                half2 a = SAMPLE_TEXTURE2D(_Waves,sampler_Waves,uv*float2(.089,.21)+_Time.y*float2(.017,.029)).rg;
                half2 b = SAMPLE_TEXTURE2D(_Waves,sampler_Waves,flow.yx*float2(.35,.16)+_Time.y*float2(-.041,.012)).gr;
                half2 slope = (a-.5h)*.52h + (b-.5h)*.32h;
                slope += i.tilt + SwimRipples(i.world.xz);
                float trail = -i.boat.y*sign(_GridroamLakeWake);
                float ridge = abs(i.boat.x)-.82-trail*.55;
                half wake = abs(_GridroamLakeWake)*smoothstep(.1,1.1,trail)*(1-smoothstep(1.1,3.7,trail))*(1-smoothstep(.06,.54,abs(ridge)));
                slope += wake*.095*sin(ridge*13-_Time.y*3.5);
                half3 n = normalize(half3(slope.x,1,slope.y));
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                half3 r = reflect(-v,n);
                half fresnel = 1-saturate(dot(n,v));
                fresnel = fresnel*fresnel*fresnel;
                if (_Stream > .5) p = float2(0,0);
                half island = length((p-float2(-16,8.5))*float2(.91,1));
                half shallow = saturate(max(i.bankFog.x,1-smoothstep(4,7,island)) + slope.y*.5h);
                half3 water = lerp(half3(.012,.105,.128),half3(.125,.284,.213),shallow);
                Light sun = GetMainLight();
                half day = saturate(dot(sun.color,half3(.3,.59,.11))*1.4);
                if (v.y < 0) return WaterUnderside(n,v,water,day,i.bankFog.y);
                half3 sky = WaterReflection(r,day);
                // Broken tree-line reflection, projected against the far bank.
                half2 d = (half2(26,20)-sign(r.xz)*p)/max(abs(r.xz),.015h);
                half height = min(d.x,d.y)*r.y;
                half bank = 1-smoothstep(.2h,3.2h,height + slope.x*4);
                sky = lerp(sky,half3(.045,.115,.085),bank*.83h);
                half3 light = saturate(.09h + sun.color*.72h + unity_AmbientSky.rgb*.5h) * lerp(1.h,.62h,_WorldKitNight);

                half3 col = lerp(water,sky,.09h+.74h*fresnel)*light;
                col += WaterGlint(r,sun);
                half fringe = smoothstep(.81h,.99h,i.bankFog.x + slope.x*.58h);
                col += fringe*light*smoothstep(.47h,.69h,b.y)*.14h;
                if (_Stream > .5)
                {
                    half streak = smoothstep(.57h,.74h,a.x+b.y*.13h);
                    col += light * (.12h*streak + .06h*fringe);
                    return half4(MixFog(col,i.bankFog.y),saturate(.49h+.32h*fresnel+.18h*streak));
                }
                // Soft contact shadows under the two joined decks.
                half2 q = p + slope*1.5h;
                half pier = max(15-q.x,abs(q.y)-2.1h);
                half rental = max(abs(q.x-19)-2.3h,abs(q.y+3.4h)-1.3h);
                col *= lerp(.34h,1.h,smoothstep(-.18h,.95h,min(pier,rental)));
                half2 hull = i.boat + slope*.48h;
                col *= lerp(.3h,1.h,smoothstep(.14h,1.h,dot(hull,hull)));
                col += wake*light*smoothstep(.43h,.64h,b.x)*.24h;
                half alpha = saturate(.92h-.41h*shallow+.4h*fresnel+.14h*fringe);
                return half4(MixFog(col,i.bankFog.y),alpha);
            }
            ENDHLSL
        }
    }

    // =========================================================================
    // SUBSHADER LOD 100 — LOW (Single Wave Lookup, Fast Mobile Lake Water)
    // =========================================================================
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        LOD 100
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex VertLow
            #pragma fragment FragLow
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "GridroamSea.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Stream;
            CBUFFER_END
            TEXTURE2D(_Waves);
            SAMPLER(sampler_Waves);

            struct VaryingsLow
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half3 bankFresFog : TEXCOORD1;
            };

            VaryingsLow VertLow(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                VaryingsLow o;
                o.world = TransformObjectToWorld(position);
                o.clip = TransformWorldToHClip(o.world);
                half3 v = GetWorldSpaceNormalizeViewDir(o.world);
                half fres = pow(1.0h - saturate(v.y), 3.0h);
                o.bankFresFog = half3(uv.x, fres, (half)ComputeFogFactor(o.clip.z));
                return o;
            }

            half4 FragLow(VaryingsLow i) : SV_Target
            {
                float2 p = i.world.xz + float2(198, 0);
                float2 flow = p - float2(_Stream * _Time.y * 0.86, 0);
                half2 a = SAMPLE_TEXTURE2D(_Waves, sampler_Waves, flow * 0.14 + _Time.y * float2(0.017, 0.029)).rg;
                half2 slope = (a - 0.5h) * 0.48h;
                half3 n = normalize(half3(slope.x, 1.0h, slope.y));
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                half shallow = saturate(i.bankFresFog.x);
                half3 water = lerp(half3(0.012h, 0.105h, 0.128h), half3(0.125h, 0.284h, 0.213h), shallow);
                Light sun = GetMainLight();
                half day = saturate(dot(sun.color, half3(0.3h, 0.59h, 0.11h)) * 1.4h);
                if (v.y < 0) return WaterUnderside(n, v, water, day, i.bankFresFog.z);
                half3 r = reflect(-v, n);
                half3 sky = SeaSky(r.y, day);
                half3 light = saturate(0.10h + sun.color * 0.72h + unity_AmbientSky.rgb * 0.5h) * lerp(1.0h, 0.62h, _WorldKitNight);
                half3 col = lerp(water, sky, 0.10h + 0.68h * i.bankFresFog.y) * light;
                col += SeaLight(sun.color) * (0.25h * pow(saturate(dot(r, (half3)sun.direction)), 48.0h));
                half alpha = saturate(0.90h - 0.34h * shallow + 0.35h * i.bankFresFog.y);
                return half4(MixFog(col, i.bankFresFog.z), alpha);
            }
            ENDHLSL
        }
    }
}
