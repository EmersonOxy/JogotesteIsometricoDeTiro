using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// IK da mao esquerda na pistola (Humanoid): a cada quadro o braco esquerdo e levado ate o lado esquerdo do cabo,
    /// com a palma virada para a pistola e os dedos para frente. Assim a mao fica presa na arma mesmo quando a
    /// conversao das animacoes para o Humanoid (limites dos musculos) tiraria ela do lugar.
    /// Funciona na camada "Pistola" do Animator (com "IK Pass" ligado). Na recarga e ao pegar item a mao fica livre.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Animator))]
    public class MaoApoioPistola : MonoBehaviour
    {
        public PistolaArma pistola;
        [Tooltip("Centro da mao esquerda no espaco da pistola (lado esquerdo do cabo)")]
        public Vector3 centroPalma = new Vector3(-0.034f, -0.010f, 0.004f);
        [Tooltip("Para onde apontam os dedos (espaco da pistola): para frente, um pouco para baixo")]
        public Vector3 dedos = new Vector3(0f, -0.259f, 0.966f);
        [Tooltip("Para onde a palma olha (espaco da pistola): para a pistola")]
        public Vector3 palma = new Vector3(1f, 0f, 0f);
        [Tooltip("Distancia do punho ate o centro da mao (m)")]
        public float centroDaMao = 0.068f;
        [Range(0f, 1f)] public float pesoPosicao = 1f;
        [Tooltip("Onde fica o cotovelo esquerdo (espaco do personagem, a partir do meio entre o ombro e a mao): para fora e para baixo")]
        public Vector3 dicaCotovelo = new Vector3(-0.22f, -0.18f, 0.06f);
        [Range(0f, 1f)] public float pesoDicaCotovelo = 0.8f;
        [Range(0f, 1f)] public float pesoRotacao = 1f;
        [Tooltip("Rapidez com que o IK entra e sai (por segundo)")]
        public float velocidade = 10f;

        [Header("Eixos do osso da mao (preenchidos pelo setup, na pose T)")]
        public Vector3 dedosNoOsso = Vector3.down;
        public Vector3 palmaNoOsso = Vector3.forward;
        [Tooltip("Giro entre o objetivo de IK do Humanoid e o osso da mao (constante do avatar; medido pelo setup)")]
        public Quaternion giroIK = Quaternion.identity;
        public bool giroIKMedido;

        /// <summary>Usado pelo setup: guarda o objetivo de IK da mao vindo da animacao (sem IK aplicado).</summary>
        [System.NonSerialized] public bool medindo;
        [System.NonSerialized] public Quaternion ultimoObjetivo = Quaternion.identity;
        [System.NonSerialized] public bool mediu;

        Animator animator;
        bool esperandoMedida;
        CombatePersonagem combate;
        AtiradorPistola atirador;
        int camadaPistola = -1;
        float peso;

        void OnEnable()
        {
            animator = GetComponent<Animator>();
            combate = GetComponent<CombatePersonagem>();
            atirador = GetComponent<AtiradorPistola>();
            if (!pistola) pistola = GetComponentInChildren<PistolaArma>(true);
            camadaPistola = animator ? animator.GetLayerIndex("Pistola") : -1;
        }

        float PesoAlvo()
        {
            if (!pistola || !pistola.gameObject.activeInHierarchy) return 0f;
            if (Application.isPlaying)
            {
                if (!combate || combate.ArmaAtual != CombatePersonagem.Arma.Pistola) return 0f;
                if (combate.EmMorteOuNascimento || combate.Pegando || combate.MaosOcupadas) return 0f;
                if (atirador && atirador.Recarregando) return 0f;              // a mao esquerda vai ate a cintura
            }
            return camadaPistola >= 0 ? animator.GetLayerWeight(camadaPistola) : 1f;
        }

        void OnAnimatorIK(int layerIndex)
        {
            if (!animator || layerIndex != camadaPistola) return;
            if (medindo)
            {
                ultimoObjetivo = animator.GetIKRotation(AvatarIKGoal.LeftHand);
                mediu = true;
                animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                return;
            }
            float alvo = PesoAlvo();
            if (Application.isPlaying && !giroIKMedido && alvo > 0f)
            {
                // primeiro quadro com a pistola: mede o giro do objetivo de IK (sem IK neste quadro; termina no LateUpdate)
                ultimoObjetivo = animator.GetIKRotation(AvatarIKGoal.LeftHand);
                esperandoMedida = true;
                animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                return;
            }
            peso = Application.isPlaying ? Mathf.MoveTowards(peso, alvo, velocidade * Time.deltaTime) : alvo;
            if (peso <= 0.001f)
            {
                animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                return;
            }
            var p = pistola.transform;
            var dedosMundo = p.TransformDirection(dedos).normalized;
            var palmaMundo = p.TransformDirection(palma).normalized;
            // rotacao que o OSSO da mao deve ter
            var rotOsso = Base(dedosMundo, palmaMundo) * Quaternion.Inverse(Base(dedosNoOsso, palmaNoOsso));
            // o objetivo de IK do Humanoid tem um giro proprio em relacao ao osso: compensa
            var giro = giroIK;
            if (!giroIKMedido)
            {
                var osso = animator.GetBoneTransform(HumanBodyBones.LeftHand);
                giro = Quaternion.Inverse(animator.GetIKRotation(AvatarIKGoal.LeftHand)) * osso.rotation;
            }
            var rotIK = rotOsso * Quaternion.Inverse(giro);
            var punho = p.TransformPoint(centroPalma) - dedosMundo * centroDaMao;
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, peso * pesoPosicao);
            animator.SetIKRotationWeight(AvatarIKGoal.LeftHand, peso * pesoRotacao);
            animator.SetIKPosition(AvatarIKGoal.LeftHand, punho);
            animator.SetIKRotation(AvatarIKGoal.LeftHand, rotIK);
            // cotovelo para fora e para baixo (sem dica o IK pode deixar o braco dentro do peito)
            var ombro = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            if (ombro)
            {
                var dica = Vector3.Lerp(ombro.position, punho, 0.5f) + transform.rotation * dicaCotovelo;
                animator.SetIKHintPosition(AvatarIKHint.LeftElbow, dica);
                animator.SetIKHintPositionWeight(AvatarIKHint.LeftElbow, peso * pesoDicaCotovelo);
            }
        }

        void LateUpdate()
        {
            if (!esperandoMedida || !animator) return;
            esperandoMedida = false;
            var osso = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            giroIK = Quaternion.Inverse(ultimoObjetivo) * osso.rotation;
            giroIKMedido = true;
        }

        /// <summary>Rotacao cujo "frente" e 'a' e cujo "cima" e 'b' (ortogonalizado).</summary>
        static Quaternion Base(Vector3 a, Vector3 b)
        {
            a.Normalize();
            b = Vector3.ProjectOnPlane(b, a);
            if (b.sqrMagnitude < 1e-6f) b = Vector3.Cross(a, Vector3.right);
            return Quaternion.LookRotation(a, b.normalized);
        }
    }
}
