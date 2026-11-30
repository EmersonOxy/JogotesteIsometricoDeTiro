using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Inimigo de teste (cilindro parado). Ao levar golpe: pisca vermelho, treme e inclina para tras.
    /// Tem barra de vida em cima; com vida zero ele tomba e volta de pe depois de alguns segundos.
    /// </summary>
    public class InimigoTeste : MonoBehaviour, IRecebeGolpe
    {
        public int vidaMaxima = 100;
        [Tooltip("Segundos caido antes de voltar com a vida cheia")]
        public float tempoParaVoltar = 3f;
        public Color corGolpe = new Color(1f, 0.15f, 0.1f);

        int vida;
        Renderer rend;
        MaterialPropertyBlock mpb;
        Color corBase;
        float piscar;
        float tremor;
        Vector3 inclinacaoDir;
        float inclinacao;
        bool caido;
        float tempoCaido;
        float queda;                      // 0 = em pe, 1 = deitado
        Vector3 posicaoBase;
        Quaternion rotacaoBase;
        Transform barraFundo, barraVida;
        Camera cam;

        public int Vida => vida;
        public bool Caido => caido;
        public bool Vivo => !caido;
        public int GolpesRecebidos { get; private set; }

        void Awake()
        {
            vida = vidaMaxima;
            rend = GetComponent<Renderer>();
            mpb = new MaterialPropertyBlock();
            corBase = rend && rend.sharedMaterial ? rend.sharedMaterial.GetColor(rend.sharedMaterial.HasProperty("_BaseColor") ? "_BaseColor" : "_Color") : Color.gray;
            posicaoBase = transform.position;
            rotacaoBase = transform.rotation;
            if (Application.isPlaying) CriarBarra();   // a barra so existe com o jogo rodando
        }

        /// <summary>Cria a barra de vida fora do Play (usado nas fotos de teste do editor).</summary>
        public void MostrarBarra()
        {
            if (!barraFundo) CriarBarra();
            AtualizarBarra();
        }

        /// <summary>Remove a barra criada fora do Play.</summary>
        public void RemoverBarra()
        {
            if (barraFundo) DestroyImmediate(barraFundo.gameObject);
            if (barraVida) DestroyImmediate(barraVida.gameObject);
        }

        public void ReceberGolpe(int dano, Vector3 origem, bool forte)
        {
            if (caido) return;
            GolpesRecebidos++;
            vida = Mathf.Max(0, vida - dano);
            piscar = 1f;
            tremor = forte ? 1f : 0.6f;
            var dir = transform.position - origem;
            dir.y = 0f;
            inclinacaoDir = dir.sqrMagnitude > 0.0001f ? dir.normalized : -transform.forward;
            inclinacao = forte ? 14f : 7f;
            if (vida <= 0)
            {
                caido = true;
                tempoCaido = 0f;
            }
            Debug.Log($"[InimigoTeste] golpe {(forte ? "forte" : "fraco")} -{dano} | vida {vida}/{vidaMaxima}");
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>Atualizacao por quadro (publica para testes).</summary>
        public void Tick(float dt)
        {
            // pisca vermelho
            piscar = Mathf.MoveTowards(piscar, 0f, dt * 4f);
            if (rend)
            {
                var cor = Color.Lerp(corBase, corGolpe, piscar);
                rend.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", cor);
                mpb.SetColor("_Color", cor);
                rend.SetPropertyBlock(mpb);
            }
            // tremida + inclinacao para tras
            tremor = Mathf.MoveTowards(tremor, 0f, dt * 3f);
            inclinacao = Mathf.MoveTowards(inclinacao, 0f, dt * 30f);
            var lado = Vector3.Cross(Vector3.up, inclinacaoDir);
            float tremido = Mathf.Sin(Time.time * 60f) * 0.03f * tremor;

            // tomba com vida zero e volta depois
            if (caido)
            {
                tempoCaido += dt;
                queda = Mathf.MoveTowards(queda, 1f, dt * 3f);
                if (tempoCaido >= tempoParaVoltar)
                {
                    caido = false;
                    vida = vidaMaxima;
                }
            }
            else queda = Mathf.MoveTowards(queda, 0f, dt * 2f);

            float angulo = inclinacao + 88f * Mathf.SmoothStep(0f, 1f, queda);
            var rot = Quaternion.AngleAxis(angulo, lado) * rotacaoBase;
            float meiaAltura = transform.localScale.y;               // cilindro padrao tem 2 de altura
            var pivo = posicaoBase - Vector3.up * meiaAltura;        // gira em torno da base
            transform.SetPositionAndRotation(pivo + rot * (Vector3.up * meiaAltura) + lado * tremido, rot);

            AtualizarBarra();
        }

        // ------------------------------------------------------------------ barra de vida

        void CriarBarra()
        {
            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            barraFundo = CriarCubo("BarraVida_Fundo", new Color(0.1f, 0.1f, 0.1f), unlit);
            barraVida = CriarCubo("BarraVida", new Color(0.2f, 0.9f, 0.3f), unlit);
        }

        Transform CriarCubo(string nome, Color cor, Shader shader)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = nome;
            if (Application.isPlaying) Destroy(go.GetComponent<Collider>());
            else DestroyImmediate(go.GetComponent<Collider>());
            var mat = new Material(shader);
            mat.SetColor("_BaseColor", cor);
            mat.SetColor("_Color", cor);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        void AtualizarBarra()
        {
            if (!barraFundo) return;
            if (!cam) cam = Camera.main;
            var topo = posicaoBase + Vector3.up * (transform.localScale.y + 0.45f);
            var rot = cam ? Quaternion.LookRotation(cam.transform.forward, Vector3.up) : Quaternion.identity;
            float largura = 0.9f;
            float fracao = (float)vida / vidaMaxima;
            barraFundo.SetPositionAndRotation(topo, rot);
            barraFundo.localScale = new Vector3(largura + 0.04f, 0.12f, 0.02f);
            var esquerda = rot * Vector3.left * (largura * (1f - fracao) * 0.5f);
            barraVida.SetPositionAndRotation(topo + esquerda - rot * Vector3.forward * 0.015f, rot);
            barraVida.localScale = new Vector3(Mathf.Max(0.001f, largura * fracao), 0.08f, 0.02f);
            barraFundo.gameObject.SetActive(!caido);
            barraVida.gameObject.SetActive(!caido);
        }

        void OnDestroy()
        {
            if (!Application.isPlaying) { RemoverBarra(); return; }
            if (barraFundo) Destroy(barraFundo.gameObject);
            if (barraVida) Destroy(barraVida.gameObject);
        }
    }
}
