using System.Collections.Generic;
using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Arma caida no chao: em vez da linha vertical, um reflexo de luz percorre o corpo da arma de uma ponta a outra.
    /// Cria copias dos meshes da arma com o material do brilho (shader PersonagemBase/BrilhoItem, somando luz por cima)
    /// e passa a direcao do comprimento da arma. Some quando o item e pego.
    /// </summary>
    public class BrilhoArmaChao : MonoBehaviour
    {
        public Material material;
        public Color cor = new Color(1f, 0.95f, 0.8f, 1f);
        [Tooltip("Forca da faixa de luz")]
        public float intensidade = 1.4f;
        [Tooltip("Largura da faixa (fracao do comprimento da arma)")]
        public float largura = 0.07f;
        [Tooltip("De quanto em quanto tempo o reflexo passa (s)")]
        public float periodo = 2.4f;
        [Tooltip("Quanto tempo o reflexo leva para atravessar a arma (s)")]
        public float passagem = 0.85f;
        [Tooltip("Brilho fraco constante nas bordas (0 = nenhum)")]
        public float baseBorda = 0.05f;

        readonly List<Renderer> copias = new List<Renderer>();
        MaterialPropertyBlock bloco;
        ItemChao item;
        Vector3 eixoLocal = Vector3.forward, eixo2Local = Vector3.up, centroLocal;
        float comprimento = 1f, fase;

        static readonly int Origem = Shader.PropertyToID("_Origem"), Eixo = Shader.PropertyToID("_Eixo"), Eixo2 = Shader.PropertyToID("_Eixo2"),
            Comprimento = Shader.PropertyToID("_Comprimento"), Fase = Shader.PropertyToID("_Fase"), Cor = Shader.PropertyToID("_Cor"),
            Intensidade = Shader.PropertyToID("_Intensidade"), Largura = Shader.PropertyToID("_Largura"), Periodo = Shader.PropertyToID("_Periodo"),
            Passagem = Shader.PropertyToID("_Passagem"), Base = Shader.PropertyToID("_Base");

        void Awake()
        {
            item = GetComponent<ItemChao>();
            if (!material)
            {
                var sh = Shader.Find("PersonagemBase/BrilhoItem");
                if (sh) material = new Material(sh) { name = "M_BrilhoItem" };
            }
            if (!material) { enabled = false; return; }
            fase = Random.Range(0f, periodo);
            bloco = new MaterialPropertyBlock();
            // eixo do comprimento: o lado maior da caixa da arma (no espaco do item)
            var b = new Bounds();
            bool achou = false;
            foreach (var mf in GetComponentsInChildren<MeshFilter>())
            {
                if (!mf.sharedMesh || mf.GetComponent<LineRenderer>()) continue;
                var mr = mf.GetComponent<MeshRenderer>();
                if (!mr || !mr.enabled) continue;
                var go = new GameObject("Brilho_" + mf.name);
                go.transform.SetParent(mf.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                var mats = new Material[mf.sharedMesh.subMeshCount];
                for (int i = 0; i < mats.Length; i++) mats[i] = material;
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                copias.Add(r);
                foreach (var c in Cantos(mf.sharedMesh.bounds))
                {
                    var p = transform.InverseTransformPoint(mf.transform.TransformPoint(c));
                    if (!achou) { b = new Bounds(p, Vector3.zero); achou = true; } else b.Encapsulate(p);
                }
            }
            if (achou)
            {
                var s = b.size;
                centroLocal = b.center;
                if (s.x >= s.y && s.x >= s.z) { eixoLocal = Vector3.right; comprimento = s.x; eixo2Local = s.y >= s.z ? Vector3.up : Vector3.forward; }
                else if (s.z >= s.y) { eixoLocal = Vector3.forward; comprimento = s.z; eixo2Local = s.x >= s.y ? Vector3.right : Vector3.up; }
                else { eixoLocal = Vector3.up; comprimento = s.y; eixo2Local = s.x >= s.z ? Vector3.right : Vector3.forward; }
            }
        }

        static IEnumerable<Vector3> Cantos(Bounds b)
        {
            for (int i = 0; i < 8; i++)
                yield return b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
        }

        void LateUpdate()
        {
            if (copias.Count == 0) return;
            bool mostrar = !(item && item.Coletado);
            var eixo = transform.TransformDirection(eixoLocal).normalized;
            var eixo2 = transform.TransformDirection(eixo2Local).normalized;
            float comp = comprimento * transform.lossyScale.x;
            // origem na ponta "de tras" do eixo: a faixa vai de 0 a 1 ao longo do comprimento
            var origem = transform.TransformPoint(centroLocal) - eixo * (comp * 0.5f);
            bloco.SetVector(Origem, origem);
            bloco.SetVector(Eixo, eixo);
            bloco.SetVector(Eixo2, eixo2);
            bloco.SetFloat(Comprimento, comp);
            bloco.SetFloat(Fase, fase);
            bloco.SetColor(Cor, cor);
            bloco.SetFloat(Intensidade, intensidade);
            bloco.SetFloat(Largura, largura);
            bloco.SetFloat(Periodo, periodo);
            bloco.SetFloat(Passagem, passagem);
            bloco.SetFloat(Base, baseBorda);
            foreach (var r in copias)
            {
                if (!r) continue;
                r.enabled = mostrar;
                r.SetPropertyBlock(bloco);
            }
        }
    }
}
