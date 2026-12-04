using UnityEngine;

namespace PersonagemBase
{
    /// <summary>Onde o tiro acertou o corpo.</summary>
    public enum ZonaTiro { Tronco, Cabeca, Pernas }

    /// <summary>
    /// Quem reage diferente conforme a parte do corpo atingida: cabeca (dano maior), pernas (fica lento e pode cair).
    /// Quem nao tem isso recebe o tiro como um golpe normal (IRecebeGolpe).
    /// </summary>
    public interface IRecebeTiro
    {
        /// <param name="dano">dano ja com o multiplicador da zona</param>
        /// <param name="chanceDerrubar">chance (0-1) de cair quando o tiro pega nas pernas</param>
        void ReceberTiro(int dano, Vector3 origem, bool forte, ZonaTiro zona, float chanceDerrubar);
    }

    /// <summary>Resultado de um raio contra o corpo de alguem.</summary>
    public struct AcertoCorpo
    {
        public IRecebeGolpe alvo;
        public Combatente quem;
        public float distancia;
        public Vector3 ponto;
        public ZonaTiro zona;
    }

    /// <summary>
    /// Corpo dos personagens para tiros e mira, pelos OSSOS da animacao (e nao pela capsula de colisao, que e reta e
    /// fica no meio do personagem): esfera na cabeca, capsulas no tronco (quadril ate o pescoco), nas pernas e nos bracos.
    /// Assim o tiro e a zona (cabeca / tronco / pernas) batem com o que aparece na tela, mesmo com o zumbi curvado.
    /// </summary>
    public static class Tiros
    {
        public const float RaioCabeca = 0.13f;
        public const float RaioTronco = 0.17f;
        public const float RaioCoxa = 0.09f;
        public const float RaioCanela = 0.075f;
        public const float RaioBraco = 0.06f;

        /// <summary>Zona pela altura (para quem nao tem ossos, ex.: alvos simples).</summary>
        public static ZonaTiro Zona(Transform alvo, Vector3 ponto)
        {
            float h = ponto.y - alvo.position.y;
            if (h >= 1.42f) return ZonaTiro.Cabeca;
            if (h <= 0.8f) return ZonaTiro.Pernas;
            return ZonaTiro.Tronco;
        }

        /// <summary>Raio contra o corpo (ossos) desse animator. Retorna a distancia ao longo do raio e a zona.</summary>
        public static bool RaioNoCorpo(Animator a, Ray r, float max, out float dist, out ZonaTiro zona)
        {
            dist = float.MaxValue;
            zona = ZonaTiro.Tronco;
            if (!a || !a.isHuman) return false;
            Transform O(HumanBodyBones b) => a.GetBoneTransform(b);
            var head = O(HumanBodyBones.Head);
            var neck = O(HumanBodyBones.Neck) ?? O(HumanBodyBones.UpperChest) ?? O(HumanBodyBones.Chest);
            var hips = O(HumanBodyBones.Hips);
            if (!head || !neck || !hips) return false;
            void Testa(bool ok, float d, ZonaTiro z, ref float melhor, ref ZonaTiro zm) { if (ok && d < melhor) { melhor = d; zm = z; } }
            float m = float.MaxValue;
            var zm = ZonaTiro.Tronco;
            // cabeca: esfera um pouco acima do osso da cabeca, na direcao pescoco -> cabeca
            var centroCab = head.position + (head.position - neck.position).normalized * 0.10f;
            Testa(Esfera(r, centroCab, RaioCabeca, out var dc), dc, ZonaTiro.Cabeca, ref m, ref zm);
            Testa(Capsula(r, hips.position, neck.position, RaioTronco, out var dt), dt, ZonaTiro.Tronco, ref m, ref zm);
            foreach (var (b0, b1, b2) in new[] { (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot),
                                                 (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot) })
            {
                var t0 = O(b0); var t1 = O(b1); var t2 = O(b2);
                if (!t0 || !t1 || !t2) continue;
                Testa(Capsula(r, t0.position, t1.position, RaioCoxa, out var d1), d1, ZonaTiro.Pernas, ref m, ref zm);
                Testa(Capsula(r, t1.position, t2.position, RaioCanela, out var d2), d2, ZonaTiro.Pernas, ref m, ref zm);
            }
            foreach (var (b0, b1, b2) in new[] { (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand),
                                                 (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand) })
            {
                var t0 = O(b0); var t1 = O(b1); var t2 = O(b2);
                if (!t0 || !t1 || !t2) continue;
                Testa(Capsula(r, t0.position, t1.position, RaioBraco, out var d1), d1, ZonaTiro.Tronco, ref m, ref zm);
                Testa(Capsula(r, t1.position, t2.position, RaioBraco, out var d2), d2, ZonaTiro.Tronco, ref m, ref zm);
            }
            if (m > max) return false;
            dist = m;
            zona = zm;
            return true;
        }

