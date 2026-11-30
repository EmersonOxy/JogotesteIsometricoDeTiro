using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Rifle de caca do personagem: fora da mira fica com a coronha embaixo da axila (Rifle_Baixo); ao mirar ergue
    /// o rifle ate o ombro e a cabeca desce na luneta (Rifle_Erguer -> Rifle_Mirar). Cada tiro tem coice e depois o
    /// personagem manobra o ferrolho (so atira de novo depois). Recarrega um cartucho por vez pela janela, repetindo
    /// ate encher (atirar no meio para depois do cartucho atual). Dano e alcance maiores que os da pistola.
    /// Camada "Rifle" do Animator (tronco, cabeca e bracos). O tiro faz barulho: zumbis por perto vem ver.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class AtiradorRifle : ArmaDeFogo
    {
        public RifleArma rifle;

        [Header("Tiro")]
        [Tooltip("Dano por tiro (zumbi tem 60 de vida)")]
        public int dano = 50;
        [Tooltip("Alcance do tiro (m)")]
        public float alcance = 50f;
        [Tooltip("Tiro completo: coice + manobra do ferrolho (s) - igual a animacao")]
        public float duracaoTiro = 1.3f;
        [Tooltip("Coice (s): durante ele o personagem nao anda")]
        public float duracaoCoice = 0.4f;
        [Tooltip("Momento do disparo depois do comando (s)")]
        public float momentoDisparo = 0.02f;
        [Tooltip("Momento em que a capsula sai pela janela (s) - quando o ferrolho recua")]
        public float momentoCapsula = 0.64f;
        bool ejetou;
        Transform janelaCapsula;
        [Tooltip("Tempo para erguer o rifle ate a mira antes de poder atirar (s) - igual a Rifle_Erguer")]
        public float tempoErguer = 0.33f;
        [Tooltip("Zumbis ate esta distancia ouvem o tiro (m)")]
        public float barulho = 28f;
        [Tooltip("Distancia em que o personagem para e comeca a atirar ao clicar num inimigo (m)")]
        public float distanciaAtaque = 16f;

        [Header("Balas")]
        public int balasPorCarregador = 5;
        public int balas = 5;
        [Tooltip("Cartuchos guardados para recarregar (caixas de municao aumentam)")]
        public int reserva = 10;
        public int reservaMaxima = 80;
        [Tooltip("Duracao de uma recarga (um cartucho) - igual a animacao")]
        public float duracaoRecarga = 1.6f;
        [Tooltip("Momento em que o cartucho entra (s)")]
        public float momentoCartucho = 1.1f;
        public bool mostrarNaTela = true;

        [Header("Mao direita no punho (IK)")]
        [Tooltip("No tiro, a mao direita sai do punho para manobrar o ferrolho entre estes tempos (s)")]
        public Vector2 maoForaNoTiro = new Vector2(0.38f, 1.28f);
        [Tooltip("Na recarga, a mao direita sai do punho entre estes tempos (s)")]
        public Vector2 maoForaNaRecarga = new Vector2(0.0f, 1.46f);

        static readonly int Mirando_ = Animator.StringToHash("Mirando");
        static readonly int Atirar_ = Animator.StringToHash("AtirarRifle");
        static readonly int Recarregar_ = Animator.StringToHash("RecarregarRifle");

        Animator animator;
        CombatePersonagem combate;
        bool mirando;
        float tempoMirando;
        float tempoTiro = -1f;
        bool disparou;
        Vector3 alvoDisparo;
        bool tiroNaFila;
        Vector3 pontoNaFila;
        float tempoRecarga = -1f;
        bool cartuchoEntrou;
        bool continuarRecarga;
        GUIStyle estilo, sombra;

        public override bool Ativa => combate && combate.ArmaAtual == CombatePersonagem.Arma.Rifle;
        public override bool Mirando => mirando;
        public override bool Atirando => tempoTiro >= 0f && tempoTiro < duracaoCoice;
        public override bool Recarregando => tempoRecarga >= 0f;
        public override float DistanciaAtaque => distanciaAtaque;
        public override Vector3 Boca => rifle ? rifle.Boca : base.Boca;
        /// <summary>O rifle derruba bem mais quando acerta as pernas.</summary>
        public override float ChanceDerrubar => 0.6f;
        public override int Reserva => reserva;

        public override int AdicionarReserva(int quantidade)
        {
            int cabe = Mathf.Clamp(quantidade, 0, reservaMaxima - reserva);
            reserva += cabe;
            return cabe;
        }
        /// <summary>Manobrando o ferrolho depois do tiro (ainda nao pode atirar).</summary>
        public bool ManobrandoFerrolho => tempoTiro >= 0f;

        /// <summary>Peso do IK da mao direita no punho (0 quando ela vai ao ferrolho, a cintura ou ao cartucho).</summary>
        public float PesoMaoDireita
        {
            get
            {
                if (tempoTiro >= 0f) return Fora(tempoTiro, maoForaNoTiro);
                if (tempoRecarga >= 0f) return Fora(tempoRecarga, maoForaNaRecarga);
                return 1f;
            }
        }

        static float Fora(float t, Vector2 janela)
        {
            float sai = Mathf.InverseLerp(janela.x, janela.x + 0.06f, t);
            float volta = Mathf.InverseLerp(janela.y - 0.06f, janela.y, t);
            return Mathf.Max(1f - sai, volta);
        }

        void Awake()
        {
            animator = GetComponent<Animator>();
            combate = GetComponent<CombatePersonagem>();
            if (!rifle) rifle = GetComponentInChildren<RifleArma>(true);
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>Capsula vazia sai pela janela do rifle quando o ferrolho recua.</summary>
        void EjetarCapsula()
        {
            if (rifle && !janelaCapsula) janelaCapsula = rifle.JanelaCapsula;
            var frente = rifle ? rifle.transform.forward : transform.forward;
            if (Vector3.Dot(frente, transform.forward) < 0f) frente = transform.forward;
            var pos = janelaCapsula ? janelaCapsula.position : transform.position + Vector3.up * 1.35f + transform.forward * 0.4f;
            CapsulaEjetada.Ejetar(pos, frente, transform.right, true, transform);
        }

        public void Tick(float dt)
        {
            tempoMirando = mirando ? tempoMirando + dt : 0f;
            if (tempoTiro >= 0f)
            {
                tempoTiro += dt;
                if (!disparou && tempoTiro >= momentoDisparo) { disparou = true; Disparar(); }
                if (!ejetou && tempoTiro >= momentoCapsula) { ejetou = true; EjetarCapsula(); }
                if (tempoTiro >= duracaoTiro) tempoTiro = -1f;
            }
            if (tempoRecarga >= 0f)
            {
                tempoRecarga += dt;
                if (!cartuchoEntrou && tempoRecarga >= momentoCartucho)
                {
                    cartuchoEntrou = true;
                    if (reserva > 0 && balas < balasPorCarregador) { balas++; reserva--; }
                }
                if (tempoRecarga >= duracaoRecarga)
                {
                    tempoRecarga = -1f;
                    if (continuarRecarga && balas < balasPorCarregador && reserva > 0 && Ativa) ComecarRecarga();
                }
            }
            if (tiroNaFila && (!mirando || !Ativa)) tiroNaFila = false;
            if (tiroNaFila && tempoMirando >= tempoErguer && tempoTiro < 0f && tempoRecarga < 0f)
            {
                tiroNaFila = false;
                Atirar(pontoNaFila);
            }
            if (!Ativa || (combate && (combate.EmMorteOuNascimento || combate.MaosOcupadas)))
            {
                if (mirando) Mirar(false);
                if (tempoRecarga >= 0f) { tempoRecarga = -1f; if (rifle) rifle.Cancelar(); }
            }
        }

        /// <summary>Liga/desliga a mira (ergue o rifle ate o ombro; desligada, a coronha volta para baixo da axila).</summary>
        public override void CancelarParaCorrer()
        {
            if (tempoTiro >= 0f && !disparou) balas++;
            tiroNaFila = continuarRecarga = false;
            tempoTiro = tempoRecarga = -1f;
            if (rifle) rifle.Cancelar();
            int camada = animator.GetLayerIndex("Rifle");
            if (camada >= 0) animator.CrossFadeInFixedTime("Rifle.Baixo", .08f, camada);
            animator.ResetTrigger(Atirar_);
            animator.ResetTrigger(Recarregar_);
            Mirar(false);
        }

        public override void Mirar(bool ligar)
        {
            mirando = ligar && Ativa && !(combate && combate.MaosOcupadas);
            animator.SetBool(Mirando_, mirando);
        }

        /// <summary>
        /// Atira na direcao do ponto. Se o rifle ainda esta subindo para a mira, o tiro sai assim que chegar.
        /// Recarregando: para de recarregar depois do cartucho atual. Sem balas: recarrega.
        /// </summary>
        public override bool Atirar(Vector3 ponto)
        {
            if (!Ativa || combate.EmMorteOuNascimento || combate.MaosOcupadas || tempoTiro >= 0f) return false;
            if (Recarregando) { if (balas > 0) continuarRecarga = false; return false; }
            if (balas <= 0) { Recarregar(); return false; }
            if (mirando && tempoMirando < tempoErguer)
            {
                tiroNaFila = true;
                pontoNaFila = ponto;
                return true;
            }
            balas--;
            tempoTiro = 0f;
            disparou = false;
            alvoDisparo = ponto;
            animator.SetTrigger(Atirar_);
            if (rifle) rifle.Tiro();
            ejetou = false;
            return true;
        }

        /// <summary>Recarrega um cartucho por vez ate encher. Retorna false se ja esta cheio ou ocupado.</summary>
        public override bool Recarregar()
        {
            if (!Ativa || Recarregando || tempoTiro >= 0f || balas >= balasPorCarregador || reserva <= 0 || combate.EmMorteOuNascimento || combate.MaosOcupadas) return false;
            continuarRecarga = true;
            ComecarRecarga();
            return true;
        }

        void ComecarRecarga()
        {
            tempoRecarga = 0f;
            cartuchoEntrou = false;
            animator.SetTrigger(Recarregar_);
            if (rifle) rifle.Recarga();
        }

        void Disparar()
        {
            var origem = rifle ? rifle.Boca : transform.position + Vector3.up * 1.4f + transform.forward * 0.9f;
            var alvo = alvoDisparo;
            var dir = alvo - origem;
            if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
            dir.Normalize();
            var fim = origem + dir * alcance;
            fim = DispararRaio(origem, dir, alcance, dano, true);
            if (rifle) rifle.MostrarRisco(origem, fim);
            AvisarTiro();
            InimigoZumbi.Barulho(transform.position, barulho);
        }

        public override int Balas => balas;
        /// <summary>Rifle (uma bala por vez): o circulo enche um pedaco a cada bala que entra.</summary>
        public override float ProgressoRecarga => tempoRecarga >= 0f
            ? Mathf.Clamp01((float)balas / Mathf.Max(1, balasPorCarregador)) : 0f;     // enche por partes: uma bala de cada vez

        // texto antigo da municao (agora a municao aparece em cima da vida, na VidaJogador)
        void OnGUI_Antigo()
        {
            if (!mostrarNaTela || !Ativa) return;
            if (estilo == null)
            {
                estilo = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
                estilo.normal.textColor = new Color(0.9f, 0.9f, 0.95f);
                sombra = new GUIStyle(estilo);
                sombra.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
            }
            var texto = Recarregando ? $"Recarregando... {balas}/{balasPorCarregador}  (reserva {reserva})" :
                balas <= 0 && reserva <= 0 ? "Sem municao!" : $"Rifle: {balas}/{balasPorCarregador}  (reserva {reserva})";
            GUI.Label(new Rect(18, 46, 360, 36), texto, sombra);
            GUI.Label(new Rect(16, 44, 360, 36), texto, estilo);
        }
    }
}
