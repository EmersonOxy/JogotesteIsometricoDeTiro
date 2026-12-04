using System.Collections.Generic;
using UnityEngine;
using B = UnityEngine.HumanBodyBones;

namespace PersonagemBase
{
    // Os corpos só existem durante a simulação. Os ossos originais continuam dirigindo a pele e as feridas.
    [DefaultExecutionOrder(100)]
    public class RagdollHumano : MonoBehaviour
    {
        [Min(1)] public int limiteAtivos = 8;
        [Min(0)] public float impulsoPorDano = .16f;
        [Min(0)] public float impulsoMaximo = 6;
        static readonly List<RagdollHumano> ativos = new();
        readonly List<(Transform osso, Rigidbody corpo)> partes = new();
        GameObject grupo;
        Animator anim;
        bool assumiu;
        public Vector3 Centro => assumiu ? anim.GetBoneTransform(B.Hips).position : transform.position;

        struct Movimento
        {
            public Transform osso;
            public Vector3 posicao, velocidade;
            public Quaternion rotacao;
            public Vector3 velocidadeAngular;
        }

        static readonly B[] ossosMoveis = {
            B.Hips, B.Chest, B.Spine, B.Head,
            B.LeftUpperArm, B.LeftLowerArm, B.RightUpperArm, B.RightLowerArm,
            B.LeftUpperLeg, B.LeftLowerLeg, B.RightUpperLeg, B.RightLowerLeg
        };
        Movimento[] movimentos;
        float instanteAmostra;
        bool temVelocidades;

        void Start()
        {
            anim = GetComponent<Animator>();
            if (!anim || !anim.isHuman) return;
            movimentos = new Movimento[ossosMoveis.Length];
            for (int i = 0; i < movimentos.Length; i++)
                movimentos[i].osso = anim.GetBoneTransform(ossosMoveis[i]);
            AmostrarPose();
        }

        void AmostrarPose()
        {
            if (movimentos == null || !anim.enabled) return;
            float dt = Time.deltaTime;
            for (int i = 0; i < movimentos.Length; i++)
            {
                ref Movimento m = ref movimentos[i];
                if (!m.osso) continue;
                var posicao = transform.InverseTransformPoint(m.osso.position);
                var rotacao = m.osso.rotation;
                if (instanteAmostra > 0 && dt > .0001f)
                {
                    m.velocidade = transform.TransformVector((posicao - m.posicao) / dt);
                    var delta = rotacao * Quaternion.Inverse(m.rotacao);
                    delta.ToAngleAxis(out float angulo, out var eixo);
                    if (angulo > 180) angulo -= 360;
                    m.velocidadeAngular = eixo * (angulo * Mathf.Deg2Rad / dt);
                    temVelocidades = true;
                }
                m.posicao = posicao;
                m.rotacao = rotacao;
            }
            instanteAmostra = Time.time;
        }

        Vector3 impactoPonto, impactoDir;
        float impactoForca, impactoTempo = -10f;

        /// <summary>Guarda o ultimo golpe/tiro (ponto e direcao): se morrer logo em seguida, o corpo cai pelo osso atingido.</summary>
        public void RegistrarImpacto(Vector3 ponto, Vector3 direcao, int dano)
        {
            impactoPonto = ponto;
            impactoDir = direcao.normalized;
            impactoForca = dano;
            impactoTempo = Time.time;
        }

