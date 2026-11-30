using UnityEngine;

namespace PersonagemBase
{
    [DefaultExecutionOrder(100)]
    public class ConsumiveisJogador : MonoBehaviour
    {
        public const string Agua = "Garrafa_Agua", Barra = "Barra_Cereal", Pilula = "Pote_Pilulas";
        public GameObject garrafa, barra, pote;
        public AnimationClip beberItem, comerItem, pilulaItem;
        public int aguas, barras, pilulas;

        Animator corpo;
        CombatePersonagem combate;
        GameObject visual;
        AnimationClip clip;
        Transform referenciaE, referenciaD, tampa;
        int estado;
        AnimatorCullingMode visibilidadeAnterior;
        bool bebendo;
        public bool TomandoPilula { get; private set; }
        public bool Bebendo => EmUso && bebendo;
        public bool EmUso => visual != null;

        void Awake()
        {
            corpo = GetComponent<Animator>();
            combate = GetComponent<CombatePersonagem>();
        }

        public void Receber(string nome, int quantidade)
        {
            if (nome == Pilula) { pilulas += quantidade; GetComponent<ControleJogador>()?.OferecerSlot(ControleJogador.ItemRapido.Pilula); }
            if (nome == Agua) aguas += quantidade;
            if (nome == Barra) barras += quantidade;
        }

        public bool Usar(bool agua, bool pilula = false)
        {
            if (EmUso || (pilula ? pilulas : agua ? aguas : barras) <= 0 || combate.MaosOcupadas ||
                combate.EmMorteOuNascimento || combate.Atacando || combate.Pegando || combate.ParadoPorDano) return false;
            foreach (var arma in GetComponents<ArmaDeFogo>())
                if (arma.Atirando || arma.Recarregando) return false;

            var modelo = pilula ? pote : agua ? garrafa : barra;
            clip = pilula ? pilulaItem : agua ? beberItem : comerItem;
            estado = Animator.StringToHash(pilula ? "Base Layer.Tomar_Pilula" : agua ? "Base Layer.Beber_Agua" : "Base Layer.Comer_Barra");
            if (!modelo || !clip || !corpo.HasState(0, estado)) return false;
            GetComponent<ControleJogador>().Parar();
            visual = Instantiate(modelo, transform, false);
            visual.transform.localRotation = Quaternion.Euler(0, 180, 0);
            if (visual.TryGetComponent<Animator>(out var anim)) anim.enabled = false;
            foreach (var t in visual.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "PulsoLeft") referenciaE = t;
                if (t.name == "PulsoRight") referenciaD = t;
                if (t.name == "Tampa estriada") tampa = t;
            }
            TomandoPilula = pilula;
            bebendo = agua || pilula;
            combate.AtualizarArma();
            visibilidadeAnterior = corpo.cullingMode;
            corpo.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            corpo.Play(estado, 0, 0f);
            return true;
        }

        void LateUpdate()
        {
            if (!visual) return;
            var atual = corpo.GetCurrentAnimatorStateInfo(0);
            if (combate.EmMorteOuNascimento || atual.fullPathHash != estado)
            {
                Encerrar();
                return;
            }
            float t = Mathf.Clamp01(atual.normalizedTime);
            visual.transform.localPosition = Vector3.zero;
            clip.SampleAnimation(visual, t * clip.length);
            Vector3 ajuste = corpo.GetBoneTransform(HumanBodyBones.LeftHand).position - referenciaE.position;
            visual.transform.position += ajuste;
            if (bebendo && tampa)
            {
                // Livre da rosca entre os quadros 43 e 128 do clipe corporal (30 fps).
                float quadro = t * 150f;
                float peso = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(42, 54, quadro)) *
                             (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(119, 128, quadro)));
                tampa.position += peso * (corpo.GetBoneTransform(HumanBodyBones.RightHand).position - referenciaD.position);
            }
            if (atual.normalizedTime < 1) return;
            if (TomandoPilula) { pilulas--; GetComponent<VidaJogador>()?.TomarPilula(); }
            else { if (bebendo) aguas--; else barras--; GetComponent<VidaJogador>()?.Alimentar(bebendo); }
            corpo.CrossFadeInFixedTime("Idle_Padrao", 0.12f, 0);
            Encerrar();
        }

        public void CancelarParaCorrer()
        {
            if (!EmUso) return;
            corpo.CrossFadeInFixedTime("Idle_Padrao", .1f, 0);
            Encerrar();
        }

        void Encerrar()
        {
            if (visual) { visual.SetActive(false); Destroy(visual); }
            visual = null;
            corpo.cullingMode = visibilidadeAnterior;
            referenciaE = referenciaD = tampa = null;
            if (combate) combate.AtualizarArma();
        }

        void OnDisable() { if (visual) Encerrar(); }
    }
}


