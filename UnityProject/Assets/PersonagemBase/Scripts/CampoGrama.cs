using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PersonagemBase
{
    /// <summary>
    /// Espalha tufos de grama (baixa, media, alta) pelo mapa em manchas e desenha tudo de uma vez (GPU instancing),
    /// so os pedacos perto da camera. O vento e o shader PersonagemBase/Grama. A cada quadro passa para o shader os
    /// personagens (jogador, zumbis, bandidos) mais perto da camera: as folhas sao empurradas e achatadas por eles.
    /// </summary>
    [ExecuteAlways]
    public class CampoGrama : MonoBehaviour
    {
        [Tooltip("Malhas dos tufos: baixa, media, alta")]
        public Mesh[] malhas = new Mesh[3];
        public Material material;

        [Header("Onde")]
        public Vector2 area = new Vector2(180f, 180f);
        [Tooltip("Quantos tufos (no total)")]
        public int tufos = 32000;
        [Tooltip("Tamanho das manchas de grama (m) - maior = manchas maiores")]
        public float tamanhoManchas = 22f;
        [Tooltip("Quanto do mapa tem grama (0-1)")]
        [Range(0f, 1f)] public float cobertura = 0.7f;
        [Tooltip("Sem grama perto do centro (onde o jogador comeca), em metros")]
        public float raioLivreCentro = 2.5f;
        public int semente = 5;
        [Tooltip("Tamanho dos tufos: aleatorio entre estes valores")]
        public Vector2 escala = new Vector2(0.8f, 1.3f);

        [Header("Desenho")]
        [Tooltip("So desenha a grama ate esta distancia da camera (m)")]
        public float distanciaDesenho = 45f;
        [Tooltip("Mostra a grama tambem no editor (fora do Play)")]
        public bool mostrarNoEditor = true;
        public bool receberSombra = true;

        [Header("Personagens empurram a grama")]
        [Tooltip("Raio em volta de cada personagem que empurra as folhas (m)")]
        public float raioPersonagem = 0.5f;

        const int Celula = 16;                       // pedacos de 16 x 16 m
        const int MaxEmpurra = 16;
        readonly Dictionary<Vector2Int, List<Matrix4x4>[]> celulas = new Dictionary<Vector2Int, List<Matrix4x4>[]>();
        readonly Matrix4x4[] lote = new Matrix4x4[1023];
        readonly Vector4[] empurra = new Vector4[MaxEmpurra];
        readonly List<(float d, Vector4 v)> candidatos = new List<(float, Vector4)>();
        static readonly int EmpurraId = Shader.PropertyToID("_GramaEmpurra");
        static readonly int EmpurraQtdId = Shader.PropertyToID("_GramaEmpurraQtd");

        void OnEnable()
        {
            if (celulas.Count == 0) Gerar();
            RenderPipelineManager.beginCameraRendering += AoRenderizarCamera;
        }

        void OnDisable() => RenderPipelineManager.beginCameraRendering -= AoRenderizarCamera;

        void OnValidate() { if (isActiveAndEnabled) Gerar(); }

        /// <summary>Desenha a grama para cada camera (jogo, Scene view e Game view no editor).</summary>
        void AoRenderizarCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (!Application.isPlaying && !mostrarNoEditor) return;
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            Desenhar(cam, true);
        }

        /// <summary>Sorteia os tufos (manchas de ruido: alta no meio das manchas, baixa nas bordas).</summary>
        public void Gerar()
        {
            celulas.Clear();
            if (malhas == null || malhas.Length == 0 || !material) return;
            var rnd = new System.Random(semente);
            float R() => (float)rnd.NextDouble();
            float ox = R() * 1000f, oz = R() * 1000f;
            int criados = 0, tentativas = 0;
            while (criados < tufos && tentativas < tufos * 8)
            {
                tentativas++;
                var p = transform.position + new Vector3((R() - 0.5f) * area.x, 0f, (R() - 0.5f) * area.y);
                var rel = p - transform.position;
                if (new Vector2(rel.x, rel.z).magnitude < raioLivreCentro) continue;
                float n = Mathf.PerlinNoise(ox + p.x / tamanhoManchas, oz + p.z / tamanhoManchas);
                float limite = 1f - cobertura;
                if (n < limite) continue;
                float forca = Mathf.InverseLerp(limite, 1f, n);          // 0 borda da mancha, 1 meio
                int tipo = forca > 0.6f && R() < 0.75f ? 2 : forca > 0.25f && R() < 0.7f ? 1 : 0;
                tipo = Mathf.Min(tipo, malhas.Length - 1);
                if (!malhas[tipo]) continue;
                if (Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out var hit, 100f, ~0, QueryTriggerInteraction.Ignore)
                    && !hit.collider.GetComponentInParent<Combatente>())
                {
                    if (hit.normal.y < 0.8f || hit.point.y > transform.position.y + 0.5f) continue;   // so no chao (nao em cima de objetos)
                    p.y = hit.point.y;
                }
                float s = Mathf.Lerp(escala.x, escala.y, R()) * Mathf.Lerp(0.85f, 1.15f, forca);
                var m = Matrix4x4.TRS(p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * s);
                var chave = new Vector2Int(Mathf.FloorToInt(p.x / Celula), Mathf.FloorToInt(p.z / Celula));
                if (!celulas.TryGetValue(chave, out var listas))
                {
                    listas = new List<Matrix4x4>[malhas.Length];
                    for (int i = 0; i < listas.Length; i++) listas[i] = new List<Matrix4x4>();
                    celulas[chave] = listas;
                }
                listas[tipo].Add(m);
                criados++;
            }
            material.enableInstancing = true;
            Debug.Log($"[CampoGrama] {criados} tufos em {celulas.Count} pedacos de {Celula} m");
        }

        /// <summary>Quantos tufos foram gerados (por tipo: baixa, media, alta).</summary>
        public int[] Contagem()
        {
            var c = new int[malhas.Length];
            foreach (var listas in celulas.Values)
                for (int i = 0; i < listas.Length; i++) c[i] += listas[i].Count;
            return c;
        }

        void Update()
        {
            var cam = Camera.main;
            if (cam) AtualizarEmpurra(cam.transform.position);
        }

        /// <summary>Desenha a grama perto da camera. soParaEla: desenha so para essa camera (fotos no editor).</summary>
        public void Desenhar(Camera cam, bool soParaEla)
        {
            if (!cam || !material) return;
            if (!Application.isPlaying) AtualizarEmpurra(cam.transform.position);
            // centro: onde a camera olha no chao (camera isometrica)
            var centro = cam.transform.position;
            if (Mathf.Abs(cam.transform.forward.y) > 0.05f)
            {
                float k = (transform.position.y - centro.y) / cam.transform.forward.y;
                if (k > 0f) centro += cam.transform.forward * k;
            }
            int raioCel = Mathf.CeilToInt(distanciaDesenho / Celula);
            var c0 = new Vector2Int(Mathf.FloorToInt(centro.x / Celula), Mathf.FloorToInt(centro.z / Celula));
            var sombra = receberSombra;
            for (int x = -raioCel; x <= raioCel; x++)
                for (int z = -raioCel; z <= raioCel; z++)
                {
                    var chave = new Vector2Int(c0.x + x, c0.y + z);
                    if (!celulas.TryGetValue(chave, out var listas)) continue;
                    var meio = new Vector3((chave.x + 0.5f) * Celula, centro.y, (chave.y + 0.5f) * Celula);
                    if ((meio - centro).sqrMagnitude > (distanciaDesenho + Celula) * (distanciaDesenho + Celula)) continue;
                    for (int t = 0; t < listas.Length; t++)
                    {
                        var lista = listas[t];
                        for (int ini = 0; ini < lista.Count; ini += lote.Length)
                        {
                            int n = Mathf.Min(lote.Length, lista.Count - ini);
                            lista.CopyTo(ini, lote, 0, n);
                            Graphics.DrawMeshInstanced(malhas[t], 0, material, lote, n, null, ShadowCastingMode.Off, sombra, 0, soParaEla ? cam : null);
                        }
                    }
                }
        }

        /// <summary>Os personagens vivos mais perto da camera empurram a grama (maximo 16).</summary>
        void AtualizarEmpurra(Vector3 perto)
        {
            candidatos.Clear();
            foreach (var c in Combatente.Todos)
            {
                if (!c) continue;
                var p = c.transform.position;
                candidatos.Add(((p - perto).sqrMagnitude, new Vector4(p.x, p.y, p.z, raioPersonagem)));
            }
            candidatos.Sort((a, b) => a.d.CompareTo(b.d));
            int n = Mathf.Min(MaxEmpurra, candidatos.Count);
            for (int i = 0; i < MaxEmpurra; i++) empurra[i] = i < n ? candidatos[i].v : Vector4.zero;
            Shader.SetGlobalVectorArray(EmpurraId, empurra);
            Shader.SetGlobalInt(EmpurraQtdId, n);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.3f, 0.8f, 0.2f);
            Gizmos.DrawWireCube(transform.position, new Vector3(area.x, 0.1f, area.y));
        }
    }
}
