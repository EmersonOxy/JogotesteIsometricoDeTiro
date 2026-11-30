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

        [Header("Zoom (scroll do mouse)")]
        public float distancia = 10f;
        public float distanciaMinima = 4f;
        public float distanciaMaxima = 18f;
        [Tooltip("Metros por 'clique' da rodinha")]
        public float passoZoom = 1.2f;
        public float suavidadeZoom = 10f;

        [Header("Acompanhamento")]
        [Tooltip("Tempo para alcancar o alvo (0 = instantaneo)")]
        public float suavidade = 0.12f;

        float distanciaAlvo;
        Vector3 velocidade;

        public float DistanciaAlvo => distanciaAlvo;

        void Start()
        {
            distanciaAlvo = distancia = Mathf.Clamp(distancia, distanciaMinima, distanciaMaxima);
            Posicionar(true);
        }

        void LateUpdate()
        {
            float rodinha = LerScroll();
            if (Mathf.Abs(rodinha) > 0.01f &&
                !(alvo && alvo.TryGetComponent<ControleJogador>(out var jogador) && jogador.UsouScrollColeta)) Zoom(-rodinha);
            Atualizar(Time.deltaTime);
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
