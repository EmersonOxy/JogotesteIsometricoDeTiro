using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Enquanto o personagem esta no Idle_Padrao, de tempos em tempos toca uma variacao
    /// (olhar para os lados ou balancar o pe) e depois volta ao idle padrao.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class IdleVariacoes : MonoBehaviour
    {
        [Tooltip("Tempo minimo e maximo (segundos) no idle padrao antes de uma variacao")]
        public Vector2 intervalo = new Vector2(7f, 14f);
        public bool ativo = true;

        static readonly int OlharLados = Animator.StringToHash("OlharLados");
        static readonly int BalancarPe = Animator.StringToHash("BalancarPe");
        static readonly int EstadoPadrao = Animator.StringToHash("Idle_Padrao");

        Animator animator;
        float proxima;

        void Awake()
        {
            animator = GetComponent<Animator>();
            Agendar();
        }

        void Agendar() => proxima = Time.time + Random.Range(intervalo.x, intervalo.y);

        void Update()
        {
            if (!ativo || animator.runtimeAnimatorController == null) return;
            var estado = animator.GetCurrentAnimatorStateInfo(0);
            if (estado.shortNameHash != EstadoPadrao || animator.IsInTransition(0))
            {
                Agendar();
                return;
            }
            if (Time.time >= proxima)
            {
                animator.SetTrigger(Random.value < 0.5f ? OlharLados : BalancarPe);
                Agendar();
            }
        }
    }
}
