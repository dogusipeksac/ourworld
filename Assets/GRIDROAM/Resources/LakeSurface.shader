Shader "GRIDROAM/LakeSurface"
{
    Properties { _Waves ("Ripple slopes", 2D) = "gray" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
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
            half _WorldKitNight;
            TEXTURE2D(_Waves);
            SAMPLER(sampler_Waves);
            float4 _GridroamLakeBoat;
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                half2 bankFog : TEXCOORD1;
                half2 boat : TEXCOORD2;
            };
            Varyings Vert(float3 position : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                o.world = TransformObjectToWorld(position);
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
                float2 uv = float2(p.x + .32*p.y,p.y - .32*p.x);
                half2 a = SAMPLE_TEXTURE2D(_Waves,sampler_Waves,uv*float2(.089,.21)+_Time.y*float2(.017,.029)).rg;
                half2 b = SAMPLE_TEXTURE2D(_Waves,sampler_Waves,p.yx*float2(.35,.16)+_Time.y*float2(-.041,.012)).gr;
                half2 slope = (a-.5h)*.52h + (b-.5h)*.32h;
                half3 n = normalize(half3(slope.x,1,slope.y));
                half3 v = GetWorldSpaceNormalizeViewDir(i.world);
                half3 r = reflect(-v,n);
                half fresnel = 1-saturate(dot(n,v));
                fresnel = fresnel*fresnel*fresnel;
                half island = length((p-float2(-16,8.5))*float2(.91,1));
                half shallow = saturate(max(i.bankFog.x,1-smoothstep(4,7,island)) + slope.y*.5h);
                half3 water = lerp(half3(.012,.105,.128),half3(.125,.284,.213),shallow);
                half3 sky = lerp(half3(.48,.68,.78),half3(.105,.32,.59),saturate(r.y));
                // Broken tree-line reflection, projected against the far bank.
                half2 d = (half2(26,20)-sign(r.xz)*p)/max(abs(r.xz),.015h);
                half height = min(d.x,d.y)*r.y;
                half bank = 1-smoothstep(.2h,3.2h,height + slope.x*4);
                sky = lerp(sky,half3(.045,.115,.085),bank*.83h);
                Light sun = GetMainLight();
                half3 light = saturate(.09h + sun.color*.72h + unity_AmbientSky.rgb*.5h) * lerp(1.h,.62h,_WorldKitNight);
                sky *= lerp(1.h,.28h,_WorldKitNight);
                half3 col = lerp(water,sky,.09h+.74h*fresnel)*light;
                half glint = saturate(dot(r,sun.direction));
                col += sun.color * (pow(glint,120)*.26h + pow(glint,480)*1.2h);
                // Soft contact shadows under the two joined decks.
                half2 q = p + slope*1.5h;
                half pier = max(15-q.x,abs(q.y)-2.1h);
                half rental = max(abs(q.x-19)-2.3h,abs(q.y+3.4h)-1.3h);
                col *= lerp(.34h,1.h,smoothstep(-.18h,.95h,min(pier,rental)));
                half2 hull = i.boat + slope*.48h;
                col *= lerp(.3h,1.h,smoothstep(.14h,1.h,dot(hull,hull)));
                return half4(MixFog(col,i.bankFog.y),.96h+.035h*shallow);
            }
            ENDHLSL
        }
    }
}
