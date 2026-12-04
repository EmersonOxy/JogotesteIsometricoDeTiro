using UnityEngine;
using System.Collections.Generic;

namespace PersonagemBase
{
    public sealed class Respingos : MonoBehaviour
    {
        static Respingos sistema;
        const int Limite=256;
        readonly Transform[] gotas=new Transform[Limite];
        readonly Vector3[] velocidades=new Vector3[Limite];
        readonly Transform[] donos=new Transform[Limite];
        readonly float[] fim=new float[Limite];
        readonly bool[] voando=new bool[Limite];
        int proxima;
        Material sangue;
        Mesh malha;
        public static void Impacto(IRecebeGolpe alvo,Vector3 origem,int dano,Vector3? contato=null)
        {
            if (Application.isPlaying) ReacaoImpacto.Registrar(alvo, origem, dano, contato);
            if(dano <= 0 || !Application.isPlaying || !(alvo is VidaJogador || alvo is InimigoZumbi || alvo is InimigoBandido)) return;
            var corpo=(Component)alvo;
            var vida=corpo as VidaJogador;
            if(!alvo.Vivo || (vida && vida.GetComponent<CombatePersonagem>().EmMorteOuNascimento)) return;
            var t=corpo.transform;
            var frente=Vector3.ProjectOnPlane(origem-t.position,Vector3.up).normalized;
            var peito=corpo.GetComponent<Animator>()?.GetBoneTransform(HumanBodyBones.Chest);
            var ponto=contato ?? ((peito ? peito.position : t.position+Vector3.up*1.17f)+frente*.105f);
            float intensidade = dano / (dano + 30f);
            int quantidade = Mathf.RoundToInt(Mathf.Lerp(9, 65, intensidade));
            float escala = Mathf.Lerp(1f, 2.3f, intensidade);
            Marcar(t, ponto, Mathf.Lerp(.13f, .34f, intensidade)).Sangrar(ponto,intensidade);
            if(!sistema) sistema=new GameObject("Respingos de sangue").AddComponent<Respingos>();
            for (int i = 0; i < quantidade; i++)
            {
                bool escorre = i % 4 == 0;
                Vector3 v = escorre ? Random.insideUnitSphere * .32f :
                    (i % 3 == 0 ? frente : -frente) * Random.Range(.25f, 2.3f) +
                    Random.insideUnitSphere * 1.35f + Vector3.up * Random.Range(.2f, 1.5f);
                sistema.Emitir(t, ponto, v, escala * (escorre ? 1.7f : Random.Range(.35f, 1.1f)));
            }
        }
        const int LimiteMarcas = 320;
        readonly MarcaSangue[] marcas = new MarcaSangue[LimiteMarcas];
        int proximaMarca;
        float proximoPasso;

        const int PassosComSangue = 40;

        sealed class Pisada
        {
            internal Vector3 ultima;
            internal int tinta;
            internal bool direita;
        }
        readonly Dictionary<Combatente, Pisada> passos = new();
        readonly List<Combatente> inativos = new();

