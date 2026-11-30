using System.Collections.Generic;
using UnityEngine;

namespace PersonagemBase
{
    public enum Faccao { Jogador, Zumbi, Bandido }

    /// <summary>
    /// Marca quem pode ser alvo das IAs e de que lado esta: jogador, zumbis e bandidos.
    /// Zumbis atacam o jogador e os bandidos; bandidos atacam o jogador e os zumbis; ninguem ataca o proprio grupo.
    /// </summary>
    public class Combatente : MonoBehaviour
    {
        public Faccao faccao = Faccao.Jogador;

        /// <summary>Todos os combatentes ativos na cena.</summary>
        public static readonly List<Combatente> Todos = new List<Combatente>();

        IRecebeGolpe vida;
        CombatePersonagem combate;
        ControleJogador controle;
        InimigoZumbi zumbi;
        InimigoBandido bandido;
        bool lido;

        void Ler()
        {
            if (lido) return;
            lido = true;
            vida = GetComponent<IRecebeGolpe>();
            combate = GetComponent<CombatePersonagem>();
            controle = GetComponent<ControleJogador>();
            zumbi = GetComponent<InimigoZumbi>();
            bandido = GetComponent<InimigoBandido>();
        }

        void OnEnable() { if (!Todos.Contains(this)) Todos.Add(this); }
        void OnDisable() => Todos.Remove(this);

        public static bool Hostis(Faccao a, Faccao b) => a != b;

        /// <summary>Vivo e de pe (nao esta morrendo nem levantando).</summary>
        public bool Vivo
        {
            get
            {
                Ler();
                if (vida != null && !vida.Vivo) return false;
                if (combate && combate.EmMorteOuNascimento) return false;
                return true;
            }
        }

        /// <summary>Correndo (faz barulho: quem estiver perto ouve, mesmo pelas costas).</summary>
        public float Visibilidade
        {
            get
            {
                Ler();
                if (controle && controle.Agachado) return controle.visibilidadeAgachado;
                return bandido && bandido.Agachado ? .55f : 1f;
            }
        }

        public bool Correndo
        {
            get
            {
                Ler();
                if (controle) return controle.Correndo;
                if (bandido) return bandido.Correndo;
                return false;
            }
        }

        /// <summary>Atacando (faz barulho).</summary>
        public bool Atacando
        {
            get
            {
                Ler();
                if (zumbi) return zumbi.Atacando;
                return combate && combate.Atacando;
            }
        }

        /// <summary>Combatente inimigo de 'minha' mais perto de 'ponto' (ate 'raio' metros). Null se nao tem.</summary>
        public static Combatente InimigoMaisPerto(Faccao minha, Vector3 ponto, float raio, Transform ignorar = null)
        {
            Combatente melhor = null;
            float melhorD = raio;
            foreach (var c in Todos)
            {
                if (!c || c.transform == ignorar || !Hostis(minha, c.faccao) || !c.Vivo) continue;
                var d = c.transform.position - ponto;
                d.y = 0f;
                float m = d.magnitude;
                if (m <= melhorD) { melhorD = m; melhor = c; }
            }
            return melhor;
        }
    }
}
