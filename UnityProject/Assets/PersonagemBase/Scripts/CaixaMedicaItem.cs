using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Caixa medica no chao: abre a tampa quando o jogador chega perto e fecha quando ele se afasta.
    /// O Animator do modelo tem os estados Fechada, Abrir, Aberta e Fechar. O ItemChao (no mesmo objeto) cuida do
    /// clique e de pegar (vira um kit medico na VidaJogador).
    /// </summary>
    public class CaixaMedicaItem : MonoBehaviour
    {
        [Tooltip("Distancia do jogador em que a tampa abre (m)")]
        public float raioAbrir = 2.2f;
        [Tooltip("Folga para fechar (evita abrir e fechar sem parar na borda)")]
        public float folga = 0.5f;

        static readonly int Abrir = Animator.StringToHash("Abrir");
        static readonly int Fechar = Animator.StringToHash("Fechar");

        Animator animator;
        Transform jogador;
        bool aberta;
        float procurar;

        void Awake()
        {
            animator = GetComponentInChildren<Animator>();
            if (animator) animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        void Update()
        {
            if (!animator) return;
            if (!jogador)
            {
                procurar -= Time.deltaTime;
                if (procurar > 0f) return;
                procurar = 1f;
                var cj = FindAnyObjectByType<ControleJogador>();
                if (!cj) return;
                jogador = cj.transform;
            }
            var d = jogador.position - transform.position;
            d.y = 0f;
            float dist = d.magnitude;
            if (!aberta && dist < raioAbrir) { aberta = true; animator.Play(Abrir, 0, 0f); }
            else if (aberta && dist > raioAbrir + folga) { aberta = false; animator.Play(Fechar, 0, 0f); }
        }
    }
}
