using System;
using System.Collections.Generic;
using UnityEngine;

namespace PersonagemBase
{
    /// <summary>Modulos (malhas) do corpo base. Cada um e um SkinnedMeshRenderer no mesmo esqueleto.</summary>
    public enum ParteDoCorpo { Cabeca, Torso, Quadril, Bracos, Antebracos, Maos, Coxas, Pernas, Pes, Olhos }

    /// <summary>Pontos de fixacao (ossos sem deformacao) para itens, armas e acessorios.</summary>
    public enum Socket { Cabeca, Costas, Peito, MaoEsquerda, MaoDireita, QuadrilEsquerdo, QuadrilDireito }

    /// <summary>
    /// Controla o corpo modular: visibilidade dos modulos, formato do corpo (blend shapes),
    /// cor da pele/olhos, sockets para acessorios e roupas skinned no mesmo esqueleto.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public class PersonagemModular : MonoBehaviour
    {
        [Serializable]
        public class Parte
        {
            public ParteDoCorpo parte;
            public SkinnedMeshRenderer renderer;
            public bool visivel = true;
        }

        public const string BlendMusculoso = "Musculoso";
        public const string BlendPesado = "Pesado";
        public const string BlendMagro = "Magro";

        static readonly Dictionary<ParteDoCorpo, string> NomesDasPartes = new Dictionary<ParteDoCorpo, string>
        {
            { ParteDoCorpo.Cabeca, "Corpo_Cabeca" }, { ParteDoCorpo.Torso, "Corpo_Torso" },
            { ParteDoCorpo.Quadril, "Corpo_Quadril" }, { ParteDoCorpo.Bracos, "Corpo_Bracos" },
            { ParteDoCorpo.Antebracos, "Corpo_Antebracos" }, { ParteDoCorpo.Maos, "Corpo_Maos" },
            { ParteDoCorpo.Coxas, "Corpo_Coxas" }, { ParteDoCorpo.Pernas, "Corpo_Pernas" },
            { ParteDoCorpo.Pes, "Corpo_Pes" }, { ParteDoCorpo.Olhos, "Corpo_Olhos" },
        };

        static readonly Dictionary<Socket, string> NomesDosSockets = new Dictionary<Socket, string>
        {
            { Socket.Cabeca, "Socket_Cabeca" }, { Socket.Costas, "Socket_Costas" }, { Socket.Peito, "Socket_Peito" },
            { Socket.MaoEsquerda, "Socket_Mao_L" }, { Socket.MaoDireita, "Socket_Mao_R" },
            { Socket.QuadrilEsquerdo, "Socket_Quadril_L" }, { Socket.QuadrilDireito, "Socket_Quadril_R" },
        };

        [Header("Modulos do corpo")]
        public List<Parte> partes = new List<Parte>();

        [Header("Formato do corpo (blend shapes)")]
        [Range(0, 100)] public float musculoso;
        [Range(0, 100)] public float pesado;
        [Range(0, 100)] public float magro;

        [Header("Aparencia")]
        public bool aplicarCores = true;
        public Color corDaPele = new Color(0.80f, 0.58f, 0.46f);
        public Color corDosOlhos = new Color(0.16f, 0.10f, 0.06f);

        readonly Dictionary<ParteDoCorpo, int> ocultacoes = new Dictionary<ParteDoCorpo, int>();
        readonly Dictionary<GameObject, ParteDoCorpo[]> itensEquipados = new Dictionary<GameObject, ParteDoCorpo[]>();
        readonly List<SkinnedMeshRenderer> renderersDeItens = new List<SkinnedMeshRenderer>();
        Dictionary<string, Transform> ossos;
        MaterialPropertyBlock mpb;

        void Reset() => ConfigurarAutomaticamente();

        void OnEnable()
        {
            if (partes.Count == 0) ConfigurarAutomaticamente();
            Aplicar();
        }

        void OnValidate() => Aplicar();

        /// <summary>Encontra os modulos do corpo pelos nomes dos objetos.</summary>
        public void ConfigurarAutomaticamente()
        {
            partes.Clear();
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                foreach (var kv in NomesDasPartes)
                    if (smr.name == kv.Value)
                        partes.Add(new Parte { parte = kv.Key, renderer = smr });
            ossos = null;
        }

        /// <summary>Aplica visibilidade, blend shapes e cores em todos os modulos (e roupas equipadas).</summary>
        public void Aplicar()
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            foreach (var p in partes)
            {
                if (!p.renderer) continue;
                ocultacoes.TryGetValue(p.parte, out int n);
                p.renderer.enabled = p.visivel && n == 0;
                AplicarBlendShapes(p.renderer);
                if (aplicarCores) AplicarCor(p);
            }
            renderersDeItens.RemoveAll(r => r == null);
            foreach (var r in renderersDeItens) AplicarBlendShapes(r);
        }

        void AplicarBlendShapes(SkinnedMeshRenderer r)
        {
            var mesh = r.sharedMesh;
            if (!mesh) return;
            DefinirPeso(r, mesh, BlendMusculoso, musculoso);
            DefinirPeso(r, mesh, BlendPesado, pesado);
            DefinirPeso(r, mesh, BlendMagro, magro);
        }

