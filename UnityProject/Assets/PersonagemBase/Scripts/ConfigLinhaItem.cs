using UnityEngine;

namespace PersonagemBase
{
    /// <summary>Aparencia da linha vertical dos itens no chao.</summary>
    [System.Serializable]
    public class AparenciaLinha
    {
        public bool mostrarLinha = true;
        [Tooltip("Comprimento da linha (m)")]
        public float comprimento = 0.30f;
        [Tooltip("Largura da linha na parte mais grossa (m)")]
        public float largura = 0.004f;
        [Tooltip("Largura minima na tela (pixels) para a linha nao sumir quando a camera esta longe")]
        public float larguraMinimaTela = 1.6f;
        [Tooltip("Fracao do comprimento em que a linha comeca a afinar ate a ponta")]
        [Range(0f, 1f)] public float inicioAfinar = 0.35f;
        [Tooltip("Largura da ponta em relacao a parte mais grossa")]
        [Range(0f, 1f)] public float larguraPonta = 0.08f;
        public Color cor = new Color(1f, 0.85f, 0.45f);
        [Tooltip("Brilho (opacidade) da linha")]
        [Range(0f, 1f)] public float brilho = 0.55f;
        [Tooltip("Clarao em volta da linha (0 = sem clarao)")]
        [Range(0f, 1f)] public float clarao = 0.12f;
        [Tooltip("Largura do clarao em relacao a linha")]
        public float larguraClarao = 3f;
        [Tooltip("Opacidade na ponta de baixo (dentro do item)")]
        [Range(0f, 1f)] public float opacidadeBase = 0.15f;
        [Tooltip("Opacidade na ponta de cima")]
        [Range(0f, 1f)] public float opacidadePonta = 0f;
        [Tooltip("Onde a linha fica mais forte (fracao do comprimento)")]
        [Range(0f, 1f)] public float pontoMaisForte = 0.25f;
        [Tooltip("Deslocamento a partir do meio do item (m)")]
        public Vector3 deslocamento = Vector3.zero;
        [Tooltip("Quanto o brilho pulsa (0 = parado)")]
        [Range(0f, 1f)] public float pulsar = 0.2f;
        public float velocidadePulsar = 2f;
    }

    /// <summary>
    /// Configuracao da linha usada por TODOS os itens no chao (inclusive os que caem depois, como as moedas dos zumbis).
    /// Fica em Assets/PersonagemBase/Resources/ConfigLinhaItem.asset. Mudancas feitas com o jogo rodando ficam salvas.
    /// </summary>
    [CreateAssetMenu(menuName = "Personagem Base/Config da Linha dos Itens", fileName = "ConfigLinhaItem")]
    public class ConfigLinhaItem : ScriptableObject
    {
        public const string NomeResources = "ConfigLinhaItem";
        public AparenciaLinha linha = new AparenciaLinha();

        static ConfigLinhaItem atual;
        static bool procurou;

        /// <summary>A configuracao de Resources (null se nao existir).</summary>
        public static ConfigLinhaItem Atual
        {
            get
            {
                if (!atual && !procurou)
                {
                    atual = Resources.Load<ConfigLinhaItem>(NomeResources);
                    procurou = true;
                }
                return atual;
            }
        }
    }
}