        /// <summary>Quem (vivo, com corpo de ossos) o raio acerta primeiro. 'ignorar' = quem atirou.</summary>
        public static bool PrimeiroCorpo(Ray r, float max, Transform ignorar, out AcertoCorpo acerto)
        {
            acerto = default;
            acerto.distancia = float.MaxValue;
            bool achou = false;
            foreach (var c in Combatente.Todos)
            {
                if (!c || (ignorar && c.transform == ignorar) || !c.Vivo) continue;
                var a = c.GetComponent<Animator>();
                // descarta rapido quem esta longe do raio
                var p = c.transform.position + Vector3.up * 0.9f;
                var v = p - r.origin;
                float t = Vector3.Dot(v, r.direction);
                if (t < -1.5f || t > max + 1.5f) continue;
                if ((v - r.direction * t).sqrMagnitude > 2.5f * 2.5f) continue;
                if (!RaioNoCorpo(a, r, max, out var d, out var z) || d >= acerto.distancia) continue;
                acerto.distancia = d;
                acerto.zona = z;
                acerto.ponto = r.GetPoint(d);
                acerto.quem = c;
                acerto.alvo = c.GetComponent<IRecebeGolpe>();
                achou = acerto.alvo != null;
            }
            return achou;
        }

        /// <summary>
        /// Primeira coisa que NAO e um personagem (caixas, paredes, chao...) que o raio acerta.
        /// Os personagens sao testados pelos ossos (PrimeiroCorpo), nao pela capsula de colisao.
        /// </summary>
        public static bool PrimeiroObjeto(Ray r, float max, Transform ignorar, out RaycastHit hit)
        {
            hit = default;
            var hits = Physics.RaycastAll(r, max, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            foreach (var h in hits)
            {
                var t = h.collider.transform;
                if (ignorar && t.IsChildOf(ignorar)) continue;
                if (h.collider.GetComponentInParent<ItemChao>()) continue;
                if (h.collider.GetComponentInParent<Combatente>()) continue;      // personagem: so pelos ossos
                hit = h;
                return true;
            }
            return false;
        }

        static bool Esfera(Ray r, Vector3 c, float raio, out float t)
        {
            t = 0f;
            var oc = r.origin - c;
            float b = Vector3.Dot(oc, r.direction);
            float cc = oc.sqrMagnitude - raio * raio;
            float disc = b * b - cc;
            if (disc < 0f) return false;
            t = -b - Mathf.Sqrt(disc);
            if (t < 0f) t = -b + Mathf.Sqrt(disc);
            return t >= 0f;
        }

        /// <summary>Raio x capsula (segmento a-b com raio): aproximado pelo ponto mais perto do segmento.</summary>
        static bool Capsula(Ray r, Vector3 a, Vector3 b, float raio, out float t)
        {
            t = 0f;
            // pontos mais proximos entre o raio e o segmento
            var u = r.direction;
            var v = b - a;
            var w = r.origin - a;
            float A = 1f, B = Vector3.Dot(u, v), C = Vector3.Dot(v, v), D = Vector3.Dot(u, w), E = Vector3.Dot(v, w);
            float den = A * C - B * B;
            float s = den > 1e-6f ? Mathf.Clamp01((A * E - B * D) / den) : 0f;
            var q = a + v * s;                                  // ponto do segmento
            return Esfera(r, q, raio, out t);
        }
    }
}