        static void DefinirPeso(SkinnedMeshRenderer r, Mesh mesh, string nome, float peso)
        {
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                string n = mesh.GetBlendShapeName(i);
                if (n == nome || n.EndsWith("." + nome)) { r.SetBlendShapeWeight(i, peso); return; }
            }
        }

        void AplicarCor(Parte p)
        {
            var mats = p.renderer.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!mats[i]) continue;
                Color? cor = null;
                if (p.parte != ParteDoCorpo.Olhos) cor = corDaPele;
                else if (mats[i].name.Contains("Iris")) cor = corDosOlhos;
                p.renderer.GetPropertyBlock(mpb, i);
                if (cor.HasValue)
                {
                    mpb.SetColor("_BaseColor", cor.Value);   // URP
                    mpb.SetColor("_Color", cor.Value);       // Built-in
                }
                p.renderer.SetPropertyBlock(mpb, i);
            }
        }

        // ------------------------------------------------------------------ modulos

        public void DefinirVisivel(ParteDoCorpo parte, bool visivel)
        {
            foreach (var p in partes) if (p.parte == parte) p.visivel = visivel;
            Aplicar();
        }

        public void DefinirFormato(float musculoso01, float pesado01, float magro01)
        {
            musculoso = Mathf.Clamp01(musculoso01) * 100f;
            pesado = Mathf.Clamp01(pesado01) * 100f;
            magro = Mathf.Clamp01(magro01) * 100f;
            Aplicar();
        }

        // ------------------------------------------------------------------ ossos e sockets

        public Transform BuscarOsso(string nome)
        {
            if (ossos == null)
            {
                ossos = new Dictionary<string, Transform>();
                foreach (var t in GetComponentsInChildren<Transform>(true))
                    if (!ossos.ContainsKey(t.name)) ossos.Add(t.name, t);
            }
            ossos.TryGetValue(nome, out var resultado);
            return resultado;
        }

        public Transform ObterSocket(Socket socket) => BuscarOsso(NomesDosSockets[socket]);

        /// <summary>Instancia um item rigido (arma, chapeu, mochila...) preso a um socket.</summary>
        public GameObject AnexarNoSocket(GameObject prefab, Socket socket, params ParteDoCorpo[] ocultar)
        {
            var alvo = ObterSocket(socket);
            if (!alvo) { Debug.LogWarning("Socket nao encontrado: " + socket, this); return null; }
            var item = Instantiate(prefab, alvo, false);
            Registrar(item, ocultar);
            return item;
        }

        /// <summary>
        /// Equipa uma roupa/acessorio skinned feito sobre o MESMO esqueleto (mesmos nomes de ossos).
        /// Os ossos do item sao religados aos ossos do personagem; as partes indicadas sao ocultadas
        /// (ex.: camisa oculta Torso e Bracos), evitando que a pele atravesse a roupa.
        /// </summary>
        public GameObject EquiparRoupa(GameObject prefab, params ParteDoCorpo[] ocultar)
        {
            BuscarOsso("Hips"); // garante o cache de ossos antes de instanciar o item
            var item = Instantiate(prefab, transform, false);
            var raiz = BuscarOsso("Hips");
            foreach (var smr in item.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var novos = new Transform[smr.bones.Length];
                for (int i = 0; i < novos.Length; i++)
                {
                    var b = smr.bones[i];
                    var meu = b ? BuscarOsso(b.name) : null;
                    novos[i] = meu ? meu : b;
                }
                smr.bones = novos;
                var rb = smr.rootBone ? BuscarOsso(smr.rootBone.name) : null;
                smr.rootBone = rb ? rb : raiz;
                renderersDeItens.Add(smr);
            }
            // remove o esqueleto duplicado que veio com o item (se houver)
            var armature = item.transform.Find("Armature");
            if (armature) DestruirObjeto(armature.gameObject);
            var anim = item.GetComponent<Animator>();
            if (anim) DestruirObjeto(anim);
            Registrar(item, ocultar);
            return item;
        }

        public void Desequipar(GameObject item)
        {
            if (!item) return;
            if (itensEquipados.TryGetValue(item, out var ocultas))
            {
                foreach (var p in ocultas)
                    if (ocultacoes.ContainsKey(p)) ocultacoes[p] = Mathf.Max(0, ocultacoes[p] - 1);
                itensEquipados.Remove(item);
            }
            foreach (var smr in item.GetComponentsInChildren<SkinnedMeshRenderer>(true)) renderersDeItens.Remove(smr);
            DestruirObjeto(item);
            Aplicar();
        }

        void Registrar(GameObject item, ParteDoCorpo[] ocultar)
        {
            ocultar = ocultar ?? Array.Empty<ParteDoCorpo>();
            foreach (var p in ocultar)
            {
                ocultacoes.TryGetValue(p, out int n);
                ocultacoes[p] = n + 1;
            }
            itensEquipados[item] = ocultar;
            Aplicar();
        }

        static void DestruirObjeto(UnityEngine.Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }
    }
}
