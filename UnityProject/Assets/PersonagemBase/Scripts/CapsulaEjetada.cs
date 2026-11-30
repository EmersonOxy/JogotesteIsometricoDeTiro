using System.Collections.Generic;
using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Capsula vazia (latao) que sai da arma ao atirar: cai, quica, rola e fica deitada no chao; depois de um tempo
    /// encolhe e some. No maximo 'Maximo' ao mesmo tempo (as mais antigas somem primeiro).
    /// O modelo e gerado aqui mesmo (cilindro de poucos lados): pistola curta, rifle comprida com pescoco.
    /// </summary>
    public class CapsulaEjetada : MonoBehaviour
    {
        public const int Maximo = 40;
        public const float Vida = 10f;
        const float TempoSumir = 0.6f;

        static readonly List<CapsulaEjetada> vivas = new List<CapsulaEjetada>();
        static Mesh meshPistola, meshRifle;
        static Material material;

        float idade;
        Vector3 escala;

        /// <summary>Solta uma capsula. 'direita' = para onde ela voa (lado da janela), 'atirador' = quem atirou (nao colide).</summary>
        public static void Ejetar(Vector3 pos, Vector3 frente, Vector3 direita, bool rifle, Transform atirador)
        {
            while (vivas.Count >= Maximo)
            {
                var velha = vivas[0];
                vivas.RemoveAt(0);
                if (velha) Destroy(velha.gameObject);
            }
            var go = new GameObject(rifle ? "Capsula_Rifle" : "Capsula_Pistola");
            go.transform.position = pos;
            // eixo da capsula (Y do modelo) ao longo do cano
            go.transform.rotation = Quaternion.LookRotation(Vector3.Cross(frente, direita).normalized, frente) ;
            go.AddComponent<MeshFilter>().sharedMesh = rifle ? MeshRifle() : MeshPistola();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Material();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            float comp = rifle ? 0.065f : 0.022f, raio = rifle ? 0.0065f : 0.0048f;
            var col = go.AddComponent<CapsuleCollider>();
            col.direction = 1;
            col.height = comp;
            col.radius = raio;
            col.center = new Vector3(0f, comp * 0.5f, 0f);
            var pm = new PhysicsMaterial("latao") { bounciness = 0.35f, dynamicFriction = 0.5f, staticFriction = 0.6f, bounceCombine = PhysicsMaterialCombine.Maximum };
            col.sharedMaterial = pm;
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.01f;
            rb.linearDamping = 0.1f;
            rb.angularDamping = 0.6f;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            if (atirador)
                foreach (var c in atirador.GetComponentsInChildren<Collider>()) Physics.IgnoreCollision(col, c);
            var v = direita * Random.Range(1.4f, 2.2f) + Vector3.up * Random.Range(1.2f, 1.9f) - frente * Random.Range(0.1f, 0.5f);
            rb.linearVelocity = v;
            rb.angularVelocity = new Vector3(Random.Range(-25f, 25f), Random.Range(-8f, 8f), Random.Range(-25f, 25f));
            var cap = go.AddComponent<CapsulaEjetada>();
            cap.escala = go.transform.localScale;
            vivas.Add(cap);
        }

        void Update()
        {
            idade += Time.deltaTime;
            if (idade > Vida)
            {
                float k = 1f - (idade - Vida) / TempoSumir;
                if (k <= 0f) { Destroy(gameObject); return; }
                transform.localScale = escala * k;
            }
        }

        void OnDestroy() => vivas.Remove(this);

        static Material Material()
        {
            if (material) return material;
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(sh) { name = "Latao_Capsula" };
            var cor = new Color(0.86f, 0.63f, 0.24f);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", cor);
            material.color = cor;
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.8f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.6f);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);          // dos dois lados
            material.doubleSidedGI = true;
            return material;
        }

        static Mesh MeshPistola() => meshPistola ? meshPistola :
            meshPistola = Torno("Capsula_Pistola", new[] { new Vector2(0.0048f, 0f), new Vector2(0.0048f, 0.022f) });

        static Mesh MeshRifle() => meshRifle ? meshRifle :
            meshRifle = Torno("Capsula_Rifle", new[] { new Vector2(0.0062f, 0f), new Vector2(0.0062f, 0.046f),
                                                     new Vector2(0.0040f, 0.053f), new Vector2(0.0040f, 0.065f) });

        /// <summary>Gira o perfil (raio, altura) em volta do eixo Y, com tampas em baixo e em cima.</summary>
        static Mesh Torno(string nome, Vector2[] perfil)
        {
            const int lados = 8;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var t = new List<int>();
            for (int p = 0; p < perfil.Length - 1; p++)
            {
                var a = perfil[p]; var b = perfil[p + 1];
                for (int i = 0; i < lados; i++)
                {
                    float a0 = i * Mathf.PI * 2f / lados, a1 = (i + 1) * Mathf.PI * 2f / lados;
                    var d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                    var d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    int s = v.Count;
                    v.Add(d0 * a.x + Vector3.up * a.y); v.Add(d1 * a.x + Vector3.up * a.y);
                    v.Add(d1 * b.x + Vector3.up * b.y); v.Add(d0 * b.x + Vector3.up * b.y);
                    var nm = ((d0 + d1) * 0.5f).normalized;
                    n.Add(nm); n.Add(nm); n.Add(nm); n.Add(nm);
                    t.AddRange(new[] { s, s + 2, s + 1, s, s + 3, s + 2 });
                }
            }
            foreach (var (pt, cima) in new[] { (perfil[0], false), (perfil[perfil.Length - 1], true) })
            {
                int c = v.Count;
                v.Add(Vector3.up * pt.y); n.Add(cima ? Vector3.up : Vector3.down);
                for (int i = 0; i < lados; i++)
                {
                    float a0 = i * Mathf.PI * 2f / lados;
                    v.Add(new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)) * pt.x + Vector3.up * pt.y);
                    n.Add(cima ? Vector3.up : Vector3.down);
                }
                for (int i = 0; i < lados; i++)
                {
                    int i0 = c + 1 + i, i1 = c + 1 + (i + 1) % lados;
                    if (cima) t.AddRange(new[] { c, i1, i0 }); else t.AddRange(new[] { c, i0, i1 });
                }
            }
            var m = new Mesh { name = nome };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
