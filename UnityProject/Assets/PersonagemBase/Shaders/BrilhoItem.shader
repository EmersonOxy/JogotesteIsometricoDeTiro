// Brilho que percorre o corpo de uma arma caida no chao (desenhado por cima do modelo, somando luz).
// Uma faixa de luz inclinada passa de uma ponta a outra ao longo de _Eixo, a cada _Periodo segundos.
// O script BrilhoArmaChao cria copias dos meshes com este material e passa _Origem/_Eixo/_Comprimento/_Fase.
Shader "PersonagemBase/BrilhoItem"
{
    Properties
    {
        _Cor ("Cor", Color) = (1, 0.95, 0.8, 1)
        _Intensidade ("Intensidade da faixa", Float) = 1.4
        _Largura ("Largura da faixa (fracao do comprimento)", Float) = 0.07
        _Periodo ("Periodo (s)", Float) = 2.4
        _Passagem ("Duracao da passagem (s)", Float) = 0.85
        _Inclinacao ("Inclinacao da faixa", Float) = 0.45
        _Base ("Brilho fraco constante (borda)", Float) = 0.05
        _Origem ("Origem (mundo)", Vector) = (0, 0, 0, 0)
        _Eixo ("Eixo (mundo)", Vector) = (1, 0, 0, 0)
        _Eixo2 ("Eixo 2 (mundo)", Vector) = (0, 1, 0, 0)
        _Comprimento ("Comprimento (m)", Float) = 1
        _Fase ("Fase (s)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Back

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float4 _Cor;
            float _Intensidade, _Largura, _Periodo, _Passagem, _Inclinacao, _Base, _Comprimento, _Fase;
            float4 _Origem, _Eixo, _Eixo2;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 mundo : TEXCOORD0;
                float3 normal : TEXCOORD1;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.mundo = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 d = i.mundo - _Origem.xyz;
                float comp = max(_Comprimento, 0.001);
                float s = (dot(d, _Eixo.xyz) + _Inclinacao * dot(d, _Eixo2.xyz)) / comp;
                float t = fmod(_Time.y + _Fase, _Periodo) / max(_Passagem, 0.01);
                float centro = lerp(-0.3, 1.3, saturate(t));
                float ativo = step(t, 1.0);
                float x = (s - centro) / max(_Largura, 0.001);
                float faixa = exp(-x * x) * ativo;
                float3 v = normalize(_WorldSpaceCameraPos - i.mundo);
                float fres = pow(1.0 - saturate(dot(normalize(i.normal), v)), 2.0);
                float k = faixa * _Intensidade * (0.65 + 0.35 * fres) + _Base * (0.4 + fres);
                return float4(_Cor.rgb * k, 1);
            }
            ENDCG
        }
    }
}
