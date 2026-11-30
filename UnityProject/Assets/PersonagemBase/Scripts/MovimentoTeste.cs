using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PersonagemBase
{
    /// <summary>
    /// Controle simples para testar as animacoes:
    ///   WASD / setas = andar | Shift = correr | Clique esquerdo ou J = atacar (alterna soco/chute)
    ///   1 = dano fraco | 2 = dano forte | K = morrer | R = renascer (do chao) | N = nascer (ajoelhado)
    /// A direcao e relativa a camera (bom para camera isometrica). As animacoes sao "no lugar":
    /// este script move o personagem e informa ao Animator a velocidade atual ("Velocidade")
    /// e a velocidade que o jogador quer ("VelocidadeAlvo", usada para escolher comecar/parar andando ou correndo).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class MovimentoTeste : MonoBehaviour
    {
        [Tooltip("Velocidade que combina com a animacao Andar (m/s)")]
        public float velocidadeAndar = 1.0f;
        [Tooltip("Velocidade que combina com a animacao Correr (m/s)")]
        public float velocidadeCorrer = 2.7f;
        [Tooltip("Aceleracao ao comecar a andar / a correr (m/s por segundo) - combina com Andar_Inicio e Correr_Inicio")]
        public float aceleracaoAndar = 1.6f;
        public float aceleracaoCorrer = 4.5f;
        [Tooltip("Desaceleracao ao parar andando / correndo (m/s por segundo) - combina com Andar_Parar e Correr_Parar")]
        public float desaceleracaoAndar = 1.7f;
        public float desaceleracaoCorrer = 3.2f;
        [Tooltip("Velocidade de giro (graus por segundo)")]
        public float giro = 540f;
        public Transform cameraReferencia;

        static readonly int Velocidade = Animator.StringToHash("Velocidade");
        static readonly int VelocidadeAlvo = Animator.StringToHash("VelocidadeAlvo");
        Animator animator;
        CombatePersonagem combate;
        float velocidadeAtual;

        void Awake()
        {
            animator = GetComponent<Animator>();
            combate = GetComponent<CombatePersonagem>();
            if (!cameraReferencia && Camera.main) cameraReferencia = Camera.main.transform;
        }

        void Update()
        {
            Vector2 entrada = LerEntrada(out bool correr, out bool atacar, out bool danoFraco, out bool danoForte);
            if (combate)
            {
                if (atacar) combate.Atacar();
                if (danoFraco) combate.LevarDano(false);
                if (danoForte) combate.LevarDano(true);
                if (Tecla(out bool k, "k") && k) combate.Morrer();
                if (Tecla(out bool r, "r") && r) combate.Renascer();
                if (Tecla(out bool n, "n") && n) combate.Nascer();
            }
            // parado durante ataque, morte e nascimento
            bool atacando = combate && (combate.Atacando || combate.EmMorteOuNascimento);

            Vector3 frente = cameraReferencia ? Vector3.ProjectOnPlane(cameraReferencia.forward, Vector3.up).normalized : Vector3.forward;
            Vector3 direita = Vector3.Cross(Vector3.up, frente);
            Vector3 direcao = frente * entrada.y + direita * entrada.x;
            if (direcao.sqrMagnitude > 1f) direcao.Normalize();

            bool movendo = direcao.sqrMagnitude > 0.01f && !atacando;   // o ataque e feito parado
            float alvo = movendo ? (correr ? velocidadeCorrer : velocidadeAndar) : 0f;
            float taxa = alvo > velocidadeAtual
                ? (alvo > velocidadeAndar + 0.1f ? aceleracaoCorrer : aceleracaoAndar)
                : (velocidadeAtual > velocidadeAndar + 0.1f ? desaceleracaoCorrer : desaceleracaoAndar);
            velocidadeAtual = Mathf.MoveTowards(velocidadeAtual, alvo, taxa * Time.deltaTime);
            if (atacando) velocidadeAtual = 0f;

            if (movendo)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direcao), giro * Time.deltaTime);
            transform.position += transform.forward * (velocidadeAtual * Time.deltaTime);
            animator.SetFloat(Velocidade, velocidadeAtual);
            animator.SetFloat(VelocidadeAlvo, alvo);
        }

        static bool Tecla(out bool apertou, string tecla)
        {
            apertou = false;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return false;
            var key = tecla == "k" ? k.kKey : tecla == "r" ? k.rKey : k.nKey;
            apertou = key.wasPressedThisFrame;
#else
            apertou = Input.GetKeyDown(tecla);
#endif
            return true;
        }

        static Vector2 LerEntrada(out bool correr, out bool atacar, out bool danoFraco, out bool danoForte)
        {
            Vector2 v = Vector2.zero;
            correr = atacar = danoFraco = danoForte = false;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.wKey.isPressed || k.upArrowKey.isPressed) v.y += 1;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) v.y -= 1;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) v.x += 1;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) v.x -= 1;
                correr = k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
                atacar = k.jKey.wasPressedThisFrame;
                danoFraco = k.digit1Key.wasPressedThisFrame;
                danoForte = k.digit2Key.wasPressedThisFrame;
            }
            var m = Mouse.current;
            if (m != null && m.leftButton.wasPressedThisFrame) atacar = true;
            var g = Gamepad.current;
            if (g != null)
            {
                if (v == Vector2.zero)
                {
                    v = g.leftStick.ReadValue();
                    correr |= g.leftStickButton.isPressed || g.buttonEast.isPressed;
                }
                atacar |= g.buttonWest.wasPressedThisFrame;
            }
#else
            v = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            correr = Input.GetKey(KeyCode.LeftShift);
            atacar = Input.GetKeyDown(KeyCode.J) || Input.GetMouseButtonDown(0);
            danoFraco = Input.GetKeyDown(KeyCode.Alpha1);
            danoForte = Input.GetKeyDown(KeyCode.Alpha2);
#endif
            return v;
        }
    }
}
