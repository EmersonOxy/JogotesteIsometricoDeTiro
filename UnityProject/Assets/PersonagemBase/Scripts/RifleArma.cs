using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// O rifle de caca (prefab Rifle): toca as animacoes das pecas (tiro = coice + ferrolho com a capsula saindo;
    /// recarga = ferrolho abre, um cartucho entra pela janela, ferrolho fecha) e mostra o risco do tiro.
    /// Fica preso na mao esquerda do personagem. O cano aponta para o +Z local da raiz; a boca e o osso "Clarao";
    /// o punho da coronha (onde a mao direita segura) e a origem.
    /// </summary>
    public class RifleArma : MonoBehaviour
    {
        [Header("Risco do tiro")]
        public Color corRisco = new Color(1f, 0.85f, 0.4f, 0.9f);
        public float larguraRisco = 0.02f;
        public float duracaoRisco = 0.08f;

        static readonly int EstadoPronto = Animator.StringToHash("Pronto");
        static readonly int EstadoTiro = Animator.StringToHash("Tiro");
        static readonly int EstadoRecarga = Animator.StringToHash("Recarga");

        Animator animator;
        Transform boca;
        LineRenderer risco;
        float tempoRisco;

        /// <summary>Ponto da boca do cano (no mundo).</summary>
        public Vector3 Boca => boca ? boca.position : transform.position + transform.forward * 0.7f;

        void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            if (animator) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Clarao") boca = t;
                else if (t.name == "Capsula") JanelaCapsula = t;
            }
            // a capsula animada fica escondida: quem aparece e a capsula com fisica (CapsulaEjetada)
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.name.Contains("Capsula")) r.enabled = false;
        }

        /// <summary>Osso da capsula (na janela de ejecao quando o ferrolho recua).</summary>
        public Transform JanelaCapsula { get; private set; }

        /// <summary>Comeca a animacao do tiro (coice, clarao, ferrolho e capsula).</summary>
        public void Tiro() { if (animator) animator.Play(EstadoTiro, 0, 0f); }

        /// <summary>Animacao de colocar um cartucho.</summary>
        public void Recarga() { if (animator) animator.Play(EstadoRecarga, 0, 0f); }

        /// <summary>Volta ao normal (ex.: o personagem morreu no meio da recarga).</summary>
        public void Cancelar() { if (animator) animator.Play(EstadoPronto, 0, 0f); }

        void Update()
        {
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

        /// <summary>Risco do tiro da boca ate o ponto atingido.</summary>
        public void MostrarRisco(Vector3 de, Vector3 ate)
        {
            if (!risco)
            {
                var go = new GameObject("RiscoTiroRifle");
                risco = go.AddComponent<LineRenderer>();
                var sh = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
                risco.sharedMaterial = new Material(sh) { name = "M_RiscoTiroRifle" };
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

        void OnDestroy()
        {
            if (risco) Destroy(risco.gameObject);
        }
    }
}
