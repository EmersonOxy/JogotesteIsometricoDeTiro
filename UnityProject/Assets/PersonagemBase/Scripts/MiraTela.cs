using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PersonagemBase
{
    /// <summary>
    /// Mira na tela (no lugar da seta do mouse) quando o personagem esta com arma de fogo:
    /// um circulo fino com quatro vaos (em cima, embaixo e nos lados), desenhado num Canvas de UI
    /// (segue o mouse exatamente, em qualquer resolucao e no editor).
    ///  - Tamanho proprio de cada arma; fecha quando mira (botao direito) e abre andando/correndo.
    ///  - No tiro a mira pula para cima (e um pouco para o lado), abre, e volta devagar.
    /// Os tamanhos sao em pixels numa tela de 1080 de altura (escala com a resolucao).
    /// </summary>
    public class MiraTela : MonoBehaviour
    {
        [System.Serializable]
        public class ConfigArma
        {
            [Tooltip("Raio do circulo mirando (px)")]
            public float raioMirando = 18f;
            [Tooltip("Raio do circulo sem mirar (px)")]
            public float raioSemMirar = 28f;
            [Tooltip("Quanto a mira pula para cima no tiro (px)")]
            public float pulo = 12f;
            [Tooltip("Quanto a mira pula para o lado no tiro (px, para um lado aleatorio)")]
            public float puloLado = 4f;
            [Tooltip("Quanto o circulo abre no tiro (0.5 = 50% maior)")]
            public float abrirNoTiro = 0.45f;
            [Tooltip("Rapidez com que volta depois do tiro")]
            public float volta = 9f;
        }

        [Header("Por arma")]
        public ConfigArma pistola = new ConfigArma();
        public ConfigArma rifle = new ConfigArma { raioMirando = 11f, raioSemMirar = 34f, pulo = 30f, puloLado = 7f, abrirNoTiro = 0.9f, volta = 5f };

        [Header("Aparencia")]
        public Color cor = new Color(1f, 1f, 1f, 0.92f);
        public Color contorno = new Color(0f, 0f, 0f, 0.55f);
        [Tooltip("Espessura do circulo (px)")]
        public float espessura = 2f;
        [Tooltip("Espessura do contorno escuro em volta (px)")]
        public float espessuraContorno = 1f;
        [Tooltip("Tamanho de cada vao (graus) - em cima, embaixo e nos lados")]
        [Range(0f, 80f)] public float vao = 34f;
        [Tooltip("Ponto no centro")]
        public bool pontoCentral = false;
        [Tooltip("Andando/correndo a mira abre (0.35 = 35% maior correndo)")]
        public float abrirAndando = 0.35f;
        [Tooltip("Rapidez com que o tamanho muda (mirar, andar, trocar de arma)")]
        public float suavidade = 14f;
        [Tooltip("Cor da mira quando esta na cabeca de um inimigo e o tiro pode acertar")]
        public Color corCabeca = new Color(1f, 0.22f, 0.18f, 0.95f);
        [Tooltip("Rapidez da troca de cor")]
        public float velocidadeCor = 18f;
        [Header("Precisao")]
        [Tooltip("Parado por um tempo a mira fecha ate esse fator (0.6 = 40% menor)")]
        public float fatorParado = 0.6f;
        [Tooltip("Segundos parado para chegar na precisao maxima")]
        public float tempoParado = 1.2f;
        [Tooltip("Tiros em sequencia: quanto cada tiro soma a mais quando ja esta aberta")]
        public float acumuloRajada = 0.5f;
        [Tooltip("Abertura maxima por tiros (3 = ate 4x o tamanho)")]
        public float aberturaMaxima = 3f;
        [Tooltip("Esconde a seta do mouse enquanto a mira aparece")]
        public bool esconderCursor = true;

        ArmaDeFogo[] armas = new ArmaDeFogo[0];
        ControleJogador controle;
        CombatePersonagem combate;
        float raio = -1f, abertura, parado;
        Vector2 deslocamento;
        bool visivel, cursorEscondido;
        float vermelho;                 // 0 = cor normal, 1 = na cabeca
        Color corTex = Color.clear;
        Texture2D textura;
        Texture2D texRecarga;
        int passoRecarga = -1, ladoRecarga;
        [Tooltip("Cor do circulo da recarga")]
        public Color corRecarga = new Color(1f, 1f, 1f, 0.85f);
        Color32[] pixels;
        float raioTex = -1f;
        int ladoTex;

        void Awake()
        {
            armas = GetComponents<ArmaDeFogo>();
            controle = GetComponent<ControleJogador>();
            combate = GetComponent<CombatePersonagem>();
            foreach (var a in armas) a.AoAtirar += () => Tiro(a);
        }

        void OnDestroy()
        {
            MostrarCursor(true);
            if (textura) Destroy(textura);
        }

        void OnDisable()
        {
            MostrarCursor(true);
        }

        ArmaDeFogo ArmaAtiva()
        {
            foreach (var a in armas) if (a && a.Ativa) return a;
            return null;
        }

        ConfigArma Config(ArmaDeFogo a) => a is AtiradorRifle ? rifle : pistola;

        void Tiro(ArmaDeFogo a)
        {
            var c = Config(a);
            abertura = Mathf.Min(aberturaMaxima, abertura + c.abrirNoTiro * (1f + abertura * acumuloRajada));
            deslocamento += new Vector2((Random.value < 0.5f ? -1f : 1f) * c.puloLado * Random.Range(0.4f, 1f), c.pulo);
        }

        /// <summary>
        /// Ponto da tela para onde vai o tiro: sorteado dentro do circulo da mira (o tamanho da mira e a chance de errar).
        /// </summary>
        public Vector2 PontoDoTiro(Vector2 mouse)
        {
            if (!visivel || raio <= 0f) return mouse;
            float esc = Screen.height / 1080f;
            var centro = mouse + deslocamento * esc;
            return centro + Random.insideUnitCircle * raio * esc;
        }

        /// <summary>Posicao do mouse na tela (pixels, origem embaixo a esquerda).</summary>
        public static Vector2 PosicaoMouse()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
            return Input.mousePosition;
#endif
        }

        void Update()
        {
            var a = ArmaAtiva();
            bool miraSemArma = !a && controle && controle.MirandoManual;
            visivel = (a || miraSemArma) && !(combate && (combate.Morto || combate.MaosOcupadas));
            MostrarCursor(!visivel);
            if (!a && !miraSemArma) { raio = -1f; abertura = 0f; deslocamento = Vector2.zero; }
            else
            {
                var c = Config(a);
                float dt = Time.deltaTime;
                float k = 1f - Mathf.Exp(-c.volta * dt);
                abertura = Mathf.Lerp(abertura, 0f, k);
                deslocamento = Vector2.Lerp(deslocamento, Vector2.zero, k);
                float andando = controle ? Mathf.Clamp01(controle.VelocidadeAtual / Mathf.Max(0.1f, controle.velocidadeCorrer)) : 0f;
                parado = andando < 0.05f ? Mathf.Min(1f, parado + dt / Mathf.Max(0.05f, tempoParado)) : 0f;
                float fParado = Mathf.Lerp(1f, fatorParado, parado);
                float alvo = ((miraSemArma || a.Mirando) ? c.raioMirando : c.raioSemMirar) * (1f + abertura) * (1f + abrirAndando * andando) * fParado;
                if (controle && controle.Agachado) alvo *= controle.dispersaoAgachado;
                raio = raio < 0f ? alvo : Mathf.Lerp(raio, alvo, 1f - Mathf.Exp(-suavidade * dt));
                float alvoCor = NaCabeca(a) ? 1f : 0f;
                vermelho = Mathf.MoveTowards(vermelho, alvoCor, velocidadeCor * dt);
            }
        }

        /// <summary>
        /// Desenha a mira pelo mesmo sistema do texto da tela (OnGUI), na posicao do mouse que o proprio OnGUI informa:
        /// fica sempre exatamente na ponta do mouse.
        /// </summary>
        void OnGUI()
        {
            if (!visivel || raio <= 0f || Event.current.type != EventType.Repaint) return;
            GUI.depth = -100;                                   // por cima do texto da tela
            float esc = Screen.height / 1080f;
            float e = Mathf.Max(1f, espessura * esc), ec = espessuraContorno * esc;
            AtualizarTextura(raio * esc, e, ec);
            var m = (Cursor.lockState == CursorLockMode.Locked ? new Vector2(Screen.width,Screen.height)*.5f : Event.current.mousePosition) + new Vector2(deslocamento.x, -deslocamento.y) * esc;   // GUI: y para baixo
            GUI.DrawTexture(new Rect(m.x - ladoTex * 0.5f, m.y - ladoTex * 0.5f, ladoTex, ladoTex), textura);
            var arma = ArmaAtiva();
            if (arma && arma.Recarregando)
            {
                float rr = raio * esc + 7f * esc;
                AtualizarRecarga(rr, Mathf.Max(2f, 2.5f * esc), arma.ProgressoRecarga);
                GUI.DrawTexture(new Rect(m.x - ladoRecarga * 0.5f, m.y - ladoRecarga * 0.5f, ladoRecarga, ladoRecarga), texRecarga);
            }
        }

        /// <summary>Circulo da recarga: um anel fino que se completa (a partir de cima, sentido horario) e um trilho apagado.</summary>
        void AtualizarRecarga(float r, float e, float progresso)
        {
            int passo = Mathf.RoundToInt(progresso * 72f) + Mathf.RoundToInt(r) * 1000;
            int lado = Mathf.CeilToInt(2f * (r + e + 2f)) + 2;
            if (lado % 2 == 1) lado++;
            if (texRecarga && passo == passoRecarga && lado == ladoRecarga) return;
            passoRecarga = passo;
            if (!texRecarga || ladoRecarga != lado)
            {
                if (texRecarga) Destroy(texRecarga);
                texRecarga = new Texture2D(lado, lado, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave };
            }
            ladoRecarga = lado;
            float limite = Mathf.Round(progresso * 72f) / 72f * 360f;
            var px = new Color32[lado * lado];
            float c = lado * 0.5f;
            for (int y = 0; y < lado; y++)
                for (int x = 0; x < lado; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float aAnel = Mathf.Clamp01(e * 0.5f + 0.5f - Mathf.Abs(d - r));
                    if (aAnel <= 0f) continue;
                    // angulo a partir de cima, sentido horario (textura: y para cima)
                    float ang = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
                    if (ang < 0f) ang += 360f;
                    bool feito = ang <= limite;
                    var col = feito ? corRecarga : new Color(0f, 0f, 0f, 0.35f);
                    px[y * lado + x] = new Color(col.r, col.g, col.b, col.a * aAnel);
                }
            texRecarga.SetPixels32(px);
            texRecarga.Apply();
        }

        /// <summary>Gera a textura do circulo com os 4 vaos (refaz so quando o tamanho muda meio pixel).</summary>
        void AtualizarTextura(float r, float e, float ec)
        {
            float rq = Mathf.Round(r * 2f) / 2f;
            int lado = Mathf.CeilToInt(2f * (rq + e * 0.5f + ec)) + 4;
            if (lado % 2 == 1) lado++;
            var corAgora = Color.Lerp(cor, corCabeca, Mathf.Round(vermelho * 10f) / 10f);
            if (textura && Mathf.Approximately(rq, raioTex) && lado == ladoTex && corAgora == corTex) return;
            raioTex = rq;
            corTex = corAgora;
            if (!textura || textura.width != lado)
            {
                if (textura) Destroy(textura);
                textura = new Texture2D(lado, lado, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                pixels = new Color32[lado * lado];
            }
            ladoTex = lado;
            float c = lado * 0.5f;
            float meioVao = vao * 0.5f;
            for (int y = 0; y < lado; y++)
                for (int x = 0; x < lado; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float ang = Mathf.Repeat(Mathf.Atan2(dy, dx) * Mathf.Rad2Deg, 90f);
                    float distVao = Mathf.Min(ang, 90f - ang);                              // graus ate o meio do vao
                    float borda = (distVao - meioVao) * Mathf.Deg2Rad * Mathf.Max(d, 1f);  // px ao longo do arco
                    float aArco = Mathf.Clamp01(e * 0.5f + 0.5f - Mathf.Abs(d - rq)) * Mathf.Clamp01(borda + 0.5f);
                    float aCont = Mathf.Clamp01(e * 0.5f + ec + 0.5f - Mathf.Abs(d - rq)) * Mathf.Clamp01(borda + ec + 0.5f);
                    if (pontoCentral)
                    {
                        float pd = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                        aArco = Mathf.Max(aArco, Mathf.Clamp01(e * 0.75f + 0.5f - pd));
                        aCont = Mathf.Max(aCont, Mathf.Clamp01(e * 0.75f + ec + 0.5f - pd));
                    }
                    // contorno embaixo, arco por cima
                    float ac = aCont * contorno.a, aa = aArco * corAgora.a;
                    float aOut = aa + ac * (1f - aa);
                    Color col = aOut > 0f ? (corAgora * aa + contorno * ac * (1f - aa)) / aOut : Color.clear;
                    col.a = aOut;
                    pixels[y * lado + x] = col;
                }
            textura.SetPixels32(pixels);
            textura.Apply(false);
        }

        /// <summary>
        /// A mira esta na cabeca de um inimigo e o tiro pode acertar: o raio da camera pega um zumbi/bandido na altura
        /// da cabeca e a linha do cano ate esse ponto esta livre.
        /// </summary>
        bool NaCabeca(ArmaDeFogo arma)
        {
            var cam = Camera.main;
            if (!cam) return false;
            var r = cam.ScreenPointToRay(Cursor.lockState == CursorLockMode.Locked ? new Vector2(Screen.width,Screen.height)*.5f : PosicaoMouse());
            if (!Tiros.PrimeiroCorpo(r, 300f, transform, out var corpo)) return false;
            if (corpo.zona != ZonaTiro.Cabeca || !corpo.quem || corpo.quem.faccao == Faccao.Jogador) return false;
            if (Tiros.PrimeiroObjeto(r, corpo.distancia, transform, out _)) return false;          // algo na frente (na tela)
            // o tiro sai do cano: a linha do cano ate a cabeca precisa chegar nessa mesma cabeca
            if (!arma) return true;
            var boca = arma.Boca;
            var dir = corpo.ponto - boca;
            float dist = dir.magnitude;
            if (dist < 0.05f) return true;
            var raioCano = new Ray(boca, dir / dist);
            if (Tiros.PrimeiroObjeto(raioCano, dist - 0.05f, transform, out _)) return false;
            if (!Tiros.PrimeiroCorpo(raioCano, dist + 0.3f, transform, out var peloCano)) return false;
            return peloCano.quem == corpo.quem && peloCano.zona == ZonaTiro.Cabeca;
        }

        void MostrarCursor(bool mostrar)
        {
            if (!esconderCursor) mostrar = true;
            if (mostrar == !cursorEscondido) return;
            Cursor.visible = mostrar;
            cursorEscondido = !mostrar;
        }
    }
}
