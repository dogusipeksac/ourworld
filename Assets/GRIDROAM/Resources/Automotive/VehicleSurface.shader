Shader "OurWorld/VehicleSurface"
{
    // Transparent skin over the car: dirt, foam and water from a mask painted in car space, plus vinyl decals.
    Properties
    {
        [NoScaleOffset] _Dirt ("mud dust stain wax", 2D) = "black" {}
        [NoScaleOffset] _Wash ("foam wet", 2D) = "black" {}
        _Half ("Half size", Vector) = (1, 0.75, 2.3, 0)
        _Center ("Centre", Vector) = (0, 0.8, 0, 0)
        _Decal ("Decal", Float) = 0
        _DecalColor ("Decal colour", Color) = (1, 1, 1, 1)
        _Glass ("Glass", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-10" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_Dirt); SAMPLER(sampler_Dirt);
            TEXTURE2D(_Wash); SAMPLER(sampler_Wash);
            CBUFFER_START(UnityPerMaterial)
                float4 _Half, _Center, _DecalColor;
                float _Decal, _Glass;
                float4x4 _ToCar;
            CBUFFER_END

            struct A { float4 v : POSITION; float3 n : NORMAL; };
            struct V { float4 p : SV_POSITION; float3 car : TEXCOORD0; float3 cn : TEXCOORD1; float3 wn : TEXCOORD2; float3 wp : TEXCOORD3; float fog : TEXCOORD4; };

            V vert(A i)
            {
                V o;
                o.wp = TransformObjectToWorld(i.v.xyz);
                o.p = TransformWorldToHClip(o.wp);
                o.wn = TransformObjectToWorldNormal(i.n);
                o.car = mul(_ToCar, float4(i.v.xyz, 1)).xyz;
                o.cn = normalize(mul((float3x3)_ToCar, i.n));
                o.fog = ComputeFogFactor(o.p.z);
                return o;
            }

            float hash(float3 p) { p = frac(p * 0.3183099 + .1); p *= 17.0; return frac(p.x * p.y * p.z * (p.x + p.y + p.z)); }
            float noise(float3 x)
            {
                float3 i = floor(x), f = frac(x); f = f * f * (3 - 2 * f);
                return lerp(lerp(lerp(hash(i), hash(i + float3(1,0,0)), f.x), lerp(hash(i + float3(0,1,0)), hash(i + float3(1,1,0)), f.x), f.y),
                            lerp(lerp(hash(i + float3(0,0,1)), hash(i + float3(1,0,1)), f.x), lerp(hash(i + float3(0,1,1)), hash(i + float3(1,1,1)), f.x), f.y), f.z);
            }

            // Five tiles of 16x8 cells stacked in a 16x40 atlas: top, left, right, front, rear.
            float2 atlas(float3 p, float3 n)
            {
                float3 q = saturate((p - _Center.xyz) / _Half.xyz * .5 + .5);
                float tile; float2 uv;
                if (n.y > .55) { tile = 0; uv = float2(q.z, q.x); }
                else if (abs(n.x) * 1.15 >= abs(n.z)) { tile = n.x < 0 ? 1 : 2; uv = float2(q.z, q.y); }
                else { tile = n.z > 0 ? 3 : 4; uv = float2(q.x, q.y); }
                uv = clamp(uv, float2(.5 / 16, .5 / 8), float2(15.5 / 16, 7.5 / 8));
                return float2(uv.x, (tile + uv.y) / 5);
            }

            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.cn), wn = normalize(i.wn), p = i.car;
                float2 uv = atlas(p, n);
                float4 d = SAMPLE_TEXTURE2D_LOD(_Dirt, sampler_Dirt, uv, 0);
                float4 w = SAMPLE_TEXTURE2D_LOD(_Wash, sampler_Wash, uv, 0);
                // Turned axes and a second octave hide the grid of the value noise.
                float3 q = float3(dot(p, float3(.36, .48, -.8)), dot(p, float3(-.8, .6, 0)), dot(p, float3(.48, .64, .6)));
                float fine = noise(q * 41) * .6 + noise(q.yzx * 97) * .4, mid = noise(q * 11) * .7 + noise(q.zxy * 26) * .3, big = noise(q * 3.2) * .75 + noise(q.yzx * 7.3) * .25;

                float3 col = 0; float a = 0;
                // Vinyls sit under the dirt.
                float decal = 0;
                if (_Decal > .5 && _Glass < .5)
                {
                    if (_Decal < 1.5) decal = n.y > .3 ? step(abs(abs(p.x) - .22), .11) : 0;                                          // twin stripes
                    else if (_Decal < 2.5) decal = abs(n.x) > .5 ? step(abs(p.y - _Center.y + .16), .055) + step(abs(p.y - _Center.y + .27), .018) : 0; // side line
                    else if (_Decal < 3.5) decal = abs(n.x) > .5 ? step(.5, frac(p.z * 1.6 + p.y * 1.1)) * step(p.y, _Center.y - .02) : 0;  // slashes
                    else decal = (n.y > .3 && p.z > .3) ? step(.5, frac(floor(p.x * 5) * .5 + floor(p.z * 5) * .5)) : 0;                  // checker bonnet
                    decal = saturate(decal);
                }
                col = _DecalColor.rgb; a = decal * .96;

                float dust = saturate(d.g * (.55 + .6 * mid)) * .72;
                col = lerp(col, float3(.52, .45, .34), dust / max(1e-4, dust + a * (1 - dust))); a = dust + a * (1 - dust);
                float stain = saturate(d.b * 1.3) * smoothstep(.56, .74, noise(p * float3(26, 9, 26))) * .5;
                col = lerp(col, float3(.86, .87, .88), stain / max(1e-4, stain + a * (1 - stain))); a = stain + a * (1 - stain);
                float mud = smoothstep(.62 - d.r * .72, .80 - d.r * .62, .55 * big + .3 * mid + .15 * fine) * step(.02, d.r);
                float3 mudCol = lerp(float3(.20, .13, .075), float3(.33, .23, .14), fine);
                mud *= .97;
                col = lerp(col, mudCol, mud / max(1e-4, mud + a * (1 - mud))); a = mud + a * (1 - mud);

                // Water: darker film with beads; foam: bright bubbles that slide off as the mask fades.
                float beads = smoothstep(.70, .80, noise(q * 70)) * w.g;
                float film = w.g * .16;
                col = lerp(col, float3(.05, .07, .09), film / max(1e-4, film + a * (1 - film))); a = film + a * (1 - film);
                float foam = smoothstep(.30, .62, w.r * (.65 + .7 * mid)) * (.86 + .14 * fine);
                float3 foamCol = lerp(float3(.82, .88, .94), float3(1, 1, 1), smoothstep(.25, .75, fine));
                col = lerp(col, foamCol, foam / max(1e-4, foam + a * (1 - foam))); a = foam + a * (1 - foam);

                Light l = GetMainLight(TransformWorldToShadowCoord(i.wp));
                float3 lit = SampleSH(wn) + l.color * (saturate(dot(wn, l.direction)) * l.shadowAttenuation);
                col *= lit;
                float3 view = normalize(GetWorldSpaceViewDir(i.wp));
                float spec = pow(saturate(dot(wn, normalize(l.direction + view))), 90) * l.shadowAttenuation;
                float shine = (beads + w.g * .5 + d.a * .22) * spec;
                float rim = beads * (.10 + .5 * pow(1 - saturate(dot(wn, view)), 3));
                col += l.color * shine + rim * lit;
                a = saturate(a + shine + rim);
                clip(a - .004);
                col = MixFog(col, i.fog);
                return half4(col, a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
