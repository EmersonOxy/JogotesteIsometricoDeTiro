using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Combate e ciclo de vida do personagem:
    ///  - Atacar(): armado = golpe de espada; desarmado = sorteia um dos 4 golpes (soco, chute, cruzado,
    ///    chute lateral) sem repetir o anterior.
    ///  - ArmaAtual (Nenhuma / Espada / Pistola / Rifle, TrocarArma() passa para a proxima): mostra a arma na mao.
    ///    Espada: corrida com a espada baixa. Pistola: liga as camadas "Pistola" e "Pistola_Recarga" do Animator.
    ///    Rifle (preso na mao esquerda): liga a camada "Rifle" (tronco, cabeca e bracos; as pernas andam normalmente).
    ///  - Pegar(): ajoelha e pega um item do chao com a mao esquerda (evento AoPegarItem quando a mao fecha).
    ///  - Curar(): enfaixa o antebraco esquerdo olhando para ele (evento AoCurar quando termina de enrolar).
    ///    Durante a cura a arma some da mao e o personagem nao anda, nao ataca e nao atira.
    ///  - LevarDano(forte): toca a reacao de dano numa camada aditiva do Animator,
    ///    entao o ataque (ou andar, ou idle) continua tocando por baixo.
    ///  - Morrer(): mao na barriga, cambaleia e cai (fica deitado ate renascer).
    ///  - Renascer(): do chao, se levanta ate ficar ajoelhado e depois se ergue (transicao + nascimento).
    ///  - Nascer(): comeca ajoelhado com a cabeca baixa e se levanta (ex.: ao entrar no jogo).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class CombatePersonagem : MonoBehaviour
    {
        public enum TipoAtaque { Soco = 0, Chute = 1, Cruzado = 2, ChuteLateral = 3, Espada = 4 }
        public enum Arma { Nenhuma = 0, Espada = 1, Pistola = 2, Rifle = 3 }

        [Header("Arma na mao")]
        [SerializeField] Arma arma = Arma.Espada;
        [Tooltip("Objeto da espada preso no Socket_Mao_R (se vazio, procura um filho chamado Espada_Quebrada)")]
        public GameObject espada;
        [Tooltip("Objeto da pistola preso no Socket_Mao_R (se vazio, procura um filho chamado Pistola)")]
        public GameObject pistola;
        [Tooltip("Objeto do rifle preso na mao esquerda (se vazio, procura um filho chamado Rifle)")]
        public GameObject rifle;

        [Header("Armas que o personagem tem (pistola e rifle: pegando do chao)")]
        public bool temEspada = true;
        public bool temPistola = false;
        public bool temRifle = false;
        [Tooltip("Copia da pistola presa na coxa direita (aparece quando tem a pistola e ela nao esta na mao)")]
        public GameObject pistolaCoxa;
        [Tooltip("Copia do rifle preso nas costas, atras do ombro (aparece quando tem o rifle e ele nao esta na mao)")]
        public GameObject rifleCostas;
        [Tooltip("Copia da espada presa no quadril esquerdo (aparece quando tem a espada e ela nao esta na mao)")]
        public GameObject espadaCintura;
        /// <summary>Chamado quando pega uma arma nova.</summary>
        public event System.Action<Arma> AoGanharArma;
        [Tooltip("Rapidez com que as camadas da pistola entram e saem")]
        public float velocidadeCamadaPistola = 8f;

        [Header("Espada")]
        public int danoEspada = 30;
        public float alcanceEspada = 1.4f;
        [Tooltip("Momento em que a espada acerta (s)")]
        public float impactoEspada = 0.48f;

        [Header("Pegar item")]
        [Tooltip("Momento em que a mao esquerda fecha no item (s)")]
        public float momentoPegar = 1.05f;
        [Tooltip("Rapidez da animacao de pegar item (1 = original)")]
        public float velocidadePegar = 1.7f;
        static readonly int RitmoPegar_ = Animator.StringToHash("RitmoPegar");
        /// <summary>Chamado quando a mao fecha no item (use para tirar o item do chao e colocar no inventario).</summary>
        public event System.Action AoPegarItem;

        [Header("Curar")]
        [Tooltip("Momento em que a atadura termina de enrolar e a vida sobe (s)")]
        public float momentoCura = 2.45f;
        [Tooltip("Duracao da animacao Curar (s)")]
        public float duracaoCura = 3.2f;
        /// <summary>Chamado quando termina de enfaixar (use para recuperar a vida).</summary>
        public event System.Action AoCurar;
        /// <summary>Chamado quando a cura comeca e quando acaba/e interrompida (true = comecou).</summary>
        public event System.Action<bool> AoMudarCura;

        [Tooltip("A partir de quanto (0-1) do ataque atual ja pode emendar o proximo")]
        [Range(0f, 1f)] public float podeEmendarEm = 0.6f;

        [Tooltip("Rapidez com que o dano nos bracos/pernas desliga ao atacar e volta depois")]
        public float velocidadeCamadaMembros = 12f;

        [Header("Golpes (acertam quem tiver IRecebeGolpe)")]
        public int danoSoco = 10;
        public int danoChute = 20;
        public int danoCruzado = 15;
        public int danoChuteLateral = 25;
        [Tooltip("Alcance a frente do personagem (m)")]
        public float alcanceSoco = 0.95f;
        public float alcanceChute = 1.15f;
        public float alcanceCruzado = 1.0f;
        public float alcanceChuteLateral = 1.3f;
        [Tooltip("Momento do impacto depois do comando (s) - punho/pe esticado")]
        public float impactoSoco = 0.26f;
        public float impactoChute = 0.46f;
        public float impactoCruzado = 0.42f;
        public float impactoChuteLateral = 0.52f;
        [Tooltip("Sorteia o golpe (sem repetir o anterior). Desligado: segue a ordem soco, chute, cruzado, chute lateral")]
        public bool golpesAleatorios = true;

        /// <summary>Chamado quando um golpe acerta algo (alvo, tipo de ataque).</summary>
        public event System.Action<IRecebeGolpe, TipoAtaque> AoAcertar;

        [Header("Levar dano")]
        [Tooltip("Segundos sem andar depois de levar dano (ainda pode atacar)")]
        public float tempoParadoAoLevarDano = 1f;

        float tempoGolpe = -1f;
        TipoAtaque golpePendente;
        float tempoParado;
        float tempoPegar = -1f;
        float tempoCura = -1f;
        bool curou;
        static readonly int Curar_ = Animator.StringToHash("Curar");
        static readonly int Pegar_ = Animator.StringToHash("Pegar");
        static readonly int ArmadoPeso = Animator.StringToHash("ArmadoPeso");
        static readonly int TagPegar = Animator.StringToHash("Pegar");

        /// <summary>True durante o tempo parado depois de levar dano (o ControleJogador nao anda).</summary>
        public bool ParadoPorDano => tempoParado > 0f;

        static readonly int Atacar_ = Animator.StringToHash("Atacar");
        static readonly int Tipo = Animator.StringToHash("TipoAtaque");
        static readonly int DanoFraco = Animator.StringToHash("DanoFraco");
        static readonly int DanoForte = Animator.StringToHash("DanoForte");
        static readonly int DanoFracoMembros = Animator.StringToHash("DanoFraco_Membros");
        static readonly int DanoForteMembros = Animator.StringToHash("DanoForte_Membros");
        static readonly int Morrer_ = Animator.StringToHash("Morrer");
        static readonly int Renascer_ = Animator.StringToHash("Renascer");
        static readonly int Nascer_ = Animator.StringToHash("Nascer");
        static readonly int TagAtaque = Animator.StringToHash("Ataque");
        static readonly int TagVida = Animator.StringToHash("Vida");   // Morte, Morte_Para_Nascimento, Nascimento

        Animator animator;
        int camadaMembros = -1;
        int camadaPistola = -1, camadaRecarga = -1, camadaRifle = -1, camadaRifleCorpo = -1, camadaAgachadoC = -1;
        AtiradorPistola atirador;
        AtiradorRifle atiradorRifle;
        TipoAtaque proximo = TipoAtaque.Soco;
        bool morto;

        public TipoAtaque ProximoAtaque => proximo;

        /// <summary>True depois de Morrer() e ate chamar Renascer() ou Nascer().</summary>
        public bool Morto => morto;

        /// <summary>True enquanto toca morte, transicao ou nascimento (nao pode andar, atacar nem levar dano).</summary>
        public bool EmMorteOuNascimento
        {
            get
            {
                var atual = animator.GetCurrentAnimatorStateInfo(0);
                return morto || atual.tagHash == TagVida ||
                       (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).tagHash == TagVida);
            }
        }

        void Awake()
        {
            consumiveis = GetComponent<ConsumiveisJogador>();
            animator = GetComponent<Animator>();
            camadaMembros = animator.GetLayerIndex("Dano_Membros");
            camadaPistola = animator.GetLayerIndex("Pistola");
            camadaRecarga = animator.GetLayerIndex("Pistola_Recarga");
            camadaRifle = animator.GetLayerIndex("Rifle");
            camadaRifleCorpo = animator.GetLayerIndex("Rifle_Corpo");
            camadaAgachadoC = animator.GetLayerIndex("Agachado");
            atirador = GetComponent<AtiradorPistola>();
            atiradorRifle = GetComponent<AtiradorRifle>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (!espada && t.name == "Espada_Quebrada") espada = t.gameObject;
                if (!pistola && t.name == "Pistola" && t.GetComponent<PistolaArma>()) pistola = t.gameObject;
                if (!rifle && t.name == "Rifle" && t.GetComponent<RifleArma>()) rifle = t.gameObject;
            }
            AtualizarArma();
            if (camadaPistola >= 0) animator.SetLayerWeight(camadaPistola, arma == Arma.Pistola ? 1f : 0f);
            if (camadaRecarga >= 0) animator.SetLayerWeight(camadaRecarga, 0f);
            if (camadaRifle >= 0) animator.SetLayerWeight(camadaRifle, arma == Arma.Rifle ? 1f : 0f);
        }

        /// <summary>Alcance do proximo golpe (espada se estiver com ela; pistola/rifle: distancia de tiro).</summary>
        public float AlcanceAtual => arma == Arma.Pistola && atirador ? atirador.distanciaAtaque :
            arma == Arma.Rifle && atiradorRifle ? atiradorRifle.distanciaAtaque :
            Valor(arma == Arma.Espada ? TipoAtaque.Espada : proximo,
                  alcanceSoco, alcanceChute, alcanceCruzado, alcanceChuteLateral, alcanceEspada);

        public Arma ArmaAtual
        {
            get => arma;
            set { arma = value; AtualizarArma(); }
        }

        /// <summary>Com a espada na mao (compatibilidade: true = espada, false = sem arma).</summary>
        public bool Armado
        {
            get => arma == Arma.Espada;
            set { arma = value ? Arma.Espada : Arma.Nenhuma; AtualizarArma(); }
        }

        /// <summary>True se o personagem tem essa arma (sem arma: sempre).</summary>
        public bool Tem(Arma a) => a == Arma.Nenhuma || (a == Arma.Espada && temEspada) || (a == Arma.Pistola && temPistola) || (a == Arma.Rifle && temRifle);

        /// <summary>Passa para a proxima arma que o personagem tem: sem arma -> espada -> pistola -> rifle -> sem arma.</summary>
        public void TrocarArma()
        {
            for (int i = 1; i <= 4; i++)
            {
                var a = (Arma)(((int)arma + i) % 4);
                if (!Tem(a)) continue;
                ArmaAtual = a;
                break;
            }
            Debug.Log("[Combate] arma: " + arma);
        }

        /// <summary>Pegou uma arma (do chao): passa a ter e ela aparece presa no corpo (Q coloca na mao).</summary>
        public void GanharArma(Arma a)
        {
            if (a == Arma.Espada) temEspada = true;
            else if (a == Arma.Pistola) temPistola = true;
            else if (a == Arma.Rifle) temRifle = true;
            AtualizarArma();
            AoGanharArma?.Invoke(a);
            Debug.Log("[Combate] pegou a arma: " + a);
        }

        internal void AtualizarArma()
        {
            if (!Tem(arma)) arma = Arma.Nenhuma;
            bool mao = !MaosOcupadas;                 // enfaixando: a arma some da mao (volta para o corpo)
            if (espada) espada.SetActive(arma == Arma.Espada && mao);
            if (pistola) pistola.SetActive(arma == Arma.Pistola && mao);
            if (rifle) rifle.SetActive(arma == Arma.Rifle && mao);
            if (pistolaCoxa) pistolaCoxa.SetActive(temPistola && !(arma == Arma.Pistola && mao));
            if (rifleCostas) rifleCostas.SetActive(temRifle && !(arma == Arma.Rifle && mao));
            if (espadaCintura) espadaCintura.SetActive(temEspada && !(arma == Arma.Espada && mao));
            if (animator) animator.SetFloat(ArmadoPeso, arma == Arma.Espada ? 1f : 0f);
        }

        void OnValidate()
        {
            if (Application.isPlaying && animator) AtualizarArma();
        }

        /// <summary>True enquanto toca a animacao de pegar item (nao anda nem ataca).</summary>
        public bool Pegando
        {
            get
            {
                var atual = animator.GetCurrentAnimatorStateInfo(0);
                return tempoPegar >= 0f || atual.tagHash == TagPegar ||
                       (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).tagHash == TagPegar);
            }
        }

        /// <summary>True enquanto enfaixa o braco (nao anda, nao ataca, nao atira).</summary>
        ConsumiveisJogador consumiveis;
        public bool MaosOcupadas => Curando || (consumiveis && consumiveis.EmUso);
        public bool Curando => tempoCura >= 0f;
        /// <summary>0..1 da animacao de curar (-1 = nao esta curando).</summary>
        public float ProgressoCura => tempoCura < 0f ? -1f : Mathf.Clamp01(tempoCura / duracaoCura);
        public float TempoCura => tempoCura;

        /// <summary>Enfaixa o braco. Retorna false se agora nao pode (morto, atacando, pegando item...).</summary>
        bool lavando;
        public bool Curar() => IniciarBandagem(false);

        public bool LavarComAgua()
        {
            var itens = GetComponent<ConsumiveisJogador>();
            return itens && itens.aguas > 0 && Respingos.EstaSujo(GetComponent<Combatente>()) && IniciarBandagem(true);
        }

        bool IniciarBandagem(bool lavar)
        {
            if (EmMorteOuNascimento || Atacando || Pegando || MaosOcupadas) return false;
            animator.SetTrigger(Curar_);
            lavando = lavar;
            tempoCura = 0f;
            curou = false;
            AtualizarArma();
            AoMudarCura?.Invoke(true);
            return true;
        }

        /// <summary>Interrompe a cura (ex.: levou um golpe forte ou morreu). A vida nao sobe.</summary>
        public void InterromperCura()
        {
            if (tempoCura < 0f) return;
            tempoCura = -1f;
            animator.ResetTrigger(Curar_);
            if (!morto) animator.CrossFadeInFixedTime("Idle_Padrao", 0.2f, 0);
            AtualizarArma();
            AoMudarCura?.Invoke(false);
        }

        /// <summary>Ajoelha e pega um item do chao (mao esquerda). Retorna false se agora nao pode.</summary>
        public bool Pegar()
        {
            if (EmMorteOuNascimento || Atacando || Pegando || MaosOcupadas) return false;
            animator.SetTrigger(Pegar_);
            foreach (var p in animator.parameters) if (p.nameHash == RitmoPegar_) { animator.SetFloat(RitmoPegar_, velocidadePegar); break; }
            tempoPegar = 0f;
            return true;
        }

        void Update() => Tick(Time.deltaTime);

        float Valor(TipoAtaque t, float soco, float chute, float cruzado, float lateral, float comEspada) =>
            t == TipoAtaque.Soco ? soco : t == TipoAtaque.Chute ? chute : t == TipoAtaque.Cruzado ? cruzado :
            t == TipoAtaque.Espada ? comEspada : lateral;

        TipoAtaque SortearProximo(TipoAtaque atual)
        {
            if (!golpesAleatorios) return (TipoAtaque)(((int)atual + 1) % 4);
            int n = Random.Range(0, 3);                 // 3 opcoes: todos menos o atual
            if (n >= (int)atual) n++;
            return (TipoAtaque)n;
        }

        /// <summary>Atualizacao por quadro (publica para testes).</summary>
        public void Tick(float dt)
        {
            if (tempoParado > 0f) tempoParado -= dt;
            if (tempoPegar >= 0f)
            {
                tempoPegar += dt * Mathf.Max(.1f, velocidadePegar);
                if (tempoPegar >= momentoPegar)
                {
                    tempoPegar = -1f;
                    AoPegarItem?.Invoke();
                }
            }
            if (tempoCura >= 0f)
            {
                tempoCura += dt;
                if (!curou && tempoCura >= momentoCura) { curou = true;
                    if (!lavando) AoCurar?.Invoke();
                    else if (GetComponent<ConsumiveisJogador>() is ConsumiveisJogador itens && itens.aguas > 0)
                    {
                        itens.aguas--;
                        Respingos.Lavar(GetComponent<Combatente>());
                    } }
                if (tempoCura >= duracaoCura) { tempoCura = -1f; AtualizarArma(); AoMudarCura?.Invoke(false); }
            }
            // momento do impacto do golpe
            if (tempoGolpe >= 0f)
            {
                tempoGolpe += dt;
                float impacto = Valor(golpePendente, impactoSoco, impactoChute, impactoCruzado, impactoChuteLateral, impactoEspada);
                if (tempoGolpe >= impacto)
                {
                    tempoGolpe = -1f;
                    AplicarGolpe(golpePendente);
                }
            }
            // pistola: camada do corpo todo (sai na morte/nascimento e ao pegar item) e camada da recarga (tronco)
            if (camadaPistola >= 0)
            {
                float alvoP = arma == Arma.Pistola && !EmMorteOuNascimento && !Pegando && !MaosOcupadas ? 1f : 0f;
                animator.SetLayerWeight(camadaPistola, Mathf.MoveTowards(animator.GetLayerWeight(camadaPistola), alvoP, velocidadeCamadaPistola * dt));
            }
            if (camadaRecarga >= 0)
            {
                float alvoR = arma == Arma.Pistola && atirador && atirador.Recarregando && !EmMorteOuNascimento ? 1f : 0f;
                animator.SetLayerWeight(camadaRecarga, Mathf.MoveTowards(animator.GetLayerWeight(camadaRecarga), alvoR, velocidadeCamadaPistola * 1.5f * dt));
            }
            if (camadaRifle >= 0)
            {
                float alvoRf = arma == Arma.Rifle && !EmMorteOuNascimento && !Pegando && !MaosOcupadas ? 1f : 0f;
                animator.SetLayerWeight(camadaRifle, Mathf.MoveTowards(animator.GetLayerWeight(camadaRifle), alvoRf, velocidadeCamadaPistola * dt));
                if (camadaRifleCorpo >= 0)
                {
                    // quadril/coluna do rifle so mirando/atirando em pe (correndo, o corpo segue a corrida)
                    var ar = atiradorRifle;
                    bool postura = alvoRf > 0f && ar && (ar.Mirando || ar.Atirando || ar.ManobrandoFerrolho);
                    float agachado = camadaAgachadoC >= 0 ? animator.GetLayerWeight(camadaAgachadoC) : 0f;
                    float alvoCorpo = postura ? 1f - agachado : 0f;
                    animator.SetLayerWeight(camadaRifleCorpo, Mathf.MoveTowards(animator.GetLayerWeight(camadaRifleCorpo), alvoCorpo, 5f * dt));
                }
            }
            PosturaTronco(dt);
            // durante o ataque o dano so mexe tronco e cabeca: o soco/chute mantem a forma
            if (camadaMembros < 0) return;
            float alvo = Atacando ? 0f : 1f;
            float peso = Mathf.MoveTowards(animator.GetLayerWeight(camadaMembros), alvo, velocidadeCamadaMembros * dt);
            animator.SetLayerWeight(camadaMembros, peso);
        }

        /// <summary>Procura alvos na frente do personagem e aplica o dano do golpe.</summary>
        public int AplicarGolpe(TipoAtaque tipo)
        {
            float alcance = Valor(tipo, alcanceSoco, alcanceChute, alcanceCruzado, alcanceChuteLateral, alcanceEspada);
            int dano = Mathf.RoundToInt(Valor(tipo, danoSoco, danoChute, danoCruzado, danoChuteLateral, danoEspada));
            var centro = transform.position + transform.forward * (alcance * 0.55f) + Vector3.up * 1.0f;
            var atingidos = new System.Collections.Generic.HashSet<IRecebeGolpe>();
            foreach (var col in Physics.OverlapSphere(centro, alcance * 0.6f, ~0, QueryTriggerInteraction.Collide))
            {
                if (col.transform.IsChildOf(transform)) continue;
                var alvo = col.GetComponentInParent<IRecebeGolpe>();
                if (alvo == null || atingidos.Contains(alvo)) continue;
                var meu = GetComponent<Combatente>();
                var dele = col.GetComponentInParent<Combatente>();
                if (meu && dele && dele != meu && meu.faccao == dele.faccao) continue;      // nao bate no proprio grupo
                var paraAlvo = col.transform.position - transform.position;
                paraAlvo.y = 0f;
                if (paraAlvo.sqrMagnitude > 0.0001f && Vector3.Dot(paraAlvo.normalized, transform.forward) < 0.2f) continue; // so na frente
                atingidos.Add(alvo);
                bool estavaVivo = alvo.Vivo;
                if (dano > 0)
                {
                    var membro = tipo == TipoAtaque.Chute || tipo == TipoAtaque.ChuteLateral ? HumanBodyBones.RightFoot :
                        tipo == TipoAtaque.Cruzado ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand;
                    var ponta = animator.GetBoneTransform(membro);
                    Respingos.Impacto(alvo, transform.position, dano,col.ClosestPoint(ponta ? ponta.position : centro));
                }
                alvo.ReceberGolpe(dano, transform.position, tipo != TipoAtaque.Soco);
                if (estavaVivo && !alvo.Vivo) GetComponent<VidaJogador>()?.RegistrarEliminacao(alvo);
                AoAcertar?.Invoke(alvo, tipo);
            }
            return atingidos.Count;
        }

        /// <summary>True enquanto uma animacao de ataque esta tocando.</summary>
        public bool Atacando
        {
            get
            {
                var atual = animator.GetCurrentAnimatorStateInfo(0);
                var seguinte = animator.GetNextAnimatorStateInfo(0);
                return atual.tagHash == TagAtaque || (animator.IsInTransition(0) && seguinte.tagHash == TagAtaque);
            }
        }

        /// <summary>Faz o proximo ataque da sequencia (soco, chute, soco...). Retorna false se ainda nao pode.</summary>
        public bool Atacar()
        {
            if (EmMorteOuNascimento) return false;
            var atual = animator.GetCurrentAnimatorStateInfo(0);
            if (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).tagHash == TagAtaque) return false;
            if (atual.tagHash == TagAtaque && atual.normalizedTime < podeEmendarEm) return false;
            if (Pegando || MaosOcupadas || arma == Arma.Pistola || arma == Arma.Rifle) return false;      // armas de fogo: AtiradorPistola / AtiradorRifle
            var tipo = arma == Arma.Espada ? TipoAtaque.Espada : proximo;
            animator.SetInteger(Tipo, (int)tipo);
            animator.SetTrigger(Atacar_);
            golpePendente = tipo;
            tempoGolpe = 0f;
            if (arma != Arma.Espada) proximo = SortearProximo(proximo);
            return true;
        }

        static readonly int PesoRifleBaixo_ = Animator.StringToHash("PesoRifleBaixo");
        static readonly int PesoRifleMira_ = Animator.StringToHash("PesoRifleMira");
        static readonly int PesoPistolaPronta_ = Animator.StringToHash("PesoPistolaPronta");
        static readonly int PesoPistolaMira_ = Animator.StringToHash("PesoPistolaMira");
        bool temPostura, posturaVerificada;
        float pRB, pRM, pPP, pPM;

        /// <summary>
        /// Postura do tronco da arma (camada aditiva "Arma_Tronco"): rifle baixo / mirando, pistola pronta / mirando.
        /// As pernas e o quadril continuam da locomocao. Agachado mirando, o tronco ja vem da camada do agachado.
        /// </summary>
        void PosturaTronco(float dt)
        {
            if (!posturaVerificada)
            {
                posturaVerificada = true;
                foreach (var p in animator.parameters) if (p.nameHash == PesoRifleBaixo_) temPostura = true;
            }
            if (!temPostura) return;
            float agachado = camadaAgachadoC >= 0 ? animator.GetLayerWeight(camadaAgachadoC) : 0f;
            float wR = camadaRifle >= 0 ? animator.GetLayerWeight(camadaRifle) : 0f;
            float wP = camadaPistola >= 0 ? animator.GetLayerWeight(camadaPistola) : 0f;
            var ar = atiradorRifle;
            bool miraR = ar && (ar.Mirando || ar.Atirando || ar.ManobrandoFerrolho);
            bool miraP = atirador && (atirador.Mirando || atirador.Atirando);
            float k = dt * 6f;
            pRB = Mathf.MoveTowards(pRB, wR * (miraR ? 0f : 1f), k);
            pRM = Mathf.MoveTowards(pRM, wR * (miraR ? 1f - agachado : 0f), k);
            pPP = Mathf.MoveTowards(pPP, wP * (miraP ? 0f : 1f), k);
            pPM = Mathf.MoveTowards(pPM, wP * (miraP ? 1f - agachado : 0f), k);
            animator.SetFloat(PesoRifleBaixo_, pRB);
            animator.SetFloat(PesoRifleMira_, pRM);
            animator.SetFloat(PesoPistolaPronta_, pPP);
            animator.SetFloat(PesoPistolaMira_, pPM);
        }

        /// <summary>Reacao de dano. Fraco: so o tronco vai para tras. Forte: o corpo todo sofre.</summary>
        public void LevarDano(bool forte = false, bool animar = true)
        {
            if (EmMorteOuNascimento) return;
            tempoParado = tempoParadoAoLevarDano;                                  // fica sem andar um instante
            if (!animar) return;                                                   // reacao feita por codigo (ReacaoImpacto)
            animator.SetTrigger(forte ? DanoForte : DanoFraco);                    // tronco e cabeca
            animator.SetTrigger(forte ? DanoForteMembros : DanoFracoMembros);      // bracos e pernas
        }

        /// <summary>Mao na barriga, cambaleia e cai. Fica deitado ate Renascer() ou Nascer().</summary>
        public void Morrer()
        {
            if (morto) return;
            InterromperCura();
            morto = true;
            tempoGolpe = -1f;                 // golpe em andamento nao acerta mais
            animator.ResetTrigger(Atacar_);
            animator.SetTrigger(Morrer_);
        }

        /// <summary>Do chao: transicao (fica ajoelhado) e nascimento (se levanta). So funciona se estiver morto.</summary>
        public void Renascer()
        {
            if (!morto) return;
            morto = false;
            animator.SetTrigger(Renascer_);
        }

        /// <summary>Toca so o nascimento (ajoelhado, cabeca baixa, se levanta). Ex.: ao aparecer no jogo.</summary>
        public void Nascer()
        {
            morto = false;
            animator.SetTrigger(Nascer_);
        }
    }
}
