using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PersonagemBase
{
    /// <summary>
    /// Controle estilo RPG isometrico:
    ///   WASD            = andar na direcao da camera (Shift = correr)
    ///   Botao esquerdo  = andar ate o ponto (segurando, segue o cursor); num item = pega; num inimigo = ataca
    ///                     (pistola: um tiro por clique)
    ///   Clique duplo ou Shift = correr
    ///   Botao direito   = virar para o cursor e atacar (alterna soco e chute)
    ///   Q = troca a arma (sem arma -> espada -> pistola -> rifle), E = pegar item do chao, H = usar kit medico
    ///   Pistola/rifle: botao direito segurado = mira (vira para o cursor); mirando, botao esquerdo = atira; R = recarrega
    ///   Teclas de teste: 1 = dano fraco, 2 = dano forte, K = morrer, R = renascer, N = nascer
    /// As animacoes sao "no lugar": este script move o personagem (CharacterController)
    /// nas mesmas velocidades das animacoes e informa ao Animator "Velocidade" e "VelocidadeAlvo".
    /// </summary>
    [RequireComponent(typeof(Animator), typeof(CharacterController))]
    public class ControleJogador : MonoBehaviour
    {
        [Header("Névoa de visão")]
        [ColorUsage(false)] public Color corNevoa = new Color(.48f,.56f,.58f);
        [Range(0,1)] public float forcaNevoa = .98f;
        [Min(0)] public float inicioNevoa = 6f;
        [Min(.01f)] public float limiteNevoa = 12f;

        [Header("Velocidades (iguais as das animacoes)")]
        [Min(0)] public float velocidadeDuranteAcao = .65f;
        [Min(0)] public float velocidadeAgachado = .72f;
        [Header("Cone de vis�o")]
        public bool usarCone = true;
        [Range(1,360)] public float anguloCone = 125;
        [Range(0,90)] public float suavidadeCone = 12;
        [Min(0)] public float raioLivreCone = 1.8f;
        [Min(.1f)] public float alcanceCone = 15;
        [Range(0,1)] public float opacidadeExterior = .22f;
        public Color corExterior = new Color(.035f,.046f,.055f);
        [Header("Furtividade")]
        [Range(.05f,1)] public float visibilidadeAgachado = .55f;
        [Range(.05f,1)] public float dispersaoAgachado = .65f;
        public bool Agachado => agachar && camadaAgachado >= 0 && animator.GetLayerWeight(camadaAgachado) > .5f;
        bool agachar, agachadoAlternado;
        int camadaBracosAgachados;
        int camadaAgachado;
        public float velocidadeAndar = 1.4f;
        public float velocidadeCorrer = 2.7f;
        [Tooltip("Igual a da animacao Andar_Inicio (1,4 m/s em 0,54 s): o pe nao escorrega ao comecar a andar")]
        public float aceleracaoAndar = 2.59f;
        public float aceleracaoCorrer = 4.5f;
        [Tooltip("Igual a da animacao Andar_Parar")]
        public float desaceleracaoAndar = 2.59f;
        public float desaceleracaoCorrer = 3.2f;
        [Tooltip("Velocidade de giro do corpo (graus por segundo). Mais baixo = o tronco vira antes e o corpo acompanha")]
        public float giro = 420f;
        [Tooltip("Diferenca de angulo (graus) em que o tronco fica todo virado para o novo lado")]
        public float anguloTroncoMaximo = 70f;
        [Tooltip("Suavidade da virada do tronco (s)")]
        public float suavidadeTronco = 0.08f;

        [Header("Clique")]
        public Camera cameraJogo;
        [Tooltip("Tempo maximo entre dois cliques para contar como clique duplo (s)")]
        public float tempoCliqueDuplo = 0.3f;
        [Tooltip("Distancia em que considera que chegou ao destino (m)")]
        public float distanciaChegada = 0.12f;
        public bool mostrarMarcador = true;
        [Tooltip("Circulos finos que surgem grandes e diminuem no ponto clicado")]
        public MarcadorClique.Config marcador = new MarcadorClique.Config();

        [Header("Clicar em item / inimigo")]
        [Tooltip("Distancia do item em que o personagem para e pega (m)")]
        public float distanciaPegar = 0.62f;
        [Tooltip("Vira um pouco para o item ficar do lado da mao esquerda (graus)")]
        public float anguloPegar = 21f;
        [Tooltip("Distancia em pixels da tela para considerar que clicou no item (ou na linha dele)")]
        public float toleranciaCliqueItem = 22f;
        [Tooltip("E pega o item mais proximo ate esta distancia (m)")]
        public float raioTeclaPegar = 2.5f;
        [Tooltip("Distancia em pixels da tela do corpo do inimigo que ainda conta como clicar nele")]
        public float toleranciaCliqueInimigo = 45f;
        [Tooltip("Depois do tiro (clicando no inimigo), continua mirando por este tempo (s)")]
        public float manterMiraDepoisDoTiro = 0.6f;

        static readonly int Velocidade = Animator.StringToHash("Velocidade");
        static readonly int VelocidadeAlvo = Animator.StringToHash("VelocidadeAlvo");
        static readonly int Giro = Animator.StringToHash("Giro");
        static readonly int EstadoIdle = Animator.StringToHash("Idle_Padrao");
        static readonly int[] EstadosLocomocao =
        {
            Animator.StringToHash("Andar_Inicio"), Animator.StringToHash("Correr_Inicio"), Animator.StringToHash("Locomocao"),
            Animator.StringToHash("Andar_Parar"), Animator.StringToHash("Correr_Parar"),
        };
        bool paradoPorDanoAntes;
        float giroTronco, giroTroncoVel;

        Animator animator;
        CharacterController controlador;
        CombatePersonagem combate;
        Vector3? destino;
        bool ordemCorrer;
        float velocidadeAtual;
        float quedaVertical;
        ArmaDeFogo[] armasDeFogo = new ArmaDeFogo[0];
        /// <summary>A arma de fogo que esta na mao (ou a primeira, se nenhuma estiver).</summary>
        ArmaDeFogo atirador
        {
            get
            {
                foreach (var a in armasDeFogo) if (a && a.Ativa) return a;
                return armasDeFogo.Length > 0 ? armasDeFogo[0] : null;
            }
        }
        Vector2 entradaTeclado;
        bool tiroPendente;
        float tempoPosTiro = -1f;
        bool miraManual;
        public bool MirandoManual => miraManual;
        IRecebeGolpe alvoInimigo;
        Transform alvoInimigoT;
        ItemChao alvoItem, itemPegando;
        Carteira carteira;

        public ItemChao AlvoItem => alvoItem;
        public Transform AlvoInimigo => alvoInimigoT;

        public Vector3? Destino => destino;
        public float VelocidadeAtual => velocidadeAtual;
        public bool Correndo => velocidadeAtual > velocidadeAndar + 0.1f;

        VidaJogador necessidades;
        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            var corpo = hit.rigidbody;
            if (!corpo || corpo.isKinematic || !corpo.TryGetComponent<ObjetoFisico>(out _) || hit.moveDirection.y < -.45f) return;
            var deslocamento = Vector3.ProjectOnPlane(hit.moveDirection, Vector3.up) * hit.moveLength;
            corpo.AddForceAtPosition(Vector3.ClampMagnitude(deslocamento, .25f) * 35f, hit.point, ForceMode.Impulse);
        }

        void Awake()
        {
            PesNoChao.Garantir(this);                 // pes seguem o terreno
            animator = GetComponent<Animator>();
            camadaBracosAgachados = animator.GetLayerIndex("BracosAgachados");
            camadaAgachado = animator.GetLayerIndex("Agachado");
            necessidades = GetComponent<VidaJogador>();

            controlador = GetComponent<CharacterController>();
            combate = GetComponent<CombatePersonagem>();
            carteira = GetComponent<Carteira>();
            armasDeFogo = GetComponents<ArmaDeFogo>();
            if (combate) combate.AoPegarItem += AoPegarItem;
            if (!cameraJogo) cameraJogo = Camera.main;
        }

        void Update()
        {
            AtualizarOpcoesDeColeta();
#if ENABLE_INPUT_SYSTEM
            bool soltouTab = Keyboard.current != null && Keyboard.current.tabKey.wasReleasedThisFrame;
#else
            bool soltouTab = Input.GetKeyUp(KeyCode.Tab);
#endif
            float giro = CameraIsometrica.LerScroll();
            if (CameraIsometrica.TabPressionado && giro != 0)
            {
                tabComScroll = true;
                AlternarColeta(giro < 0 ? 1 : -1);
            }
            if (soltouTab)
            {
                if (!tabComScroll) AlternarColeta(1);
                tabComScroll = false;
            }
            LerEntrada();
            Tick(Time.deltaTime, ShiftApertado());
        }

        // ------------------------------------------------------------------ comandos (publicos para usar em outros scripts)

        /// <summary>Anda (ou corre) ate o ponto.</summary>
        public void MoverPara(Vector3 ponto, bool correr)
        {
            LimparAlvos();
            IrPara(ponto, correr);
        }

        void IrPara(Vector3 ponto, bool correr)
        {
            destino = new Vector3(ponto.x, transform.position.y, ponto.z);
            ordemCorrer = correr;
        }

        public void Parar() { LimparAlvos(); destino = null; }

        void LimparAlvos()
        {
            alvoInimigo = null;
            alvoInimigoT = null;
            alvoItem = null;
            if (atirador && !miraManual) atirador.Mirar(false);
        }

        bool ComArmaDeFogo => atirador && atirador.Ativa;

        [Header("Mira com arma de fogo")]
        [Tooltip("Altura (acima dos pes) em que o tiro passa quando nao ha inimigo embaixo da mira (m)")]
        public float alturaMira = 1.2f;

        /// <summary>
        /// Onde o tiro vai: no inimigo embaixo do cursor (altura do peito) ou no ponto embaixo da mira na altura do peito
        /// (o raio da camera cortando um plano na altura 'alturaMira'), assim o tiro passa exatamente pela mira.
        /// </summary>
        public Vector3 PontoDeMira(Vector2 telaPos, IRecebeGolpe inimigo)
        {
            if (cameraJogo)
            {
                // o que estiver exatamente embaixo da mira: cabeca, pernas (pelos ossos), caixa, chao...
                var r = cameraJogo.ScreenPointToRay(telaPos);
                bool temObj = Tiros.PrimeiroObjeto(r, 300f, transform, out var obj);
                bool temCorpo = Tiros.PrimeiroCorpo(r, 300f, transform, out var corpo);
                if (temCorpo && (!temObj || corpo.distancia < obj.distance)) return corpo.ponto;
                if (temObj && (inimigo == null || obj.collider.GetComponentInParent<IRecebeGolpe>() != null)) return obj.point;
            }
            if (cameraJogo && Cursor.lockState == CursorLockMode.Locked)
                return cameraJogo.ScreenPointToRay(telaPos).GetPoint(70);
            if (inimigo != null) return ((Component)inimigo).transform.position + Vector3.up * 1.1f;
            if (cameraJogo)
            {
                var raio = cameraJogo.ScreenPointToRay(telaPos);
                var plano = new Plane(Vector3.up, transform.position + Vector3.up * alturaMira);
                if (plano.Raycast(raio, out float d)) return raio.GetPoint(d);
            }
            return transform.position + transform.forward * 5f + Vector3.up * alturaMira;
        }

        /// <summary>Mira na direcao do ponto: liga a pose de mira e vira o corpo para a linha do cano passar pelo ponto.</summary>
        public void MirarEm(Vector3 ponto, float dt)
        {
            if (!ComArmaDeFogo) return;
            destino = null;
            atirador.Mirar(true);
            var dir = ponto - transform.position;
            dir.y = 0f;
            // a arma fica do lado do corpo: vira para o cano (nao o meio do corpo) apontar para o ponto
            var doCano = ponto - atirador.Boca;
            doCano.y = 0f;
            if (dir.magnitude > 2f && doCano.sqrMagnitude > 0.01f) dir = doCano;
            if (dir.sqrMagnitude > 0.0001f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), giro * 1.5f * dt);
        }

        /// <summary>Usa um kit medico (H): para, guarda a arma e enfaixa o braco.</summary>
        public bool UsarKitMedico()
        {
            var vida = GetComponent<VidaJogador>();
            if (!vida) return false;
            if (miraManual) { miraManual = false; if (atirador) atirador.Mirar(false); }
            LimparAlvos();
            destino = null;
            return vida.UsarKit();
        }

        /// <summary>Vai ate o item e pega (ajoelha e pega com a mao esquerda).</summary>
        public void PegarItem(ItemChao item, bool correr = false)
        {
            LimparAlvos();
            if (!item || item.Coletado) return;
            alvoItem = item;
            ordemCorrer = correr;
        }

        /// <summary>Vai ate o inimigo e ataca sozinho ate ele morrer (ou ate outra ordem).</summary>
        public void AtacarAlvo(IRecebeGolpe inimigo, bool correr = false)
        {
            LimparAlvos();
            if (inimigo == null || !inimigo.Vivo) return;
            alvoInimigo = inimigo;
            alvoInimigoT = ((Component)inimigo).transform;
            ordemCorrer = correr;
            tiroPendente = true;                 // pistola: um tiro por clique
            tempoPosTiro = -1f;
        }

        /// <summary>Vira para o ponto e ataca (alterna soco e chute).</summary>
        public bool AtacarEm(Vector3 ponto)
        {
            LimparAlvos();
            return Golpear(ponto);
        }

        bool Golpear(Vector3 ponto)
        {
            if (!combate || combate.EmMorteOuNascimento) return false;
            if (combate.Atacando && !PodeEmendar()) return false;
            destino = null;
            var dir = ponto - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(dir);
            return combate.Atacar();
        }

        bool PodeEmendar()
        {
            var info = animator.GetCurrentAnimatorStateInfo(0);
            return info.normalizedTime >= combate.podeEmendarEm;
        }

        // ------------------------------------------------------------------ simulacao (publica para testes)

        public void Tick(float dt, bool shift = false)
        {
            AtualizarAlvos();
            bool paradoPorDano = combate && combate.ParadoPorDano;
            var dirTeclado = DirecaoTeclado();
            bool teclado = dirTeclado.sqrMagnitude > .01f;
            bool correr = !agachar && !(miraManual && !ComArmaDeFogo) && (teclado ? shift : destino.HasValue && (shift || ordemCorrer)) &&
                          (!necessidades || necessidades.PodeCorrer);
            // recarregar nao deixa lento nem e cancelado ao correr (da para recarregar correndo)
            bool armaOcupada = ComArmaDeFogo && (atirador.Mirando || atirador.Atirando ||
                                 (atirador is AtiradorRifle rifle && rifle.ManobrandoFerrolho));
            // mirando sem arma (botao direito) tambem anda devagar olhando para a mira, com os passos em 8 direcoes
            bool lenta = (combate && combate.MaosOcupadas) || armaOcupada || (miraManual && !ComArmaDeFogo);
            bool bloqueado = combate && (combate.Atacando || combate.EmMorteOuNascimento || paradoPorDano || combate.Pegando);
            if (correr && lenta && !bloqueado)
            {
                if (combate.Curando) combate.InterromperCura();
                GetComponent<ConsumiveisJogador>()?.CancelarParaCorrer();
                if (armaOcupada) atirador.CancelarParaCorrer();
                miraManual = tiroPendente = false;
                LimparAlvos();
                lenta = false;
            }
            // levou dano andando: para na hora (vai para o idle) e volta a andar depois do tempo parado
            if (paradoPorDano && !paradoPorDanoAntes && EmLocomocao())
                animator.CrossFadeInFixedTime(EstadoIdle, 0.15f, 0);
            paradoPorDanoAntes = paradoPorDano;
            float alvo = 0f;
            Vector3 direcao = Vector3.zero;

            if (dirTeclado.sqrMagnitude > 0.01f)
            {
                // WASD: cancela o clique e anda na direcao da camera
                if (destino.HasValue || TemAlvo) { destino = null; LimparAlvos(); }
                if (!bloqueado)
                {
                    direcao = dirTeclado.normalized;
                    alvo = shift && (!necessidades || necessidades.PodeCorrer) ? velocidadeCorrer : velocidadeAndar;
                }
            }
            else if (destino.HasValue && !bloqueado)
            {
                var delta = destino.Value - transform.position;
                delta.y = 0f;
                float dist = delta.magnitude;
                if (dist <= distanciaChegada)
                {
                    destino = null;
                }
                else
                {
                    direcao = delta / dist;
                    float desejada = (ordemCorrer || shift) && (!necessidades || necessidades.PodeCorrer) ? velocidadeCorrer : velocidadeAndar;
                    // comeca a frear antes para a animacao de parar terminar no ponto clicado
                    float desac = velocidadeAtual > velocidadeAndar + 0.1f ? desaceleracaoCorrer : desaceleracaoAndar;
                    float distanciaFreada = velocidadeAtual * velocidadeAtual / (2f * desac);
                    alvo = dist <= distanciaFreada + 0.02f ? 0f : desejada;
                    if (alvo == 0f && velocidadeAtual < 0.05f) destino = null;
                }
            }

            if (agachar) alvo = Mathf.Min(alvo, velocidadeAgachado);
            if (lenta) alvo = Mathf.Min(alvo, velocidadeDuranteAcao);
            float taxa = alvo > velocidadeAtual
                ? (alvo > velocidadeAndar + 0.1f ? aceleracaoCorrer : aceleracaoAndar)
                : (velocidadeAtual > velocidadeAndar + 0.1f ? desaceleracaoCorrer : desaceleracaoAndar);
            velocidadeAtual = Mathf.MoveTowards(velocidadeAtual, alvo, taxa * dt);
            if (lenta) velocidadeAtual = Mathf.Min(velocidadeAtual, velocidadeDuranteAcao);
            if (agachar) velocidadeAtual = Mathf.Min(velocidadeAtual, velocidadeAgachado);
            if (bloqueado) velocidadeAtual = 0f;

            // o tronco (cabeca primeiro) vira para o novo lado; o corpo gira atras dele
            float alvoTronco = 0f;
            // com arma de fogo na mao (sem correr): o corpo olha para onde a camera olha e as pernas andam para
            // qualquer lado (passos em 8 direcoes), como nos jogos de tiro em terceira pessoa
            bool correndoAgora = alvo > velocidadeAndar + .1f;
            modoCombate = ComArmaDeFogo && !correndoAgora && !bloqueado && cameraJogo && Cursor.lockState == CursorLockMode.Locked;
            if (modoCombate && !miraManual)
            {
                var olhar = Vector3.ProjectOnPlane(cameraJogo.transform.forward, Vector3.up);
                if (olhar.sqrMagnitude > .001f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(olhar), giro * dt);
            }
            else if (direcao.sqrMagnitude > 0f && !miraManual && !(lenta && ComArmaDeFogo && atirador.Mirando))
            {
                float diferenca = Vector3.SignedAngle(transform.forward, direcao, Vector3.up);   // + = direita
                alvoTronco = Mathf.Clamp(-diferenca / anguloTroncoMaximo, -1f, 1f);           // + = esquerda
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direcao), giro * dt);
            }
            giroTronco = Mathf.SmoothDamp(giroTronco, alvoTronco, ref giroTroncoVel, suavidadeTronco, Mathf.Infinity, dt);
            animator.SetFloat(Giro, giroTronco);

            // gravidade simples para manter o personagem no chao
            quedaVertical = controlador.isGrounded ? -1f : quedaVertical - 9.81f * dt;
            var passo = (lenta || miraManual || modoCombate) && direcao.sqrMagnitude > 0f ? direcao : transform.forward;
            var movimento = passo * (velocidadeAtual * dt * (necessidades ? necessidades.FatorPasso : 1f)) + Vector3.up * (quedaVertical * dt);
            if (controlador.enabled) controlador.Move(movimento);

            if (necessidades) necessidades.AtualizarFolego(alvo > velocidadeAndar && velocidadeAtual > velocidadeAndar, dt);
            AtualizarPassos(lenta || modoCombate, bloqueado, movimento, dt);
            if (camadaAgachado >= 0)
            {
                float peso = animator.GetLayerWeight(camadaAgachado);
                bool querAgachar = agachar && !bloqueado;
                if (querAgachar != agachadoAntes)
                {
                    // captura de entrar/sair do agachado (camada Agachado); ao sair, a camada fica ligada ate ele levantar
                    agachadoAntes = querAgachar;
                    entrouComCaptura = temEntrarSair && velocidadeAtual < .3f;
                    if (entrouComCaptura)
                    {
                        animator.SetTrigger(querAgachar ? AgacharEntrar_ : AgacharSair_);
                        tempoSaindo = querAgachar ? 0f : .62f;
                    }
                }
                if (tempoSaindo > 0f) tempoSaindo -= dt;
                float alvoPeso = querAgachar || tempoSaindo > 0f ? 1f : 0f;
                // com a captura de entrar/sair a camada entra rapido (a propria animacao abaixa o corpo); sem ela (andando
                // rapido) a mistura e mais lenta para nao "cair" de uma vez
                float rapidez = temEntrarSair && entrouComCaptura ? (querAgachar ? 6f : 4f) : 2.6f;
                animator.SetLayerWeight(camadaAgachado, Mathf.MoveTowards(peso, alvoPeso, dt * rapidez));
            }
            if (camadaBracosAgachados >= 0)
            {
                bool bracosLivres = !bloqueado && !lenta && (!combate || combate.ArmaAtual == CombatePersonagem.Arma.Nenhuma);
                float peso = animator.GetLayerWeight(camadaBracosAgachados);
                animator.SetLayerWeight(camadaBracosAgachados, Mathf.MoveTowards(peso, agachar && bracosLivres ? 1f : 0f, dt * 6f));
            }
            animator.SetFloat(Velocidade, velocidadeAtual);
            animator.SetFloat(VelocidadeAlvo, alvo);
        }

        // ------------------------------------------------------------------ pernas: 8 direcoes e girar no lugar

        static readonly int MoveX_ = Animator.StringToHash("MoveX");
        static readonly int MoveZ_ = Animator.StringToHash("MoveZ");
        static readonly int GiroPe_ = Animator.StringToHash("GiroPe");
        static readonly int RitmoPasso_ = Animator.StringToHash("RitmoPasso");
        static readonly int RitmoAgachado_ = Animator.StringToHash("RitmoAgachado");
        static readonly int RitmoDirecional_ = Animator.StringToHash("RitmoDirecional");
        bool temRitmo, ritmoVerificado, temAnelAndar;
        bool modoCombate;
        /// <summary>Com arma de fogo na mao: corpo virado para a camera e passos em qualquer direcao.</summary>
        public bool ModoCombate => modoCombate;
        static readonly int AgachadoMira_ = Animator.StringToHash("AgachadoMira");
        bool temAgachadoMira, temAgachadoPeso, temEntrarSair, agachadoAntes;
        float tempoSaindo;
        bool entrouComCaptura;
        /// <summary>0 em pe, 1 agachado (peso da camada; a camera usa para baixar suave).</summary>
        public float PesoAgachado => camadaAgachado >= 0 && animator ? animator.GetLayerWeight(camadaAgachado) : 0f;
        static readonly int AgacharEntrar_ = Animator.StringToHash("AgacharEntrar");
        static readonly int AgacharSair_ = Animator.StringToHash("AgacharSair");
        static readonly int AgachadoPeso_ = Animator.StringToHash("AgachadoPeso");
        int camadaDirecoes = -2, camadaGiro = -2, camadaPassosAcao = -2;
        float pesoDirecoes, pesoGiro, giroPe, yawAnterior, velocidadePassosAnim = .65f;
        Vector2 dirPassos = Vector2.up;
        bool temYaw;
        [Header("Pernas")]
        [Tooltip("Graus por segundo que correspondem ao passo de girar no lugar completo")]
        public float giroDosPes = 100f;

        /// <summary>
        /// Andando devagar (mirando / com as maos ocupadas) as pernas usam os passos em 8 direcoes, pela direcao do
        /// movimento em relacao a frente do corpo. Parado e virando, as pernas dao passinhos de girar no lugar.
        /// </summary>
        void AtualizarPassos(bool lenta, bool bloqueado, Vector3 movimento, float dt)
        {
            if (camadaDirecoes == -2)
            {
                camadaDirecoes = animator.GetLayerIndex("PassosDirecionais");
                camadaGiro = animator.GetLayerIndex("PassosGiro");
                camadaPassosAcao = animator.GetLayerIndex("PassosDuranteAcao");
            }
            dt = Mathf.Max(dt, 1e-4f);
            bool andandoLento = lenta && !bloqueado && velocidadeAtual > .04f;
            // velocidade real (com o cansaco) / velocidade da animacao: o ciclo toca no ritmo dos passos (pe nao escorrega)
            float real = velocidadeAtual * (necessidades ? necessidades.FatorPasso : 1f);
            if (!ritmoVerificado)
            {
                ritmoVerificado = true;
                foreach (var c in animator.runtimeAnimatorController.animationClips)
                    if (c && c.name == "Passo_Andar_F") temAnelAndar = true;      // passos em 8 direcoes tambem andando normal (1.4 m/s)
                foreach (var p in animator.parameters)
                {
                    if (p.nameHash == RitmoPasso_) temRitmo = true;
                    if (p.nameHash == AgachadoMira_) temAgachadoMira = true;
                    if (p.nameHash == AgachadoPeso_) temAgachadoPeso = true;
                    if (p.nameHash == AgacharEntrar_) temEntrarSair = true;
                }
            }
            if (temAgachadoMira)
            {
                // agachado mirando: tronco de pe na postura da arma (1 = rifle, 2 = pistola)
                float alvoMira = ComArmaDeFogo && atirador.Mirando ? (atirador is AtiradorRifle ? 1f : 2f) : 0f;
                animator.SetFloat(AgachadoMira_, alvoMira, .1f, dt);
            }
            if (temRitmo)
            {
                animator.SetFloat(RitmoPasso_, Mathf.Clamp(real / Mathf.Max(velocidadeAtual, velocidadeAndar), .2f, 1.5f));
                animator.SetFloat(RitmoAgachado_, Mathf.Clamp(real / velocidadeAgachado, .2f, 1.5f));
                // passos em 8 direcoes: em pe a animacao anda a 0.65 m/s, agachado a 0.72 m/s
                float pesoAgachado = camadaAgachado >= 0 ? animator.GetLayerWeight(camadaAgachado) : 0f;
                float velPassos = temAgachadoPeso ? Mathf.Lerp(.65f, .72f, pesoAgachado) : .65f;
                if (temAnelAndar && pesoAgachado < .5f) velPassos = Mathf.Clamp(real, .65f, velocidadeAndar);
                animator.SetFloat(RitmoDirecional_, Mathf.Clamp(real / velPassos, .2f, 2.3f));
                velocidadePassosAnim = velPassos;
                if (temAgachadoPeso) animator.SetFloat(AgachadoPeso_, pesoAgachado);
            }
            float yaw = transform.eulerAngles.y;
            float taxaGiro = temYaw ? Mathf.DeltaAngle(yawAnterior, yaw) / dt : 0f;      // + = virando para a direita
            yawAnterior = yaw;
            temYaw = true;
            if (camadaDirecoes >= 0)
            {
                // so a direcao (sempre o passo inteiro); a velocidade fica com o RitmoDirecional
                var local = transform.InverseTransformDirection(Vector3.ProjectOnPlane(movimento, Vector3.up));
                // a direcao; o tamanho escolhe passo lento / andando e vai a zero quando para (o agachado usa o mesmo blend
                // e precisa voltar para o parado)
                if (local.sqrMagnitude > 1e-8f) dirPassos = new Vector2(local.x, local.z).normalized;
                var alvoMove = dirPassos * velocidadePassosAnim * Mathf.Clamp01(velocidadeAtual / .15f);
                animator.SetFloat(MoveX_, alvoMove.x, .12f, dt);
                animator.SetFloat(MoveZ_, alvoMove.y, .12f, dt);
                pesoDirecoes = Mathf.MoveTowards(pesoDirecoes, andandoLento ? 1f : 0f, dt * 6f);
                animator.SetLayerWeight(camadaDirecoes, pesoDirecoes);
                if (camadaPassosAcao >= 0) animator.SetLayerWeight(camadaPassosAcao, 0f);
            }
            else if (camadaPassosAcao >= 0) animator.SetLayerWeight(camadaPassosAcao, andandoLento ? 1f : 0f);
            if (camadaGiro >= 0)
            {
                bool parado = velocidadeAtual < .05f && !bloqueado && !(combate && combate.Morto);
                float alvo = parado ? Mathf.Clamp(-taxaGiro / Mathf.Max(1f, giroDosPes), -1f, 1f) : 0f;
                giroPe = Mathf.MoveTowards(giroPe, alvo, dt * 5f);
                animator.SetFloat(GiroPe_, giroPe);
                pesoGiro = Mathf.MoveTowards(pesoGiro, parado && Mathf.Abs(giroPe) > .12f ? 1f : 0f, dt * 6f);
                animator.SetLayerWeight(camadaGiro, pesoGiro);
            }
        }

        /// <summary>Segue o item/inimigo clicado: chega perto e pega / ataca.</summary>
        void AtualizarAlvos()
        {
            if (!combate) return;
            if (alvoItem)
            {
                if (alvoItem.Coletado) { alvoItem = null; return; }
                var delta = alvoItem.Centro - transform.position;
                delta.y = 0f;
                float d = delta.magnitude;
                var dir = d > 0.001f ? delta / d : transform.forward;
                if (d <= distanciaPegar + 0.1f)
                {
                    destino = null;
                    if (velocidadeAtual < 0.15f && !combate.Atacando && !combate.EmMorteOuNascimento)
                    {
                        // o item fica na frente, um pouco para o lado da mao esquerda
                        transform.rotation = Quaternion.LookRotation(dir) * Quaternion.Euler(0f, anguloPegar, 0f);
                        if (combate.Pegar()) itemPegando = alvoItem;
                        alvoItem = null;
                    }
                }
                else IrPara(alvoItem.Centro - dir * distanciaPegar, ordemCorrer);
            }
            else if (alvoInimigo != null)
            {
                if (!alvoInimigoT || !alvoInimigo.Vivo) { alvoInimigo = null; alvoInimigoT = null; return; }
                var delta = alvoInimigoT.position - transform.position;
                delta.y = 0f;
                float d = delta.magnitude;
                var dir = d > 0.001f ? delta / d : transform.forward;
                float alcance = combate.AlcanceAtual * 0.85f;
                if (ComArmaDeFogo)
                {
                    // pistola: chega na distancia de tiro, mira e da UM tiro por clique (continua mirando um instante)
                    if (!tiroPendente)
                    {
                        if (tempoPosTiro >= 0f)
                        {
                            MirarEm(alvoInimigoT.position, Time.deltaTime);
                            tempoPosTiro += Time.deltaTime;
                            if (tempoPosTiro >= manterMiraDepoisDoTiro) { tempoPosTiro = -1f; alvoInimigo = null; alvoInimigoT = null; atirador.Mirar(false); }
                        }
                        else { alvoInimigo = null; alvoInimigoT = null; }
                    }
                    else if (d <= alcance)
                    {
                        MirarEm(alvoInimigoT.position, Time.deltaTime);
                        if (Vector3.Angle(transform.forward, dir) < 8f && atirador.Atirar(alvoInimigoT.position + Vector3.up * 1.1f))
                        {
                            tiroPendente = false;
                            tempoPosTiro = 0f;
                        }
                    }
                    else { atirador.Mirar(false); IrPara(alvoInimigoT.position - dir * (alcance * 0.8f), ordemCorrer); }
                }
                else if (d <= alcance)
                {
                    destino = null;
                    Golpear(alvoInimigoT.position);           // ataca de novo assim que puder
                }
                else if (!combate.Atacando) IrPara(alvoInimigoT.position - dir * (alcance * 0.8f), ordemCorrer);
            }
        }

        void AoPegarItem()
        {
            if (!itemPegando || itemPegando.Coletado) { itemPegando = null; return; }
            var mao = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if (carteira) carteira.Adicionar(itemPegando.nomeItem, itemPegando.quantidade);
            itemPegando.Coletar(mao);
            itemPegando = null;
        }

        ItemChao ItemMaisProximo(float raio)
        {
            ItemChao melhor = null;
            float md = raio;
            foreach (var it in ItemChao.Todos)
            {
                if (!it || it.Coletado) continue;
                var d = Vector3.Distance(it.Centro, transform.position);
                if (d <= md) { md = d; melhor = it; }
            }
            return melhor;
        }

        /// <summary>O que esta embaixo do cursor: item, inimigo vivo ou um ponto do chao.</summary>
        public bool AlvoNoCursor(Vector2 telaPos, out IRecebeGolpe inimigo, out ItemChao item, out Vector3 ponto)
        {
            inimigo = null;
            item = null;
            ponto = Vector3.zero;
            if (!cameraJogo) return false;
            var raio = cameraJogo.ScreenPointToRay(telaPos);
            var hits = Physics.RaycastAll(raio, 500f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            bool achouChao = false;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                var it = h.collider.GetComponentInParent<ItemChao>();
                if (it && !it.Coletado) { item = it; ponto = it.Centro; return true; }
                var rg = h.collider.GetComponentInParent<IRecebeGolpe>();
                if (rg != null && rg.Vivo) { inimigo = rg; ponto = h.point; return true; }
                if (h.collider.isTrigger) continue;
                ponto = h.point;
                achouChao = true;
                break;
            }
            // itens sao pequenos: aceita clicar perto deles ou na linha vertical
            float melhor = toleranciaCliqueItem;
            foreach (var it in ItemChao.Todos)
            {
                if (!it || it.Coletado) continue;
                var a = cameraJogo.WorldToScreenPoint(it.Centro);
                var b = cameraJogo.WorldToScreenPoint(it.Centro + it.Linha.deslocamento + Vector3.up * it.Linha.comprimento);
                if (a.z <= 0f) continue;
                float d = DistanciaSegmento(telaPos, a, b);
                if (d < melhor) { melhor = d; item = it; }
            }
            // inimigos: aceita clicar perto do corpo (na tela), nao so exatamente em cima
            var perto = InimigoPertoDoCursor(telaPos, out float distInimigo);
            if (perto != null && (!item || distInimigo < melhor))
            {
                inimigo = perto;
                ponto = ((Component)perto).transform.position;
                return true;
            }
            if (item) { ponto = item.Centro; return true; }
            if (!achouChao) return PontoNoCursor(telaPos, out ponto);
            return true;
        }

        /// <summary>Inimigo vivo cujo corpo (dos pes a cabeca, na tela) esta mais perto do cursor, dentro da tolerancia.</summary>
        IRecebeGolpe InimigoPertoDoCursor(Vector2 telaPos, out float dist)
        {
            dist = toleranciaCliqueInimigo;
            IRecebeGolpe melhor = null;
            if (!cameraJogo) return null;
            var vistos = new System.Collections.Generic.HashSet<IRecebeGolpe>();
            foreach (var z in InimigoZumbi.Todos) if (z && z.Vivo) vistos.Add(z);
            foreach (var b in InimigoBandido.Todos) if (b && b.Vivo) vistos.Add(b);
            // outros alvos (ex.: cilindro de teste): procura em volta do ponto do chao sob o cursor
            if (PontoNoCursor(telaPos, out var chao))
                foreach (var col in Physics.OverlapSphere(chao, 2.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    var rg = col.GetComponentInParent<IRecebeGolpe>();
                    if (rg != null && rg.Vivo && !((Component)rg).transform.IsChildOf(transform)) vistos.Add(rg);
                }
            foreach (var rg in vistos)
            {
                var t = ((Component)rg).transform;
                var a = cameraJogo.WorldToScreenPoint(t.position);
                var b = cameraJogo.WorldToScreenPoint(t.position + Vector3.up * 1.6f);
                if (a.z <= 0f) continue;
                float d = DistanciaSegmento(telaPos, a, b);
                if (d < dist) { dist = d; melhor = rg; }
            }
            return melhor;
        }

        /// <summary>WASD/setas em relacao a camera (frente = para onde a camera olha).</summary>
        Vector3 DirecaoTeclado()
        {
            if (entradaTeclado.sqrMagnitude < 0.01f) return Vector3.zero;
            var cam = cameraJogo ? cameraJogo.transform : null;
            var frente = cam ? Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized : Vector3.forward;
            if (frente.sqrMagnitude < 0.01f && cam) frente = Vector3.ProjectOnPlane(cam.up, Vector3.up).normalized;
            var direita = Vector3.Cross(Vector3.up, frente);
            return frente * entradaTeclado.y + direita * entradaTeclado.x;
        }

        static float DistanciaSegmento(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude > 0.0001f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        bool EmLocomocao()
        {
            var atual = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;
            var seguinte = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0).shortNameHash : 0;
            foreach (var h in EstadosLocomocao)
                if (h == atual || h == seguinte) return true;
            return false;
        }

        // ------------------------------------------------------------------ entrada

        int arrastando = -1;
        readonly int[] ordemSlots = {0,1,2,3,4,5,6,7};
        public int Selecionado { get; private set; } = -1;

        void ComandarMouse(Vector2 mouse, bool mirar, bool pressionou, bool soltou)
        {
            bool central = Cursor.lockState == CursorLockMode.Locked;
            int slot = central ? -1 : VidaJogador.SlotSobMouse(mouse);
            if (pressionou && slot >= 0) { arrastando = slot; Slot(slot); }
            if (soltou && arrastando >= 0)
            {
                if (slot >= 0)
                {
                    (ordemSlots[slot], ordemSlots[arrastando]) = (ordemSlots[arrastando], ordemSlots[slot]);
                    Selecionado = slot;
                }
                arrastando = -1;
            }
            float scroll = CameraIsometrica.LerScroll();
            if (!CameraIsometrica.TabPressionado && !CameraIsometrica.AltPressionado && scroll != 0)
                Slot(Selecionado < 0 ? (scroll < 0 ? 0 : 7) : (Selecionado + (scroll < 0 ? 1 : 7)) % 8);
            if (slot >= 0 || arrastando >= 0) pressionou = mirar = false;
            if (central) mouse = new Vector2(Screen.width,Screen.height)*.5f;
            miraManual = mirar;
            if (ComArmaDeFogo) atirador.Mirar(mirar);
            if (!mirar && !pressionou) return;
            var ponto = PontoDeMira(mouse,null);
            if (ComArmaDeFogo && (mirar || pressionou)) MiraColuna.De(this).Mirar(ponto);   // o tronco inclina para o ponto
            if (ComArmaDeFogo && pressionou && !mirar)
            {
                // tiro sem mirar (do quadril): vira para a mira antes
                var frente = Vector3.ProjectOnPlane(ponto - transform.position, Vector3.up);
                if (frente.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(frente);
            }
            if (mirar && ComArmaDeFogo) MirarEm(ponto,Time.deltaTime);
            else if (mirar)
            {
                var dir = Vector3.ProjectOnPlane(ponto-transform.position,Vector3.up);
                if (dir.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(dir);
            }
            if (!pressionou || !combate || combate.MaosOcupadas) return;
            var item = Selecionado >= 0 ? ItemDoSlot(Selecionado) : ItemRapido.Vazio;
            if ((int)item >= (int)ItemRapido.Kit && Quantidade(item) > 0) { UsarSelecionado(item); return; }
            if (ComArmaDeFogo) atirador.Atirar(TiroDisperso(mouse,null));
            else AtacarEm(central && !mirar ? transform.position + transform.forward : ponto);
        }

        void SelecionarMaosLivres()
        {
            if (combate.MaosOcupadas) return;
            LimparAlvos();
            Selecionado = -1;
            combate.ArmaAtual = CombatePersonagem.Arma.Nenhuma;
        }

        void LerEntrada()
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            var k = Keyboard.current;
            if (m != null) ComandarMouse(m.position.ReadValue(), m.rightButton.isPressed, m.leftButton.wasPressedThisFrame, m.leftButton.wasReleasedThisFrame);
            entradaTeclado = Vector2.zero;
            if (k != null)
            {
                if (k.wKey.isPressed || k.upArrowKey.isPressed) entradaTeclado.y += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) entradaTeclado.y -= 1f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) entradaTeclado.x += 1f;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) entradaTeclado.x -= 1f;
            }
            if (k != null && k.cKey.wasPressedThisFrame) agachadoAlternado = !agachadoAlternado;
            agachar = agachadoAlternado || (k != null && (k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed));
            if (k != null && combate)
            {
                if (k.digit0Key.wasPressedThisFrame) SelecionarMaosLivres();
                if (k.digit1Key.wasPressedThisFrame) Slot(0);
                if (k.digit2Key.wasPressedThisFrame) Slot(1);
                if (k.digit3Key.wasPressedThisFrame) Slot(2);
                if (k.digit4Key.wasPressedThisFrame) Slot(3);
                if (k.digit5Key.wasPressedThisFrame) Slot(4);
                if (k.digit6Key.wasPressedThisFrame) Slot(5);
                if (k.digit7Key.wasPressedThisFrame) Slot(6);
                if (k.digit8Key.wasPressedThisFrame) Slot(7);
                if (k.kKey.wasPressedThisFrame) { destino = null; combate.Morrer(); }
                if (k.rKey.wasPressedThisFrame) { if (combate.Morto) combate.Renascer(); else if (atirador) atirador.Recarregar(); }
                if (k.nKey.wasPressedThisFrame) combate.Nascer();
                if (k.qKey.wasPressedThisFrame) { LimparAlvos(); combate.TrocarArma(); Selecionado = -1; }
                if (k.eKey.wasReleasedThisFrame) TeclaPegar();
                if (k.bKey.wasPressedThisFrame) GetComponent<ConsumiveisJogador>()?.Usar(true);
                if (k.zKey.wasPressedThisFrame) GetComponent<ConsumiveisJogador>()?.Usar(false);
                if (k.lKey.wasPressedThisFrame) combate.LavarComAgua();
                if (k.hKey.wasPressedThisFrame) UsarKitMedico();
            }
