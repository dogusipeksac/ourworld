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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float2 tile : TEXCOORD0;
                half4 tint : TEXCOORD1;
                half fog : TEXCOORD2;
            };
            // Vertex alpha selects painted metal, perforated aluminium, glazing or signage.
            Varyings Vert(float3 p : POSITION, float3 normal : NORMAL, half4 c : COLOR)
            {
                Varyings o;
                o.clip = TransformObjectToHClip(p);
                o.fog = ComputeFogFactor(o.clip.z);
                o.tile = float2(abs(normal.x)>.7 ? p.z : p.x,p.y);
                half3 n = TransformObjectToWorldNormal(normal);
                Light sun = GetMainLight();
                half3 fill = max(.075h,SampleSH(n)) + sun.color*.23h;
                half3 lit = min(1.12h,fill + sun.color*saturate(dot(n,sun.direction))*.65h);
                if(c.a<.15h) lit=max(lit,.92h);
                if(c.a>.75h && p.y>20 && n.y<-.5h)
                    lit *= .72h + .26h*saturate((-p.z-16)*.13);
                if(c.a>.35h && c.a<.65h)
                {
                    half3 v = GetWorldSpaceNormalizeViewDir(TransformObjectToWorld(p));
                    half edge=1-saturate(dot(n,v));
                    // Approximate reflected sky above the neighbouring roofline without a second camera.
                    half3 ray=reflect(-v,n);
                    half sky=smoothstep(.045h,.42h,ray.y+ray.x*.12h);
                    half3 reflected=lerp(half3(.032,.036,.04),half3(.32,.43,.52),sky);
                    c.rgb=c.rgb*(.67h+.33h*sky)+reflected*(.16h+edge*edge*.46h);
                    c.rgb*=1-.28h*saturate((p.y-15)*.3h);
                }
                o.tint=half4(c.rgb*lit,c.a);
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 col=i.tint.rgb;
                if(i.tint.a>.15h && i.tint.a<.35h)
                {
                    float2 uv=i.tile*5.4;
                    float2 d=frac(uv)-.5;
                    float w=clamp(fwidth(uv.x)+fwidth(uv.y),.015,1);
                    half holes=1-smoothstep(.055-w*.11,.055+w*.11,dot(d,d));
                    col *= 1-.85h*lerp(holes,.17h,smoothstep(.38,1,w));
                }
                return half4(MixFog(col,i.fog),1);
            }
            ENDHLSL
        }
    }
}
