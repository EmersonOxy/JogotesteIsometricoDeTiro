using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Atadura da animacao "Curar": um rolo na mao direita enquanto enfaixa e a atadura crescendo no antebraco
    /// esquerdo (do punho ate perto do cotovelo, nos mesmos tempos da animacao). Depois da cura a atadura fica
    /// no braco por 'duracaoNoBraco' segundos. Feito com cilindros simples posicionados pelos ossos (Humanoid).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class AtaduraCura : MonoBehaviour
    {
        public Material material;
        public float raioRolo = 0.022f;
        public float larguraRolo = 0.045f;
        public float raioAtadura = 0.046f;
        [Tooltip("Tempo que a atadura fica no braco depois da cura (s)")]
        public float duracaoNoBraco = 20f;

        [Header("Tempos (iguais aos da animacao Curar)")]
        public float inicioEnrolar = 0.40f;
        public float fimEnrolar = 2.40f;
        public Vector2 roloVisivel = new Vector2(0.30f, 2.75f);
        [Tooltip("Onde a atadura comeca e termina no antebraco (0 = cotovelo, 1 = punho)")]
        public float pontaPunho = 0.86f;
        public float inicioNoBraco = 0.80f;
        public float fimNoBraco = 0.32f;

        [Header("Mao direita (eixos do osso na pose T)")]
        public Vector3 dedosNoOsso = Vector3.down;
        public Vector3 palmaNoOsso = Vector3.forward;
        public float centroDaMao = 0.068f;

        Animator animator;
        CombatePersonagem combate;
        Transform rolo, manga;
        float tempoNoBraco = -1f;

        void Awake()
        {
            animator = GetComponent<Animator>();
            combate = GetComponent<CombatePersonagem>();
            var rn = GetComponent<RifleNoPeito>();
            if (rn) { dedosNoOsso = rn.dedosNoOssoD; palmaNoOsso = rn.palmaNoOssoD; }
            if (!material)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(sh) { name = "M_Atadura", color = new Color(0.93f, 0.91f, 0.86f) };
            }
            rolo = Cilindro("Atadura_Rolo");
            manga = Cilindro("Atadura_Braco");
            if (combate)
            {
                combate.AoCurar += () => tempoNoBraco = duracaoNoBraco;
                combate.AoMudarCura += comecou => { if (comecou) tempoNoBraco = -1f; };
            }
        }

        Transform Cilindro(string nome)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = nome;
            Destroy(go.GetComponent<Collider>());
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            return go.transform;
        }

        static float Suave(float u) { u = Mathf.Clamp01(u); return u * u * (3f - 2f * u); }

        void LateUpdate()
        {
            if (!combate || !animator) return;
            float t = combate.TempoCura;
            bool curando = t >= 0f;
            if (tempoNoBraco > 0f && !curando) tempoNoBraco -= Time.deltaTime;

            // rolo na mao direita
            bool mostraRolo = curando && t > roloVisivel.x && t < roloVisivel.y;
            rolo.gameObject.SetActive(mostraRolo);
            if (mostraRolo)
            {
                var mao = animator.GetBoneTransform(HumanBodyBones.RightHand);
                var dedos = (mao.rotation * dedosNoOsso).normalized;
                var palma = (mao.rotation * palmaNoOsso).normalized;
                var eixo = Vector3.Cross(dedos, palma).normalized;
                rolo.position = mao.position + dedos * centroDaMao + palma * raioRolo;
                rolo.rotation = Quaternion.FromToRotation(Vector3.up, eixo);
                rolo.localScale = Vector3.one;
                SetEscalaMundo(rolo, new Vector3(raioRolo * 2f, larguraRolo * 0.5f, raioRolo * 2f));
            }

            // atadura no antebraco esquerdo
            float s1;
            bool mostraManga;
            if (curando)
            {
                float k = Suave((t - inicioEnrolar) / (fimEnrolar - inicioEnrolar));
                s1 = Mathf.Lerp(inicioNoBraco, fimNoBraco, k);
                mostraManga = k > 0.02f;
            }
            else { s1 = fimNoBraco; mostraManga = tempoNoBraco > 0f; }
            manga.gameObject.SetActive(mostraManga);
            if (mostraManga)
            {
                var cot = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm).position;
                var pun = animator.GetBoneTransform(HumanBodyBones.LeftHand).position;
                var a = Vector3.Lerp(cot, pun, s1);
                var b = Vector3.Lerp(cot, pun, pontaPunho);
                var d = b - a;
                manga.position = (a + b) * 0.5f;
                manga.rotation = Quaternion.FromToRotation(Vector3.up, d.sqrMagnitude > 1e-8f ? d.normalized : Vector3.up);
                manga.localScale = Vector3.one;
                SetEscalaMundo(manga, new Vector3(raioAtadura * 2f, d.magnitude * 0.5f, raioAtadura * 2f));
            }
        }

        static void SetEscalaMundo(Transform t, Vector3 escala)
        {
            var p = t.parent ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(escala.x / Mathf.Max(1e-5f, p.x), escala.y / Mathf.Max(1e-5f, p.y), escala.z / Mathf.Max(1e-5f, p.z));
        }
    }
}
