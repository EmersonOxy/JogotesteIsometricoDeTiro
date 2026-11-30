using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// A pistola (prefab Pistola): toca as animacoes das pecas (disparo e recarga), mostra o risco do tiro e,
    /// na recarga, coloca uma copia do carregador na mao esquerda enquanto ela vai ate a cintura e volta.
    /// O cano aponta para o +Z local da raiz; a boca e o osso "Clarao".
    /// </summary>
    public class PistolaArma : MonoBehaviour
    {
        [Header("Tempos da recarga (iguais aos da animacao)")]
        [Tooltip("O carregador ja saiu do cabo e a mao esquerda pega")]
        public float pegaCarregador = 0.22f;
        [Tooltip("A copia na mao aparece (o carregador do cabo some)")]
        public float mostraNaMao = 0.30f;
        [Tooltip("A copia some (o carregador volta para o cabo)")]
        public float someDaMao = 0.95f;

        [Header("Risco do tiro")]
        public Color corRisco = new Color(1f, 0.85f, 0.4f, 0.9f);
        public float larguraRisco = 0.015f;
        public float duracaoRisco = 0.06f;

        static readonly int EstadoPronta = Animator.StringToHash("Pronta");
        static readonly int EstadoDisparo = Animator.StringToHash("Disparo");
        static readonly int EstadoRecarga = Animator.StringToHash("Recarga");

        Animator animator;
        Transform boca, carregador;
        GameObject copiaCarregador;
        Transform maoEsquerda;
        float tempoRecarga = -1f;
        LineRenderer risco;
        float tempoRisco;

        /// <summary>Ponto da boca do cano (no mundo).</summary>
        public Vector3 Boca => boca ? boca.position : transform.position + transform.forward * 0.15f;
        public bool Recarregando => tempoRecarga >= 0f;

        void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            if (animator) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Clarao") boca = t;
                if (t.name == "Pistola_Carregador") carregador = t;
            }
            if (carregador)
            {
                copiaCarregador = Instantiate(carregador.gameObject);
                copiaCarregador.name = "Carregador_Mao";
                copiaCarregador.SetActive(false);
            }
        }

        void OnDestroy()
        {
            if (copiaCarregador) Destroy(copiaCarregador);
        }

        /// <summary>Animacao do tiro (ferrolho, cao, clarao) e o risco ate o ponto atingido.</summary>
        public void Disparar(Vector3 pontoAtingido)
        {
            if (animator) animator.Play(EstadoDisparo, 0, 0f);
            MostrarRisco(Boca, pontoAtingido);
        }

        /// <summary>Animacao da recarga das pecas. maoEsq = osso da mao esquerda do personagem.</summary>
        public void Recarregar(Transform maoEsq)
        {
            if (animator) animator.Play(EstadoRecarga, 0, 0f);
            maoEsquerda = maoEsq;
            tempoRecarga = 0f;
        }

        /// <summary>Cancela a recarga (ex.: o personagem morreu).</summary>
        public void Cancelar()
        {
            tempoRecarga = -1f;
            if (copiaCarregador) { copiaCarregador.transform.SetParent(null); copiaCarregador.SetActive(false); }
            if (animator) animator.Play(EstadoPronta, 0, 0f);
        }

        void Update()
        {
            if (tempoRecarga >= 0f)
            {
                float antes = tempoRecarga;
                tempoRecarga += Time.deltaTime;
                if (copiaCarregador && carregador && maoEsquerda)
                {
                    // no instante em que a mao pega: a copia fica onde o carregador esta, presa na mao
                    if (antes < pegaCarregador && tempoRecarga >= pegaCarregador)
                    {
                        copiaCarregador.transform.SetParent(null);
                        copiaCarregador.transform.SetPositionAndRotation(carregador.position, carregador.rotation);
                        copiaCarregador.transform.localScale = carregador.lossyScale;
                        copiaCarregador.transform.SetParent(maoEsquerda, true);
                    }
                    copiaCarregador.SetActive(tempoRecarga >= mostraNaMao && tempoRecarga < someDaMao);
                }
                if (tempoRecarga >= someDaMao + 0.6f) tempoRecarga = -1f;
            }
            if (risco && risco.enabled)
            {
                tempoRisco += Time.deltaTime;
                var c = corRisco;
                c.a *= Mathf.Clamp01(1f - tempoRisco / duracaoRisco);
                risco.startColor = c;
                risco.endColor = new Color(c.r, c.g, c.b, c.a * 0.3f);
                if (tempoRisco >= duracaoRisco) risco.enabled = false;
            }
        }

        void MostrarRisco(Vector3 de, Vector3 ate)
        {
            if (!risco)
            {
                var go = new GameObject("RiscoTiro");
                risco = go.AddComponent<LineRenderer>();
                var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                risco.sharedMaterial = new Material(sh) { name = "M_RiscoTiro" };
                risco.positionCount = 2;
                risco.useWorldSpace = true;
                risco.numCapVertices = 0;
                risco.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                risco.receiveShadows = false;
            }
            risco.widthMultiplier = larguraRisco;
            risco.SetPosition(0, de);
            risco.SetPosition(1, ate);
            risco.enabled = true;
            tempoRisco = 0f;
        }
    }
}
