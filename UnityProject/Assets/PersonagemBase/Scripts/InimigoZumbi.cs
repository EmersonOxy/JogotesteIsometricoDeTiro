using System.Collections.Generic;
using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Inimigo zumbi (mesmo corpo do personagem, pele verde).
    /// IA:
    ///   - Vagando: anda devagar entre pontos perto de onde nasceu, com pausas (arrastando o pe quase no lugar).
    ///   - Percebe o jogador e os bandidos (Combatente) pela visao (cone a frente, sem obstaculo no meio), pela audicao
    ///     (correndo ou atacando perto, mesmo pelas costas) ou quando chegam muito perto. Persegue o mais perto.
    ///   - Tiros (Barulho) fazem os zumbis por perto irem ver o lugar.
    ///   - Perseguindo: chama os zumbis em volta, chega pelo proprio lado (cercando), se afasta dos outros zumbis,
    ///     desvia de obstaculos e, no alcance, para e ataca (golpe de cima para baixo com os dois bracos).
    ///   - Perdeu de vista: vai ate o ultimo lugar onde viu o jogador, procura um pouco e volta a vagar.
    ///   - Golpe forte (chute/espada): empurra para tras, atordoa e cancela o ataque se ele ainda estava armando.
    ///   - Cada zumbi tem velocidade, visao e ritmo de ataque um pouco diferentes.
    ///   - Sem vida: cai de cara no chao, solta moedas, e levanta de novo (ou afunda e some, se criado pelo spawner).
    /// As animacoes sao "no lugar": este script move o zumbi; a animacao de andar acompanha a velocidade.
    /// </summary>
    [RequireComponent(typeof(RagdollHumano))]
    [RequireComponent(typeof(Animator), typeof(CharacterController))]
    public class InimigoZumbi : MonoBehaviour, IRecebeGolpe, IRecebeTiro
    {
        public enum EstadoIA { Vagando, Perseguindo, Investigando, Atordoado }

        [Header("Vida")]
        public int vidaMaxima = 60;
        [Tooltip("Segundos caido antes de levantar de novo no ponto inicial (0 = fica morto)")]
        public float voltarDepoisDe = 6f;

        [Header("Movimento")]
        [Tooltip("Velocidade da animacao Zumbi_Andar (m/s): nessa velocidade o pe nao escorrega")]
        public float velocidade = 0.35f;
        [Tooltip("Cada zumbi anda ate esta fracao mais rapido ou mais devagar (0.2 = +-20%)")]
        [Range(0f, 0.5f)] public float variacaoVelocidade = 0.2f;
        public float giro = 120f;
        [Tooltip("Distancia que tenta manter dos outros zumbis (m)")]
        public float raioSeparacao = 1.1f;
        public float forcaSeparacao = 1.2f;
        [Tooltip("Distancia a frente em que procura obstaculos para desviar (m)")]
        public float distanciaDesvio = 1.2f;
        [Tooltip("Mais perto do jogador que isso, procura um lado livre para cercar (m)")]
        public float distanciaCerco = 4f;
        [Tooltip("Espaco em angulo que tenta manter dos outros zumbis em volta do jogador (graus)")]
        public float espacoCerco = 75f;

        [Header("Vagar (sem ver o jogador)")]
        [Tooltip("Raio em volta de onde nasceu em que ele vaga (m)")]
        public float raioVagar = 6f;
        [Tooltip("Velocidade ao vagar (fracao da velocidade normal)")]
        [Range(0.1f, 1f)] public float fatorVagar = 0.6f;
        public Vector2 pausaVagar = new Vector2(1.5f, 4f);

        [Header("Percepcao")]
        [Tooltip("Distancia da visao (m)")]
        public float distanciaVisao = 10f;
        [Tooltip("Abertura do cone de visao (graus)")]
        public float anguloVisao = 120f;
        [Tooltip("Nao enxerga atraves de obstaculos")]
        public bool usarLinhaDeVisao = true;
        [Tooltip("Ouve o jogador correndo ate esta distancia (m), mesmo pelas costas")]
        public float ouvirCorrida = 8f;
        [Tooltip("Ouve o jogador atacando ate esta distancia (m)")]
        public float ouvirAtaque = 6f;
        [Tooltip("Sempre percebe o jogador mais perto que isso (m)")]
        public float percebePerto = 2f;
        [Tooltip("Perde o interesse quando o jogador fica mais longe que isso (m)")]
        public float perderInteresse = 15f;
        [Tooltip("Segundos sem perceber o jogador antes de ir procurar no ultimo lugar visto")]
        public float tempoMemoria = 3f;
        [Tooltip("Segundos procurando no ultimo lugar visto antes de voltar a vagar")]
        public float tempoProcurar = 3f;
        [Tooltip("Ao ver o jogador, chama os zumbis ate esta distancia (m)")]
        public float raioChamarGrupo = 6f;

        [Header("Ataque")]
        public int dano = 15;
        [Tooltip("Distancia para comecar o ataque (m)")]
        public float alcanceAtaque = 1.05f;
        [Tooltip("Depois de chegar no alcance, o jogador precisa se afastar esta distancia a mais para o zumbi voltar a andar (m)")]
        public float margemAlcance = 0.4f;
        [Tooltip("Momento do impacto dentro da animacao de ataque (s)")]
        public float momentoImpacto = 0.70f;
        [Tooltip("Pausa entre um ataque e outro (s)")]
        public float intervaloAtaque = 0.8f;

        [Header("Golpe recebido")]
        public Color corGolpe = new Color(1f, 0.15f, 0.1f);
        [Tooltip("Golpe forte empurra o zumbi para tras (m)")]
        public float empurraoForte = 0.35f;
        [Tooltip("Golpe forte deixa o zumbi atordoado (s)")]
        public float atordoarForte = 0.5f;
        [Tooltip("Golpe forte cancela o ataque do zumbi se ele ainda estava armando")]
        public bool cancelarAtaque = true;

        [Header("Tiro nas pernas")]
        [Tooltip("Velocidade (fracao) enquanto esta com a perna machucada")]
        public float fatorLento = 0.45f;
        [Tooltip("Segundos lento depois de um tiro na perna")]
        public float tempoLentoTiro = 3f;
        [Tooltip("Segundos no chao quando cai (depois levanta)")]
        public float tempoNoChao = 1.8f;

        [Header("Drop (ao morrer)")]
        [Tooltip("Prefab das moedas que caem do zumbi")]
        public GameObject dropMoedas;
        [Range(0f, 1f)] public float chanceDrop = 1f;
        public int moedasMin = 3;
        public int moedasMax = 12;
        [Tooltip("Segundos depois de morrer (quando o corpo ja caiu)")]
        public float atrasoDrop = 1.4f;
        [Tooltip("Outros itens que podem cair (cada um com a sua chance): caixas de municao, kit medico...")]
        public DropExtra[] dropsExtras = new DropExtra[0];

        [System.Serializable]
        public class DropExtra
        {
            public GameObject prefab;
            [Range(0f, 1f)] public float chance = 0.1f;
        }

        [Header("Spawn")]
        [Tooltip("Segundos caido antes de afundar no chao e sumir (0 = nao some). So vale se voltarDepoisDe = 0")]
        public float sumirDepoisDe = 0f;
        [Tooltip("Ao aparecer, sai do chao levantando (animacao de nascimento)")]
        public bool nascerAoSurgir;

        public Transform alvo;

        /// <summary>Zumbis vivos na cena (para separacao e para chamar o grupo).</summary>
        public static readonly List<InimigoZumbi> Todos = new List<InimigoZumbi>();

        static readonly int VelAnim = Animator.StringToHash("VelAnim");
        static readonly int Atacar_ = Animator.StringToHash("Atacar");
        static readonly int Morrer_ = Animator.StringToHash("Morrer");
        static readonly int Nascer_ = Animator.StringToHash("Nascer");
        static readonly int DanoFraco = Animator.StringToHash("DanoFraco");
        static readonly int DanoForte = Animator.StringToHash("DanoForte");
        static readonly int EstadoAtaque = Animator.StringToHash("Ataque");
        static readonly int EstadoNascimento = Animator.StringToHash("Nascimento");
        static readonly int EstadoSurgir = Animator.StringToHash("Surgir");
        static readonly int Mov_ = Animator.StringToHash("Mov");
        static readonly int RitmoZumbi_ = Animator.StringToHash("RitmoZumbi");
        static readonly int Fase_ = Animator.StringToHash("Fase");
        static readonly int Espelho_ = Animator.StringToHash("Espelho");
        static readonly int Surgir_ = Animator.StringToHash("Surgir");
        [Header("Capturas (mocap)")]
        [Tooltip("Velocidade da captura de andar do zumbi (m/s)")]
        public float velocidadeCaptura = 1.03f;
        [Tooltip("Com as capturas o zumbi anda pelo menos nesta velocidade (m/s): mais devagar a animacao fica em camera lenta")]
        public float velocidadeMinimaCaptura = 0.6f;
        [Tooltip("Duracao de surgir do chao (s)")]
        public float tempoSurgir = 2.65f;
        bool temMocap, temSurgir, temAtaques;
        float impactoAtual = -1f;
        static readonly int TipoAtaque_ = Animator.StringToHash("TipoAtaque");
        [Tooltip("Momento do golpe nas capturas (s): arranhar / morder")]
        public Vector2 impactoCapturas = new Vector2(0.95f, 0.75f);
        float passoZumbi = 1f, movAnim;
        static readonly int EstadoAndar = Animator.StringToHash("Andar");

        Animator animator;
        CharacterController controlador;
        Transform alvoLido;
        Combatente alvoCombatente;
        CombatePersonagem alvoCombate;
        SkinnedMeshRenderer[] renderers;
        MaterialPropertyBlock mpb;
        Color corBase = new Color(0.36f, 0.55f, 0.30f);
        int vida;
        bool morto;
        float tempoMorto;
        float tempoAtaque = -1f;
        float esperaAtaque;
        bool noAlcance;
        bool dropou;
        float surgindo = -1f;
        Vector3 surgirFim;
        float piscar;
        float quedaVertical;
        Vector3 posicaoInicial;
        Quaternion rotacaoInicial;

        // IA
        EstadoIA estado = EstadoIA.Vagando;
        float fatorVel = 1f;
        Vector3 casa;
        Vector3? pontoVagar;
        float pausa;
        Vector3 ultimaPosicao;
        float tempoSemPerceber;
        float tempoProcurando;
        float proximaPercepcao;
        bool percebendo;
        float atordoado;
        Vector3 empurrao;
        float tempoEmpurrao;
        float tempoPreso;
        Vector3 posicaoChecagem;
        float desvioLateral;
        float ladoDesvio = 1f;
        float ladoContorno = 1f;
        float tempoContornando;
        float giroProcura;
        float desempate;
        float tempoLento;
        float tempoCaido = -1f;
        bool levantando;            // numero sorteado: decide quem vai para cada lado quando dois zumbis estao no mesmo angulo

        public int Vida => vida;
        public bool Morto => morto;
        public bool Vivo => !morto;
        public bool Atacando => tempoAtaque >= 0f;
        /// <summary>Caido no chao por um tiro na perna (levanta sozinho).</summary>
        public bool Caido => tempoCaido >= 0f;
        public bool Lento => tempoLento > 0f;
        /// <summary>True enquanto o jogador esta no alcance de ataque (o zumbi fica parado).</summary>
        public bool NoAlcance => noAlcance;
        public EstadoIA Estado => estado;
        /// <summary>Velocidade deste zumbi (ja com a variacao individual).</summary>
        public float VelocidadeEste => velocidade * fatorVel;

        RagdollHumano ragdoll;
        void Awake()
        {
            PesNoChao.Garantir(this);                 // pes seguem o terreno
            if (!TryGetComponent(out ragdoll)) ragdoll = gameObject.AddComponent<RagdollHumano>();
            animator = GetComponent<Animator>();
            controlador = GetComponent<CharacterController>();
            foreach (var p in animator.parameters)
            {
                if (p.nameHash == Mov_) temMocap = true;
                if (p.nameHash == Surgir_) temSurgir = true;
                if (p.nameHash == TipoAtaque_) temAtaques = true;
            }
            if (temMocap)
            {
                // cada zumbi diferente: espelhado ou nao, outro ponto do ciclo, passo maior/menor e postura propria
                velocidade = Mathf.Max(velocidade, velocidadeMinimaCaptura);
                passoZumbi = Random.Range(0.85f, 1.12f);
                animator.SetBool(Espelho_, Random.value < 0.5f);
                animator.SetFloat(Fase_, Random.value);
                var v = GetComponent<ZumbiVariacao>() ?? gameObject.AddComponent<ZumbiVariacao>();
                v.Sortear();
            }
            renderers = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            mpb = new MaterialPropertyBlock();
            foreach (var r in renderers)
            {
                var m = r.sharedMaterial;
                if (m && m.name.Contains("Zumbi") && m.HasProperty("_BaseColor")) { corBase = m.GetColor("_BaseColor"); break; }
            }
            vida = vidaMaxima;
            posicaoInicial = transform.position;
            rotacaoInicial = transform.rotation;
            casa = transform.position;
            // cada zumbi um pouco diferente
            fatorVel = 1f + Random.Range(-variacaoVelocidade, variacaoVelocidade);
            intervaloAtaque *= Random.Range(0.8f, 1.3f);
            distanciaVisao *= Random.Range(0.85f, 1.15f);
            pausa = Random.Range(0f, pausaVagar.y);
            proximaPercepcao = Random.Range(0f, 0.2f);
            desempate = Random.value;
        }

        void OnEnable() { if (!Todos.Contains(this)) Todos.Add(this); }
        void OnDisable() => Todos.Remove(this);

        void Start()
        {
            if (nascerAoSurgir && !morto) ComecarASurgir();
            if (!alvo)
            {
                var jogador = FindAnyObjectByType<ControleJogador>();
                if (jogador) alvo = jogador.transform;
            }
        }

        void Update() => Tick(Time.deltaTime);

        // ------------------------------------------------------------------ atualizacao

        /// <summary>Atualizacao por quadro (publica para testes).</summary>
        public void Tick(float dt)
        {
            Piscar(dt);
            if (morto)
            {
                tempoMorto += dt;
                if (!dropou && tempoMorto >= atrasoDrop) Soltar();
                if (voltarDepoisDe > 0f)
                {
                    if (tempoMorto >= voltarDepoisDe) Reviver();
                }
                else if (inicioSumir >= 0f || Corpos.DeveSumir(this, tempoMorto, sumirDepoisDe))
                {
                    // o corpo fica bastante tempo (Corpos); depois afunda no chao e some
                    if (inicioSumir < 0f) inicioSumir = tempoMorto;
                    ragdoll.Congelar();
                    transform.position += Vector3.down * (0.35f * dt);
                    if (tempoMorto >= inicioSumir + 2.5f) { Corpos.Remover(this); Destroy(gameObject); }
                }
                return;
            }
            if (surgindo >= 0f)
            {
                // saindo do chao: sobe enquanto a animacao de nascimento levanta o corpo
                surgindo += dt;
                if (temSurgir)
                {
                    // a captura ja sai de baixo da terra: o zumbi fica no lugar ate terminar
                    if (surgindo >= tempoSurgir) { surgindo = -1f; controlador.enabled = true; }
                    return;
                }
                float u = Mathf.Clamp01(surgindo / 0.7f);
                transform.position = surgirFim + Vector3.down * (0.6f * (1f - u * u * (3f - 2f * u)));
                if (u >= 1f) { surgindo = -1f; controlador.enabled = true; }
                return;
            }
            if (alvo != alvoLido) DefinirAlvo(alvo);

            // golpe em andamento: aplica o dano no momento em que os bracos descem
            if (tempoAtaque >= 0f)
            {
                tempoAtaque += dt;
                if (tempoAtaque < 0.4f && alvo) Virar(DirecaoPara(alvo.position), giro * 0.5f, dt);   // ainda ajusta a mira
                if (tempoAtaque >= (impactoAtual > 0f ? impactoAtual : momentoImpacto))
                {
                    tempoAtaque = -1f;
                    esperaAtaque = intervaloAtaque;
                    AplicarGolpe();
                }
            }
            esperaAtaque -= dt;

            proximaPercepcao -= dt;
            if (proximaPercepcao <= 0f)
            {
                proximaPercepcao = 0.2f;
                Perceber(0.2f);
            }

            float vel = 0f;
            Vector3 desejo = Vector3.zero;
            if (atordoado > 0f)
            {
                atordoado -= dt;
                if (atordoado <= 0f && estado == EstadoIA.Atordoado) estado = EstadoIA.Perseguindo;
            }
            else
            {
                var st = animator.GetCurrentAnimatorStateInfo(0);
                bool ocupado = Atacando || st.shortNameHash == EstadoAtaque || st.shortNameHash == EstadoNascimento
                               || st.shortNameHash == EstadoSurgir
                               || animator.IsInTransition(0);
                if (!ocupado) Decidir(dt, ref vel, ref desejo);
            }

            // empurrao do golpe forte
            Vector3 extra = Vector3.zero;
            if (tempoEmpurrao > 0f)
            {
                tempoEmpurrao -= dt;
                extra = empurrao * dt;
            }

            if (tempoLento > 0f) { tempoLento -= dt; vel *= fatorLento; }
            if (tempoCaido >= 0f)
            {
                // caido: fica no chao, depois levanta (animacao de nascimento)
                tempoCaido += dt;
                vel = 0f;
                if (!levantando && tempoCaido >= tempoNoChao) { levantando = true; animator.SetTrigger(Nascer_); }
                if (tempoCaido >= tempoNoChao + 1.4f) { tempoCaido = -1f; levantando = false; }
            }
            if (temMocap)
            {
                // capturas: blend parado/andando e o ritmo acompanha a velocidade (cada zumbi com o passo dele)
                movAnim = Mathf.MoveTowards(movAnim, vel > 0.03f ? 1f : 0f, dt * 4f);
                animator.SetFloat(Mov_, movAnim);
                animator.SetFloat(RitmoZumbi_, vel > 0.03f ? Mathf.Clamp(vel / (velocidadeCaptura * passoZumbi), 0.3f, 2f) : passoZumbi);
            }
            else animator.SetFloat(VelAnim, vel / velocidade);          // a animacao acompanha a velocidade
            quedaVertical = controlador.isGrounded ? -1f : quedaVertical - 9.81f * dt;
            if (controlador.enabled)
                controlador.Move(transform.forward * (vel * dt) + extra + Vector3.up * (quedaVertical * dt));
            ChecarPreso(vel, dt);
        }

        // ------------------------------------------------------------------ percepcao

        /// <summary>Troca o alvo (jogador ou bandido).</summary>
        public void DefinirAlvo(Transform t)
        {
            alvo = t;
            alvoLido = t;
            alvoCombatente = t ? t.GetComponent<Combatente>() : null;
            alvoCombate = t ? t.GetComponent<CombatePersonagem>() : null;
        }

        [Min(0)] public float alcanceCheiroSangue = 9f;
        float ultimaMarcaFarejada = -1f;
        float proximoFarejo;

        void Perceber(float passo)
        {
            // procura o inimigo percebido mais perto (prefere continuar no alvo atual)
            Combatente melhor = null;
            float melhorD = float.MaxValue;
            float alcance = Mathf.Max(distanciaVisao, ouvirCorrida, ouvirAtaque, percebePerto, alcanceCheiroSangue) + 0.5f;
            foreach (var c in Combatente.Todos)
            {
                if (!c || !Combatente.Hostis(Faccao.Zumbi, c.faccao) || !c.Vivo) continue;
                var delta = c.transform.position - transform.position;
                delta.y = 0f;
                float d = delta.magnitude;
                if (d > alcance) continue;
                float visibilidade = c.Visibilidade;
                bool ve = d <= distanciaVisao * visibilidade && Vector3.Angle(transform.forward, delta) <= anguloVisao * 0.5f && LinhaLivre(c.transform);
                bool ouve = (c.Correndo && d <= ouvirCorrida) || (c.Atacando && d <= ouvirAtaque);
                if (!(ve || ouve || d <= percebePerto * visibilidade || (d < alcanceCheiroSangue && Respingos.EstaSujo(c)))) continue;
                if (c.transform == alvo) d *= 0.7f;
                if (d < melhorD) { melhorD = d; melhor = c; }
            }
            percebendo = melhor;
            if (melhor)
            {
                if (melhor.transform != alvo) DefinirAlvo(melhor.transform);
                Alertar(alvo.position, true);
                tempoSemPerceber = 0f;
                return;
            }
            if (estado == EstadoIA.Vagando && Time.time >= proximoFarejo && alcanceCheiroSangue > 0)
            {
                proximoFarejo = Time.time + 1;
                if (Respingos.Farejar(transform.position,alcanceCheiroSangue,ref ultimaMarcaFarejada,out var pista))
                    Investigar(pista);
            }
            if (!alvo || AlvoMorto())
            {
                if (estado == EstadoIA.Perseguindo) VoltarAVagar();
                return;
            }
            var dAlvo = alvo.position - transform.position;
            dAlvo.y = 0f;
            float d0 = dAlvo.magnitude;
            if (estado == EstadoIA.Perseguindo)
            {
                tempoSemPerceber += passo;
                if (d0 > perderInteresse) VoltarAVagar();
                else if (tempoSemPerceber >= tempoMemoria) { estado = EstadoIA.Investigando; tempoProcurando = 0f; }
            }
        }

        /// <summary>Faz o zumbi perseguir (ou ir ate) a posicao. Pode chamar os zumbis em volta.</summary>
        public void Alertar(Vector3 posicao, bool chamarOutros)
        {
            if (morto) return;
            bool novo = estado != EstadoIA.Perseguindo && estado != EstadoIA.Atordoado;
            ultimaPosicao = posicao;
            if (estado != EstadoIA.Atordoado) estado = EstadoIA.Perseguindo;
            tempoSemPerceber = 0f;
            if (novo && chamarOutros)
                foreach (var z in Todos)
                {
                    if (z == this || !z || z.morto) continue;
                    if (Vector3.Distance(z.transform.position, transform.position) <= raioChamarGrupo) z.Alertar(posicao, false);
                }
        }

        /// <summary>Barulho alto (ex.: tiro): os zumbis e bandidos ate 'raio' metros vao ver o lugar.</summary>
        public static void Barulho(Vector3 ponto, float raio)
        {
            foreach (var z in Todos.ToArray())
            {
                if (!z || z.morto) continue;
                if (Vector3.Distance(z.transform.position, ponto) <= raio) z.Investigar(ponto);
            }
            InimigoBandido.Barulho(ponto, raio);
        }

        /// <summary>Vai ate o ponto ver o que foi (se ja nao estiver perseguindo alguem).</summary>
        public void Investigar(Vector3 ponto)
        {
            if (morto || estado == EstadoIA.Perseguindo || estado == EstadoIA.Atordoado) return;
            ultimaPosicao = ponto;
            estado = EstadoIA.Investigando;
            tempoProcurando = 0f;
        }

        void VoltarAVagar()
        {
            estado = EstadoIA.Vagando;
            pontoVagar = null;
            pausa = Random.Range(pausaVagar.x, pausaVagar.y);
            noAlcance = false;
        }

        bool LinhaLivre(Transform quem)
        {
            if (!usarLinhaDeVisao || !quem) return true;
            var olho = transform.position + Vector3.up * 1.45f;
            var peito = quem.position + Vector3.up * 1.1f;
            var dir = peito - olho;
            foreach (var h in Physics.RaycastAll(olho, dir.normalized, dir.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var t = h.collider.transform;
                if (t.IsChildOf(transform) || t.IsChildOf(quem)) continue;
                if (h.collider.GetComponentInParent<InimigoZumbi>()) continue;      // outros zumbis nao tapam a visao
                if (h.collider.GetComponentInParent<Combatente>()) continue;        // gente tambem nao (ve por entre)
                return false;
            }
            return true;
        }

        bool AlvoMorto() => alvoCombatente ? !alvoCombatente.Vivo : (alvoCombate && alvoCombate.EmMorteOuNascimento);

        // ------------------------------------------------------------------ decisao e movimento

        void Decidir(float dt, ref float vel, ref Vector3 desejo)
        {
            switch (estado)
            {
                case EstadoIA.Perseguindo:
                    Perseguir(dt, ref vel);
                    break;
                case EstadoIA.Investigando:
                    noAlcance = false;
                    if (Ir(ultimaPosicao, 0.6f, VelocidadeEste * 0.85f, dt, ref vel)) break;
                    // chegou: olha em volta e desiste
                    tempoProcurando += dt;
                    giroProcura += dt;
                    Virar(Quaternion.Euler(0f, Mathf.Sin(giroProcura * 1.3f) * 70f, 0f) * transform.forward, giro * 0.4f, dt);
                    vel = VelocidadeEste * 0.1f;
                    if (tempoProcurando >= tempoProcurar) VoltarAVagar();
                    break;
                default:
                    Vagar(dt, ref vel);
                    break;
            }
        }

        void Perseguir(float dt, ref float vel)
        {
            if (!alvo) { VoltarAVagar(); return; }
            var delta = alvo.position - transform.position;
            delta.y = 0f;
            float dist = delta.magnitude;
            var dir = dist > 0.01f ? delta / dist : transform.forward;
            // entra no alcance em alcanceAtaque e so sai depois de alcanceAtaque + margemAlcance
            if (noAlcance) noAlcance = dist <= alcanceAtaque + margemAlcance;
            else noAlcance = dist <= alcanceAtaque;
            if (noAlcance)
            {
                Virar(dir, giro, dt);
                if (Vector3.Angle(transform.forward, dir) < 25f && esperaAtaque <= 0f) Atacar();
                return;
            }
            // perto: cada zumbi procura um lado livre em volta do jogador (cercam em vez de amontoar)
            var destino = alvo.position;
            if (dist < distanciaCerco) destino = PontoDeCerco(dist);
            Ir(destino, 0.05f, VelocidadeEste, dt, ref vel);
        }

        /// <summary>Ponto no circulo em volta do jogador, longe (em angulo) dos outros zumbis que estao perseguindo.</summary>
        Vector3 PontoDeCerco(float dist)
        {
            var c = alvo.position;
            var meu = transform.position - c;
            meu.y = 0f;
            float angulo = Mathf.Atan2(meu.x, meu.z) * Mathf.Rad2Deg;
            float empurra = 0f;
            foreach (var z in Todos)
            {
                if (z == this || !z || z.morto || z.estado != EstadoIA.Perseguindo) continue;
                var outro = z.transform.position - c;
                outro.y = 0f;
                if (outro.magnitude > distanciaCerco + 1f) continue;
                float delta = Mathf.DeltaAngle(Mathf.Atan2(outro.x, outro.z) * Mathf.Rad2Deg, angulo);
                if (Mathf.Abs(delta) < espacoCerco)
                {
                    // muito perto em angulo: anda em volta para o lado oposto ao do outro
                    float s = Mathf.Abs(delta) < 0.5f ? (desempate > z.desempate ? 1f : -1f) : Mathf.Sign(delta);
                    empurra += s * (espacoCerco - Mathf.Abs(delta));
                }
            }
            angulo += Mathf.Clamp(empurra, -60f, 60f);
            float raio = alcanceAtaque * 0.8f;
            // ainda longe do circulo: vai chegando em espiral (nao atravessa o jogador)
            if (dist > raio + 0.6f) raio = Mathf.Lerp(raio, dist, 0.5f);
            var a = angulo * Mathf.Deg2Rad;
            return c + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * raio;
        }

        void Vagar(float dt, ref float vel)
        {
            noAlcance = false;
            if (pausa > 0f)
            {
                // pausa: arrasta o pe quase no lugar, virando devagar
                pausa -= dt;
                giroProcura += dt;
                Virar(Quaternion.Euler(0f, Mathf.Sin(giroProcura * 0.7f) * 40f, 0f) * transform.forward, giro * 0.2f, dt);
                vel = VelocidadeEste * 0.12f;
                return;
            }
            if (!pontoVagar.HasValue)
            {
                var r = Random.insideUnitCircle * raioVagar;
                pontoVagar = casa + new Vector3(r.x, 0f, r.y);
            }
            if (!Ir(pontoVagar.Value, 0.5f, VelocidadeEste * fatorVagar, dt, ref vel))
            {
                pontoVagar = null;
                pausa = Random.Range(pausaVagar.x, pausaVagar.y);
            }
        }

        /// <summary>Anda ate o ponto (com separacao e desvio). Retorna false quando ja chegou.</summary>
        bool Ir(Vector3 ponto, float chegada, float rapidez, float dt, ref float vel)
        {
            var delta = ponto - transform.position;
            delta.y = 0f;
            float d = delta.magnitude;
            if (d <= chegada) return false;
            var dir = delta / d;
            dir += Separacao() * forcaSeparacao;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = delta / d;
            dir = DirecaoLivre(dir.normalized, Mathf.Min(distanciaDesvio, d));
            if (desvioLateral > 0f)
            {
                desvioLateral -= dt;
                dir = (transform.right * ladoDesvio * 0.8f + dir * 0.2f);
            }
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = delta / d;
            dir.Normalize();
            Virar(dir, giro, dt);
            // vira primeiro, anda depois: devagar enquanto a direcao esta muito diferente
            float alinhamento = Mathf.Clamp01(Vector3.Dot(transform.forward, dir));
            vel = rapidez * Mathf.Lerp(0.25f, 1f, alinhamento);
            if (d < 0.6f) vel *= Mathf.Clamp01(d / 0.6f) * 0.6f + 0.4f;
            return true;
        }

        Vector3 Separacao()
        {
            var empurra = Vector3.zero;
            foreach (var z in Todos)
            {
                if (z == this || !z || z.morto) continue;
                var delta = transform.position - z.transform.position;
                delta.y = 0f;
                float d = delta.magnitude;
                if (d < raioSeparacao && d > 0.001f) empurra += delta / d * (1f - d / raioSeparacao);
            }
            return empurra;
        }

        /// <summary>
        /// Se o caminho a frente esta bloqueado por um obstaculo, testa direcoes cada vez mais para o lado
        /// (primeiro para o lado que ja estava contornando) e devolve a primeira livre.
        /// </summary>
        Vector3 DirecaoLivre(Vector3 dir, float alcance)
        {
            if (Livre(dir, alcance)) { tempoContornando = Mathf.Max(0f, tempoContornando - Time.deltaTime); return dir; }
            tempoContornando = 1.5f;
            for (int passo = 1; passo <= 6; passo++)
            {
                float ang = passo * 25f;
                foreach (var lado in new[] { ladoContorno, -ladoContorno })
                {
                    var d = Quaternion.Euler(0f, ang * lado, 0f) * dir;
                    if (Livre(d, alcance)) { ladoContorno = lado; return d; }
                }
            }
            return Quaternion.Euler(0f, 90f * ladoContorno, 0f) * dir;       // tudo bloqueado: anda de lado
        }

        bool Livre(Vector3 dir, float alcance)
        {
            var origem = transform.position + Vector3.up * 0.6f;
            foreach (var h in Physics.SphereCastAll(origem, 0.22f, dir, alcance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var t = h.collider.transform;
                if (t.IsChildOf(transform) || (alvo && t.IsChildOf(alvo))) continue;
                if (h.collider.GetComponentInParent<InimigoZumbi>()) continue;          // outros zumbis: separacao cuida
                if (h.distance <= 0f && h.point == Vector3.zero) continue;              // ja encostado de lado (sem ponto)
                if (h.normal.y > 0.7f) continue;                                         // chao / rampa
                return false;
            }
            return true;
        }

        void ChecarPreso(float vel, float dt)
        {
            if (vel < VelocidadeEste * 0.4f || desvioLateral > 0f) { tempoPreso = 0f; posicaoChecagem = transform.position; return; }
            tempoPreso += dt;
            if (tempoPreso < 1f) return;
            var andou = Vector3.Distance(transform.position, posicaoChecagem);
            if (andou < vel * 0.25f)
            {
                // preso: da uns passos para o lado e tenta de novo
                ladoDesvio = Random.value < 0.5f ? -1f : 1f;
                desvioLateral = 0.9f;
            }
            tempoPreso = 0f;
            posicaoChecagem = transform.position;
        }

        Vector3 DirecaoPara(Vector3 p)
        {
            var d = p - transform.position;
            d.y = 0f;
            return d.sqrMagnitude > 0.0001f ? d.normalized : transform.forward;
        }

        void Virar(Vector3 dir, float velocidadeGiro, float dt)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), velocidadeGiro * dt);
        }

        // ------------------------------------------------------------------ ataque e golpes

        /// <summary>Golpe de cima para baixo com os dois bracos.</summary>
        public void Atacar()
        {
            if (morto || Atacando || atordoado > 0f) return;
            if (temAtaques)
            {
                // sorteia arranhar ou morder (cada um com o momento do golpe dele)
                bool morde = Random.value < 0.5f;
                animator.SetFloat(TipoAtaque_, morde ? 1f : 0f);
                impactoAtual = morde ? impactoCapturas.y : impactoCapturas.x;
            }
            animator.SetTrigger(Atacar_);
            tempoAtaque = 0f;
        }

        void AplicarGolpe()
        {
            if (!alvo) return;
            var delta = alvo.position - transform.position;
            delta.y = 0f;
            if (delta.magnitude > alcanceAtaque + 0.35f) return;                         // o jogador saiu do alcance
            if (Vector3.Dot(delta.normalized, transform.forward) < 0.3f) return;           // so na frente
            if (alvoCombate) alvoCombate.LevarDano(true);
            var recebe = alvo.GetComponent<IRecebeGolpe>();
            if (recebe != null && dano > 0)
            {
                var mao = animator.GetBoneTransform(HumanBodyBones.RightHand);
                var col = alvo.GetComponent<Collider>();
                Respingos.Impacto(recebe, transform.position, dano, mao && col ? col.ClosestPoint(mao.position) : (Vector3?)null);
            }
            recebe?.ReceberGolpe(dano, transform.position, true);
            Debug.Log($"[InimigoZumbi] acertou {alvo.name} (-{dano})");
        }

        /// <summary>Tiro: na cabeca ja vem com dano maior; nas pernas fica lento e pode cair.</summary>
        public void ReceberTiro(int dano, Vector3 origem, bool forte, ZonaTiro zona, float chanceDerrubar)
        {
            ReceberGolpe(dano, origem, forte);
            if (morto || zona != ZonaTiro.Pernas) return;
            tempoLento = tempoLentoTiro;
            if (Random.value < chanceDerrubar) Derrubar();
        }

        /// <summary>Cai no chao (tiro na perna) e levanta depois de um tempo.</summary>
        public void Derrubar()
        {
            if (morto || tempoCaido >= 0f) return;
            tempoCaido = 0f;
            levantando = false;
            tempoAtaque = -1f;
            animator.ResetTrigger(Atacar_);
            animator.SetTrigger(Morrer_);
            atordoado = tempoNoChao + 1.4f;
            estado = EstadoIA.Atordoado;
            Debug.Log($"[InimigoZumbi] {name} caiu (tiro na perna)");
        }

        public void ReceberGolpe(int danoRecebido, Vector3 origem, bool forte)
        {
            if (morto) return;
            vida = Mathf.Max(0, vida - danoRecebido);
            piscar = 1f;
            // reacao ao dano: feita por codigo no osso atingido (ReacaoImpacto), sem animacao pronta
            Debug.Log($"[InimigoZumbi] golpe {(forte ? "forte" : "fraco")} -{danoRecebido} | vida {vida}/{vidaMaxima}");
            if (vida <= 0) { Morrer(transform.position - origem, danoRecebido); return; }
            // apanhou: persegue quem bateu (jogador ou bandido) e chama os outros
            var atacante = Combatente.InimigoMaisPerto(Faccao.Zumbi, origem, 2f);
            if (atacante && atacante.transform != alvo) DefinirAlvo(atacante.transform);
            Alertar(alvo ? alvo.position : origem, true);
            if (!forte) return;
            // golpe forte: empurra para tras e atordoa
            var para = transform.position - origem;
            para.y = 0f;
            empurrao = (para.sqrMagnitude > 0.0001f ? para.normalized : -transform.forward) * (empurraoForte / 0.25f);
            tempoEmpurrao = 0.25f;
            atordoado = atordoarForte;
            estado = EstadoIA.Atordoado;
            // ainda armando o golpe: cancela
            if (cancelarAtaque && Atacando && tempoAtaque < momentoImpacto - 0.08f)
            {
                tempoAtaque = -1f;
                esperaAtaque = intervaloAtaque;
                animator.ResetTrigger(Atacar_);
                animator.CrossFadeInFixedTime(EstadoAndar, 0.15f, 0);
            }
        }

        /// <summary>Cai de cara no chao.</summary>
        public void Morrer() => Morrer(Vector3.zero, 0);

        float inicioSumir = -1f;

        void Morrer(Vector3 impacto, int danoFatal)
        {
            if (morto) return;
            inicioSumir = -1f;
            Corpos.Registrar(this);
            var velocidadeImpacto = controlador.velocity;
            morto = true;
            tempoMorto = 0f;
            tempoAtaque = -1f;
            tempoEmpurrao = 0f;
            animator.ResetTrigger(Atacar_);
            animator.SetFloat(VelAnim, 1f);
            animator.SetTrigger(Morrer_);
            controlador.enabled = false;           // o jogador pode passar por cima do corpo
            ragdoll.Ativar(velocidadeImpacto, impacto, danoFatal);
            Todos.Remove(this);
        }

        void ComecarASurgir()
        {
            surgirFim = transform.position;
            surgindo = 0f;
            controlador.enabled = false;
            esperaAtaque = intervaloAtaque;
            if (temSurgir) { animator.SetTrigger(Surgir_); return; }
            transform.position = surgirFim + Vector3.down * 0.6f;
            animator.SetTrigger(Nascer_);
        }

        /// <summary>Solta as moedas ao lado do corpo caido.</summary>
        void Soltar()
        {
            dropou = true;
            if (dropMoedas && Random.value <= chanceDrop)
            {
                var go = Instantiate(dropMoedas, NoChao(ragdoll.Centro + transform.forward * 0.5f + transform.right * 0.45f),
                                     Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                var item = go.GetComponent<ItemChao>();
                if (item) item.quantidade = Random.Range(moedasMin, moedasMax + 1);
            }
            // itens extras: cada um sorteia a sua chance e cai num lado diferente do corpo
            int n = 0;
            foreach (var d in dropsExtras)
            {
                if (d == null || !d.prefab || Random.value > d.chance) continue;
                float ang = 40f + 70f * n++;
                var dir = Quaternion.Euler(0f, ang, 0f) * transform.right;
                Instantiate(d.prefab, NoChao(ragdoll.Centro + dir * 0.6f + transform.forward * 0.2f),
                            Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            }
        }

        Vector3 NoChao(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(transform))
                p.y = hit.point.y;
            return p;
        }

        /// <summary>Volta no ponto inicial, levantando do chao (ajoelhado -> em pe).</summary>
        public void Reviver()
        {
            Corpos.Remover(this);
            surgindo = tempoCaido = -1f;
            ragdoll.Restaurar();
            morto = false;
            dropou = false;
            vida = vidaMaxima;
            esperaAtaque = intervaloAtaque;
            transform.SetPositionAndRotation(posicaoInicial, rotacaoInicial);
            controlador.enabled = true;
            if (!Todos.Contains(this)) Todos.Add(this);
            VoltarAVagar();
            animator.ResetTrigger(Morrer_);
            animator.SetTrigger(Nascer_);
        }

        void Piscar(float dt)
        {
            piscar = Mathf.MoveTowards(piscar, 0f, dt * 4f);
            var cor = Color.Lerp(corBase, corGolpe, piscar);
            foreach (var r in renderers)
            {
                if (!r || !r.sharedMaterial || !r.sharedMaterial.name.Contains("Zumbi")) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", cor);
                mpb.SetColor("_Color", cor);
                r.SetPropertyBlock(mpb);
            }
        }

        void OnDrawGizmosSelected()
        {
            // cone de visao, audicao e area de vagar
            var p = transform.position + Vector3.up * 0.1f;
            Gizmos.color = estado == EstadoIA.Perseguindo ? Color.red : estado == EstadoIA.Investigando ? new Color(1f, 0.6f, 0f) : Color.yellow;
            var e = Quaternion.Euler(0f, -anguloVisao * 0.5f, 0f) * transform.forward;
            var d = Quaternion.Euler(0f, anguloVisao * 0.5f, 0f) * transform.forward;
            Gizmos.DrawLine(p, p + e * distanciaVisao);
            Gizmos.DrawLine(p, p + d * distanciaVisao);
            Gizmos.color = new Color(0.3f, 0.7f, 1f, 0.6f);
            Gizmos.DrawWireSphere(p, ouvirCorrida);
            Gizmos.color = new Color(0.4f, 0.9f, 0.3f, 0.5f);
            Gizmos.DrawWireSphere(Application.isPlaying ? casa : transform.position, raioVagar);
        }
    }
}
