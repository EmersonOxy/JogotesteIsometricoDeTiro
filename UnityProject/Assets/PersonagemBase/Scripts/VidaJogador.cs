using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Vida do jogador e kits medicos. Os zumbis tiram vida (ReceberGolpe); sem vida o personagem morre
    /// (R renasce com a vida cheia). H usa um kit: o personagem enfaixa o braco e, quando termina de enrolar,
    /// recupera 'curaPorKit'. Um golpe no meio interrompe a cura (o kit nao e gasto).
    /// Mostra a barra de vida e os kits no canto da tela.
    /// </summary>
    [RequireComponent(typeof(CombatePersonagem))]
    public class VidaJogador : MonoBehaviour, IRecebeGolpe
    {
        public int vidaMaxima = 100;
        public int vida = 100;
        [Range(0,100)] public float saciedade = 100, hidratacao = 100, estamina = 100;
        public float perdaFome = .12f, perdaSede = .20f, custoCorrida = 12f, recuperacao = 8f;
        [Header("Sanidade")]
        [Range(0,100)] public float sanidade = 100;
        [Min(0)] public float raioPressao = 10f, perdaPorEliminacao = 3f, recuperacaoPilula = 30f;
        [Range(1,100)] public float inicioPenalidade = 40f;
        float tempoPressao;
        float Gravidade => 1f - Mathf.Clamp01(sanidade / Mathf.Max(1f,inicioPenalidade));
        public float FatorPasso => Mathf.Lerp(1f,.55f,Gravidade);
        public void TomarPilula() => sanidade = Mathf.Min(100,sanidade + recuperacaoPilula);
        public void RegistrarEliminacao(IRecebeGolpe alvo)
        {
            if (!alvo.Vivo && (alvo is InimigoBandido || alvo is InimigoZumbi))
                sanidade = Mathf.Max(0,sanidade-perdaPorEliminacao);
        }
        void PressaoZumbi()
        {
            tempoPressao += Time.deltaTime;
            if (tempoPressao < 1f) return;
            tempoPressao -= 1f;
            int total = 0;
            foreach (var z in InimigoZumbi.Todos)
                if (z && z.Vivo && (z.transform.position-transform.position).sqrMagnitude <= raioPressao*raioPressao) total++;
            if (total >= 5) sanidade = Mathf.Max(0,sanidade-1f-((total-5)/3)*.5f);
        }
        bool exausto;
        public bool PodeCorrer => !exausto && estamina > 0;
        public void AtualizarFolego(bool correndo, float dt)
        {
            if (!Vivo) return;
            estamina = Mathf.Clamp(estamina + (correndo ? -custoCorrida : recuperacao) * dt, 0, 100);
            if (estamina <= 0) exausto = true;
            if (estamina >= 20) exausto = false;
        }
        public void Alimentar(bool agua)
        {
            if (agua) hidratacao = Mathf.Min(100, hidratacao + 40);
            else saciedade = Mathf.Min(100, saciedade + 35);
        }
        [Tooltip("Kits medicos guardados (pegar a caixa medica no chao adiciona um)")]
        public int kits = 0;
        public int curaPorKit = 50;
        [Tooltip("Levar um golpe no meio da cura interrompe (o kit nao e gasto)")]
        public bool golpeInterrompeCura = true;
        public bool mostrarNaTela = true;

        /// <summary>(vida, vidaMaxima) sempre que muda.</summary>
        public event System.Action<int, int> AoMudarVida;

        CombatePersonagem combate;
        bool estavaMorto;
        bool usandoKit;
        GUIStyle estilo, sombra;
        Texture2D branco;

        public bool Vivo => combate && !combate.Morto;
        public bool Curando => combate && combate.Curando;

        void Awake()
        {
            combate = GetComponent<CombatePersonagem>();
            combate.AoCurar += Curou;
            combate.AoMudarCura += comecou => { if (!comecou) usandoKit = false; };
        }

        void Update()
        {
            if (estavaMorto && !combate.Morto) Mudar(vidaMaxima);          // renasceu
            if (estavaMorto && !combate.Morto) { sanidade = saciedade = hidratacao = estamina = 100; tempoPressao = 0; exausto = false; }
            estavaMorto = combate.Morto;
            if (Vivo) {
                PressaoZumbi();
                saciedade = Mathf.Max(0, saciedade - perdaFome * Time.deltaTime);
                hidratacao = Mathf.Max(0, hidratacao - perdaSede * Time.deltaTime);
            }
        }

        void Mudar(int nova)
        {
            nova = Mathf.Clamp(nova, 0, vidaMaxima);
            if (nova == vida) return;
            vida = nova;
            AoMudarVida?.Invoke(vida, vidaMaxima);
        }

        public void ReceberGolpe(int dano, Vector3 origem, bool forte)
        {
            if (!Vivo || combate.EmMorteOuNascimento) return;
            Mudar(vida - dano);
            piscar = Mathf.Clamp01(piscar + 0.35f + 0.65f * dano / Mathf.Max(1f, vidaMaxima * 0.3f));
            if (combate.Curando && golpeInterrompeCura) combate.InterromperCura();
            Debug.Log($"[VidaJogador] -{dano} | vida {vida}/{vidaMaxima}");
            if (vida <= 0) combate.Morrer();
        }

        /// <summary>Usa um kit medico (enfaixa o braco). False se nao tem kit, a vida esta cheia ou agora nao pode.</summary>
        public bool UsarKit()
        {
            if (kits <= 0 || vida >= vidaMaxima || !Vivo) return false;
            if (!combate.Curar()) return false;
            usandoKit = true;
            return true;
        }

        void Curou()
        {
            if (!usandoKit) return;
            usandoKit = false;
            kits = Mathf.Max(0, kits - 1);
            Mudar(vida + curaPorKit);
            Debug.Log($"[VidaJogador] curou +{curaPorKit} | vida {vida}/{vidaMaxima} | kits {kits}");
        }

        GUIStyle estiloSlot, estiloQtd;
        Texture2D brilho, vinheta;
        Texture2D[] sinais;
        Texture2D[] icones;
        float piscar;
        Carteira carteira;

        [Header("Tela")]
        [Tooltip("Rapidez com que o vermelho do dano some")]
        public float velocidadePiscar = 2.5f;

        ControleJogador controle;
        static readonly string[] NomeIcone = { "", "Rifle", "Pistola", "Espada", "KitMedico", "Garrafa_Agua", "Barra_Cereal", "Pote_Pilulas" };

        void LateUpdate()
        {
            piscar = Mathf.MoveTowards(piscar, 0f, velocidadePiscar * Time.unscaledDeltaTime);
        }

        /// <summary>Cor da linha de vida: branca (cheia) -> amarela -> laranja -> vermelha (quase sem vida).</summary>
        static Color CorVida(float f)
        {
            var branco = new Color(0.95f, 0.95f, 0.95f, 0.95f);
            var amarelo = new Color(1f, 0.86f, 0.25f, 0.95f);
            var laranja = new Color(1f, 0.52f, 0.12f, 0.95f);
            var vermelho = new Color(0.92f, 0.16f, 0.12f, 0.95f);
            if (f > 0.7f) return Color.Lerp(amarelo, branco, (f - 0.7f) / 0.3f);
            if (f > 0.45f) return Color.Lerp(laranja, amarelo, (f - 0.45f) / 0.25f);
            if (f > 0.2f) return Color.Lerp(vermelho, laranja, (f - 0.2f) / 0.25f);
            return vermelho;
        }

        static Rect AreaSlot(int i)
        {
            float esc = Screen.height / 1080f;
            return new Rect(Screen.width-120*esc, Screen.height-(120+(7-i)*98)*esc,88*esc,88*esc);
        }

        public static int SlotSobMouse(Vector2 tela)
        {
            tela.y = Screen.height-tela.y;
            for(int i=0;i<8;i++) if(AreaSlot(i).Contains(tela)) return i;
            return -1;
        }

        void Texto(Rect r, string t, GUIStyle st, float esc)
        {
            GUI.Label(new Rect(r.x + 1.5f * esc, r.y + 1.5f * esc, r.width, r.height), t, sombra);
            GUI.Label(r, t, st);
        }

        /// <summary>
        /// Tela: no canto inferior esquerdo (de baixo para cima) a vida (linha fina), a municao e as moedas;
        /// no canto inferior direito o inventario: 1 arma principal, 2 secundaria, 3 branca, 4 utilizavel (com a previa do item).
        /// Levar dano pisca a borda da tela em vermelho.
        /// </summary>
        void OnGUI()
        {
            if (!mostrarNaTela || Event.current.type != EventType.Repaint) return;
            float esc = Screen.height / 1080f;
            if (estilo == null)
            {
                estilo = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerLeft };
                sombra = new GUIStyle(estilo);
                estiloSlot = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperLeft };
                estiloQtd = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerRight };
                branco = Texture2D.whiteTexture;
                brilho = CriarBrilho();
                vinheta = CriarVinheta();
                sinais = System.Array.ConvertAll(new[]{"Vida","Fome","Sede","Estamina","Sanidade"}, n => Resources.Load<Texture2D>("Icones/Status"+n));
                icones = new Texture2D[NomeIcone.Length];
                controle = GetComponent<ControleJogador>();
                for (int k = 1; k < icones.Length; k++) icones[k] = Resources.Load<Texture2D>("Icones/" + NomeIcone[k]);
                carteira = GetComponent<Carteira>();
            }
            estilo.fontSize = sombra.fontSize = Mathf.RoundToInt(20 * esc);
            estilo.normal.textColor = new Color(0.95f, 0.95f, 0.95f, 0.95f);
            sombra.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
            var antes = GUI.color;
            float m = 32f * esc;

            if (Gravidade > 0) { GUI.color = new Color(0,0,0,Gravidade*.97f); GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),vinheta); GUI.color = antes; }
            // dano: borda vermelha piscando
            if (piscar > 0.001f)
            {
                GUI.color = new Color(0.85f, 0.05f, 0.03f, 0.75f * piscar);
                GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), vinheta);
            }

            // vida: linha fina que muda de cor
            float w = 260f * esc, h = Mathf.Max(2f, 3f * esc);
            float y = Screen.height - m - h - 96f * esc;
            for (int i=0;i<5;i++)
            {
                float linhaY=y+i*24f*esc;
                float valor=i==0 ? (float)vida/Mathf.Max(1,vidaMaxima) : (i==1 ? saciedade : i==2 ? hidratacao : i==3 ? estamina : sanidade)/100f;
                Color cor=i==0 ? CorVida(valor) : i==1 ? new Color(1,.73f,.35f) : i==2 ? new Color(.36f,.8f,1) : i==3 ? new Color(.55f,.93f,.45f) : new Color(.78f,.56f,1);
                GUI.color=cor;
                if(sinais[i]) GUI.DrawTexture(new Rect(m,linhaY-8*esc,18*esc,18*esc),sinais[i]);
                float inicio=m+25*esc;
                GUI.color=new Color(0,0,0,.55f);
                GUI.DrawTexture(new Rect(inicio,linhaY,w,h),branco);
                GUI.color=cor;
                GUI.DrawTexture(new Rect(inicio,linhaY,w*Mathf.Clamp01(valor),h),branco);
            }
            GUI.color=antes;

            // municao (so com arma de fogo na mao) e moedas em cima
            float linha = 30f * esc;
            float topo = y - 8f * esc;
            ArmaDeFogo arma = null;
            foreach (var a in GetComponents<ArmaDeFogo>()) if (a && a.Ativa) { arma = a; break; }
            if (arma)
            {
                string texto = arma.Recarregando ? "recarregando  " + arma.Balas + " / " + arma.Reserva :
                               arma.Balas <= 0 && arma.Reserva <= 0 ? "sem municao" : arma.Balas + " / " + arma.Reserva;
                Texto(new Rect(m, topo - linha, 400f * esc, linha), texto, estilo, esc);
                topo -= linha;
            }
            if (carteira)
            {
                estilo.normal.textColor = new Color(1f, 0.85f, 0.35f, 0.95f);
                Texto(new Rect(m, topo - linha, 400f * esc, linha), "$ " + carteira.moedas, estilo, esc);
                estilo.normal.textColor = new Color(0.95f, 0.95f, 0.95f, 0.95f);
            }

            // inventario: 1 principal, 2 secundaria, 3 branca, 4 utilizavel (de cima para baixo)
            float s = 88f * esc, gap = 10f * esc;
            estiloSlot.fontSize = Mathf.RoundToInt(15 * esc);
            estiloQtd.fontSize = Mathf.RoundToInt(16 * esc);
            if (!controle) return;
            for (int i = 0; i < 8; i++)
            {
                var item = controle.ItemDoSlot(i);
                int quantidade = controle.Quantidade(item);
                bool tem = quantidade > 0, eq = controle.Selecionado >= 0 ? controle.Selecionado == i : controle.Equipado(item);
                float x = Screen.width - m - s;
                float yy = Screen.height - m - s - (7 - i) * (s + gap);
                var q = AreaSlot(i);
                if (eq)
                {
                    float b = 16f * esc;
                    GUI.color = new Color(1f, 1f, 1f, 0.45f);
                    GUI.DrawTexture(new Rect(x - b, yy - b, s + 2 * b, s + 2 * b), brilho);
                }
                GUI.color = new Color(0f, 0f, 0f, eq ? 0.45f : 0.3f);
                GUI.DrawTexture(q, branco);
                if (tem && icones[(int)item])
                {
                    float pad = 6f * esc;
                    GUI.color = new Color(1f, 1f, 1f, eq ? 1f : 0.8f);
                    GUI.DrawTexture(new Rect(x + pad, yy + pad, s - 2 * pad, s - 2 * pad), icones[(int)item], ScaleMode.ScaleToFit);
                }
                GUI.color = new Color(1f, 1f, 1f, eq ? 0.9f : tem ? 0.4f : 0.18f);
                Borda(q, Mathf.Max(1f, (eq ? 2f : 1f) * esc));
                GUI.color = Color.white;
                estiloSlot.normal.textColor = new Color(1f, 1f, 1f, eq ? 0.95f : 0.55f);
                GUI.Label(new Rect(x + 6f * esc, yy + 4f * esc, s, s), (i + 1).ToString(), estiloSlot);
                if ((int)item >= (int)ControleJogador.ItemRapido.Kit && tem)
                {
                    estiloQtd.normal.textColor = new Color(1f, 1f, 1f, 0.95f);
                    GUI.Label(new Rect(x, yy, s - 6f * esc, s - 3f * esc), "x" + quantidade, estiloQtd);
                }
            }
            GUI.color = antes;
        }

        /// <summary>Borda da tela (centro transparente) para o vermelho do dano.</summary>
        static Texture2D CriarVinheta()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                    float d = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) * 0.6f + Mathf.Sqrt(dx * dx + dy * dy) * 0.4f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.05f, d));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        void Borda(Rect r, float e)
        {
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, e), branco);
            GUI.DrawTexture(new Rect(r.x, r.yMax - e, r.width, e), branco);
            GUI.DrawTexture(new Rect(r.x, r.y, e, r.height), branco);
            GUI.DrawTexture(new Rect(r.xMax - e, r.y, e, r.height), branco);
        }

        /// <summary>Quadrado com borda desfocada (brilho suave em volta do slot equipado).</summary>
        static Texture2D CriarBrilho()
        {
            const int n = 64;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            float borda = n * 0.2f;
            for (int yy = 0; yy < n; yy++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Min(Mathf.Min(x + 0.5f, n - x - 0.5f), Mathf.Min(yy + 0.5f, n - yy - 0.5f));
                    float a = Mathf.SmoothStep(0f, 1f, d / borda);
                    px[yy * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }
    }
}
