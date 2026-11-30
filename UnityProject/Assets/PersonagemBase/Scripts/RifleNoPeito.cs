using System.Collections.Generic;
using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Coloca o rifle exatamente onde ele esta nas animacoes do Blender, seguindo o PEITO do personagem
    /// (Animacoes/Rifle_Poses.json, exportado por Scripts/rifle_poses_unity.py, quadro a quadro de cada animacao da
    /// camada "Rifle"). Depois leva as duas maos ate o rifle com IK de dois ossos (depois da animacao):
    /// a esquerda na madeira e a direita no punho (a direita solta quando vai ao ferrolho/cintura/cartucho).
    /// Assim nao depende de como o Humanoid converte os bracos (cotovelo/punho), que mudava a posicao do rifle.
    /// Fora da camada do rifle (ex.: pegando item) o rifle volta a ficar so preso na mao esquerda.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [RequireComponent(typeof(Animator))]
    public class RifleNoPeito : MonoBehaviour
    {
        public TextAsset poses;
        public RifleArma rifle;

        [Header("Peito na pose T (preenchido pelo setup, espaco do personagem)")]
        public Vector3 peitoPosT;
        public Quaternion peitoRotT = Quaternion.identity;

        [Header("Eixos dos ossos das maos na pose T (preenchidos pelo setup)")]
        public Vector3 dedosNoOssoE = Vector3.down;
        public Vector3 palmaNoOssoE = Vector3.forward;
        public Vector3 dedosNoOssoD = Vector3.down;
        public Vector3 palmaNoOssoD = Vector3.forward;
        [Tooltip("Distancia do punho ate o centro da mao (m)")]
        public float centroDaMao = 0.068f;

        [Header("IK das maos")]
        [Range(0f, 1f)] public float pesoMaoEsquerda = 1f;
        [Range(0f, 1f)] public float pesoMaoDireita = 1f;
        [Range(0f, 1f)] public float pesoRotacaoMaos = 1f;
        [Tooltip("Para onde o cotovelo esquerdo tende a ir (espaco do personagem): para fora e para baixo, fora do peito")]
        public Vector3 dicaCotoveloEsquerdo = new Vector3(-0.8f, -1f, 0.1f);
        [Tooltip("Para onde o cotovelo direito tende a ir (espaco do personagem)")]
        public Vector3 dicaCotoveloDireito = new Vector3(0.8f, -1f, -0.1f);
        [Tooltip("Forca da dica do cotovelo (0 = so o lado da animacao)")]
        public float forcaDicaCotovelo = 1.5f;
        [Tooltip("Rapidez com que a mao direita sai e volta para o punho (por segundo)")]
        public float velocidadeMaoDireita = 14f;

        [System.Serializable] class Mao { public float[] centro, dedos, palma; }
        [System.Serializable] class Clip { public string nome; public int quadros; public float[] dados; }
        [System.Serializable] class Arquivo { public int fps; public Clip[] clips; public Mao maoEsq, maoDir; }

        struct Pose
        {
            public Vector3 pos, frente, cima;
            public static Pose Misturar(Pose a, Pose b, float t) => new Pose
            {
                pos = Vector3.Lerp(a.pos, b.pos, t),
                frente = Vector3.Slerp(a.frente, b.frente, t),
                cima = Vector3.Slerp(a.cima, b.cima, t),
            };
        }

        static readonly string[] Estados = { "Baixo", "Erguer", "Mirar", "Baixar", "Atirar", "Recarregar" };
        static readonly HashSet<string> EmLoop = new HashSet<string> { "Rifle_Baixo", "Rifle_Mirar" };

        Animator animator;
        AtiradorRifle atirador;
        int camada = -1;
        Arquivo arq;
        readonly Dictionary<int, Clip> porEstado = new Dictionary<int, Clip>();
        Vector3 localPos0;
        Quaternion localRot0;
        bool iniciado;
        float pesoD = 1f;

        Vector3 centroE, dedosE, palmaE, centroD, dedosD, palmaD;

        /// <summary>Centro da mao esquerda / direita no espaco do rifle (para conferir).</summary>
        public Vector3 CentroEsquerda { get { Iniciar(); return centroE; } }
        public Vector3 CentroDireita { get { Iniciar(); return centroD; } }

        static Vector3 V(float[] a, int i = 0) => a != null && a.Length >= i + 3 ? new Vector3(a[i], a[i + 1], a[i + 2]) : Vector3.zero;

        void Iniciar()
        {
            if (iniciado) return;
            iniciado = true;
            animator = GetComponent<Animator>();
            atirador = GetComponent<AtiradorRifle>();
            camada = animator ? animator.GetLayerIndex("Rifle") : -1;
            if (!rifle) rifle = GetComponentInChildren<RifleArma>(true);
            if (rifle) { localPos0 = rifle.transform.localPosition; localRot0 = rifle.transform.localRotation; }
            if (poses) arq = JsonUtility.FromJson<Arquivo>(poses.text);
            if (arq == null || arq.clips == null) { Debug.LogWarning("[RifleNoPeito] sem poses do rifle"); return; }
            foreach (var est in Estados)
            {
                var c = System.Array.Find(arq.clips, x => x.nome == "Rifle_" + est);
                if (c != null) porEstado[Animator.StringToHash(est)] = c;
            }
            centroE = V(arq.maoEsq?.centro); dedosE = V(arq.maoEsq?.dedos); palmaE = V(arq.maoEsq?.palma);
            centroD = V(arq.maoDir?.centro); dedosD = V(arq.maoDir?.dedos); palmaD = V(arq.maoDir?.palma);
        }

        void OnEnable() => Iniciar();

        void LateUpdate() => Aplicar(Time.deltaTime);

        Pose Amostrar(Clip c, float tNorm)
        {
            int n = Mathf.Max(1, c.quadros);
            float t = EmLoop.Contains(c.nome) ? Mathf.Repeat(tNorm, 1f) : Mathf.Clamp01(tNorm);
            float f = t * (n - 1);
            int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, n - 1);
            int j = Mathf.Min(i + 1, n - 1);
            float a = f - i;
            Pose P(int k) => new Pose { pos = V(c.dados, k * 9), frente = V(c.dados, k * 9 + 3), cima = V(c.dados, k * 9 + 6) };
            return Pose.Misturar(P(i), P(j), a);
        }

        bool PoseDaCamada(out Pose pose)
        {
            pose = default;
            var atual = animator.GetCurrentAnimatorStateInfo(camada);
            if (!porEstado.TryGetValue(atual.shortNameHash, out var ca)) return false;
            pose = Amostrar(ca, atual.normalizedTime);
            if (animator.IsInTransition(camada))
            {
                var prox = animator.GetNextAnimatorStateInfo(camada);
                if (porEstado.TryGetValue(prox.shortNameHash, out var cp))
                    pose = Pose.Misturar(pose, Amostrar(cp, prox.normalizedTime), animator.GetAnimatorTransitionInfo(camada).normalizedTime);
            }
            return true;
        }

        /// <summary>Posiciona o rifle e faz o IK das maos (chamado no LateUpdate; o setup chama direto para as fotos).</summary>
        public void Aplicar(float dt)
        {
            Iniciar();
            if (!rifle || !rifle.gameObject.activeInHierarchy || arq == null || camada < 0) return;
            float w = animator.GetLayerWeight(camada);
            var rt = rifle.transform;
            // pose "presa na mao esquerda" (o rifle e filho da mao)
            var natPos = rt.parent ? rt.parent.TransformPoint(localPos0) : rt.position;
            var natRot = rt.parent ? rt.parent.rotation * localRot0 : rt.rotation;
            if (w <= 0.001f || !PoseDaCamada(out var p))
            {
                rt.SetPositionAndRotation(natPos, natRot);
                return;
            }
            // pose do Blender (com o peito na pose T) -> segue o giro e o deslocamento do peito
            var peito = animator.GetBoneTransform(HumanBodyBones.UpperChest) ?? animator.GetBoneTransform(HumanBodyBones.Chest);
            var raiz = transform;
            var giro = peito.rotation * Quaternion.Inverse(raiz.rotation * peitoRotT);
            var pos = peito.position + giro * (raiz.TransformPoint(p.pos) - raiz.TransformPoint(peitoPosT));
            var rot = giro * (raiz.rotation * Quaternion.LookRotation(p.frente, p.cima));
            var finalPos = Vector3.Lerp(natPos, pos, w);
            var finalRot = Quaternion.Slerp(natRot, rot, w);
            rt.SetPositionAndRotation(finalPos, finalRot);

            // maos ate o rifle
            float alvoD = atirador ? atirador.PesoMaoDireita : 1f;
            pesoD = dt > 0f ? Mathf.MoveTowards(pesoD, alvoD, velocidadeMaoDireita * dt) : alvoD;
            Segurar(HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
                    rt, centroE, dedosE, palmaE, dedosNoOssoE, palmaNoOssoE, w * pesoMaoEsquerda, transform.rotation * dicaCotoveloEsquerdo);
            // o rifle e filho da mao esquerda: o IK dela arrasta o rifle junto, entao recoloca o rifle no lugar
            rt.SetPositionAndRotation(finalPos, finalRot);
            Segurar(HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                    rt, centroD, dedosD, palmaD, dedosNoOssoD, palmaNoOssoD, w * pesoMaoDireita * pesoD, transform.rotation * dicaCotoveloDireito);
        }

        void Segurar(HumanBodyBones ob, HumanBodyBones oa, HumanBodyBones om, Transform rt, Vector3 centro, Vector3 dedos,
                     Vector3 palma, Vector3 dedosOsso, Vector3 palmaOsso, float peso, Vector3 dica)
        {
            if (peso <= 0.001f) return;
            var braco = animator.GetBoneTransform(ob);
            var ante = animator.GetBoneTransform(oa);
            var mao = animator.GetBoneTransform(om);
            if (!braco || !ante || !mao) return;
            var dW = rt.TransformDirection(dedos).normalized;
            var pW = rt.TransformDirection(palma).normalized;
            var punho = rt.TransformPoint(centro) - dW * centroDaMao;
            DoisOssos(braco, ante, mao, Vector3.Lerp(mao.position, punho, peso), dica.normalized * forcaDicaCotovelo);
            var rotMao = Base(dW, pW) * Quaternion.Inverse(Base(dedosOsso, palmaOsso));
            mao.rotation = Quaternion.Slerp(mao.rotation, rotMao, peso * pesoRotacaoMaos);
        }

        /// <summary>IK de dois ossos: leva o punho ate 'alvo'; o cotovelo continua para o lado em que a animacao dobrou.</summary>
        static void DoisOssos(Transform braco, Transform ante, Transform mao, Vector3 alvo, Vector3 dica)
        {
            var a = braco.position;
            var b = ante.position;
            var c = mao.position;
            float l1 = (b - a).magnitude, l2 = (c - b).magnitude;
            var at = alvo - a;
            if (at.sqrMagnitude < 1e-8f || l1 < 1e-5f || l2 < 1e-5f) return;
            float d = Mathf.Clamp(at.magnitude, Mathf.Abs(l1 - l2) + 1e-4f, l1 + l2 - 1e-4f);
            var dir = at.normalized;
            // lado do cotovelo: o da animacao, puxado pela dica (para fora e para baixo, sem entrar no peito)
            var polo = (b - a).normalized + dica;
            polo -= Vector3.Project(polo, dir);
            if (polo.sqrMagnitude < 1e-8f) polo = Vector3.Cross(dir, Vector3.up);
            polo.Normalize();
            float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
            float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));
            var cotovelo = a + dir * (l1 * cosA) + polo * (l1 * sinA);
            braco.rotation = Quaternion.FromToRotation(b - a, cotovelo - a) * braco.rotation;
            b = ante.position;
            c = mao.position;
            ante.rotation = Quaternion.FromToRotation(c - b, a + dir * d - b) * ante.rotation;
        }

        static Quaternion Base(Vector3 a, Vector3 b)
        {
            a.Normalize();
            b = Vector3.ProjectOnPlane(b, a);
            if (b.sqrMagnitude < 1e-6f) b = Vector3.Cross(a, Vector3.right);
            return Quaternion.LookRotation(a, b.normalized);
        }
    }
}
