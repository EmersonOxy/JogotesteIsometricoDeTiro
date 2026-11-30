using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace PersonagemBase
{
    /// <summary>
    /// Camera isometrica 3/4 (perspectiva, vista de cima na diagonal) que segue o alvo.
    /// Scroll do mouse: zoom in / zoom out.
    /// </summary>
    public class CameraIsometrica : MonoBehaviour
    {
        public Transform alvo;
        [Tooltip("Ponto do alvo que a camera olha (altura do peito)")]
        public Vector3 deslocamentoAlvo = new Vector3(0f, 1.0f, 0f);

        [Header("Angulo")]
        [Range(20f, 80f)] public float inclinacao = 50f;   // quanto a camera olha para baixo
        public float rotacao = 45f;                          // diagonal

        [Header("Zoom isom�trico (Alt + rodinha)")]
        public float distancia = 10f;
        public float distanciaMinima = 4f;
        public float distanciaMaxima = 18f;
        [Tooltip("Metros por 'clique' da rodinha")]
        public float passoZoom = 1.2f;
        public float suavidadeZoom = 10f;

        [Header("Acompanhamento")]
        [Tooltip("Tempo para alcancar o alvo (0 = instantaneo)")]
        public float suavidade = 0.12f;

        [Header("Transparência dos obstáculos")]
        public bool abrirVisao = true;
        [Min(.05f), Tooltip("Raio externo da abertura em metros na altura do jogador.")]
        public float raioAbertura = 1.38f;
        [Range(0, 1), Tooltip("Fração do raio usada para suavizar a borda.")]
        public float suavidadeBorda = .42f;
        [Range(0, 1), Tooltip("Opacidade no centro. Zero deixa o jogador totalmente visível.")]
        public float opacidadeCentral = .095f;

        TransparenciaCenario transparencia;
        float distanciaAlvo;
        Vector3 velocidade;

        public float DistanciaAlvo => distanciaAlvo;

        public bool Ombro { get; private set; }
        [Header("C�mera de ombro")]
        public Vector3 posicaoOmbro = new Vector3(.55f,.1f,-2.65f);
        public Vector3 rotacaoOmbro = new Vector3(10,0,0);
        public float alturaEmPe = 1.45f, alturaAgachado = 1.13f;
        float yaw, pitch, fovIso;

#if ENABLE_INPUT_SYSTEM
        internal static bool TabPressionado => Keyboard.current != null && Keyboard.current.tabKey.isPressed;
        internal static bool AltPressionado => Keyboard.current != null && (Keyboard.current.leftAltKey.isPressed || Keyboard.current.rightAltKey.isPressed);
#else
        internal static bool TabPressionado => Input.GetKey(KeyCode.Tab);
        internal static bool AltPressionado => Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
#endif

        void Start()
        {
            distanciaAlvo = distancia = Mathf.Clamp(distancia, distanciaMinima, distanciaMaxima);
            fovIso = GetComponent<Camera>().fieldOfView;
            transparencia = gameObject.AddComponent<TransparenciaCenario>();
            Posicionar(true);
        }

        void LateUpdate()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            var m = Mouse.current;
            bool trocar = k != null && k.vKey.wasPressedThisFrame;
            bool liberar = AltPressionado;
            bool orbitar = m != null && m.middleButton.isPressed;
            Vector2 delta = m != null ? m.delta.ReadValue() : Vector2.zero;
#else
            bool trocar = Input.GetKeyDown(KeyCode.V), liberar = AltPressionado, orbitar = Input.GetMouseButton(2);
            Vector2 delta = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 8;
#endif
            if (trocar)
            {
                Ombro = !Ombro;
                if (Ombro && alvo) yaw = alvo.eulerAngles.y;
                GetComponent<Camera>().fieldOfView = Ombro ? 62 : fovIso;
            }
            Cursor.lockState = Ombro && !liberar ? CursorLockMode.Locked : CursorLockMode.None;
            if (Ombro && alvo)
            {
                if (!liberar) { yaw += delta.x * .16f; pitch = Mathf.Clamp(pitch - delta.y * .16f,-48-rotacaoOmbro.x,68-rotacaoOmbro.x); }
                var rot = Quaternion.Euler(pitch+rotacaoOmbro.x,yaw+rotacaoOmbro.y,rotacaoOmbro.z);
                var pivot = alvo.position + Vector3.up * (alvo.TryGetComponent<ControleJogador>(out var j) && j.Agachado ? alturaAgachado : alturaEmPe);
                var offset = rot * posicaoOmbro;
                float dist = offset.magnitude;
                if (Physics.SphereCast(pivot,.12f,offset.normalized,out var hit,dist,~0,QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(alvo))
                    dist = Mathf.Max(.12f,hit.distance-.04f);
                transform.SetPositionAndRotation(pivot + offset.normalized * dist,rot);
                transparencia.Restaurar();
                return;
            }
            if (AltPressionado && !TabPressionado) Zoom(-LerScroll());
            if (orbitar) { rotacao += delta.x * .22f; inclinacao = Mathf.Clamp(inclinacao - delta.y * .22f,20,80); }
            Atualizar(Time.deltaTime);
            transparencia.Atualizar(this);
        }

        /// <summary>Aproxima (valor negativo) ou afasta (positivo) a camera, em "cliques" da rodinha.</summary>
        public void Zoom(float cliques)
        {
            if (distanciaAlvo <= 0f) distanciaAlvo = distancia;
            distanciaAlvo = Mathf.Clamp(distanciaAlvo + cliques * passoZoom, distanciaMinima, distanciaMaxima);
        }

        /// <summary>Atualiza a camera (chamado a cada quadro; publico para testes).</summary>
        public void Atualizar(float dt)
        {
            if (distanciaAlvo <= 0f) distanciaAlvo = distancia;
            distancia = Mathf.Lerp(distancia, distanciaAlvo, 1f - Mathf.Exp(-suavidadeZoom * dt));
            Posicionar(false, dt);
        }

        void Posicionar(bool instantaneo, float dt = 0f)
        {
            if (!alvo) return;
            var rot = Quaternion.Euler(inclinacao, rotacao, 0f);
            var destino = alvo.position + deslocamentoAlvo - rot * Vector3.forward * distancia;
            transform.rotation = rot;
            transform.position = instantaneo || suavidade <= 0f || dt <= 0f
                ? destino
                : Vector3.SmoothDamp(transform.position, destino, ref velocidade, suavidade, Mathf.Infinity, dt);
        }

        void OnDisable() { if (Ombro) Cursor.lockState = CursorLockMode.None; if (transparencia) transparencia.Restaurar(); }

        internal static float LerScroll()
        {
#if ENABLE_INPUT_SYSTEM
            var m = Mouse.current;
            if (m == null) return 0f;
            float y = m.scroll.ReadValue().y;
            return Mathf.Abs(y) < 0.01f ? 0f : Mathf.Sign(y) * Mathf.Max(1f, Mathf.Abs(y) / 120f);
#else
            return Input.mouseScrollDelta.y;
#endif
        }
    }
}
