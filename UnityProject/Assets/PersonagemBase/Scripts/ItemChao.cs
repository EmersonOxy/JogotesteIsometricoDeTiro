using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PersonagemBase
{
    /// <summary>
    /// Item caido no chao (ex.: moedas). Mostra uma linha vertical fina saindo do meio do item:
    /// opacidade menor embaixo, afina e some na ponta de cima. Tem uma area clicavel (o jogador clica
    /// e o personagem vai ate o item e pega). A aparencia da linha vem de Resources/ConfigLinhaItem (vale para todos os itens).
    /// </summary>
    [RequireComponent(typeof(ObjetoFisico))]
    public class ItemChao : MonoBehaviour
    {
        [Header("Item")]
        public string nomeItem = "Moedas";
        public int quantidade = 1;
        [Tooltip("Raio da area clicavel em volta do meio do item (m)")]
        public float raioClique = 0.3f;

        [Header("Linha vertical")]
        [Tooltip("Usa a configuracao compartilhada (Resources/ConfigLinhaItem) - vale para todos os itens, inclusive os que caem depois. Desmarque para este item ter uma linha propria.")]
        public bool usarConfigCompartilhada = true;
        [Tooltip("Linha so deste item (usada quando 'usar config compartilhada' esta desmarcado ou o arquivo nao existe)")]
        public AparenciaLinha linhaPropria = new AparenciaLinha();

        /// <summary>Aparencia da linha que este item esta usando.</summary>
        public AparenciaLinha Linha => usarConfigCompartilhada && ConfigLinhaItem.Atual ? ConfigLinhaItem.Atual.linha : linhaPropria;

        /// <summary>Itens no chao (para o jogador achar o mais proximo).</summary>
        public static readonly List<ItemChao> Todos = new List<ItemChao>();

        static Material materialLinha;
        const int Pontos = 12;
        LineRenderer nucleo, halo;
        Vector3 centroLocal;
        bool coletado;
        readonly Gradient grad = new Gradient();
        readonly GradientColorKey[] corKeys = new GradientColorKey[2];
        readonly GradientAlphaKey[] alfaKeys = new GradientAlphaKey[3];
        readonly Vector3[] pos = new Vector3[Pontos];

        public bool Coletado => coletado;
        /// <summary>Meio do item no mundo.</summary>
        public Vector3 Centro => transform.TransformPoint(centroLocal);

        void Awake()
        {
            if (!GetComponent<ObjetoFisico>()) gameObject.AddComponent<ObjetoFisico>();
            CalcularCentro();
            if (!GetComponent<Collider>())
            {
                var esfera = gameObject.AddComponent<SphereCollider>();
                esfera.isTrigger = true;
                esfera.center = centroLocal;
                esfera.radius = raioClique / Mathf.Max(0.0001f, transform.lossyScale.x);
            }
            nucleo = CriarLinha("Linha");
            halo = CriarLinha("Clarao");
            Aplicar();
        }

        void OnEnable() { if (!Todos.Contains(this)) Todos.Add(this); }
        void OnDisable() => Todos.Remove(this);

        void CalcularCentro()
        {
            var rs = GetComponentsInChildren<Renderer>();
            bool achou = false;
            var b = new Bounds(transform.position, Vector3.zero);
            foreach (var r in rs)
            {
                if (r is LineRenderer) continue;
                if (!achou) { b = r.bounds; achou = true; }
                else b.Encapsulate(r.bounds);
            }
            centroLocal = transform.InverseTransformPoint(b.center);
        }

        LineRenderer CriarLinha(string nome)
        {
            if (!materialLinha)
            {
                var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                materialLinha = new Material(sh) { name = "M_LinhaItem" };
            }
            var go = new GameObject(nome);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = materialLinha;
            lr.useWorldSpace = true;
            lr.positionCount = Pontos;
            lr.alignment = LineAlignment.View;
            lr.numCapVertices = 0;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.textureMode = LineTextureMode.Stretch;
            return lr;
        }

        void Update()
        {
            if (!coletado) Aplicar();
        }

        void OnValidate()
        {
            if (Application.isPlaying && nucleo) Aplicar();
        }

        /// <summary>Atualiza a linha com os valores do Inspector (ou da configuracao compartilhada).</summary>
        public void Aplicar()
        {
            if (!nucleo || !halo) return;
            var L = Linha;
            nucleo.enabled = halo.enabled = L.mostrarLinha && !coletado;
            if (!nucleo.enabled) return;
            halo.enabled = L.clarao > 0.001f;
            var baseL = Centro + L.deslocamento;
            for (int i = 0; i < Pontos; i++)
                pos[i] = baseL + Vector3.up * (L.comprimento * i / (Pontos - 1));
            float pulso = 1f - L.pulsar * 0.5f * (1f + Mathf.Sin(Time.time * L.velocidadePulsar * Mathf.PI));
            var curva = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(Mathf.Clamp(L.inicioAfinar, 0.01f, 0.99f), 1f),
                                           new Keyframe(1f, L.larguraPonta));
            // de longe a linha fica com pelo menos 'larguraMinimaTela' pixels (e o brilho cai um pouco para compensar)
            float larg = L.largura, fator = 1f;
            var cam = Camera.main;
            if (cam && L.larguraMinimaTela > 0f)
            {
                float dist = Vector3.Distance(cam.transform.position, baseL);
                float porPixel = cam.orthographic ? 2f * cam.orthographicSize / Screen.height
                                                  : 2f * dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Screen.height;
                float minimo = porPixel * L.larguraMinimaTela;
                if (minimo > larg) { fator = Mathf.Lerp(1f, 0.75f, Mathf.Clamp01(minimo / larg - 1f)); larg = minimo; }
            }
            Configurar(L, nucleo, curva, larg, L.brilho * pulso * fator);
            Configurar(L, halo, curva, larg * L.larguraClarao, L.clarao * pulso * fator);
        }

        void Configurar(AparenciaLinha L, LineRenderer lr, AnimationCurve curva, float larg, float alfa)
        {
            lr.SetPositions(pos);
            lr.widthCurve = curva;
            lr.widthMultiplier = larg;
            corKeys[0] = new GradientColorKey(L.cor, 0f);
            corKeys[1] = new GradientColorKey(L.cor, 1f);
            alfaKeys[0] = new GradientAlphaKey(alfa * L.opacidadeBase, 0f);
            alfaKeys[1] = new GradientAlphaKey(alfa, Mathf.Clamp(L.pontoMaisForte, 0.01f, 0.99f));
            alfaKeys[2] = new GradientAlphaKey(alfa * L.opacidadePonta, 1f);
            grad.SetKeys(corKeys, alfaKeys);
            lr.colorGradient = grad;
        }

        /// <summary>O personagem pegou o item: vai para a mao, a linha some e o objeto e apagado.</summary>
        public void Coletar(Transform mao)
        {
            if (coletado) return;
            coletado = true;
            GetComponent<ObjetoFisico>()?.Suspender();
            Todos.Remove(this);
            if (nucleo) nucleo.enabled = false;
            if (halo) halo.enabled = false;
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            if (mao) transform.SetParent(mao, true);
            Destroy(gameObject, 0.9f);
        }

        void OnDrawGizmosSelected()
        {
            var L = Linha;
            Gizmos.color = L.cor;
            var c = Application.isPlaying ? Centro : transform.position;
            Gizmos.DrawLine(c + L.deslocamento, c + L.deslocamento + Vector3.up * L.comprimento);
            Gizmos.DrawWireSphere(c, raioClique);
        }
    }
}
