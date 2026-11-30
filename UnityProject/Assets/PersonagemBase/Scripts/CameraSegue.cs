using UnityEngine;

namespace PersonagemBase
{
    /// <summary>Camera que segue o alvo mantendo o mesmo angulo (ex.: camera isometrica).</summary>
    public class CameraSegue : MonoBehaviour
    {
        public Transform alvo;
        [Tooltip("Suavidade do acompanhamento (0 = instantaneo)")]
        public float suavidade = 0.15f;

        Vector3 deslocamento;
        Vector3 velocidade;

        void Start()
        {
            if (alvo) deslocamento = transform.position - alvo.position;
        }

        void LateUpdate()
        {
            if (!alvo) return;
            var destino = alvo.position + deslocamento;
            transform.position = suavidade > 0f
                ? Vector3.SmoothDamp(transform.position, destino, ref velocidade, suavidade)
                : destino;
        }
    }
}
