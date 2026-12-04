using System.Collections.Generic;
using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Reacao ao impacto feita por codigo (no lugar das animacoes prontas de dano): o osso atingido e jogado na direcao
    /// do golpe/tiro e volta sozinho, com os ossos de cima (pais) acompanhando menos. Tiro no ombro gira o ombro, na
    /// cabeca joga a cabeca, na perna dobra a perna, no tronco empurra o tronco. Nao mexe na posicao do personagem
    /// (nao sai do chao). Tambem avisa o ragdoll de onde veio o ultimo impacto (para a queda seguir o tiro).
    /// Roda depois da animacao e antes dos ajustes das maos.
    /// </summary>
    [DefaultExecutionOrder(-15)]
    public class ReacaoImpacto : MonoBehaviour
    {
        [Tooltip("Graus por ponto de dano (no osso atingido)")]
        public float grausPorDano = 0.9f;
        [Tooltip("Inclinacao maxima de um impacto (graus)")]
        public float grausMaximos = 28f;
        [Tooltip("Tempo ate o pico do impacto (s)")]
        public float subida = 0.05f;
        [Tooltip("Rapidez com que volta (maior = volta mais rapido)")]
        public float volta = 7f;
        [Tooltip("Quanto passa para cada osso pai (0.5 = metade)")]
        public float passaParaPai = 0.45f;

        static readonly HumanBodyBones[] Atingiveis =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck,
            HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightUpperArm,
            HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
        };

        struct Impulso
        {
            public Transform osso;
            public Vector3 eixoLocal;        // eixo de giro no espaco do personagem
            public float graus, tempo;
        }

        readonly List<Impulso> impulsos = new List<Impulso>();
        Animator anim;
        Transform quadril;

        void Awake()
        {
            anim = GetComponent<Animator>();
            if (anim && anim.isHuman) quadril = anim.GetBoneTransform(HumanBodyBones.Hips);
        }

        /// <summary>
        /// Chamado a cada golpe/tiro que acerta um personagem vivo (Respingos.Impacto). 'origem' = de onde veio
        /// (quem bateu/atirou), 'ponto' = onde acertou.
        /// </summary>
        public static void Registrar(IRecebeGolpe alvo, Vector3 origem, int dano, Vector3? ponto)
        {
            if (dano <= 0 || !(alvo is Component c) || !c) return;
            var anim = c.GetComponent<Animator>();
            if (!anim || !anim.isHuman) return;
            var p = ponto ?? (c.transform.position + Vector3.up * 1.2f);
            var dir = p - (origem + Vector3.up * 1.3f);
            if (dir.sqrMagnitude < 1e-4f) dir = -c.transform.forward;
            dir.Normalize();
            if (c.TryGetComponent(out RagdollHumano rag)) rag.RegistrarImpacto(p, dir, dano);
            if (!alvo.Vivo) return;
            var r = c.TryGetComponent(out ReacaoImpacto ri) ? ri : c.gameObject.AddComponent<ReacaoImpacto>();
            r.Impacto(p, dir, dano);
        }

        /// <summary>Joga o osso mais perto do ponto na direcao 'dir'.</summary>
        public void Impacto(Vector3 ponto, Vector3 dir, int dano)
        {
            if (!anim || !anim.isHuman) return;
            Transform osso = null;
            float melhor = float.MaxValue;
            foreach (var b in Atingiveis)
            {
                var t = anim.GetBoneTransform(b);
                if (!t) continue;
                // distancia ate o segmento do osso (osso -> primeiro filho)
                var fim = t.childCount > 0 ? t.GetChild(0).position : t.position;
                float d = DistanciaSegmento(ponto, t.position, fim);
                if (d < melhor) { melhor = d; osso = t; }
            }
            if (!osso) return;
            float graus = Mathf.Min(grausMaximos, 4f + dano * grausPorDano);
            // gira para "fugir" do golpe: eixo = cima do osso x direcao do golpe
            var braco = ponto - osso.position;
            var eixo = Vector3.Cross(braco.sqrMagnitude > 1e-4f ? braco : Vector3.up, dir);
            if (eixo.sqrMagnitude < 1e-6f) eixo = Vector3.Cross(Vector3.up, dir);
            if (eixo.sqrMagnitude < 1e-6f) return;
            eixo.Normalize();
            var eixoLocal = transform.InverseTransformDirection(eixo);
            // o osso atingido e os pais (ate o quadril), cada um com menos
            float f = 1f;
            for (var t = osso; t && f > 0.05f; t = t.parent)
            {
                impulsos.Add(new Impulso { osso = t, eixoLocal = eixoLocal, graus = graus * f, tempo = 0f });
                if (t == quadril) break;
                f *= passaParaPai;
            }
            if (impulsos.Count > 48) impulsos.RemoveRange(0, impulsos.Count - 48);
        }

        static float DistanciaSegmento(Vector3 p, Vector3 a, Vector3 b)
        {
            var ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(p, a + ab * t);
        }

        void LateUpdate()
        {
            if (impulsos.Count == 0 || !anim || !anim.enabled) return;
            float dt = Time.deltaTime;
            for (int i = impulsos.Count - 1; i >= 0; i--)
            {
                var im = impulsos[i];
                im.tempo += dt;
                // sobe rapido ate o pico e volta amortecido (um pequeno balanco no fim)
                float k = im.tempo < subida ? im.tempo / subida
                    : Mathf.Exp(-(im.tempo - subida) * volta) * Mathf.Cos((im.tempo - subida) * volta * 0.9f);
                if (im.tempo > subida + 5f / volta) { impulsos.RemoveAt(i); continue; }
                impulsos[i] = im;
                if (!im.osso) continue;
                var eixo = transform.TransformDirection(im.eixoLocal);
                im.osso.rotation = Quaternion.AngleAxis(im.graus * k, eixo) * im.osso.rotation;
            }
        }
    }
}
