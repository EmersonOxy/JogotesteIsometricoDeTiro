Shader "PersonagemBase/CenarioTranslucido"
{
    Properties {
        [MainTexture] _BaseMap("Textura",2D)="white"{}
        [MainColor] _BaseColor("Cor",Color)=(1,1,1,1)
        _Inteiro("Objeto pequeno",Float)=0
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" "RenderType"="Transparent" }
        Pass {
            // Cobertura pontilhada conserva a profundidade entre paredes, objetos e manchas.
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            float4 _BaseMap_ST, _BaseColor;
            float _Inteiro;
            float3 _VisaoCentro, _VisaoOrigem;
            float4 _VisaoAbertura;
            struct V { float4 pos:SV_POSITION; float3 p:TEXCOORD0; float3 n:TEXCOORD1; float2 uv:TEXCOORD2; };
            V vert(float4 p:POSITION,float3 n:NORMAL,float2 uv:TEXCOORD0) {
                V o; o.p=TransformObjectToWorld(p.xyz); o.pos=TransformWorldToHClip(o.p);
                o.n=TransformObjectToWorldNormal(n); o.uv=TRANSFORM_TEX(uv,_BaseMap); return o;
            }
            half4 frag(V i):SV_Target {
                float3 eixo=_VisaoCentro-_VisaoOrigem;
                float t=dot(i.p-_VisaoOrigem,eixo)/max(.001,dot(eixo,eixo));
                float d=distance(i.p,_VisaoOrigem+t*eixo);
                float abertura=(1-smoothstep(_VisaoAbertura.x*(1-max(.0001,_VisaoAbertura.y)),_VisaoAbertura.x,d/max(.15,t)))*(1-smoothstep(1.0,1.10,t));
                float alpha=lerp(1,_VisaoAbertura.z,max(abertura,_Inteiro));
                Light sol=GetMainLight(TransformWorldToShadowCoord(i.p));
                half3 n=normalize(i.n);
                half3 luz=SampleSH(n)+sol.color*saturate(dot(n,sol.direction))*sol.shadowAttenuation;
                half4 base=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor;
                clip(base.a-.08);
                float ruido=frac(52.9829189*frac(dot(floor(i.pos.xy),float2(.06711056,.00583715))));
                clip(alpha-max(.00001,ruido));
                return half4(base.rgb*luz,1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
    }
}