#else
            ComandarMouse(Input.mousePosition, Input.GetMouseButton(1), Input.GetMouseButtonDown(0), Input.GetMouseButtonUp(0));
            entradaTeclado = Vector2.zero;
            if (Input.GetKeyDown(KeyCode.C)) agachadoAlternado = !agachadoAlternado;
            agachar = agachadoAlternado || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) entradaTeclado.y += 1f;
            if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) entradaTeclado.y -= 1f;
            if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) entradaTeclado.x += 1f;
            if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) entradaTeclado.x -= 1f;
            if (combate)
            {
                if (Input.GetKeyDown(KeyCode.Alpha0)) SelecionarMaosLivres();
                if (Input.GetKeyDown(KeyCode.Alpha1)) Slot(0);
                if (Input.GetKeyDown(KeyCode.Alpha2)) Slot(1);
                if (Input.GetKeyDown(KeyCode.Alpha3)) Slot(2);
                if (Input.GetKeyDown(KeyCode.Alpha4)) Slot(3);
                for (int i = 4; i < 8; i++)
                    if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) Slot(i);
                if (Input.GetKeyDown(KeyCode.K)) { destino = null; combate.Morrer(); }
                if (Input.GetKeyDown(KeyCode.R)) { if (combate.Morto) combate.Renascer(); else if (atirador) atirador.Recarregar(); }
                if (Input.GetKeyDown(KeyCode.N)) combate.Nascer();
                if (Input.GetKeyDown(KeyCode.Q)) { LimparAlvos(); combate.TrocarArma(); Selecionado = -1; }
                if (Input.GetKeyUp(KeyCode.E)) TeclaPegar();
                if (Input.GetKeyDown(KeyCode.B)) GetComponent<ConsumiveisJogador>()?.Usar(true);
                if (Input.GetKeyDown(KeyCode.Z)) GetComponent<ConsumiveisJogador>()?.Usar(false);
                if (Input.GetKeyDown(KeyCode.L)) combate.LavarComAgua();
                if (Input.GetKeyDown(KeyCode.H)) UsarKitMedico();
            }
