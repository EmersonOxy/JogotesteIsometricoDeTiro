Shader "PersonagemBase/NevoaDeVisao"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+490" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Centro, _Nevoa, _Direcao, _Cone, _Exterior; float _Forca;
            struct V { float4 pos:SV_POSITION; float3 origem:TEXCOORD0; float3 raio:TEXCOORD1; };
            V vert(float4 v : POSITION)
            {
                V o;
                o.pos = float4(v.xy*2,0,1);
                float2 uv = v.xy+.5;
                #if UNITY_UV_STARTS_AT_TOP
                uv.y = 1-uv.y;
                #endif
                #if UNITY_REVERSED_Z
                const float nearZ = 1;
                #else
                const float nearZ = UNITY_NEAR_CLIP_VALUE;
                #endif
                o.origem = ComputeWorldSpacePosition(uv,nearZ,UNITY_MATRIX_I_VP);
                o.raio = ComputeWorldSpacePosition(uv,.5,UNITY_MATRIX_I_VP)-o.origem;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 origin=i.origem, ray=i.raio;
                if (abs(ray.y) < 0.000001 || (_Centro.y - origin.y) / ray.y < 0) return half4(_Nevoa.rgb, _Forca);
                float3 world = origin + ray * ((_Centro.y - origin.y) / ray.y);
                float2 delta = world.xz-_Centro.xz;
                float dist = length(delta);
                float alpha = smoothstep(_Centro.w,_Nevoa.w,dist);
                float lado = (1-smoothstep(_Direcao.z,_Direcao.w,dot(delta,_Direcao.xy)/max(.0001,dist)))*_Cone.w;
                float fora = max(lado,smoothstep(_Cone.y,_Cone.y+.5,dist));
                float mascara = fora * smoothstep(_Cone.x,_Cone.x+.35,dist) * _Cone.z;
                float nevoa = alpha*_Forca*(1-mascara);
                return half4((_Exterior.rgb*mascara+_Nevoa.rgb*nevoa)/max(.00001,mascara+nevoa),mascara+nevoa);
            }
            ENDHLSL
        }
    }
}