        public void Ativar(Vector3 velocidade, Vector3 impacto, int dano)
        {
            anim = GetComponent<Animator>();
            if (assumiu || !anim || !anim.isHuman) return;
            while (ativos.Count >= Mathf.Max(1, limiteAtivos)) ativos[0].Congelar();
            grupo = new GameObject("Fisica do corpo");
            grupo.transform.SetParent(transform, false);
            var quadril = Parte(B.Hips, B.Spine, null, 10, .13f, 20);
            var peito = Parte(B.Chest, B.Neck, quadril, 12, .15f, 25);
            if (!peito) peito = Parte(B.Spine, B.Head, quadril, 12, .14f, 25);
            Parte(B.Head, B.LastBone, peito, 4, .105f, 32);
            void Membro(B inicio, B meio, B fim, Rigidbody pai, bool perna)
            {
                var proximal = Parte(inicio, meio, pai, perna ? 6 : 2.4f, perna ? .082f : .055f, perna ? 48 : 70);
                Parte(meio, fim, proximal, perna ? 4 : 1.5f, perna ? .065f : .043f, 12, true);
            }
            Membro(B.LeftUpperLeg, B.LeftLowerLeg, B.LeftFoot, quadril, true);
            Membro(B.RightUpperLeg, B.RightLowerLeg, B.RightFoot, quadril, true);
            Membro(B.LeftUpperArm, B.LeftLowerArm, B.LeftHand, peito, false);
            Membro(B.RightUpperArm, B.RightLowerArm, B.RightHand, peito, false);
            foreach (var parte in partes)
            {
                parte.corpo.sleepThreshold = .015f;
                parte.corpo.linearVelocity = Vector3.ClampMagnitude(velocidade, 9);
                if (temVelocidades && Time.time - instanteAmostra < .1f)
                    foreach (var m in movimentos)
                        if (m.osso == parte.osso)
                        {
                            parte.corpo.linearVelocity += Vector3.ClampMagnitude(m.velocidade, 4f);
                            parte.corpo.angularVelocity = Vector3.ClampMagnitude(m.velocidadeAngular, 7f);
                            break;
                        }
                foreach (var outra in partes)
                {
                    if (outra.corpo == parte.corpo) break;
                    Physics.IgnoreCollision(parte.corpo.GetComponent<Collider>(), outra.corpo.GetComponent<Collider>());
                }
            }
            anim.enabled = false;
            assumiu = true;
            ativos.Add(this);
            if (Time.time - impactoTempo < .35f && partes.Count > 0)
            {
                // empurra o osso mais perto de onde o golpe/tiro acertou, na direcao dele (o corpo cai "pelo" ponto atingido)
                Rigidbody atingido = null;
                float melhor = float.MaxValue;
                foreach (var parte in partes)
                {
                    var col = parte.corpo.GetComponent<Collider>();
                    float d = col ? (col.ClosestPoint(impactoPonto) - impactoPonto).sqrMagnitude : (parte.corpo.position - impactoPonto).sqrMagnitude;
                    if (d < melhor) { melhor = d; atingido = parte.corpo; }
                }
                float forca = Mathf.Clamp(Mathf.Max(dano, impactoForca) * impulsoPorDano, 0, impulsoMaximo);
                var dir = Vector3.ProjectOnPlane(impactoDir, Vector3.up) + Vector3.up * Mathf.Clamp(impactoDir.y, -.3f, .3f);
                // ponto perto do centro do osso (longe do centro o giro fica exagerado)
                var centro = atingido.worldCenterOfMass;
                var ponto = centro + Vector3.ClampMagnitude(impactoPonto - centro, .08f);
                atingido.AddForceAtPosition(dir.normalized * forca * .75f, ponto, ForceMode.Impulse);
                if (peito && peito != atingido) peito.AddForce(dir.normalized * forca * .25f, ForceMode.Impulse);
            }
            else if (peito) peito.AddForce(impacto.normalized * Mathf.Clamp(dano * impulsoPorDano, 0, impulsoMaximo), ForceMode.Impulse);
        }

        Rigidbody Parte(B chave, B ponta, Rigidbody pai, float massa, float raio, float abertura, bool dobradica = false)
        {
            var osso = anim.GetBoneTransform(chave);
            if (!osso) return pai;
            var fim = ponta == B.LastBone ? null : anim.GetBoneTransform(ponta);
            var delta = fim ? fim.position - osso.position : transform.up * raio * 1.5f;
            var go = new GameObject(chave.ToString());
            go.layer = LayerMask.NameToLayer("Ignore Raycast");
            go.transform.SetParent(grupo.transform, true);
            go.transform.SetPositionAndRotation(osso.position, osso.rotation);
            var corpo = go.AddComponent<Rigidbody>();
            corpo.mass = massa;
            corpo.angularDamping = .55f;
            corpo.maxAngularVelocity = 9;
            corpo.interpolation = RigidbodyInterpolation.Interpolate;
            var col = go.AddComponent<CapsuleCollider>();
            var local = go.transform.InverseTransformDirection(delta);
            col.direction = Mathf.Abs(local.x) > Mathf.Abs(local.y) && Mathf.Abs(local.x) > Mathf.Abs(local.z) ? 0 : Mathf.Abs(local.y) > Mathf.Abs(local.z) ? 1 : 2;
            col.center = local * .5f;
            col.radius = raio;
            col.height = Mathf.Max(2 * raio, delta.magnitude);
            if (pai)
            {
                var j = go.AddComponent<CharacterJoint>();
                j.connectedBody = pai;
                j.anchor = Vector3.zero;
                j.axis = go.transform.InverseTransformDirection(transform.right);
                j.swingAxis = go.transform.InverseTransformDirection(transform.forward);
                j.lowTwistLimit = new SoftJointLimit { limit = dobradica ? -85 : -abertura };
                j.highTwistLimit = new SoftJointLimit { limit = dobradica ? 35 : abertura };
                j.swing1Limit = j.swing2Limit = new SoftJointLimit { limit = abertura };
                j.enableProjection = true;
            }
            partes.Add((osso, corpo));
            return corpo;
        }

        void LateUpdate()
        {
            if (!assumiu) { AmostrarPose(); return; }
            if (!grupo) return;
            foreach (var p in partes) p.osso.SetPositionAndRotation(p.corpo.position, p.corpo.rotation);
        }

        public void Congelar()
        {
            if (grupo)
            {
                LateUpdate();
                grupo.SetActive(false);
                Destroy(grupo);
                grupo = null;
                partes.Clear();
            }
            ativos.Remove(this);
        }

        public void Restaurar()
        {
            Congelar();
            if (!assumiu) return;
            assumiu = false;
            temVelocidades = false;
            instanteAmostra = 0;
            anim.enabled = true;
            anim.Rebind();
        }
        void OnDisable() => Congelar();
    }
}