        static SangueCorpo Marcar(Transform t,Vector3 p,float r)
        {
            var m=t.GetComponent<SangueCorpo>() ?? t.gameObject.AddComponent<SangueCorpo>();
            m.Marcar(p,r);
            return m;
        }
        void Awake()
        {
            sangue = new Material(Resources.Load<Shader>("SangueLiquido"));
            malha = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        }
        void Emitir(Transform dono,Vector3 p,Vector3 v,float escala)
        {
            int i=proxima;proxima=(i+1)%Limite;
            if(!gotas[i]){
                var go=new GameObject("Gota");gotas[i]=go.transform;
                go.AddComponent<MeshFilter>().sharedMesh=malha;
                var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=sangue;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var t=gotas[i]; t.SetParent(transform,false);t.position=p;t.localScale=new Vector3(.022f,.068f,.022f)*Random.Range(.7f,1.35f)*escala;
            t.gameObject.SetActive(true);velocidades[i]=v;donos[i]=dono;fim[i]=Time.time+2;voando[i]=true;
        }
        readonly RaycastHit[] hits=new RaycastHit[16];
        void Update()
        {
            var cameraAtual = Camera.main;
            for(int i=0;i<Limite;i++){
                var t=gotas[i];if(!t || !t.gameObject.activeSelf) continue;
                if(Time.time>=fim[i]) {t.gameObject.SetActive(false);continue;}
                if(!voando[i]) continue;
                velocidades[i]+=Physics.gravity*Time.deltaTime;
                var cam = cameraAtual;
                if (cam)
                {
                    var normal = cam.transform.forward;
                    var eixo = Vector3.ProjectOnPlane(velocidades[i], normal);
                    if (eixo.sqrMagnitude > .001f) t.rotation = Quaternion.LookRotation(normal, eixo);
                }
                var passo=velocidades[i]*Time.deltaTime;
                int n=Physics.RaycastNonAlloc(t.position,passo.normalized,hits,passo.magnitude,~0,QueryTriggerInteraction.Ignore);
                int melhor=-1;
                for(int j=0;j<n;j++) if(!(donos[i] && hits[j].transform.IsChildOf(donos[i])) &&
                    (melhor<0 || hits[j].distance<hits[melhor].distance)) melhor=j;
                if(melhor<0){t.position+=passo;continue;}
                var h=hits[melhor];var humano=h.collider.GetComponentInParent<Combatente>();
                voando[i]=false;
                if(humano){Marcar(humano.transform,h.point,t.localScale.x * 2.6f);t.gameObject.SetActive(false);continue;}
                float tamanho = t.localScale.x * Random.Range(3.8f, 7f);
                Depositar(h, tamanho);
                t.gameObject.SetActive(false);
            }
            foreach (var marca in marcas)
            {
                if (!marca || !marca.gameObject.activeSelf) continue;
                if (Time.time >= marca.validade) marca.gameObject.SetActive(false);
                else marca.Crescer(Time.deltaTime);
            }
            if (Time.time >= proximoPasso)
            {
                proximoPasso = Time.time + .09f;
                AtualizarPegadas();
            }
        }

        public static bool EstaSujo(Combatente c)
        {
            return c && ((c.TryGetComponent<SangueCorpo>(out var pele) && pele.Sujo) ||
                (sistema && sistema.passos.TryGetValue(c,out var passo) && passo.tinta > 0));
        }

        public static void Lavar(Combatente c)
        {
            if (!c) return;
            if (c.TryGetComponent<SangueCorpo>(out var pele)) pele.Zerar();
            if (sistema) sistema.passos.Remove(c);
        }

        public static void Pingar(Transform dono, Vector3 origem, float tamanho)
        {
            if (!sistema) return;
            var hits = sistema.hits;
            int n = Physics.RaycastNonAlloc(origem + Vector3.up*.04f,Vector3.down,hits,4,~0,QueryTriggerInteraction.Ignore);
            int piso=-1;
            for (int i=0;i<n;i++)
                if (!hits[i].collider.transform.IsChildOf(dono) && !hits[i].collider.GetComponentInParent<Combatente>() &&
                    (piso<0 || hits[i].distance<hits[piso].distance)) piso=i;
            if (piso>=0) sistema.Depositar(hits[piso],tamanho);
        }

        public static bool Farejar(Vector3 origem,float raio,ref float ultimaMarca,out Vector3 ponto)
        {
            ponto=origem;
            if (!sistema) return false;
            float recente=ultimaMarca;
            foreach(var m in sistema.marcas)
            {
                if (!m || !m.gameObject.activeInHierarchy || m.depositada <= recente ||
                    (m.transform.position-origem).sqrMagnitude > raio*raio) continue;
                ponto=m.transform.position;
                recente=m.depositada;
            }
            if (recente <= ultimaMarca) return false;
            ultimaMarca=recente;
            return true;
        }

        void Depositar(RaycastHit h, float tamanho)
        {
            if (h.normal.y > .65f)
            {
                foreach (var m in marcas)
                {
                    if (!m || !m.gameObject.activeInHierarchy || !m.molhada || m.superficie != h.collider) continue;
                    float alcance = (m.diametro + tamanho) * .33f;
                    if ((m.transform.position - h.point).sqrMagnitude > alcance * alcance) continue;
                    m.Somar(tamanho);
                    return;
                }
            }
            NovaMarca().Depositar(h, tamanho, false, Vector3.forward, .94f);
        }

        MarcaSangue NovaMarca()
        {
            int i = proximaMarca;
            proximaMarca = (i + 1) % marcas.Length;
            if (!marcas[i])
            {
                marcas[i] = new GameObject("Marca de sangue").AddComponent<MarcaSangue>();
                marcas[i].Preparar(malha, sangue);
            }
            return marcas[i];
        }

        void AtualizarPegadas()
        {
            inativos.Clear();
            foreach (var par in passos)
                if (!par.Key || !par.Key.isActiveAndEnabled) inativos.Add(par.Key);
            foreach (var c in inativos) passos.Remove(c);
            foreach (var c in Combatente.Todos)
            {
                if (!c || !c.Vivo) continue;
                var pos = c.transform.position;
                if (!passos.TryGetValue(c, out var passo))
                {
                    passo = new Pisada { ultima = pos };
                    passos.Add(c, passo);
                }
                Vector3 avanco = Vector3.ProjectOnPlane(pos - passo.ultima, Vector3.up);
                if (avanco.sqrMagnitude < .34f * .34f) continue;
                passo.ultima = pos;
                passo.direita = !passo.direita;
                var pe = pos + c.transform.right * (passo.direita ? .105f : -.105f);
                int n = Physics.RaycastNonAlloc(pe + Vector3.up * .32f, Vector3.down, hits, .72f, ~0, QueryTriggerInteraction.Ignore);
                int piso = -1;
                for (int j = 0; j < n; j++)
                    if (!hits[j].collider.GetComponentInParent<Combatente>() && hits[j].normal.y > .55f &&
                        (piso < 0 || hits[j].distance < hits[piso].distance)) piso = j;
                if (piso < 0) continue;
                var h = hits[piso];
                foreach (var m in marcas)
                {
                    if (!m || !m.gameObject.activeInHierarchy || !m.molhada || m.superficie != h.collider) continue;
                    float raio = .07f + .34f * m.diametro;
                    if ((m.transform.position - h.point).sqrMagnitude < raio * raio) { passo.tinta = PassosComSangue; break; }
                }
                if (passo.tinta <= 0) continue;
                NovaMarca().Depositar(h, .29f, true, c.transform.forward, Mathf.Lerp(.23f, .99f, (float)passo.tinta-- / PassosComSangue));
            }
        }

        void OnDestroy()
        {
            foreach (var m in marcas) if (m) Destroy(m.gameObject);
            Destroy(sangue);
        }
    }
}
