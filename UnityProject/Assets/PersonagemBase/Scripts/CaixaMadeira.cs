using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Caixa de madeira quebravel: tem colisao (ninguem atravessa), recebe golpes e tiros (IRecebeGolpe).
    /// Golpe sem quebrar: treme (Caixa_Golpe). Sem vida: as tabuas voam (Caixa_Quebrar), a colisao some e solta o drop
    /// (moedas e, com sorte, municao, kit medico ou arma). Depois de quebrar, some da cena.
    /// Clicar na caixa faz o jogador ir ate ela e bater (como num inimigo).
    /// </summary>
    [RequireComponent(typeof(ObjetoFisico))]
    public class CaixaMadeira : MonoBehaviour, IRecebeGolpe
    {
        public int vidaMaxima = 30;
        [Tooltip("Segundos depois de quebrar ate apagar o objeto")]
        public float apagarDepoisDe = 3f;

        [Header("Drop ao quebrar")]
        public GameObject dropMoedas;
        [Range(0f, 1f)] public float chanceMoedas = 0.7f;
        public int moedasMin = 4;
        public int moedasMax = 14;
        public InimigoZumbi.DropExtra[] dropsExtras = new InimigoZumbi.DropExtra[0];

        static readonly int Golpe = Animator.StringToHash("Golpe");
        static readonly int Quebrar = Animator.StringToHash("Quebrar");

        [Tooltip("Após o início da animação de quebra, as tábuas passam a colidir com o cenário.")]
        public bool simularTabuas = true;

        Animator animator;
        int vida;
        bool quebrada;

        public bool Vivo => !quebrada;
        public bool Quebrada => quebrada;
        public int Vida => vida;

        void Awake()
        {
            if (!GetComponent<ObjetoFisico>()) gameObject.AddComponent<ObjetoFisico>();
            animator = GetComponentInChildren<Animator>();
            if (animator) animator.cullingMode = AnimatorCullingMode.CullCompletely;
            vida = vidaMaxima;
        }

        public void ReceberGolpe(int dano, Vector3 origem, bool forte)
        {
            if (quebrada) return;
            vida -= dano;
            if (vida <= 0) { QuebrarAgora(); return; }
            if (animator) animator.Play(Golpe, 0, 0f);
        }

        public void QuebrarAgora()
        {
            if (quebrada) return;
            quebrada = true;
            GetComponent<ObjetoFisico>()?.Suspender();
            if (animator)
            {
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                animator.Play(Quebrar, 0, 0f);
                if (simularTabuas) StartCoroutine(SoltarTabuas());
            }
            foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = false;
            Soltar();
            Destroy(gameObject, apagarDepoisDe);
        }

        System.Collections.IEnumerator SoltarTabuas()
        {
            const float inicio = .12f;
            yield return new WaitForSeconds(inicio);
            var pecas = GetComponentsInChildren<MeshFilter>();
            var anteriores = new Vector3[pecas.Length];
            for (int i = 0; i < pecas.Length; i++) anteriores[i] = pecas[i].transform.position;
            yield return null;
            for (int i = 0; i < pecas.Length; i++)
            {
                var malha = pecas[i];
                if (!malha.sharedMesh || !malha.name.StartsWith("Caixa_")) continue;
                var t = malha.transform;
                var velocidade = (t.position - anteriores[i]) / Mathf.Max(.001f, Time.deltaTime);
                t.SetParent(null, true);
                t.gameObject.layer = LayerMask.NameToLayer("Ignore Raycast");
                var caixa = t.gameObject.AddComponent<BoxCollider>();
                caixa.center = malha.sharedMesh.bounds.center;
                caixa.size = malha.sharedMesh.bounds.size;
                var corpo = t.gameObject.AddComponent<Rigidbody>();
                corpo.mass = .4f;
                corpo.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
                corpo.linearVelocity = Vector3.ClampMagnitude(velocidade, 5);
                Destroy(t.gameObject, Mathf.Max(.01f, apagarDepoisDe - inicio));
            }
        }

        void Soltar()
        {
            var p = transform.position;
            if (dropMoedas && Random.value <= chanceMoedas)
            {
                var go = Instantiate(dropMoedas, p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                var item = go.GetComponent<ItemChao>();
                if (item) item.quantidade = Random.Range(moedasMin, moedasMax + 1);
            }
            int n = 0;
            foreach (var d in dropsExtras)
            {
                if (d == null || !d.prefab || Random.value > d.chance) continue;
                var dir = Quaternion.Euler(0f, 30f + 80f * n++ + Random.Range(-15f, 15f), 0f) * Vector3.forward;
                Instantiate(d.prefab, p + dir * 0.55f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            }
        }
    }
}
