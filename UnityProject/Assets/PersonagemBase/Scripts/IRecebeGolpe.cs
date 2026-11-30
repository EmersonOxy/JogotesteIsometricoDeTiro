using UnityEngine;

namespace PersonagemBase
{
    /// <summary>Qualquer coisa que pode ser atingida pelos ataques do personagem (inimigos, caixas...).</summary>
    public interface IRecebeGolpe
    {
        /// <param name="dano">quantidade de dano</param>
        /// <param name="origem">posicao de quem bateu</param>
        /// <param name="forte">true para golpes fortes (chute)</param>
        void ReceberGolpe(int dano, Vector3 origem, bool forte);

        /// <summary>False quando ja morreu/caiu (o jogador para de atacar e nao mira mais nele).</summary>
        bool Vivo { get; }
    }
}
