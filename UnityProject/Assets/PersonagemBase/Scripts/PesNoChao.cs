using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Pes no chao de verdade (terreno com subidas e descidas): depois da animacao, cada pe e levado para a altura do
    /// chao embaixo dele, mantendo o quanto a animacao levanta o pe (o passo continua igual, so que em cima do terreno).
    /// O quadril desce o necessario para o pe mais baixo alcancar o chao, e o pe apoiado inclina junto com o chao.
    /// IK de dois ossos (coxa -> canela -> pe), sem depender das camadas do Animator.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public class PesNoChao : MonoBehaviour
    {
        [Tooltip("Quanto o quadril pode descer para o pe alcancar um chao mais baixo (m)")]
        public float descidaMaxima = 0.35f;
        [Tooltip("Quanto o pe pode subir para um chao mais alto (m)")]
        public float subidaMaxima = 0.3f;
        [Tooltip("Suavidade do quadril (s)")]
        public float suavidade = 0.08f;
        [Tooltip("Acima desta altura (m) o pe esta no ar e nao inclina com o chao")]
        public float alturaPeNoAr = 0.12f;

        Animator anim;
        CharacterController cc;
        Transform quadril, coxaE, joelhoE, peE, coxaD, joelhoD, peD;
        float alturaTornozeloE, alturaTornozeloD, desce, desceVel;
        readonly RaycastHit[] hits = new RaycastHit[12];

        /// <summary>Adiciona no personagem (se ainda nao tiver).</summary>
        public static void Garantir(Component c) { if (c && !c.GetComponent<PesNoChao>()) c.gameObject.AddComponent<PesNoChao>(); }

        void Awake()
        {
            anim = GetComponent<Animator>();
            cc = GetComponent<CharacterController>();
            if (!anim || !anim.isHuman) { enabled = false; return; }
            quadril = anim.GetBoneTransform(HumanBodyBones.Hips);
            coxaE = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            joelhoE = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            peE = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            coxaD = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            joelhoD = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            peD = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            alturaTornozeloE = anim.leftFeetBottomHeight;
            alturaTornozeloD = anim.rightFeetBottomHeight;
            if (!quadril || !coxaE || !joelhoE || !peE || !coxaD || !joelhoD || !peD) enabled = false;
        }

        void LateUpdate()
        {
            if (!anim.enabled || (cc && !cc.enabled))
            {
                desce = 0f; desceVel = 0f;
                return;
            }
            float baseY = transform.position.y;
            bool noChao = !cc || cc.isGrounded;
            var pE = peE.position;
            var pD = peD.position;
            var rE = peE.rotation;
            var rD = peD.rotation;
            bool okE = Chao(pE, baseY, out float dE, out var nE);
            bool okD = Chao(pD, baseY, out float dD, out var nD);
            if (!noChao) { okE = okD = false; }
            float alvo = Mathf.Clamp(Mathf.Min(okE ? dE : 0f, okD ? dD : 0f, 0f), -descidaMaxima, 0f);
            desce = Mathf.SmoothDamp(desce, alvo, ref desceVel, suavidade);
            if (Mathf.Abs(desce) > 1e-4f) quadril.position += Vector3.up * desce;
            if (okE) Perna(coxaE, joelhoE, peE, pE, rE, dE, nE, baseY, alturaTornozeloE);
            if (okD) Perna(coxaD, joelhoD, peD, pD, rD, dD, nD, baseY, alturaTornozeloD);
        }

        /// <summary>Altura do chao embaixo do pe em relacao aos pes do personagem (+ = mais alto).</summary>
        bool Chao(Vector3 pe, float baseY, out float d, out Vector3 normal)
        {
            d = 0f; normal = Vector3.up;
            var origem = new Vector3(pe.x, baseY + 0.6f, pe.z);
            int n = Physics.RaycastNonAlloc(origem, Vector3.down, hits, 0.6f + descidaMaxima + 0.2f, ~0, QueryTriggerInteraction.Ignore);
            float melhor = float.MaxValue;
            bool achou = false;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                var t = h.collider.transform;
                if (t.IsChildOf(transform)) continue;
                if (h.collider.attachedRigidbody && !h.collider.attachedRigidbody.isKinematic) continue;   // capsulas, itens soltos
                if (h.collider.GetComponentInParent<Combatente>()) continue;                               // outros personagens
                if (h.distance < melhor) { melhor = h.distance; d = h.point.y - baseY; normal = h.normal; achou = true; }
            }
            d = Mathf.Clamp(d, -descidaMaxima, subidaMaxima);
            return achou;
        }

        void Perna(Transform a, Transform b, Transform c, Vector3 peAnim, Quaternion rotAnim, float d, Vector3 normal,
                   float baseY, float tornozelo)
        {
            // o pe vai para a altura do chao + o quanto a animacao o levanta
            var alvo = peAnim + Vector3.up * d;
            // nunca abaixo do chao (o tornozelo fica pelo menos na altura dele acima do solo): o pe nao afunda
            alvo.y = Mathf.Max(alvo.y, baseY + d + Mathf.Min(tornozelo, 0.08f) * 0.9f);
            // quase no lugar da animacao: nao mexe (evita tremer e dobrar a perna esticada para o lado errado)
            if ((alvo - c.position).sqrMagnitude > 0.0001f) DoisOssos(a, b, c, alvo, transform.forward);
            float noAr = peAnim.y - baseY - tornozelo;
            float w = 1f - Mathf.Clamp01(noAr / Mathf.Max(0.01f, alturaPeNoAr));
            var incl = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, normal), w);
            c.rotation = incl * rotAnim;
        }

        /// <summary>IK analitico de dois ossos (mantem o joelho no mesmo plano em que a animacao o colocou).</summary>
        static void DoisOssos(Transform a, Transform b, Transform c, Vector3 t, Vector3 frente)
        {
            Vector3 A = a.position, B = b.position, C = c.position;
            float lab = (B - A).magnitude, lcb = (C - B).magnitude;
            float lat = Mathf.Clamp((t - A).magnitude, 0.01f, lab + lcb - 0.001f);
            float acab0 = Angulo((C - A), (B - A));
            float babc0 = Angulo((A - B), (C - B));
            float acat0 = Angulo((C - A), (t - A));
            float acab1 = Mathf.Acos(Mathf.Clamp((lcb * lcb - lab * lab - lat * lat) / (-2f * lab * lat), -1f, 1f));
            float babc1 = Mathf.Acos(Mathf.Clamp((lat * lat - lab * lab - lcb * lcb) / (-2f * lab * lcb), -1f, 1f));
            // eixo do joelho: pela dobra atual; com a perna quase reta usa a frente do personagem (o joelho dobra para frente)
            var meio = (A + C) * 0.5f;
            var dobra = B - meio;
            var joelhoFrente = dobra.sqrMagnitude > 0.0004f ? dobra : frente;
            var eixo0 = Vector3.Cross(C - A, joelhoFrente);
            if (eixo0.sqrMagnitude < 1e-8f) return;
            eixo0.Normalize();
            if (Vector3.Dot(Vector3.Cross(C - A, B - A), eixo0) < 0f && dobra.sqrMagnitude > 0.0004f) eixo0 = -eixo0;
            var eixo1 = Vector3.Cross(C - A, t - A);
            var ra = a.rotation;
            var rb = b.rotation;
            a.localRotation = a.localRotation * Quaternion.AngleAxis((acab1 - acab0) * Mathf.Rad2Deg, Quaternion.Inverse(ra) * eixo0);
            b.localRotation = b.localRotation * Quaternion.AngleAxis((babc1 - babc0) * Mathf.Rad2Deg, Quaternion.Inverse(rb) * eixo0);
            if (eixo1.sqrMagnitude > 1e-10f)
                a.localRotation = a.localRotation * Quaternion.AngleAxis(acat0 * Mathf.Rad2Deg, Quaternion.Inverse(ra) * eixo1.normalized);
        }

        static float Angulo(Vector3 u, Vector3 v) => Mathf.Acos(Mathf.Clamp(Vector3.Dot(u.normalized, v.normalized), -1f, 1f));
    }
}
