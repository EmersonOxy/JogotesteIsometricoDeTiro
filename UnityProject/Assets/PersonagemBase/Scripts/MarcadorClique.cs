using UnityEngine;
using UnityEngine.Rendering;

namespace PersonagemBase
{
    /// <summary>
    /// Marcador do clique no chao: circulos bem finos e transparentes que surgem grandes e vao diminuindo
    /// ate o ponto (um atras do outro), sumindo no fim. Cada clique cria um marcador (podem se sobrepor).
    /// </summary>
    public class MarcadorClique : MonoBehaviour
    {
        [System.Serializable]
        public class Config
        {
            [Tooltip("Quantos circulos por clique")]
            public int aneis = 3;
            [Tooltip("Raio com que cada circulo surge (m)")]
            public float raioInicial = 0.75f;
            [Tooltip("Raio em que cada circulo termina (m)")]
            public float raioFinal = 0.06f;
            [Tooltip("Tempo de cada circulo, de grande a pequeno (s)")]
            public float duracao = 0.55f;
            [Tooltip("Atraso entre um circulo e o proximo (s)")]
            public float atrasoEntreAneis = 0.09f;
            [Tooltip("Espessura da linha (m)")]
            public float largura = 0.012f;
            [Tooltip("Opacidade maxima (0-1)")]
            [Range(0f, 1f)] public float opacidade = 0.35f;
        }

        static Material material;
        const int Pontos = 48;
        LineRenderer[] aneis;
        Config cfg;
        Color cor;
        float tempo;

        /// <summary>Cria um marcador no ponto (altura do chao).</summary>
        public static MarcadorClique Criar(Vector3 ponto, Color cor, Config cfg)
        {
            var go = new GameObject("MarcadorClique");
            go.transform.position = ponto + Vector3.up * 0.02f;
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);          // circulos deitados no chao
            var m = go.AddComponent<MarcadorClique>();
            m.Iniciar(cor, cfg);
            return m;
        }

        void Iniciar(Color c, Config config)
        {
            cor = c;
            cfg = config ?? new Config();
            if (!material)
            {
                var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                material = new Material(sh) { name = "M_MarcadorClique" };
            }
            aneis = new LineRenderer[Mathf.Max(1, cfg.aneis)];
            for (int i = 0; i < aneis.Length; i++)
            {
                var go = new GameObject("Anel" + i);
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = material;
                lr.useWorldSpace = false;
                lr.loop = true;
                lr.positionCount = Pontos;
                lr.alignment = LineAlignment.TransformZ;
                lr.numCapVertices = 0;
                lr.numCornerVertices = 0;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.widthMultiplier = cfg.largura;
                lr.enabled = false;
                aneis[i] = lr;
            }
            Update();
        }

        void Update()
        {
            tempo += Time.deltaTime;
            bool algum = false;
            for (int i = 0; i < aneis.Length; i++)
            {
                float u = (tempo - i * cfg.atrasoEntreAneis) / Mathf.Max(0.01f, cfg.duracao);
                var lr = aneis[i];
                if (u < 0f) { lr.enabled = false; algum = true; continue; }
                if (u > 1f) { lr.enabled = false; continue; }
                algum = true;
                lr.enabled = true;
                float e = 1f - (1f - u) * (1f - u);                               // comeca rapido e desacelera
                float r = Mathf.Lerp(cfg.raioInicial, cfg.raioFinal, e);
                for (int k = 0; k < Pontos; k++)
                {
                    float a = 2f * Mathf.PI * k / Pontos;
                    lr.SetPosition(k, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
                }
                float alfa = cfg.opacidade * Mathf.Clamp01(u / 0.15f) * (1f - u * u);   // surge e some
                var c = new Color(cor.r, cor.g, cor.b, alfa);
                lr.startColor = c;
                lr.endColor = c;
            }
            if (!algum) Destroy(gameObject);
        }
    }
}
