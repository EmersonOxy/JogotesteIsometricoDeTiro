using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Cada zumbi com uma postura propria por cima da animacao (sorteada ao nascer): mais ou menos curvado, cabeca
    /// tombada para um lado, um ombro caido. Junto com o espelhamento, o ponto do ciclo e o ritmo (InimigoZumbi),
    /// os zumbis nao andam todos iguais.
    /// </summary>
    [DefaultExecutionOrder(-25)]
    public class ZumbiVariacao : MonoBehaviour
    {
        [Tooltip("Curvatura extra da coluna (graus, para frente)")]
        public float curvatura;
        [Tooltip("Cabeca tombada para o lado (graus)")]
        public float cabecaLado;
        [Tooltip("Cabeca para baixo (graus)")]
        public float cabecaBaixo;
        [Tooltip("Ombro caido (graus; + esquerdo, - direito)")]
        public float ombroCaido;

        Animator anim;
        Transform coluna, peito, pescoco, cabeca, ombroE, ombroD;

        /// <summary>Sorteia uma postura nova.</summary>
        public void Sortear()
        {
            curvatura = Random.Range(-2f, 12f);
            cabecaLado = Random.Range(-16f, 16f);
            cabecaBaixo = Random.Range(-4f, 14f);
            ombroCaido = Random.value < 0.5f ? Random.Range(-10f, -3f) : Random.Range(3f, 10f);
        }

        void Awake()
        {
            anim = GetComponent<Animator>();
            if (!anim || !anim.isHuman) { enabled = false; return; }
            coluna = anim.GetBoneTransform(HumanBodyBones.Spine);
            peito = anim.GetBoneTransform(HumanBodyBones.Chest);
            pescoco = anim.GetBoneTransform(HumanBodyBones.Neck);
            cabeca = anim.GetBoneTransform(HumanBodyBones.Head);
            ombroE = anim.GetBoneTransform(HumanBodyBones.LeftShoulder);
            ombroD = anim.GetBoneTransform(HumanBodyBones.RightShoulder);
        }

        void LateUpdate()
        {
            if (!anim.enabled) return;
            var lado = transform.right;
            var frente = transform.forward;
            Girar(coluna, curvatura * 0.5f, lado);
            Girar(peito, curvatura * 0.5f, lado);
            Girar(pescoco, cabecaBaixo * 0.4f, lado);
            Girar(cabeca, cabecaBaixo * 0.6f, lado);
            Girar(pescoco, cabecaLado * 0.4f, frente);
            Girar(cabeca, cabecaLado * 0.6f, frente);
            if (ombroCaido > 0f) Girar(ombroE, ombroCaido, frente);
            else Girar(ombroD, ombroCaido, frente);
        }

        static void Girar(Transform t, float graus, Vector3 eixo)
        {
            if (t && Mathf.Abs(graus) > 0.01f) t.rotation = Quaternion.AngleAxis(graus, eixo) * t.rotation;
        }
    }
}
