using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Mirando com arma de fogo, inclina a coluna (quadril -> peito -> peito alto) para cima/baixo ate o cano apontar
    /// para o ponto mirado. Bracos, maos e arma vao juntos (sao filhos do peito), entao o tiro sai de onde a arma aponta.
    /// Roda depois da animacao e antes dos ajustes das maos (RifleNoPeito / MaoApoioPistola).
    /// Quem mira chama Mirar(ponto) a cada quadro (jogador e bandidos).
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class MiraColuna : MonoBehaviour
    {
        [Tooltip("Quanto da inclinacao vai para cada osso (coluna, peito, peito alto)")]
        public Vector3 divisao = new Vector3(0.3f, 0.3f, 0.4f);
        [Tooltip("Inclinacao maxima para cima e para baixo (graus)")]
        public float limite = 60f;
        [Tooltip("Rapidez para entrar/sair da mira")]
        public float velocidadePeso = 5f;
        [Tooltip("Suavidade da correcao (s)")]
        public float suavidade = 0.06f;

        Animator anim;
        Transform coluna, peito, peitoAlto, ombro;
        ArmaDeFogo[] armas;
        Vector3 alvo;
        float ultimoPedido = -10f, peso, angulo, anguloVel;
        // boca do cano no espaco do peito, medida no fim do quadro anterior (depois do rifle/pistola no lugar)
        Vector3 bocaNoPeito;
        bool temMedida;
        Transform referencia;

        /// <summary>Componente do personagem (cria se nao tiver).</summary>
        public static MiraColuna De(Component c) => c.TryGetComponent(out MiraColuna m) ? m : c.gameObject.AddComponent<MiraColuna>();

        /// <summary>Mira neste ponto (chamar a cada quadro enquanto mira).</summary>
        public void Mirar(Vector3 ponto) { alvo = ponto; ultimoPedido = Time.time; }

        void Awake()
        {
            anim = GetComponent<Animator>();
            armas = GetComponents<ArmaDeFogo>();
            if (anim && anim.isHuman)
            {
                coluna = anim.GetBoneTransform(HumanBodyBones.Spine);
                peito = anim.GetBoneTransform(HumanBodyBones.Chest);
                peitoAlto = anim.GetBoneTransform(HumanBodyBones.UpperChest);
                ombro = anim.GetBoneTransform(HumanBodyBones.RightShoulder) ?? anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                referencia = peitoAlto ? peitoAlto : peito ? peito : coluna;
            }
            gameObject.AddComponent<MiraColunaMedida>().mira = this;
        }

        ArmaDeFogo Ativa()
        {
            foreach (var a in armas) if (a && a.Ativa) return a;
            return null;
        }

        void LateUpdate()
        {
            if (!anim || !anim.enabled || !coluna) return;
            var arma = Ativa();
            bool mirando = arma && arma.Mirando && Time.time - ultimoPedido < 0.25f;
            float dt = Time.deltaTime;
            peso = Mathf.MoveTowards(peso, mirando ? 1f : 0f, velocidadePeso * dt);
            if (peso <= 0f) { angulo = 0f; anguloVel = 0f; return; }

            // correcao: a pose de mira das animacoes deixa a arma nivelada; inclina o tronco pelo angulo vertical
            // de "ombro -> alvo" (sem medir a arma: medir a arma realimentava a correcao e entortava o corpo)
            var pivo = ombro ? ombro.position : peito ? peito.position : coluna.position;
            var direita = transform.right;
            var paraAlvo = alvo - pivo;
            float horizontal = Vector3.ProjectOnPlane(paraAlvo, Vector3.up).magnitude;
            float desejado = 0f;
            if (mirando && paraAlvo.sqrMagnitude > 1e-4f)
                desejado = Mathf.Clamp(-Mathf.Atan2(paraAlvo.y, Mathf.Max(horizontal, .05f)) * Mathf.Rad2Deg, -limite, limite);
            // a pose de cada quadro ja vem sem a correcao: o "desejado" e a correcao total
            angulo = Mathf.SmoothDamp(angulo, desejado, ref anguloVel, suavidade, Mathf.Infinity, dt);
            float total = angulo * peso;
            var d = divisao;
            if (!peitoAlto) { d.y += d.z; d.z = 0f; }
            if (!peito) { d.x += d.y; d.y = 0f; }
            Girar(coluna, total * d.x, direita);
            Girar(peito, total * d.y, direita);
            Girar(peitoAlto, total * d.z, direita);
        }

        /// <summary>Fim do quadro: guarda onde a boca do cano ficou em relacao ao peito.</summary>
        internal void Medir()
        {
            var arma = Ativa();
            if (!arma || !referencia) { temMedida = false; return; }
            bocaNoPeito = referencia.InverseTransformPoint(arma.Boca);
            temMedida = true;
        }

        static void Girar(Transform osso, float graus, Vector3 eixo)
        {
            if (!osso || Mathf.Abs(graus) < 0.001f) return;
            osso.rotation = Quaternion.AngleAxis(graus, eixo) * osso.rotation;
        }
    
    }

    /// <summary>Roda depois de tudo (maos e arma no lugar) para a MiraColuna medir a arma.</summary>
    [DefaultExecutionOrder(500)]
    public class MiraColunaMedida : MonoBehaviour
    {
        internal MiraColuna mira;
        void LateUpdate() { if (mira) mira.Medir(); }
    }
}
