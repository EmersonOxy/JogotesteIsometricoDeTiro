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
        [Tooltip("Unica visao do jogo: terceira pessoa acima do ombro (a visao isometrica fica desligada)")]
        public bool somenteOmbro = true;
        [Tooltip("Posicao da camera mirando (botao direito): mais perto do ombro")]
        public Vector3 posicaoOmbroMirando = new Vector3(.48f, .05f, -1.55f);
        public float fovOmbro = 62f, fovMirando = 50f;
        [Tooltip("Rapidez da aproximacao ao mirar")]
        public float velocidadeMira = 9f;
        [Tooltip("Sensibilidade do mouse")]
        public float sensibilidade = .16f;
        [Tooltip("Distancia minima da camera ate o ombro quando algo fica atras (nao entra no corpo)")]
        public float distanciaMinimaOmbro = .85f;
        [Tooltip("Altura minima da camera acima do chao")]
        public float folgaChao = .35f;
        float mira;
        float alturaAtual = -1f, alturaVel, pivoY, pivoYVel;
        bool pivoYIniciado;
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
            if (somenteOmbro)
            {
                Ombro = true;
                if (alvo) yaw = alvo.eulerAngles.y;
                GetComponent<Camera>().fieldOfView = fovOmbro;
            }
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
            if (somenteOmbro) { trocar = false; Ombro = true; }
            if (trocar)
            {
                Ombro = !Ombro;
                if (Ombro && alvo) yaw = alvo.eulerAngles.y;
                GetComponent<Camera>().fieldOfView = Ombro ? 62 : fovIso;
            }
            Cursor.lockState = Ombro && !liberar ? CursorLockMode.Locked : CursorLockMode.None;
            if (Ombro && alvo)
            {
                if (!liberar) { yaw += delta.x * sensibilidade; pitch = Mathf.Clamp(pitch - delta.y * sensibilidade,-48-rotacaoOmbro.x,68-rotacaoOmbro.x); }
                var rot = Quaternion.Euler(pitch+rotacaoOmbro.x,yaw+rotacaoOmbro.y,rotacaoOmbro.z);
                bool temJogador = alvo.TryGetComponent<ControleJogador>(out var j);
                // mirando: a camera chega mais perto do ombro e fecha um pouco o campo de visao
                mira = Mathf.MoveTowards(mira, temJogador && j.MirandoManual ? 1f : 0f, velocidadeMira * Time.deltaTime);
                float mz = mira * mira * (3f - 2f * mira);
                GetComponent<Camera>().fieldOfView = Mathf.Lerp(fovOmbro, fovMirando, mz);
                // altura da camera acompanha o agachar devagar (sem pulo de camera)
                float alvoAltura = temJogador ? Mathf.Lerp(alturaEmPe, alturaAgachado, j.PesoAgachado) : alturaEmPe;
                alturaAtual = alturaAtual <= 0f ? alvoAltura : Mathf.SmoothDamp(alturaAtual, alvoAltura, ref alturaVel, .28f);
                // o pivo vertical tambem e suavizado (degraus/terreno nao sacodem a camera)
                float baseY = alvo.position.y;
                pivoY = pivoYIniciado ? Mathf.SmoothDamp(pivoY, baseY, ref pivoYVel, .08f) : baseY;
                pivoYIniciado = true;
                var pivot = new Vector3(alvo.position.x, pivoY, alvo.position.z) + Vector3.up * alturaAtual;
                var offset = rot * Vector3.Lerp(posicaoOmbro, posicaoOmbroMirando, mz);
                float dist = offset.magnitude;
                if (Physics.SphereCast(pivot,.12f,offset.normalized,out var hit,dist,~0,QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(alvo))
                    dist = Mathf.Max(distanciaMinimaOmbro,hit.distance-.04f);
                var posCam = pivot + offset.normalized * dist;
                // agachado olhando para baixo a camera batia no chao e entrava no corpo: mantem uma folga acima do chao
                if (Physics.Raycast(posCam + Vector3.up * 1.5f, Vector3.down, out var chao, 3f, ~0, QueryTriggerInteraction.Ignore) &&
                    !chao.transform.IsChildOf(alvo) && posCam.y < chao.point.y + folgaChao)
                    posCam.y = chao.point.y + folgaChao;
                var camC = GetComponent<Camera>();
                if (camC.nearClipPlane > .05f) camC.nearClipPlane = .05f;
                transform.SetPositionAndRotation(posCam,rot);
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
