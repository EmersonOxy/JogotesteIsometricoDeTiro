using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Pistola do personagem: mirar, atirar (tiro instantaneo em linha reta), balas por carregador e recarga.
    /// O Animator tem a camada "Pistola" (corpo todo: pronta/andar/correr, mirar, atirar) e a camada
    /// "Pistola_Recarga" (so tronco e bracos: recarrega andando). O CombatePersonagem liga as camadas quando a
    /// pistola esta na mao. O tiro faz barulho: zumbis por perto vem ver.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class AtiradorPistola : ArmaDeFogo
    {
        public PistolaArma pistola;

        [Header("Tiro")]
        [Tooltip("Dano por tiro (zumbi tem 60 de vida)")]
        public int dano = 10;
        [Tooltip("Alcance do tiro (m)")]
        public float alcance = 25f;
        [Tooltip("Tempo minimo entre dois tiros (s)")]
        public float cadencia = 0.28f;
        [Tooltip("Momento do disparo depois do comando (s)")]
        public float momentoDisparo = 0.025f;
        [Tooltip("Zumbis ate esta distancia ouvem o tiro (m)")]
        public float barulho = 16f;
        [Tooltip("Distancia em que o personagem para e comeca a atirar ao clicar num inimigo (m)")]
        public float distanciaAtaque = 8f;

        [Header("Balas")]
        public int balasPorCarregador = 12;
        public int balas = 12;
        [Tooltip("Balas guardadas para recarregar (caixas de municao aumentam)")]
        public int reserva = 24;
        public int reservaMaxima = 150;
        [Tooltip("Duracao da recarga (s) - igual a animacao")]
        public float duracaoRecarga = 1.5f;
        public bool mostrarNaTela = true;

        static readonly int Mirando_ = Animator.StringToHash("Mirando");
        static readonly int Atirar_ = Animator.StringToHash("AtirarPistola");
        static readonly int Recarregar_ = Animator.StringToHash("RecarregarPistola");

        Animator animator;
        CombatePersonagem combate;
        bool mirando;
        float esperaTiro;
        float tempoDisparo = -1f;
        Vector3 alvoDisparo;
        float tempoRecarga = -1f;
        GUIStyle estilo, sombra;

        public override bool Mirando => mirando;
        public override bool Recarregando => tempoRecarga >= 0f;
        /// <summary>Durante o coice (alguns instantes depois do tiro).</summary>
        bool coiceCancelado;
        public override bool Atirando => esperaTiro > 0f && !coiceCancelado;
        public override bool Ativa => combate && combate.ArmaAtual == CombatePersonagem.Arma.Pistola;
        public override float DistanciaAtaque => distanciaAtaque;
        public override Vector3 Boca => pistola ? pistola.Boca : base.Boca;
        public override int Reserva => reserva;

        public override int AdicionarReserva(int quantidade)
        {
            int cabe = Mathf.Clamp(quantidade, 0, reservaMaxima - reserva);
            reserva += cabe;
            return cabe;
        }

        void Awake()
        {
            animator = GetComponent<Animator>();
            combate = GetComponent<CombatePersonagem>();
            if (!pistola) pistola = GetComponentInChildren<PistolaArma>(true);
        }

        void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            if (esperaTiro > 0f) esperaTiro -= dt;
            if (tempoDisparo >= 0f)
            {
                tempoDisparo += dt;
                if (tempoDisparo >= momentoDisparo) { tempoDisparo = -1f; Disparar(); }
            }
            if (tempoRecarga >= 0f)
            {
                tempoRecarga += dt;
                if (tempoRecarga >= duracaoRecarga)
                {
                    tempoRecarga = -1f;
                    int pega = Mathf.Min(balasPorCarregador - balas, reserva);
                    balas += pega;
                    reserva -= pega;
                }
            }
            if (!Ativa || (combate && (combate.EmMorteOuNascimento || combate.MaosOcupadas)))
            {
                if (mirando) Mirar(false);
                if (tempoRecarga >= 0f) { tempoRecarga = -1f; if (pistola) pistola.Cancelar(); }
            }
        }

        /// <summary>Liga/desliga a mira (bracos esticados para frente).</summary>
        public override void CancelarParaCorrer()
        {
            if (tempoDisparo >= 0f) balas++;
            tempoDisparo = tempoRecarga = -1f;
            coiceCancelado = true;
            if (pistola) pistola.Cancelar();
            int camada = animator.GetLayerIndex("Pistola");
            if (camada >= 0) animator.CrossFadeInFixedTime("Pistola.Locomocao_Pistola", .08f, camada);
            animator.ResetTrigger(Atirar_);
            animator.ResetTrigger(Recarregar_);
            Mirar(false);
        }

        public override void Mirar(bool ligar)
        {
            mirando = ligar && Ativa && !(combate && combate.MaosOcupadas);
            animator.SetBool(Mirando_, mirando);
        }

        /// <summary>Atira na direcao do ponto. Sem balas: recarrega. Retorna true se atirou.</summary>
        public override bool Atirar(Vector3 ponto)
        {
            if (!Ativa || combate.EmMorteOuNascimento || combate.MaosOcupadas || Recarregando || esperaTiro > 0f) return false;
            if (balas <= 0) { Recarregar(); return false; }
            balas--;
            coiceCancelado = false;
            esperaTiro = cadencia;
            tempoDisparo = 0f;
            alvoDisparo = ponto;
            animator.SetTrigger(Atirar_);
            return true;
        }

        /// <summary>Recarrega (pode andar enquanto isso). Retorna false se ja esta cheio.</summary>
        public override bool Recarregar()
        {
            if (!Ativa || Recarregando || balas >= balasPorCarregador || reserva <= 0 || combate.EmMorteOuNascimento || combate.MaosOcupadas) return false;
            tempoRecarga = 0f;
            animator.SetTrigger(Recarregar_);
            if (pistola) pistola.Recarregar(animator.GetBoneTransform(HumanBodyBones.LeftHand));
            return true;
        }

        void Disparar()
        {
            var origem = pistola ? pistola.Boca : transform.position + Vector3.up * 1.3f + transform.forward * 0.6f;
            // mira na altura do peito do alvo, na frente do personagem
            var alvo = alvoDisparo;
            var dir = alvo - origem;
            if (dir.sqrMagnitude < 0.0001f) dir = transform.forward;
            dir.Normalize();
            var fim = origem + dir * alcance;
            fim = DispararRaio(origem, dir, alcance, dano, false);
            if (pistola) pistola.Disparar(fim);
            // capsula sai pela janela (lado direito, em cima do ferrolho)
            var janela = pistola ? pistola.transform.position + Vector3.up * 0.035f : origem - dir * 0.12f;
            CapsulaEjetada.Ejetar(janela, dir, transform.right, false, transform);
            AvisarTiro();
            InimigoZumbi.Barulho(transform.position, barulho);
        }

        public override int Balas => balas;
        public override float ProgressoRecarga => tempoRecarga >= 0f ? Mathf.Clamp01(tempoRecarga / Mathf.Max(0.01f, duracaoRecarga)) : 0f;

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
            var texto = Recarregando ? $"Recarregando...  (reserva {reserva})" :
                balas <= 0 && reserva <= 0 ? "Sem municao!" : $"Balas: {balas}/{balasPorCarregador}  (reserva {reserva})";
            GUI.Label(new Rect(18, 46, 300, 36), texto, sombra);
            GUI.Label(new Rect(16, 44, 300, 36), texto, estilo);
        }
    }
}
