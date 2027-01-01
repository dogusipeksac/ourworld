// Single shared shader of the WorldKit model library.
// Vertex colour RGB = albedo (sRGB), A = baked ambient occlusion.
// UV0 = surface metres (or 0..1 inside a window pane). UV1.x = material class, UV1.y = tint slot / window seed.
Shader "GRIDROAM/WorldKit"
{
    Properties
    {
        [NoScaleOffset] _DetailTex("Detail (R plaster, G brick, B planks, A roof tile)", 2D) = "gray" {}
        _BaseColor("Tint", Color) = (1,1,1,1)
    }

    HLSLINCLUDE
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
    CBUFFER_END
    ENDHLSL

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            TEXTURE2D(_DetailTex); SAMPLER(sampler_DetailTex);
            half _WorldKitNight;
            half _WorldRich;        // 0 on the Low tier
            half _WorldQualityTier; // 0=Low, 1=Medium, 2=High, 3=Ultra
            half _WorldIndoor;      // 1 while the player is in a room
            half _GlobalWetness;    // 0..1 dynamic rain surface wetness

            // x smoothness, y metallic, z detail strength, w detail repeats per metre
            static const half4 kSurface[18] =
            {
                half4(.38,.0,.05,.50),  // 0 paint
                half4(.10,.0,.085,.42),  // 1 plaster
                half4(.16,.0,.13,.40),  // 2 concrete
                half4(.20,.0,.15,.60),  // 3 stone
                half4(.12,.0,.55,1.0),  // 4 brick
                half4(.18,.0,.60,1.0),  // 5 roof tile
                half4(.26,.0,.38,1.0),  // 6 wood
                half4(.46,.25,.05,.50), // 7 painted metal
                half4(.60,.80,.08,.50), // 8 raw metal
                half4(.90,.0,.0,1.0),   // 9 window
                half4(.40,.0,.0,1.0),   // 10 emissive
                half4(.10,.0,.14,.80),  // 11 fabric
                half4(.14,.0,.20,.60),  // 12 rubber / asphalt
                half4(.14,.0,.34,.90),  // 13 foliage
                half4(.88,.0,.0,1.0),   // 14 shop glass
                half4(.06,.0,.34,.45),  // 15 soil
                half4(.50,.0,.045,.60), // 16 polished marble
                half4(.34,.30,.10,.70)  // 17 weathered copper
            };
            static const half4 kChannel[18] =
            {
                half4(1,0,0,0), half4(1,0,0,0), half4(1,0,0,0), half4(1,0,0,0),
                half4(0,1,0,0), half4(0,0,0,1), half4(0,0,1,0), half4(1,0,0,0),
                half4(1,0,0,0), half4(0,0,0,0), half4(0,0,0,0), half4(1,0,0,0),
                half4(1,0,0,0), half4(1,0,0,0), half4(0,0,0,0), half4(1,0,0,0),
                half4(1,0,0,0), half4(1,0,0,0)
            };
            // Joinery / awning accents picked by the top byte of the renderer user value.
            static const half3 kAccent[8] =
            {
                half3(.62,.12,.10), half3(.10,.24,.42), half3(.09,.30,.20), half3(.72,.45,.10),
                half3(.30,.17,.09), half3(.08,.33,.36), half3(.36,.09,.17), half3(.12,.13,.15)
            };

            struct Attributes
            {
                float3 positionOS : POSITION;
                half3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 data : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float2 uv : TEXCOORD3;
                nointerpolation half4 surface : TEXCOORD4;
                nointerpolation half4 channel : TEXCOORD5;
                nointerpolation half2 mode : TEXCOORD6;   // class, window seed
                half4 fogLight : TEXCOORD7;
            };

            // One palette for the whole kit: strong hues are pulled towards grey the way sun, dust and rain do it. Lamps keep their colour.
            half3 Weathered(half3 c, int cls)
            {
                half hi = max(c.r, max(c.g, c.b)), lo = min(c.r, min(c.g, c.b));
                half sat = (hi - lo) / max(hi, 0.001h);
                half cut = cls == 10 ? 0.0h : 0.30h * smoothstep(0.50h, 0.95h, sat) + (cls == 6 ? 0.24h : 0.0h);
                return lerp(c, dot(c, half3(0.2126h, 0.7152h, 0.0722h)).xxx, cut);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                int cls = clamp((int)(v.data.x + .5), 0, 17);
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.color.rgb = SRGBToLinear(v.color.rgb) * _BaseColor.rgb;
                o.surface = kSurface[cls];
                o.channel = kChannel[cls];
                o.uv = v.uv;
                o.mode = half2(cls, v.data.y);
                if (cls == 9 || cls == 14)
                {
                    float3 origin = GetObjectToWorldMatrix()._m03_m13_m23;
                    o.mode.y = frac(v.data.y + frac(dot(origin.xz, float2(.137, .371))));
                }
                else
                {
                    uint user = unity_RendererUserValue;
                    if (user != 0u && v.data.y > .5)
                    {
                        if (v.data.y < 1.5)
                        {
                            if ((user >> 24) < 16u) o.color.rgb = SRGBToLinear(half3(user & 255u, (user >> 8) & 255u, (user >> 16) & 255u) / 255.0h);
                        }
                        else if ((user >> 24) != 0u)
                            o.color.rgb = kAccent[(user >> 24) & 7u];
                    }
                }
                o.color.rgb = Weathered(o.color.rgb, cls);
                half3 vertexLight = 0;
                #if defined(_ADDITIONAL_LIGHTS_VERTEX)
                vertexLight = VertexLighting(o.positionWS, o.normalWS);
                #endif
                o.fogLight = half4(vertexLight, ComputeFogFactor(o.positionCS.z));
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                #if defined(LOD_FADE_CROSSFADE)
                LODFadeCrossFade(i.positionCS);
                #endif
                half3 n = normalize(i.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(i.positionWS);
                half ao = i.color.a;
                half3 albedo = i.color.rgb;
                half3 emission = 0;
                half smooth = i.surface.x;
                bool glass = i.mode.x > 13.5h ? i.mode.x < 14.5h : (i.mode.x > 8.5h && i.mode.x < 9.5h);

                if (glass)
                {
                    half seed = i.mode.y;
                    half pick = frac(seed * 7.31h);
                    half lit;
                    half cover = 0;

                    // 2-Layer Parallax Fake Interior Room Depth on Medium/High/Ultra (0 extra textures!)
                    float2 roomUV = i.uv;
                    half roomDepthShade = 1.0h;
                    if (_WorldRich > 0.5h)
                    {
                        // Project camera view ray into window plane to simulate ~1.8m recessed room interior
                        half3 upAxis = abs(n.y) > 0.8h ? half3(0, 0, 1) : half3(0, 1, 0);
                        half3 rightAxis = normalize(cross(upAxis, n));
                        half3 bitAxis = cross(n, rightAxis);
                        half2 viewTan = half2(dot(view, rightAxis), dot(view, bitAxis));
                        half viewZ = max(0.28h, abs(dot(view, n)));
                        roomUV = frac(i.uv - viewTan * (0.22h / viewZ));
                        // Interior room box shading: ceiling brighter, floor darker, corner AO gradient
                        half edgeDist = min(min(roomUV.x, 1.0h - roomUV.x), min(roomUV.y, 1.0h - roomUV.y));
                        roomDepthShade = 0.42h + 0.58h * smoothstep(0.0h, 0.28h, edgeDist);
                        half ceilingBand = smoothstep(0.68h, 0.94h, roomUV.y);
                        half floorBand = 1.0h - smoothstep(0.05h, 0.26h, roomUV.y);
                        half3 backWall = lerp(half3(0.22h, 0.20h, 0.18h), half3(0.36h, 0.34h, 0.30h), ceilingBand);
                        backWall = lerp(backWall, half3(0.11h, 0.10h, 0.09h), floorBand);
                        albedo = lerp(albedo, backWall * roomDepthShade, 0.58h);
                    }

                    if (i.mode.x < 10.0h)
                    {
                        // Drawn curtains or a half-lowered blind behind the pane, different in every window.
                        half side = abs(i.uv.x - 0.5h) * 2.0h;
                        half folds = 0.86h + 0.14h * sin(i.uv.x * 58.0h);
                        cover = pick < 0.62h ? smoothstep(0.0h, 0.06h, side - (0.42h + pick * 0.6h)) * folds
                                             : step(0.45h + pick * 0.35h, i.uv.y) * (0.9h + 0.1h * sin(i.uv.y * 70.0h));
                        albedo = lerp(albedo, half3(0.46h, 0.42h, 0.35h), cover * 0.55h);
                        lit = step(0.50h, frac(seed * 13.7h));
                        half warmTint = lerp(0.88h, 1.12h, frac(seed * 3.17h));
                        half3 roomGlow = half3(1.0h, 0.68h * warmTint, 0.34h) * (0.65h + 0.35h * roomDepthShade);
                        emission = roomGlow * (1.0h - cover * 0.38h) * lit * _WorldKitNight * 1.25h;
                    }
                    else
                    {
                        // Shop windows: recessed display shelves, interior depth and a warm lit ceiling strip.
                        half shelf = step(0.80h, frac(roomUV.y * 4.0h)) * step(roomUV.y, 0.78h);
                        albedo += half3(0.11h, 0.09h, 0.065h) * shelf + half3(0.06h, 0.055h, 0.048h) * roomUV.y;
                        emission = half3(1.0h, 0.84h, 0.60h) * (0.38h + 0.62h * roomUV.y) * roomDepthShade * _WorldKitNight * 1.05h;
                    }
                }
                else
                {
                    half d = dot(SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, i.uv * i.surface.w), i.channel);
                    albedo *= 1.0h + (d - 0.5h) * 2.0h * i.surface.z;
                    // Micro-roughness variation + cavity AO darkening eliminates uniform plastic highlights
                    smooth = saturate(smooth * lerp(0.58h, 1.04h, ao) + (0.5h - d) * (0.14h + 0.18h * i.surface.z));

                    bool marble = i.mode.x > 15.5h && i.mode.x < 16.5h, copper = i.mode.x > 16.5h;
                    // Character of the two noble materials: kept on every tier, so the low setting still reads as marble and copper.
                    if (marble)
                    {
                        half warp = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, i.uv * 0.19 + 0.17).r;
                        half vein = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, float2(i.uv.x * 0.55 + warp * 0.5, i.uv.y * 0.21 - warp * 0.35)).r;
                        vein = 1.0h - smoothstep(0.0h, 0.075h, abs(vein - 0.5h));
                        albedo *= lerp(half3(1, 1, 1), half3(0.80h, 0.815h, 0.83h), vein * 0.62h) * (0.95h + 0.10h * warp);
                    }
                    else if (copper)
                    {
                        // Verdigris is the vertex colour; bare brown metal shows through in patches and in streaks that follow the rain.
                        half bare = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, i.uv * 0.43 + 0.07).r;
                        half run = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, float2(i.uv.x * 1.35, i.uv.y * 0.11)).r;
                        half show = saturate(smoothstep(0.50h, 0.72h, bare) * 0.55h + smoothstep(0.52h, 0.74h, run) * 0.50h);
                        albedo = lerp(albedo, half3(0.105h, 0.072h, 0.050h), show * 0.72h);
                        smooth = lerp(smooth * 0.62h, smooth, show);
                    }

                    if (_WorldRich > 0.5h && (i.mode.x < 8.5h || marble || copper))
                    {
                        // The detail texture doubles as a height map: its screen slope tilts the normal, no normal map or tangents needed.
                        float dist = distance(GetCameraPositionWS(), i.positionWS);
                        float3 px = ddx(i.positionWS), py = ddy(i.positionWS);
                        float hx = ddx((float)d), hy = ddy((float)d);
                        float3 r1 = cross(py, n), r2 = cross(n, px);
                        float det = dot(px, r1);
                        bool sheet = i.mode.x < 0.5h || i.mode.x > 6.5h; // paint and metal are smooth sheet, no plaster grain
                        float depth = sheet ? 0.0008 : 0.007 + 0.034 * i.surface.z; // metres
                        n = normalize(abs(det) * (float3)n - sign(det) * (hx * r1 + hy * r2) * depth * saturate(1.4 - dist * 0.035));

                        // Weather on walls: rain streaks below ledges, splashed dirt at the foot, subtle sun-faded patches.
                        if ((i.mode.x < 4.5h || marble) && abs(n.y) < 0.5h)
                        {
                            half streak = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, float2(i.uv.x * 0.61, i.uv.y * 0.045)).r;
                            half patch = SAMPLE_TEXTURE2D(_DetailTex, sampler_DetailTex, i.uv * 0.071 + 0.31).r;
                            half rise = i.positionWS.y - GetObjectToWorldMatrix()._m13;
                            half foot = saturate(1.0h - rise * 0.78h) * (0.38h + patch);
                            half wall = (i.mode.x < 0.5h ? 0.38h : marble ? 0.55h : 1.0h) * (1.0h - _WorldIndoor);
                            albedo *= 1.0h - wall * (0.16h * smoothstep(0.54h, 0.85h, streak) + 0.13h * smoothstep(0.45h, 0.85h, patch));
                            albedo = lerp(albedo, albedo * half3(0.60h, 0.53h, 0.44h), saturate(foot) * 0.58h * wall);
                            // Weathered plaster/concrete gets slightly rougher near damp ground plinths
                            smooth *= 1.0h - saturate(foot) * 0.35h * wall;
                        }
                    }
                    if (i.mode.x > 9.5h && i.mode.x < 10.5h)
                        emission = i.color.rgb * (.10h + 1.7h * _WorldKitNight);

                    if (_WorldRich > .5h)
                    {
                        half rainWet = saturate(_GlobalWetness) * (1.0h - _WorldIndoor);
                        if (rainWet > .01h && (i.mode.x < 8.5h || i.mode.x > 10.5h))
                        {
                            // Porous masonry, wood, tile, fabric and asphalt darken when wet; upward faces form a glossy water film.
                            half porous = (i.mode.x > .5h && i.mode.x < 6.5h) || (i.mode.x > 10.5h && i.mode.x < 15.5h) ? 1.0h : .25h;
                            half upFilm = saturate(n.y * .75h + .25h) * rainWet;
                            albedo *= 1.0h - rainWet * porous * .26h;
                            smooth = lerp(smooth, max(smooth, .84h), upFilm * .70h);
                        }
                    }
                }

                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(shadowCoord);
                half ndl = saturate(dot(n, sun.direction));
                half metallic = i.surface.y;
                half3 diffuse = albedo * (1.0h - metallic * .75h);
                half3 f0 = lerp(.04h, albedo, metallic);
                half3 ambient = SampleSH(n) * ao;
                half3 col = diffuse * (ambient + sun.color * ndl * sun.shadowAttenuation * lerp(1.0h, ao, .35h) + i.fogLight.rgb);

                half3 h = normalize(sun.direction + view);
                half power = exp2(smooth * 9.0h + 1.0h);
                col += sun.color * f0 * pow(saturate(dot(n, h)), power) * (power * .08h) * ndl * sun.shadowAttenuation;

                half fres = pow(1.0h - saturate(dot(n, view)), 4.0h);
                half refl = glass ? .22h + .6h * fres : (metallic * .7h + fres * smooth * .25h);
                if (refl > .02h)
                {
                    half3 r = reflect(-view, n);
                    half3 env = GlossyEnvironmentReflection(r, 1.0h - smooth, ao);
                    col = lerp(col, col * (1.0h - .3h * glass) + env * (glass ? 1.0h : f0 + .04h), refl);
                }

                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = n;
                inputData.viewDirectionWS = view;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light l = GetAdditionalLight(lightIndex, i.positionWS);
                    col += diffuse * l.color * (l.distanceAttenuation * saturate(dot(n, l.direction)));
                LIGHT_LOOP_END
                #endif

                col += emission;
                return half4(MixFog(col, i.fogLight.w), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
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
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing
            struct A { float3 p : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            float4 DepthVert(A v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); return TransformObjectToHClip(v.p); }
            half4 DepthFrag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex DNVert
            #pragma fragment DNFrag
            #pragma multi_compile_instancing
            struct A { float3 p : POSITION; half3 n : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 p : SV_POSITION; half3 n : TEXCOORD0; };
            V DNVert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); o.p = TransformObjectToHClip(v.p); o.n = TransformObjectToWorldNormal(v.n); return o; }
            half4 DNFrag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }

    // =========================================================================
    // SUBSHADER LOD 100 — LOW (Fast Mobile WorldKit: No Parallax/ddx Bump/Probes)
    // =========================================================================
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 100


        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_DetailTex); SAMPLER(sampler_DetailTex);
            half _WorldKitNight;

            static const half3 kAccentLow[8] =
            {
                half3(.62,.12,.10), half3(.10,.24,.42), half3(.09,.30,.20), half3(.72,.45,.10),
                half3(.30,.17,.09), half3(.08,.33,.36), half3(.36,.09,.17), half3(.12,.13,.15)
            };

            struct Attributes
            {
                float3 positionOS : POSITION;
                half3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 data : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                nointerpolation half2 mode : TEXCOORD3;
                half fog : TEXCOORD4;
            };

            // One palette for the whole kit: strong hues are pulled towards grey the way sun, dust and rain do it. Lamps keep their colour.
            half3 Weathered(half3 c, int cls)
            {
                half hi = max(c.r, max(c.g, c.b)), lo = min(c.r, min(c.g, c.b));
                half sat = (hi - lo) / max(hi, 0.001h);
                half cut = cls == 10 ? 0.0h : 0.30h * smoothstep(0.50h, 0.95h, sat) + (cls == 6 ? 0.24h : 0.0h);
                return lerp(c, dot(c, half3(0.2126h, 0.7152h, 0.0722h)).xxx, cut);
            }

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                int cls = clamp((int)(v.data.x + 0.5), 0, 17);
                o.positionWS = TransformObjectToWorld(v.positionOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.color.rgb = SRGBToLinear(v.color.rgb) * _BaseColor.rgb;
                o.mode = half2(cls, v.data.y);
                if (cls != 9 && cls != 14)
                {
                    uint user = unity_RendererUserValue;
                    if (user != 0u && v.data.y > 0.5)
                    {
                        if (v.data.y < 1.5 && (user >> 24) < 16u)
                            o.color.rgb = SRGBToLinear(half3(user & 255u, (user >> 8) & 255u, (user >> 16) & 255u) / 255.0h);
                        else if (v.data.y >= 1.5 && (user >> 24) != 0u)
                            o.color.rgb = kAccentLow[(user >> 24) & 7u];
                    }
                }
                o.color.rgb = Weathered(o.color.rgb, cls);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS);
                half ao = i.color.a;
                half3 albedo = i.color.rgb;
                half3 emission = 0;
                bool glass = (i.mode.x > 8.5h && i.mode.x < 9.5h) || (i.mode.x > 13.5h && i.mode.x < 14.5h);
                if (glass)
                {
                    half lit = i.mode.x > 13.5h ? 1.0h : step(0.50h, frac(i.mode.y * 13.7h));
                    emission = half3(1.0h, 0.72h, 0.38h) * lit * _WorldKitNight * 0.95h;
                }
                else if (i.mode.x > 9.5h && i.mode.x < 10.5h)
                {
                    emission = albedo * (0.10h + 1.6h * _WorldKitNight);
                }

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = saturate(dot(n, sun.direction));
                half3 col = albedo * (SampleSH(n) * ao + sun.color * ndl * sun.shadowAttenuation) + emission;
                return half4(MixFog(col, i.fog), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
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
            ZWrite On ColorMask R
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