#endif
        }

        bool TemAlvo => alvoItem || alvoInimigo != null;

        public enum ItemRapido { Vazio, Rifle, Pistola, Espada, Kit, Agua, Barra, Pilula }
        [SerializeField] ItemRapido[] extras = { ItemRapido.Agua, ItemRapido.Barra, ItemRapido.Pilula, ItemRapido.Vazio };

        public void OferecerSlot(ItemRapido item)
        {
            if (System.Array.IndexOf(extras,item) >= 0) return;
            int livre = System.Array.IndexOf(extras,ItemRapido.Vazio);
            if (livre >= 0) extras[livre] = item;
        }

        public ItemRapido ItemDoSlot(int i) => ordemSlots[i] < 4 ? (ItemRapido)(ordemSlots[i] + 1) : extras[ordemSlots[i] - 4];

        static CombatePersonagem.Arma ArmaDe(ItemRapido item)
        {
            switch (item)
            {
                case ItemRapido.Rifle: return CombatePersonagem.Arma.Rifle;
                case ItemRapido.Pistola: return CombatePersonagem.Arma.Pistola;
                case ItemRapido.Espada: return CombatePersonagem.Arma.Espada;
                default: return CombatePersonagem.Arma.Nenhuma;
            }
        }

        public int Quantidade(ItemRapido item)
        {
            var arma = ArmaDe(item);
            if (arma != CombatePersonagem.Arma.Nenhuma) return combate && combate.Tem(arma) ? 1 : 0;
            var consumo = GetComponent<ConsumiveisJogador>();
            switch (item)
            {
                case ItemRapido.Kit: return GetComponent<VidaJogador>().kits;
                case ItemRapido.Agua: return consumo ? consumo.aguas : 0;
                case ItemRapido.Pilula: return consumo ? consumo.pilulas : 0;
                case ItemRapido.Barra: return consumo ? consumo.barras : 0;
                default: return 0;
            }
        }

        public bool Equipado(ItemRapido item)
        {
            var arma = ArmaDe(item);
            if (arma != CombatePersonagem.Arma.Nenhuma) return combate && combate.ArmaAtual == arma;
            if (item == ItemRapido.Kit) return combate && combate.Curando;
            var consumo = GetComponent<ConsumiveisJogador>();
            return consumo && consumo.EmUso && item == (consumo.TomandoPilula ? ItemRapido.Pilula : consumo.Bebendo ? ItemRapido.Agua : ItemRapido.Barra);
        }

        public void Slot(int i, bool configurar = false)
        {
            if (i < 0 || i >= 8) return;
            var item = ItemDoSlot(i);
            if (configurar && ordemSlots[i] >= 4)
            {
                do { item = (ItemRapido)(((int)item + 1) % ((int)ItemRapido.Pilula + 1)); }
                while (item != ItemRapido.Vazio && Quantidade(item) == 0);
                extras[ordemSlots[i] - 4] = item;
                return;
            }
            if (combate.MaosOcupadas) return;
            Selecionado = i;
            LimparAlvos();
            combate.ArmaAtual = Quantidade(item) > 0 ? ArmaDe(item) : CombatePersonagem.Arma.Nenhuma;
        }

        void UsarSelecionado(ItemRapido item)
        {
            if (Quantidade(item) == 0) return;
            if (item == ItemRapido.Kit) { UsarKitMedico(); return; }
            if (item == ItemRapido.Pilula) { GetComponent<ConsumiveisJogador>().Usar(false,true); return; }
            if (item == ItemRapido.Agua || item == ItemRapido.Barra)
            {
                GetComponent<ConsumiveisJogador>().Usar(item == ItemRapido.Agua);
                return;
            }
        }

        /// <summary>Tiro para um ponto sorteado dentro da mira (quanto maior a mira, mais chance de errar).</summary>
        Vector3 TiroDisperso(Vector2 mouse, IRecebeGolpe inimigo)
        {
            var mt = GetComponent<MiraTela>();
            return PontoDeMira(mt ? mt.PontoDoTiro(mouse) : mouse, inimigo);
        }

        void CliqueEsquerdo(Vector2 tela, bool duplo)
        {
            if (!AlvoNoCursor(tela, out var inimigo, out var item, out var p)) return;
            if (item)
            {
                PegarItem(item, duplo);
                MostrarMarcador(item.Centro, new Color(1f, 0.85f, 0.3f));
            }
            else if (inimigo != null)
            {
                AtacarAlvo(inimigo, duplo);
                MostrarMarcador(((Component)inimigo).transform.position, new Color(1f, 0.25f, 0.2f));
            }
            else
            {
                MoverPara(p, duplo);
                MostrarMarcador(p, duplo);
            }
        }

        readonly List<ItemChao> opcoesColeta = new List<ItemChao>();
        ItemChao selecaoColeta;
        bool tabComScroll;
        void AlternarColeta(int passo)
        {
            int n = opcoesColeta.Count;
            if (n < 2) return;
            int indice = opcoesColeta.IndexOf(selecaoColeta);
            selecaoColeta = opcoesColeta[(indice + n + passo) % n];
        }
        [Tooltip("Dist�ncia entre itens para mostrar uma lista de coleta (metros).")]
        [Min(0)] public float raioGrupoColeta = .75f;

        void AtualizarOpcoesDeColeta()
        {
            opcoesColeta.Clear();
            if (!combate || combate.EmMorteOuNascimento || combate.Pegando ||
                combate.Atacando || combate.MaosOcupadas) { selecaoColeta = null; return; }
            var perto = ItemMaisProximo(raioTeclaPegar);
            if (!perto) { selecaoColeta = null; return; }
            var centro = perto.Centro;
            foreach (var item in ItemChao.Todos)
            {
                if (!item || item.Coletado) continue;
                if ((item.Centro - centro).sqrMagnitude <= raioGrupoColeta * raioGrupoColeta &&
                    (item.Centro - transform.position).sqrMagnitude <= raioTeclaPegar * raioTeclaPegar)
                    opcoesColeta.Add(item);
            }
            if (!opcoesColeta.Contains(selecaoColeta)) selecaoColeta = perto;
        }

        void TeclaPegar()
        {
            if (selecaoColeta && !selecaoColeta.Coletado) PegarItem(selecaoColeta);
        }

        GUIStyle estiloPegar;
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !cameraJogo || !selecaoColeta || opcoesColeta.Count == 0) return;
            var ancora = opcoesColeta[0];
            if (!ancora) return;
            var linha = ancora.Linha;
            var ponto = cameraJogo.WorldToScreenPoint(ancora.Centro + linha.deslocamento + Vector3.up * (linha.comprimento * .65f));
            var tela = cameraJogo.pixelRect;
            if (ponto.z <= 0 || !tela.Contains(new Vector2(ponto.x,ponto.y))) return;
            if (estiloPegar == null)
                estiloPegar = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            estiloPegar.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 62f),12,24);
            float altura = estiloPegar.lineHeight + 6;
            float y = Mathf.Clamp(Screen.height-ponto.y-altura/2, Screen.height-tela.yMax,
                Mathf.Max(Screen.height-tela.yMax, Screen.height-tela.yMin-opcoesColeta.Count*(altura+2)));
            var cor = GUI.color;
            foreach (var item in opcoesColeta)
            {
                if (!item || item.Coletado) continue;
                string texto = "[E] Pegar  " + item.nomeItem.Replace('_',' ');
                float largura = estiloPegar.CalcSize(new GUIContent(texto)).x + 12;
                var rect = new Rect(Mathf.Clamp(ponto.x+7,tela.xMin,Mathf.Max(tela.xMin,tela.xMax-largura)),y,largura,altura);
                bool ativo = item == selecaoColeta;
                GUI.color = new Color(0,0,0,ativo ? .55f : .20f);
                GUI.DrawTexture(rect, Texture2D.whiteTexture);
                GUI.color = Color.white;
                estiloPegar.normal.textColor = ativo ? Color.white : new Color(.86f,.86f,.86f);
                rect.x += 6;
                GUI.Label(rect,texto,estiloPegar);
                y += altura + 2;
            }
            GUI.color = cor;
        }

        static bool ShiftApertado()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            return k != null && (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed);
