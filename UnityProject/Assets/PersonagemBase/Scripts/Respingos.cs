using UnityEngine;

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
            Marcar(t, ponto, Mathf.Lerp(.13f, .34f, intensidade));
            if(!sistema) sistema=new GameObject("Respingos de sangue").AddComponent<Respingos>();
            for(int i=0;i<quantidade;i++)
                sistema.Emitir(t,ponto,(i%3==0?frente:-frente)*Random.Range(1f,3.3f)+Random.insideUnitSphere*1.8f+Vector3.up*1.2f, escala);
        }
        static void Marcar(Transform t,Vector3 p,float r)
        {
            var m=t.GetComponent<SangueCorpo>() ?? t.gameObject.AddComponent<SangueCorpo>();
            m.Marcar(p,r);
        }
        void Awake()
        {
            sangue=new Material(Shader.Find("Universal Render Pipeline/Lit"));
            sangue.color=new Color(.42f,.035f,.027f);
            // Lóbulo irregular, usado como gota no ar e achatado sobre a superfície.
            var vertices=new Vector3[14]; var indices=new int[72];
            vertices[12]=Vector3.up*.52f; vertices[13]=Vector3.down*.48f;
            for(int i=0;i<12;i++){
                float a=i*Mathf.PI/6f,r=.46f+.09f*Mathf.Sin(i*2.6f);
                vertices[i]=new Vector3(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);
                int j=(i+1)%12,k=i*6;
                indices[k]=12;indices[k+1]=j;indices[k+2]=i;
                indices[k+3]=13;indices[k+4]=i;indices[k+5]=j;
            }
            malha=new Mesh(); malha.vertices=vertices;malha.triangles=indices;malha.RecalculateNormals();
        }
        void Emitir(Transform dono,Vector3 p,Vector3 v,float escala)
        {
            int i=proxima;proxima=(i+1)%Limite;
            if(!gotas[i]){
                var go=new GameObject("Gota");gotas[i]=go.transform;
                go.AddComponent<MeshFilter>().sharedMesh=malha;
                var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=sangue;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var t=gotas[i]; t.SetParent(transform,false);t.position=p;t.localScale=Vector3.one*Random.Range(.028f,.05f)*escala;
            t.gameObject.SetActive(true);velocidades[i]=v;donos[i]=dono;fim[i]=Time.time+2;voando[i]=true;
        }
        readonly RaycastHit[] hits=new RaycastHit[16];
        void Update()
        {
            for(int i=0;i<Limite;i++){
                var t=gotas[i];if(!t || !t.gameObject.activeSelf) continue;
                if(Time.time>=fim[i]) {t.gameObject.SetActive(false);continue;}
                if(!voando[i]) continue;
                velocidades[i]+=Physics.gravity*Time.deltaTime;
                var passo=velocidades[i]*Time.deltaTime;
                int n=Physics.RaycastNonAlloc(t.position,passo.normalized,hits,passo.magnitude,~0,QueryTriggerInteraction.Ignore);
                int melhor=-1;
                for(int j=0;j<n;j++) if(!(donos[i] && hits[j].transform.IsChildOf(donos[i])) &&
                    (melhor<0 || hits[j].distance<hits[melhor].distance)) melhor=j;
                if(melhor<0){t.position+=passo;continue;}
                var h=hits[melhor];var humano=h.collider.GetComponentInParent<Combatente>();
                voando[i]=false;
                if(humano){Marcar(humano.transform,h.point,t.localScale.x * 2.6f);t.gameObject.SetActive(false);continue;}
                t.SetPositionAndRotation(h.point+h.normal*.002f,Quaternion.FromToRotation(Vector3.up,h.normal)*Quaternion.Euler(0,Random.Range(0,360),0));
                float r=t.localScale.x * Random.Range(2f, 3.5f);
                t.localScale=new Vector3(r,.003f,r*.75f);t.SetParent(h.transform,true);fim[i]=Time.time+35;
            }
        }
        void OnDestroy(){Destroy(sangue);Destroy(malha);}
    }
}
