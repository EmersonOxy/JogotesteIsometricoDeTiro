using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Guarda o que o jogador pega: moedas, caixas de municao (vao para a reserva da pistola/rifle) e kits medicos
    /// (vao para a VidaJogador; H usa um). Mostra as moedas no canto da tela.
    /// </summary>
    public class Carteira : MonoBehaviour
    {
        public int moedas;
        public bool mostrarNaTela = true;

        /// <summary>Chamado quando pega algo: (nome do item, quantidade).</summary>
        public event System.Action<string, int> AoPegar;

        GUIStyle estilo, sombra;

        public void Adicionar(string nomeItem, int quantidade)
        {
            if (nomeItem == "Moedas") moedas += quantidade;
            else if (nomeItem == "Municao_Pistola") { var a = GetComponent<AtiradorPistola>(); if (a) a.AdicionarReserva(quantidade); }
            else if (nomeItem == "Municao_Rifle") { var a = GetComponent<AtiradorRifle>(); if (a) a.AdicionarReserva(quantidade); }
            else if (nomeItem == "Kit_Medico") { var v = GetComponent<VidaJogador>(); if (v) v.kits += quantidade; }
            else if (nomeItem == "Arma_Pistola") { var c = GetComponent<CombatePersonagem>(); if (c) c.GanharArma(CombatePersonagem.Arma.Pistola); }
            else if (nomeItem == "Arma_Rifle") { var c = GetComponent<CombatePersonagem>(); if (c) c.GanharArma(CombatePersonagem.Arma.Rifle); }
            else if (nomeItem == "Arma_Espada") { var c = GetComponent<CombatePersonagem>(); if (c) c.GanharArma(CombatePersonagem.Arma.Espada); }
            if (nomeItem == ConsumiveisJogador.Agua || nomeItem == ConsumiveisJogador.Barra || nomeItem == ConsumiveisJogador.Pilula)
                GetComponent<ConsumiveisJogador>()?.Receber(nomeItem, quantidade);
            AoPegar?.Invoke(nomeItem, quantidade);
            Debug.Log($"[Carteira] +{quantidade} {nomeItem} | moedas: {moedas}");
        }

        // texto antigo (as moedas agora aparecem em cima da municao, na VidaJogador)
        void OnGUI_Antigo()
        {
            if (!mostrarNaTela) return;
            if (estilo == null)
            {
                estilo = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
                estilo.normal.textColor = new Color(1f, 0.85f, 0.35f);
                sombra = new GUIStyle(estilo);
                sombra.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
            }
            var texto = "Moedas: " + moedas;
            GUI.Label(new Rect(18, 14, 300, 40), texto, sombra);
            GUI.Label(new Rect(16, 12, 300, 40), texto, estilo);
        }
    }
}
