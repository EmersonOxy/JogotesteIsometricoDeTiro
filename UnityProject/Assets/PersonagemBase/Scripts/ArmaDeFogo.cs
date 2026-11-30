using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Base das armas de fogo do personagem (pistola, rifle). O ControleJogador usa a que estiver na mao:
    /// mirar (segurando o botao direito), atirar (clique), recarregar (R) e a distancia em que para para atirar.
    /// </summary>
    public abstract class ArmaDeFogo : MonoBehaviour
    {
        /// <summary>Esta arma esta na mao.</summary>
        public abstract bool Ativa { get; }
        public abstract bool Mirando { get; }
        /// <summary>Durante o coice (nao anda).</summary>
        public abstract bool Atirando { get; }
        public abstract bool Recarregando { get; }
        /// <summary>Distancia em que o personagem para e atira ao clicar num inimigo (m).</summary>
        public abstract float DistanciaAtaque { get; }
        public abstract void CancelarParaCorrer();
        public abstract void Mirar(bool ligar);
        /// <summary>Atira na direcao do ponto. Retorna true se o tiro foi aceito.</summary>
        public abstract bool Atirar(Vector3 ponto);
        public abstract bool Recarregar();
        /// <summary>Balas guardadas (fora da arma) para recarregar.</summary>
        public abstract int Reserva { get; }
        /// <summary>Guarda mais balas (ex.: pegou uma caixa de municao). Retorna quantas couberam.</summary>
        public abstract int AdicionarReserva(int quantidade);
        /// <summary>Balas no pente agora.</summary>
        public abstract int Balas { get; }
        /// <summary>0-1: quanto da recarga ja foi (0 quando nao esta recarregando).</summary>
        public virtual float ProgressoRecarga => 0f;

        [Header("Partes do corpo")]
        [Tooltip("Multiplicador do dano na cabeca")]
        public float multiplicadorCabeca = 2f;
        [Tooltip("Multiplicador do dano nas pernas")]
        public float multiplicadorPernas = 0.7f;

        /// <summary>Chance (0-1) de derrubar quando acerta as pernas.</summary>
        public virtual float ChanceDerrubar => 0.2f;

        /// <summary>Ultima parte do corpo atingida (para conferir).</summary>
        public ZonaTiro UltimaZona { get; protected set; }

        /// <summary>Aplica o tiro em quem foi atingido: cabeca (dano maior), tronco ou pernas (fica lento e pode cair).</summary>
        protected void AplicarTiro(IRecebeGolpe alvo, Vector3 ponto, int dano, bool forte)
            => AplicarTiro(alvo, Tiros.Zona(((Component)alvo).transform, ponto), dano, forte, ponto);

        protected void AplicarTiro(IRecebeGolpe alvo, ZonaTiro zona, int dano, bool forte, Vector3 ponto)
        {
            bool vivo = alvo.Vivo;
            UltimaZona = zona;
            float mult = zona == ZonaTiro.Cabeca ? multiplicadorCabeca : zona == ZonaTiro.Pernas ? multiplicadorPernas : 1f;
            int final = Mathf.Max(1, Mathf.RoundToInt(dano * mult));
            if (dano > 0) Respingos.Impacto(alvo, transform.position, final, ponto);
            if (alvo is IRecebeTiro rt) rt.ReceberTiro(final, transform.position, forte, zona, ChanceDerrubar);
            else alvo.ReceberGolpe(final, transform.position, forte);
            if (vivo && !alvo.Vivo) GetComponent<VidaJogador>()?.RegistrarEliminacao(alvo);
        }

        /// <summary>Boca do cano (no mundo): de onde sai o tiro.</summary>
        public virtual Vector3 Boca => transform.position + Vector3.up * 1.35f + transform.forward * 0.4f;

        /// <summary>Chamado no instante do disparo (ex.: a mira na tela pula e abre).</summary>
        public event System.Action AoAtirar;
        protected void AvisarTiro() => AoAtirar?.Invoke();

        /// <summary>
        /// Dispara um raio do cano: personagens sao acertados pelos OSSOS (cabeca/tronco/pernas como aparecem na tela),
        /// o resto (caixas, alvos) pela colisao. Aplica o dano no que for acertado primeiro e devolve onde o tiro parou.
        /// </summary>
        protected Vector3 DispararRaio(Vector3 origem, Vector3 dir, float alcance, int dano, bool forte)
        {
            var raio = new Ray(origem, dir);
            var fim = origem + dir * alcance;
            bool temObj = Tiros.PrimeiroObjeto(raio, alcance, transform, out var obj);
            bool temCorpo = Tiros.PrimeiroCorpo(raio, alcance, transform, out var corpo);
            if (temCorpo && (!temObj || corpo.distancia < obj.distance))
            {
                fim = corpo.ponto;
                var eu = GetComponent<Combatente>();
                bool mesmo = eu && corpo.quem && eu.faccao == corpo.quem.faccao;
                if (!mesmo) AplicarTiro(corpo.alvo, corpo.zona, dano, forte, corpo.ponto);
            }
            else if (temObj)
            {
                fim = obj.point;
                var rg = obj.collider.GetComponentInParent<IRecebeGolpe>();
                if (rg != null && rg.Vivo && !MesmoGrupo(obj.collider)) AplicarTiro(rg, obj.point, dano, forte);
            }
            return fim;
        }

        /// <summary>True se quem foi atingido e do mesmo grupo (ex.: bandido acertando bandido): nao leva dano.</summary>
        protected bool MesmoGrupo(Collider atingido)
        {
            var eu = GetComponent<Combatente>();
            var ele = atingido ? atingido.GetComponentInParent<Combatente>() : null;
            return eu && ele && ele != eu && eu.faccao == ele.faccao;
        }
    }
}
