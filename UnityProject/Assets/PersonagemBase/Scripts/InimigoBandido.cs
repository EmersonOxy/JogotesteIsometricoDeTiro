using System.Collections.Generic;
using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Inimigo bandido: mesmo corpo, animacoes e armas do jogador (CombatePersonagem, AtiradorPistola/AtiradorRifle,
    /// IK das maos), outra cor. Ataca o jogador e os zumbis (e os zumbis atacam ele).
    /// IA (parecida com a do zumbi):
    ///   - Vagando: anda entre pontos perto de onde nasceu, com pausas.
    ///   - Percebe inimigos pela visao (cone, sem obstaculo), pela audicao (correndo/atacando perto, tiros) ou muito perto.
    ///     Persegue o inimigo percebido mais perto e chama os bandidos em volta.
    ///   - Com pistola/rifle: chega na distancia de tiro, para, mira e atira (com algum erro); sem linha livre, se aproxima.
    ///     Se o inimigo chega perto demais, abaixa a arma e corre para longe ate uma distancia segura, e volta a atirar
    ///     (se nao conseguir se afastar em alguns segundos, luta ali mesmo e so tenta de novo depois).
    ///   - Com espada/sem arma: chega no alcance e golpeia.
    ///   - Perdeu de vista: vai ate o ultimo lugar visto, procura e volta a vagar.
    ///   - Sem vida: cai, solta moedas/itens e (se criado pelo spawner) afunda e some.
    /// As animacoes sao "no lugar": este script move o bandido (CharacterController) e informa "Velocidade" ao Animator.
    /// </summary>
    [RequireComponent(typeof(RagdollHumano))]
    [RequireComponent(typeof(Animator), typeof(CharacterController), typeof(CombatePersonagem))]
    public class InimigoBandido : MonoBehaviour, IRecebeGolpe, IRecebeTiro
    {
        public enum EstadoIA { Vagando, Perseguindo, Investigando }

        [Header("Vida")]
        public int vidaMaxima = 80;
        [Tooltip("Segundos caido antes de afundar e sumir (0 = fica no chao)")]
        public float sumirDepoisDe = 8f;

        [Header("Movimento (iguais as animacoes do jogador)")]
        public float velocidadeAndar = 1.4f;
        public float velocidadeCorrer = 2.7f;
        public float aceleracao = 3.5f;
        public float giro = 360f;
        [Tooltip("Distancia que tenta manter dos outros bandidos (m)")]
        public float raioSeparacao = 1.3f;
        public float distanciaDesvio = 1.3f;

        [Header("Vagar")]
        public float raioVagar = 10f;
        public Vector2 pausaVagar = new Vector2(2f, 5f);

        [Header("Percepcao")]
        public float distanciaVisao = 14f;
        public float anguloVisao = 130f;
        public float ouvirCorrida = 8f;
        public float ouvirAtaque = 6f;
        public float percebePerto = 2.5f;
        public float perderInteresse = 28f;
        public float tempoMemoria = 4f;
        public float tempoProcurar = 4f;
        [Tooltip("Ao ver um inimigo, chama os bandidos ate esta distancia (m)")]
        public float raioChamarGrupo = 10f;

        [Header("Tiro")]
        [Tooltip("Distancia em que para e atira com a pistola (m)")]
        public float distanciaTiroPistola = 8f;
        [Tooltip("Distancia em que para e atira com o rifle (m)")]
        public float distanciaTiroRifle = 15f;
        public Vector2 intervaloPistola = new Vector2(0.7f, 1.4f);
        public Vector2 intervaloRifle = new Vector2(1.8f, 2.8f);
        [Tooltip("Tempo mirando antes do primeiro tiro (s)")]
        public float tempoMirar = 0.45f;
        [Header("Manter distancia (pistola/rifle)")]
        [Tooltip("Mais perto que isso, o bandido de pistola recua (m)")]
        public float recuarPistola = 3.5f;
        [Tooltip("Recua ate ficar a esta distancia (m)")]
        public float seguroPistola = 6f;
        [Tooltip("Mais perto que isso, o bandido de rifle recua (m)")]
        public float recuarRifle = 6f;
        public float seguroRifle = 10f;
        [Tooltip("Tempo maximo correndo para longe; se nao conseguiu, luta ali mesmo (s)")]
        public float tempoMaxRecuo = 2.5f;
        [Tooltip("Depois de recuar (ou desistir), espera isso para recuar de novo (s)")]
        public float esperaEntreRecuos = 3f;

        [Tooltip("Erro da mira da pistola (m de desvio a cada 10 m de distancia)")]
        public float erroMira = 0.9f;
        [Tooltip("Erro da mira do rifle (m de desvio a cada 10 m) - o rifle e bem mais preciso")]
        public float erroMiraRifle = 0.55f;

        [Header("Tiro nas pernas")]
        public float fatorLento = 0.5f;
        public float tempoLentoTiro = 3f;
        [Tooltip("Segundos no chao quando cai (depois levanta)")]
        public float tempoNoChao = 1.6f;

        [Header("Drop (ao morrer)")]
        public GameObject dropMoedas;
        public int moedasMin = 5;
        public int moedasMax = 15;
        public InimigoZumbi.DropExtra[] dropsExtras = new InimigoZumbi.DropExtra[0];
        public float atrasoDrop = 1.6f;

        /// <summary>Bandidos vivos na cena.</summary>
        public static readonly List<InimigoBandido> Todos = new List<InimigoBandido>();

        static readonly int Velocidade_ = Animator.StringToHash("Velocidade");
        static readonly int VelocidadeAlvo_ = Animator.StringToHash("VelocidadeAlvo");

        Animator animator;
        CharacterController controlador;
        CombatePersonagem combate;
        ArmaDeFogo[] armas = new ArmaDeFogo[0];
        int vida;
        bool morto;
        float tempoMorto;
        bool dropou;
        float velocidadeAtual;
        float quedaVertical;

        // IA
        EstadoIA estado = EstadoIA.Vagando;
        Combatente alvo;
        Vector3 casa;
        Vector3? pontoVagar;
        Vector3 ultimaPosicao;
        float pausa;
        float tempoSemPerceber, tempoProcurando, proximaPercepcao, giroProcura;
        float tempoMirando, esperaTiro;
        bool recuando;
        float tempoRecuando, esperaRecuo;
        float ladoContorno = 1f;
        float tempoPreso;
        Vector3 posicaoChecagem;
        float desvioLateral, ladoDesvio = 1f;

        public bool Vivo => !morto;
        public bool Morto => morto;
        public int Vida => vida;
        public EstadoIA Estado => estado;
        public Combatente Alvo => alvo;
        public bool podeAgachar = true;
        public bool Agachado { get; private set; }
        int camadaAgachado, camadaBracos;
        public bool Correndo => velocidadeAtual > velocidadeAndar + 0.1f;
        public float VelocidadeAtual => velocidadeAtual;
        /// <summary>Correndo para longe do inimigo (pistola/rifle).</summary>
        public bool Recuando => recuando;
        float dtAtual;
        float tempoLento;
        float tempoCaido = -1f;
        bool levantando;
        /// <summary>Caido no chao por um tiro na perna (levanta sozinho).</summary>
        public bool Caido => tempoCaido >= 0f;

        ArmaDeFogo ArmaAtiva()
        {
            foreach (var a in armas) if (a && a.Ativa) return a;
            return null;
        }

        RagdollHumano ragdoll;
        void Awake()
        {
            PesNoChao.Garantir(this);                 // pes seguem o terreno
            if (!TryGetComponent(out ragdoll)) ragdoll = gameObject.AddComponent<RagdollHumano>();
            animator = GetComponent<Animator>();
            camadaAgachado = animator.GetLayerIndex("Agachado");
            camadaBracos = animator.GetLayerIndex("BracosAgachados");
            controlador = GetComponent<CharacterController>();
            combate = GetComponent<CombatePersonagem>();
            armas = GetComponents<ArmaDeFogo>();
            vida = vidaMaxima;
            casa = transform.position;
            pausa = Random.Range(0f, pausaVagar.y);
            proximaPercepcao = Random.Range(0f, 0.25f);
            distanciaVisao *= Random.Range(0.9f, 1.1f);
        }

        void OnEnable() { if (!Todos.Contains(this)) Todos.Add(this); }
        void OnDisable() => Todos.Remove(this);

        void Update() => Tick(Time.deltaTime);

        // ------------------------------------------------------------------ atualizacao

        public void Tick(float dt)
        {
            dtAtual = dt;
            if (morto)
            {
                tempoMorto += dt;
                if (!dropou && tempoMorto >= atrasoDrop) Soltar();
                if (inicioSumir >= 0f || Corpos.DeveSumir(this, tempoMorto, sumirDepoisDe))
                {
                    // o corpo fica bastante tempo (Corpos); depois afunda no chao e some
                    if (inicioSumir < 0f) inicioSumir = tempoMorto;
                    ragdoll.Congelar();
                    transform.position += Vector3.down * (0.35f * dt);
                    if (tempoMorto >= inicioSumir + 2.5f) { Corpos.Remover(this); Destroy(gameObject); }
                }
                return;
            }
            proximaPercepcao -= dt;
            if (proximaPercepcao <= 0f)
            {
                proximaPercepcao = 0.2f;
                Perceber(0.2f);
            }
            esperaTiro -= dt;
            esperaRecuo -= dt;

            float alvoVel = 0f;
            Vector3 direcao = Vector3.zero;
            // levou dano: fica sem andar um instante, mas ainda pode atacar e atirar (igual ao jogador)
            bool ocupado = combate.Atacando || combate.EmMorteOuNascimento || combate.Pegando;
            var arma = ArmaAtiva();
            if (!ocupado)
            {
                switch (estado)
                {
                    case EstadoIA.Perseguindo: Perseguir(arma, dt, ref alvoVel, ref direcao); break;
                    case EstadoIA.Investigando: Investigar(dt, ref alvoVel, ref direcao); break;
                    default: Vagar(dt, ref alvoVel, ref direcao); break;
                }
            }
            if (arma && (arma.Mirando || arma.Atirando)) alvoVel = 0f;
            Agachado = podeAgachar && camadaAgachado >= 0 && !ocupado && tempoCaido < 0 && !combate.ParadoPorDano &&
                (estado == EstadoIA.Investigando || (arma && arma.Mirando));
            if (Agachado) alvoVel = Mathf.Min(alvoVel, .72f);
            if (camadaAgachado >= 0)
                animator.SetLayerWeight(camadaAgachado, Mathf.MoveTowards(animator.GetLayerWeight(camadaAgachado), Agachado ? 1 : 0, dt * 6));
            if (camadaBracos >= 0)
                animator.SetLayerWeight(camadaBracos, Agachado && combate.ArmaAtual == CombatePersonagem.Arma.Nenhuma ? 1 : 0);
            if (combate.ParadoPorDano) alvoVel = 0f;
            if (tempoLento > 0f) { tempoLento -= dt; alvoVel *= fatorLento; }
            if (tempoCaido >= 0f)
            {
                tempoCaido += dt;
                alvoVel = 0f;
                if (!levantando && tempoCaido >= tempoNoChao) { levantando = true; animator.SetTrigger("Renascer"); }
                if (tempoCaido >= tempoNoChao + 2.5f) { tempoCaido = -1f; levantando = false; }
            }
            if (estado != EstadoIA.Perseguindo && arma && arma.Mirando) arma.Mirar(false);

            float taxa = alvoVel > velocidadeAtual ? aceleracao : aceleracao * 1.3f;
            velocidadeAtual = Mathf.MoveTowards(velocidadeAtual, alvoVel, taxa * dt);
            if (ocupado) velocidadeAtual = 0f;
            if (direcao.sqrMagnitude > 0.0001f && !ocupado) Virar(direcao, giro, dt);

            quedaVertical = controlador.isGrounded ? -1f : quedaVertical - 9.81f * dt;
            if (controlador.enabled)
                controlador.Move(transform.forward * (velocidadeAtual * dt) + Vector3.up * (quedaVertical * dt));
            animator.SetFloat(Velocidade_, velocidadeAtual);
            animator.SetFloat(VelocidadeAlvo_, alvoVel);
            ChecarPreso(dt);
        }

        // ------------------------------------------------------------------ percepcao

        void Perceber(float passo)
        {
            Combatente melhor = null;
            float melhorD = float.MaxValue;
            float alcance = Mathf.Max(distanciaVisao, ouvirCorrida, ouvirAtaque, percebePerto) + 0.5f;
            foreach (var c in Combatente.Todos)
            {
                if (!c || c.transform == transform || !Combatente.Hostis(Faccao.Bandido, c.faccao) || !c.Vivo) continue;
                var delta = c.transform.position - transform.position;
                delta.y = 0f;
                float d = delta.magnitude;
                if (d > alcance) continue;
                float visibilidade = c.Visibilidade;
                bool ve = d <= distanciaVisao * visibilidade && Vector3.Angle(transform.forward, delta) <= anguloVisao * 0.5f && LinhaLivre(c.transform);
                bool ouve = (c.Correndo && d <= ouvirCorrida) || (c.Atacando && d <= ouvirAtaque);
                if (!(ve || ouve || d <= percebePerto * visibilidade)) continue;
                if (c == alvo) d *= 0.7f;
                if (c.faccao == Faccao.Jogador) d *= 0.85f;           // um pouco mais interessado no jogador
                if (d < melhorD) { melhorD = d; melhor = c; }
            }
            if (melhor)
            {
                bool novo = estado != EstadoIA.Perseguindo;
                alvo = melhor;
                ultimaPosicao = melhor.transform.position;
                estado = EstadoIA.Perseguindo;
                tempoSemPerceber = 0f;
                if (novo) ChamarGrupo(melhor);
                return;
            }
            if (estado != EstadoIA.Perseguindo) return;
            if (!alvo || !alvo.Vivo) { alvo = null; VoltarAVagar(); return; }
            tempoSemPerceber += passo;
            float dAlvo = Vector3.Distance(alvo.transform.position, transform.position);
            if (dAlvo > perderInteresse) VoltarAVagar();
            else if (tempoSemPerceber >= tempoMemoria) { estado = EstadoIA.Investigando; tempoProcurando = 0f; }
        }

        void ChamarGrupo(Combatente quem)
        {
            foreach (var b in Todos)
            {
                if (b == this || !b || b.morto || b.estado == EstadoIA.Perseguindo) continue;
                if (Vector3.Distance(b.transform.position, transform.position) <= raioChamarGrupo) b.Alertar(quem);
            }
        }

        /// <summary>Passa a perseguir esse inimigo.</summary>
        public void Alertar(Combatente quem)
        {
            if (morto || !quem) return;
            alvo = quem;
            ultimaPosicao = quem.transform.position;
            estado = EstadoIA.Perseguindo;
            tempoSemPerceber = 0f;
        }

        /// <summary>Barulho alto (tiro): os bandidos ate 'raio' metros vao ver o lugar.</summary>
        public static void Barulho(Vector3 ponto, float raio)
        {
            foreach (var b in Todos.ToArray())
            {
                if (!b || b.morto || b.estado == EstadoIA.Perseguindo) continue;
                if (Vector3.Distance(b.transform.position, ponto) > raio) continue;
                b.ultimaPosicao = ponto;
                b.estado = EstadoIA.Investigando;
                b.tempoProcurando = 0f;
            }
        }

        void VoltarAVagar()
        {
            recuando = false;
            estado = EstadoIA.Vagando;
            pontoVagar = null;
            pausa = Random.Range(pausaVagar.x, pausaVagar.y);
            var arma = ArmaAtiva();
            if (arma && arma.Mirando) arma.Mirar(false);
        }

        bool LinhaLivre(Transform quem)
        {
            var olho = transform.position + Vector3.up * 1.45f;
            var peito = quem.position + Vector3.up * 1.1f;
            var dir = peito - olho;
            foreach (var h in Physics.RaycastAll(olho, dir.normalized, dir.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var t = h.collider.transform;
                if (t.IsChildOf(transform) || t.IsChildOf(quem)) continue;
                if (h.collider.GetComponentInParent<Combatente>()) continue;        // gente nao tapa a visao
                return false;
            }
            return true;
        }

        // ------------------------------------------------------------------ decisao

        void Perseguir(ArmaDeFogo arma, float dt, ref float vel, ref Vector3 dir)
        {
            if (!alvo || !alvo.Vivo) { VoltarAVagar(); return; }
            var delta = alvo.transform.position - transform.position;
            delta.y = 0f;
            float dist = delta.magnitude;
            var para = dist > 0.01f ? delta / dist : transform.forward;
            if (arma)
            {
                float alcance = arma is AtiradorRifle ? distanciaTiroRifle : distanciaTiroPistola;
                bool ehRifle = arma is AtiradorRifle;
                float perto = ehRifle ? recuarRifle : recuarPistola;
                float seguro = ehRifle ? seguroRifle : seguroPistola;
                // muito perto: corre para longe e depois volta a atirar
                if (recuando)
                {
                    tempoRecuando += dt;
                    if (dist >= seguro || tempoRecuando >= tempoMaxRecuo) { recuando = false; esperaRecuo = esperaEntreRecuos; }
                }
                else if (dist < perto && esperaRecuo <= 0f && !arma.Atirando)
                {
                    recuando = true;
                    tempoRecuando = 0f;
                }
                if (recuando)
                {
                    if (arma.Mirando) arma.Mirar(false);
                    var fuga = transform.position - para * 4f;
                    dir = Caminho(fuga, 4f);
                    vel = velocidadeCorrer;
                    return;
                }
                bool linha = LinhaLivre(alvo.transform);
                if (dist <= alcance && linha)
                {
                    // para, vira, mira e atira
                    dir = para;
                    if (!arma.Mirando) { arma.Mirar(true); tempoMirando = 0f; }
                    MiraColuna.De(this).Mirar(alvo.transform.position + Vector3.up * 1.1f);   // inclina o tronco para o alvo
                    tempoMirando += dt;
                    bool virado = Vector3.Angle(transform.forward, para) < 10f;
                    var rifle = arma as AtiradorRifle;
                    bool pronto = !arma.Recarregando && !(rifle && rifle.ManobrandoFerrolho);
                    if (virado && pronto && tempoMirando >= tempoMirar && esperaTiro <= 0f)
                    {
                        float erro = (rifle ? erroMiraRifle : erroMira) * dist / 10f * (Agachado ? .65f : 1f);
                        var ponto = alvo.transform.position + Vector3.up * 1.1f + Random.insideUnitSphere * erro;
                        if (arma.Atirar(ponto))
                        {
                            var iv = rifle ? intervaloRifle : intervaloPistola;
                            esperaTiro = Random.Range(iv.x, iv.y);
                        }
                    }
                    return;
                }
                if (arma.Mirando) arma.Mirar(false);
                dir = Caminho(alvo.transform.position, dist);
                vel = dist > alcance + 6f ? velocidadeCorrer : velocidadeAndar;
                return;
            }
            // corpo a corpo
            float alcanceGolpe = Mathf.Max(0.8f, combate.AlcanceAtual * 0.85f);
            if (dist <= alcanceGolpe)
            {
                dir = para;
                if (Vector3.Angle(transform.forward, para) < 20f) combate.Atacar();
                return;
            }
            dir = Caminho(alvo.transform.position, dist);
            vel = dist > 4f ? velocidadeCorrer : velocidadeAndar;
        }

        void Investigar(float dt, ref float vel, ref Vector3 dir)
        {
            var delta = ultimaPosicao - transform.position;
            delta.y = 0f;
            if (delta.magnitude > 0.8f)
            {
                dir = Caminho(ultimaPosicao, delta.magnitude);
                vel = velocidadeAndar;
                return;
            }
            tempoProcurando += dt;
            giroProcura += dt;
            dir = Quaternion.Euler(0f, Mathf.Sin(giroProcura * 1.2f) * 60f * dt * 4f, 0f) * transform.forward;
            if (tempoProcurando >= tempoProcurar) VoltarAVagar();
        }

        void Vagar(float dt, ref float vel, ref Vector3 dir)
        {
            if (pausa > 0f) { pausa -= dt; return; }
            if (!pontoVagar.HasValue)
            {
                var r = Random.insideUnitCircle * raioVagar;
                pontoVagar = casa + new Vector3(r.x, 0f, r.y);
            }
            var delta = pontoVagar.Value - transform.position;
            delta.y = 0f;
            if (delta.magnitude <= 0.7f)
            {
                pontoVagar = null;
                pausa = Random.Range(pausaVagar.x, pausaVagar.y);
                return;
            }
            dir = Caminho(pontoVagar.Value, delta.magnitude);
            vel = velocidadeAndar;
        }

        /// <summary>Direcao para o ponto, com separacao dos outros bandidos e desvio de obstaculos.</summary>
        Vector3 Caminho(Vector3 ponto, float dist)
        {
            var dir = ponto - transform.position;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward;
            var sep = Vector3.zero;
            foreach (var b in Todos)
            {
                if (b == this || !b || b.morto) continue;
                var d = transform.position - b.transform.position;
                d.y = 0f;
                float m = d.magnitude;
                if (m < raioSeparacao && m > 0.001f) sep += d / m * (1f - m / raioSeparacao);
            }
            dir = (dir + sep * 1.2f);
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : transform.forward;
            dir = DirecaoLivre(dir, Mathf.Min(distanciaDesvio, dist));
            if (desvioLateral > 0f)
            {
                desvioLateral -= dtAtual;
                dir = (transform.right * ladoDesvio * 0.8f + dir * 0.2f).normalized;
            }
            return dir;
        }

        Vector3 DirecaoLivre(Vector3 dir, float alcance)
        {
            if (Livre(dir, alcance)) return dir;
            for (int passo = 1; passo <= 6; passo++)
            {
                float ang = passo * 25f;
                foreach (var lado in new[] { ladoContorno, -ladoContorno })
                {
                    var d = Quaternion.Euler(0f, ang * lado, 0f) * dir;
                    if (Livre(d, alcance)) { ladoContorno = lado; return d; }
                }
            }
            return Quaternion.Euler(0f, 90f * ladoContorno, 0f) * dir;
        }

        bool Livre(Vector3 dir, float alcance)
        {
            var origem = transform.position + Vector3.up * 0.6f;
            foreach (var h in Physics.SphereCastAll(origem, 0.25f, dir, alcance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                var t = h.collider.transform;
                if (t.IsChildOf(transform) || (alvo && t.IsChildOf(alvo.transform))) continue;
                if (h.collider.GetComponentInParent<Combatente>()) continue;        // gente: separacao cuida
                if (h.distance <= 0f && h.point == Vector3.zero) continue;
                if (h.normal.y > 0.7f) continue;
                return false;
            }
            return true;
        }

        void ChecarPreso(float dt)
        {
            if (velocidadeAtual < 0.5f || desvioLateral > 0f) { tempoPreso = 0f; posicaoChecagem = transform.position; return; }
            tempoPreso += dt;
            if (tempoPreso < 1f) return;
            if (Vector3.Distance(transform.position, posicaoChecagem) < velocidadeAtual * 0.25f)
            {
                ladoDesvio = Random.value < 0.5f ? -1f : 1f;
                desvioLateral = 0.9f;
            }
            tempoPreso = 0f;
            posicaoChecagem = transform.position;
        }

        void Virar(Vector3 dir, float velGiro, float dt)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), velGiro * dt);
        }

        // ------------------------------------------------------------------ vida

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
            var arma = ArmaAtiva();
            if (arma && arma.Mirando) arma.Mirar(false);
            recuando = false;
            animator.SetTrigger("Morrer");
            Debug.Log($"[InimigoBandido] {name} caiu (tiro na perna)");
        }

        public void ReceberGolpe(int dano, Vector3 origem, bool forte)
        {
            if (morto) return;
            vida = Mathf.Max(0, vida - dano);
            Debug.Log($"[InimigoBandido] {name} -{dano} | vida {vida}/{vidaMaxima}");
            if (vida <= 0) { Morrer(transform.position - origem, dano); return; }
            combate.LevarDano(forte, false);              // reacao no osso atingido (ReacaoImpacto)
            // apanhou: persegue quem bateu e chama o grupo
            var atacante = Combatente.InimigoMaisPerto(Faccao.Bandido, origem, 2f);
            if (atacante)
            {
                bool novo = estado != EstadoIA.Perseguindo;
                Alertar(atacante);
                if (novo) ChamarGrupo(atacante);
            }
        }

        public void Morrer() => Morrer(Vector3.zero, 0);

        float inicioSumir = -1f;

        void Morrer(Vector3 impacto, int danoFatal)
        {
            if (morto) return;
            inicioSumir = -1f;
            Corpos.Registrar(this);
            Agachado = false;
            if (camadaAgachado >= 0) animator.SetLayerWeight(camadaAgachado, 0);
            if (camadaBracos >= 0) animator.SetLayerWeight(camadaBracos, 0);
            var velocidadeImpacto = controlador.velocity;
            morto = true;
            tempoMorto = 0f;
            var arma = ArmaAtiva();
            if (arma && arma.Mirando) arma.Mirar(false);
            combate.Morrer();
            combate.enabled = false;
            controlador.enabled = false;
            velocidadeAtual = 0f;
            animator.SetFloat(Velocidade_, 0f);
            animator.SetFloat(VelocidadeAlvo_, 0f);
            ragdoll.Ativar(velocidadeImpacto, impacto, danoFatal);
            Todos.Remove(this);
        }

        void Soltar()
        {
            dropou = true;
            if (dropMoedas)
            {
                var go = Instantiate(dropMoedas, NoChao(ragdoll.Centro + transform.right * 0.5f), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                var item = go.GetComponent<ItemChao>();
                if (item) item.quantidade = Random.Range(moedasMin, moedasMax + 1);
            }
            int n = 0;
            foreach (var d in dropsExtras)
            {
                if (d == null || !d.prefab || Random.value > d.chance) continue;
                var dir = Quaternion.Euler(0f, 40f + 70f * n++, 0f) * transform.right;
                Instantiate(d.prefab, NoChao(ragdoll.Centro + dir * 0.7f), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            }
        }

        Vector3 NoChao(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && !hit.collider.transform.IsChildOf(transform))
                p.y = hit.point.y;
            return p;
        }
    }
}
