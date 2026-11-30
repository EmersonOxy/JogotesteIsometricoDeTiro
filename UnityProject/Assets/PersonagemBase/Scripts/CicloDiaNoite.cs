using UnityEngine;

namespace PersonagemBase
{
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    public sealed class CicloDiaNoite : MonoBehaviour
    {
        enum Periodo { Dia, PorDoSol, Noite }

        [System.Serializable]
        struct Ritmo
        {
            [Min(1), Tooltip("Duração em segundos de jogo quando a velocidade vale 1.")]
            public float duracao;
            [Range(0, 10), Tooltip("2 dobra a velocidade. 0 pausa este período.")]
            public float velocidade;

            public Ritmo(float segundos)
            {
                duracao = segundos;
                velocidade = 1;
            }
        }

        [SerializeField] Periodo periodoInicial = Periodo.Dia;
        [SerializeField] Ritmo dia = new Ritmo(240);
        [InspectorName("Pôr do sol"), SerializeField] Ritmo porDoSol = new Ritmo(45);
        [SerializeField] Ritmo noite = new Ritmo(120);
        [Range(0, 1), SerializeField, Tooltip("Fração da luminosidade diurna durante a noite.")]
        float luminosidadeDaNoite = 0.18f;

        [Header("Cores dos períodos")]
        [SerializeField] Color corDoDia = new Color(1f, .957f, .839f);
        [InspectorName("Cor do pôr do sol"), SerializeField] Color corDoPorDoSol = new Color(1f, .32f, .07f);
        [SerializeField] Color corDaNoite = new Color(.65f, .77f, 1f);

        internal static Color LuzDaNevoa { get; private set; } = Color.white;
        Light sol;
        Color corOriginal;
        Quaternion rotacaoOriginal;
        float intensidadeOriginal, ambienteOriginal, reflexoOriginal, exposicaoOriginal;
        Material ceuOriginal, ceu;
        Periodo periodo;
        float progresso;

        void OnEnable()
        {
            sol = GetComponent<Light>();
            intensidadeOriginal = sol.intensity;
            corOriginal = sol.color;
            rotacaoOriginal = transform.localRotation;
            ambienteOriginal = RenderSettings.ambientIntensity;
            reflexoOriginal = RenderSettings.reflectionIntensity;
            ceuOriginal = RenderSettings.skybox;
            if (ceuOriginal && ceuOriginal.HasProperty("_Exposure"))
            {
                ceu = new Material(ceuOriginal);
                exposicaoOriginal = ceu.GetFloat("_Exposure");
                RenderSettings.skybox = ceu;
            }
            periodo = periodoInicial;
            progresso = 0;
            Iluminar();
        }

        void Update()
        {
            float restante = Time.deltaTime;
            while (restante > 0)
            {
                Ritmo ritmo = periodo == Periodo.Dia ? dia : periodo == Periodo.Noite ? noite : porDoSol;
                if (ritmo.velocidade <= 0) break;
                float segundos = Mathf.Max(1, ritmo.duracao) / ritmo.velocidade;
                float ateFim = (1 - progresso) * segundos;
                if (restante < ateFim)
                {
                    progresso += restante / segundos;
                    break;
                }
                restante -= ateFim;
                progresso = 0;
                periodo = (Periodo)(((int)periodo + 1) % 3);
            }
            Iluminar();
        }

        void Iluminar()
        {
            // O amanhecer ocupa os últimos 15% da noite e termina na luz original da cena.
            float transicao = periodo == Periodo.PorDoSol ? progresso :
                periodo == Periodo.Noite ? 1 - Mathf.InverseLerp(0.85f, 1, progresso) : 0;
            float sombra = Mathf.SmoothStep(0, 1, transicao);
            float calor;
            if (periodo == Periodo.Dia)
                calor = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.95f, 1f, progresso));
            else if (periodo == Periodo.PorDoSol)
                calor = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.65f, 1f, progresso));
            else
                calor = 4 * sombra * (1 - sombra);
            float brilho = Mathf.Lerp(1, luminosidadeDaNoite, sombra);
            sol.color = Color.Lerp(Color.Lerp(corDoDia, corDaNoite, sombra), corDoPorDoSol, calor);
            sol.intensity = intensidadeOriginal * brilho;
            transform.localRotation = rotacaoOriginal * Quaternion.Euler(-30 * calor, 0, 0);
            RenderSettings.ambientIntensity = ambienteOriginal * brilho;
            RenderSettings.reflectionIntensity = reflexoOriginal * brilho;
            if (ceu) ceu.SetFloat("_Exposure", exposicaoOriginal * brilho);
            LuzDaNevoa = Color.Lerp(Color.Lerp(Color.white, corDaNoite, sombra), corDoPorDoSol, calor) * brilho;
        }

        void OnDisable()
        {
            sol.color = corOriginal;
            sol.intensity = intensidadeOriginal;
            transform.localRotation = rotacaoOriginal;
            RenderSettings.ambientIntensity = ambienteOriginal;
            RenderSettings.reflectionIntensity = reflexoOriginal;
            if (ceu)
            {
                RenderSettings.skybox = ceuOriginal;
                Destroy(ceu);
            }
            LuzDaNevoa = Color.white;
        }
    }
}
