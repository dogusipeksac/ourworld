Shader "GRIDROAM/Coachwork" {
Properties {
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
SubShader {
 Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
 Pass {
 Tags { "LightMode"="UniversalForwardOnly" }
 Blend [_SrcBlend] [_DstBlend]
 ZWrite [_ZWrite]
 Cull [_Cull]
 HLSLPROGRAM
 #pragma target 3.0
 #pragma vertex Vert
 #pragma fragment Frag
 #pragma multi_compile_fog
 #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
 #pragma multi_compile _ _ADDITIONAL_LIGHTS
 #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
 #pragma multi_compile_fragment _ _SHADOWS_SOFT
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
 CBUFFER_START(UnityPerMaterial)
 half4 _BaseColor, _EmissionColor;
 half _Metallic, _Smoothness, _Pearl, _Surface, _RoadDust;
 CBUFFER_END
 struct A { float4 p:POSITION; float3 n:NORMAL; half4 c:COLOR; float4 spec:TEXCOORD0; };
 struct V { float4 p:SV_POSITION; float3 w:TEXCOORD0; half3 n:TEXCOORD1; half4 c:COLOR; half4 spec:TEXCOORD2; float3 local:TEXCOORD3; half fog:TEXCOORD4; };
 V Vert(A a) {
   V o; o.w=TransformObjectToWorld(a.p.xyz); o.p=TransformWorldToHClip(o.w);
   o.n=TransformObjectToWorldNormal(a.n); o.c=a.c; o.spec=a.spec;
   o.local=a.p.xyz; o.fog=ComputeFogFactor(o.p.z); return o;
 }
 half4 Frag(V i):SV_Target {
   InputData d=(InputData)0;
   d.positionWS=i.w; d.positionCS=i.p; d.normalWS=normalize(i.n);
   d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.w);
   if(_Surface>.5 && dot(d.normalWS,d.viewDirectionWS)<0)d.normalWS=-d.normalWS;
   d.shadowCoord=TransformWorldToShadowCoord(i.w);
   d.bakedGI=SampleSH(d.normalWS); d.shadowMask=1;
   d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.p);
   half edge=1-saturate(dot(d.normalWS,d.viewDirectionWS));
   half3 paint=_BaseColor.rgb;
   paint=lerp(paint,paint.brg,edge*edge*_Pearl);
   SurfaceData s=(SurfaceData)0;
   s.albedo=i.c.rgb*paint;
   s.occlusion=i.c.a; s.metallic=i.spec.x*_Metallic; s.smoothness=i.spec.y*lerp(_Smoothness,.32,_RoadDust);
   s.normalTS=half3(0,0,1); s.alpha=1;
   s.emission=_EmissionColor.rgb+i.spec.z*i.c.rgb;
   float2 uv=(i.local.xy+i.local.z*float2(.64,-.81))*235;
   half fade=1-saturate(length(fwidth(uv))*.45);
   half grain=frac(52.982*frac(dot(floor(uv),float2(.06711,.00584))))-.5;
   half weave=sin(uv.x+uv.y)*sin(uv.x-uv.y);
   s.smoothness=saturate(s.smoothness+fade*(grain*.045+i.spec.w*weave*.15));
   s.albedo*=1+fade*i.spec.w*weave*.23;
   half4 result=UniversalFragmentPBR(d,s);
   // Approximate a broad sky reflection on smooth surfaces between mobile probes.
   half3 reflected=reflect(-d.viewDirectionWS,d.normalWS);
   half sky=smoothstep(-.14,.21,reflected.y);
   half band=exp2(-32*abs(reflected.y-.18));
   half coat=pow(saturate(s.smoothness),4)*(1-saturate(i.spec.z));
   result.rgb+=coat*(.025+.28*edge*edge)*(sky*half3(.42,.62,.85)+band)*s.occlusion;
   result.rgb=MixFog(result.rgb,i.fog);
   result.a=lerp(1,saturate(_BaseColor.a+edge*edge*.45),_Surface);
   return result;
 }
 ENDHLSL
 }
 UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 UsePass "Universal Render Pipeline/Lit/DepthOnly"
}
}