#else
            return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#endif
        }

        /// <summary>Ponto do mapa sob o cursor (ignora o proprio personagem).</summary>
        public bool PontoNoCursor(Vector2 telaPos, out Vector3 ponto)
        {
            ponto = Vector3.zero;
            if (!cameraJogo) return false;
            var raio = cameraJogo.ScreenPointToRay(telaPos);
            var hits = Physics.RaycastAll(raio, 500f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float melhor = float.MaxValue;
            bool achou = false;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(transform)) continue;
                if (h.distance < melhor) { melhor = h.distance; ponto = h.point; achou = true; }
            }
            if (!achou)
            {
                // sem colisor: usa o plano do chao na altura do personagem
                var plano = new Plane(Vector3.up, transform.position);
                if (plano.Raycast(raio, out float d)) { ponto = raio.GetPoint(d); achou = true; }
            }
            return achou;
        }

        // ------------------------------------------------------------------ marcador do clique

        void MostrarMarcador(Vector3 p, bool correr) =>
            MostrarMarcador(p, correr ? new Color(1f, 0.55f, 0.1f) : new Color(0.3f, 0.9f, 1f));

        void MostrarMarcador(Vector3 p, Color cor)
        {
            if (!mostrarMarcador) return;
            MarcadorClique.Criar(new Vector3(p.x, transform.position.y, p.z), cor, marcador);
        }
    }
}


