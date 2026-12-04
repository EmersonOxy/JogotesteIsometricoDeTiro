using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace PersonagemBase
{
    /// <summary>Renderiza os detalhes pintados do Terrain em lotes por malha e por chunk de 16 m.</summary>
    [ExecuteAlways]
    public class CampoGrama : MonoBehaviour
    {
        [Tooltip("Malhas dos tufos: baixa, media, alta")]
        public Mesh[] malhas = new Mesh[3];
        public Material material;

        [Header("Preenchimento procedural inicial")]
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

        [Header("Paint Details")]
        [Tooltip("Vazio usa o Terrain da mesma cena. Sem Terrain, usa o campo procedural.")]
        public Terrain terreno;
        [Range(0, 90)] public float inclinacaoMaxima = 37f;
        [Min(0.01f), Tooltip("Tufos por m² com cobertura máxima no modo Coverage do Terrain.")]
        public float densidadeCobertura = 3f;

        const int Celula = 16;
        const int MaxEmpurra = 16;
        sealed class Chunk
        {
            public readonly List<Matrix4x4>[] listas;
            public int[][,] mapas;
            public int revisao = -1;
            public bool relevoSujo = true;
            public Bounds limites;
            public bool ocupado;
#if UNITY_EDITOR
            public float[,] alturas;
            public int revisaoUndo;
#endif
            public Chunk(int tipos)
            {
                listas = new List<Matrix4x4>[tipos];
                for (int i = 0; i < tipos; i++) listas[i] = new List<Matrix4x4>();
            }
        }

        readonly Dictionary<Vector2Int, Chunk> celulas = new Dictionary<Vector2Int, Chunk>();
        readonly Plane[] planos = new Plane[6];
        readonly Matrix4x4[] lote = new Matrix4x4[1023];
        readonly Vector4[] empurra = new Vector4[MaxEmpurra];
        readonly List<(float d, Vector4 v)> candidatos = new List<(float, Vector4)>();
        static readonly int EmpurraId = Shader.PropertyToID("_GramaEmpurra");
        static readonly int EmpurraQtdId = Shader.PropertyToID("_GramaEmpurraQtd");
        Terrain alvo;
        TerrainCollider colisor;
        TerrainData dados;
        Vector3 origem, tamanho;
        int resolucao, revisao;
        DetailScatterMode modoDensidade;
        int[] tiposPorCamada;
        bool refazer = true;
        bool verificarCamadas;
        bool temCamadas;
        public Terrain TerrainAtual => terreno ? terreno : alvo;

        void OnEnable()
        {
            refazer = true;
            RenderPipelineManager.beginCameraRendering += AoRenderizarCamera;
            RenderPipelineManager.endCameraRendering += FimCamera;
            TerrainCallbacks.heightmapChanged += RelevoAlterado;
#if UNITY_EDITOR
            UnityEditor.Undo.undoRedoPerformed += AposUndo;
            UnityEditor.SceneView.duringSceneGui += PinturaNaCena;
#endif
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= AoRenderizarCamera;
            RenderPipelineManager.endCameraRendering -= FimCamera;
            RestaurarDistancia();
            TerrainCallbacks.heightmapChanged -= RelevoAlterado;
#if UNITY_EDITOR
            UnityEditor.Undo.undoRedoPerformed -= AposUndo;
            UnityEditor.SceneView.duringSceneGui -= PinturaNaCena;
#endif
        }

        void OnValidate() => refazer = true;

        Terrain ResolverTerrain()
        {
            if (terreno) return terreno;
            foreach (var t in Terrain.activeTerrains)
                if (t.gameObject.scene == gameObject.scene) return t;
            return null;
        }

        public void Gerar()
        {
            refazer = false;
            celulas.Clear();
            alvo = ResolverTerrain();
            dados = alvo ? alvo.terrainData : null;
            origem = alvo ? alvo.GetPosition() : transform.position;
            colisor = alvo ? alvo.GetComponent<TerrainCollider>() : null;
            temCamadas = false;
            if (!material || malhas == null || malhas.Length == 0) return;
            material.enableInstancing = true;
            if (dados)
            {
                tamanho = dados.size;
                resolucao = dados.detailResolution;
                modoDensidade = dados.detailScatterMode;
                LerPrototipos();
            }
            else
            {
                DistribuirProcedural((p, tipo, s, giro) =>
                    Adicionar(ObterChunk(Chave(p - origem)), tipo, p, s, giro));
            }
        }

        void LerPrototipos()
        {
            var prototipos = dados.detailPrototypes;
            var tipos = new int[prototipos.Length];
            temCamadas = false;
            for (int i = 0; i < tipos.Length; i++)
            {
                var modelo = prototipos[i].prototype;
                var filtro = modelo ? modelo.GetComponentInChildren<MeshFilter>() : null;
                tipos[i] = filtro && filtro.sharedMesh ? System.Array.IndexOf(malhas, filtro.sharedMesh) : -1;
                temCamadas |= tipos[i] >= 0;
            }
            if (tiposPorCamada == null || !System.Linq.Enumerable.SequenceEqual(tiposPorCamada, tipos))
                celulas.Clear();
            tiposPorCamada = tipos;
            verificarCamadas = false;
        }

        public void AtualizarPintura()
        {
            revisao++;
            verificarCamadas = true;
        }

#if UNITY_EDITOR
        int revisaoUndo;
        int ultimaEdicao;
        double proximaConsulta;
        void PinturaNaCena(UnityEditor.SceneView view)
        {
            if (!alvo || UnityEditor.Selection.activeGameObject != alvo.gameObject) return;
            var evento = Event.current.rawType;
            if (evento == EventType.MouseUp ||
                (evento == EventType.MouseDrag && UnityEditor.EditorApplication.timeSinceStartup >= proximaConsulta))
            {
                AtualizarPintura();
                proximaConsulta = UnityEditor.EditorApplication.timeSinceStartup + 0.1;
            }
        }

        void AposUndo()
        {
            revisaoUndo++;
            AtualizarPintura();
            UnityEditor.SceneView.RepaintAll();
        }
#endif

        void RelevoAlterado(Terrain t, RectInt r, bool sincronizado)
        {
            if (!dados || t.terrainData != dados) return;
            // Uma amostra de margem para interpolação e normais nos limites do pincel.
            var passo = dados.heightmapScale;
            var min = Chave(new Vector3((r.xMin - 2) * passo.x, 0, (r.yMin - 2) * passo.z));
            var max = Chave(new Vector3((r.xMax + 1) * passo.x, 0, (r.yMax + 1) * passo.z));
            for (int z = min.y; z <= max.y; z++)
                for (int x = min.x; x <= max.x; x++)
                    if (celulas.TryGetValue(new Vector2Int(x, z), out var chunk)) chunk.relevoSujo = true;
        }

        void Preparar()
        {
            if (refazer || (alvo && (alvo.terrainData != dados || alvo.GetPosition() != origem)) ||
                (dados && (dados.size != tamanho || dados.detailResolution != resolucao || dados.detailScatterMode != modoDensidade))) Gerar();
            if (!dados || !material || malhas == null) return;
#if UNITY_EDITOR
            int edicao = UnityEditor.EditorUtility.GetDirtyCount(dados);
            if (edicao != ultimaEdicao)
            {
                ultimaEdicao = edicao;
                AtualizarPintura();
            }
#endif
            if (verificarCamadas) LerPrototipos();
        }

        static Vector2Int Chave(Vector3 local) =>
            new Vector2Int(Mathf.FloorToInt(local.x / Celula), Mathf.FloorToInt(local.z / Celula));

        Chunk ObterChunk(Vector2Int chave)
        {
            if (!celulas.TryGetValue(chave, out var c))
                celulas.Add(chave, c = new Chunk(malhas.Length));
            return c;
        }

        void Adicionar(Chunk chunk, int tipo, Vector3 p, float s, float giro)
        {
            chunk.listas[tipo].Add(Matrix4x4.TRS(p, Quaternion.Euler(0, giro, 0), Vector3.one * s));
            // A esfera inclui a malha em qualquer rotação e a flexão das pontas.
            var b = malhas[tipo].bounds;
            float raio = (b.center.magnitude + b.extents.magnitude) * Mathf.Abs(s);
            var limites = new Bounds(p, Vector3.one * (2 * raio));
            if (chunk.ocupado) chunk.limites.Encapsulate(limites);
            else chunk.limites = limites;
            chunk.ocupado = true;
        }

        static bool Iguais(int[,] a, int[,] b)
        {
            if (a == null || a.Length != b.Length) return false;
            for (int z = 0; z < b.GetLength(0); z++)
                for (int x = 0; x < b.GetLength(1); x++)
                    if (a[z, x] != b[z, x]) return false;
            return true;
        }

#if UNITY_EDITOR
        float[,] LerAlturas(Vector2Int chave)
        {
            // O Undo pode restaurar o heightmap sem emitir heightmapChanged.
            var passo = dados.heightmapScale;
            int ultimo = dados.heightmapResolution - 1;
            int x = Mathf.Max(0, Mathf.FloorToInt(chave.x * Celula / passo.x) - 2);
            int z = Mathf.Max(0, Mathf.FloorToInt(chave.y * Celula / passo.z) - 2);
            int fimX = Mathf.Min(ultimo, Mathf.CeilToInt((chave.x + 1) * Celula / passo.x) + 2);
            int fimZ = Mathf.Min(ultimo, Mathf.CeilToInt((chave.y + 1) * Celula / passo.z) + 2);
            return dados.GetHeights(x, z, fimX - x + 1, fimZ - z + 1);
        }
#endif

        Chunk LerChunk(Vector2Int chave)
        {
            var c = ObterChunk(chave);
#if UNITY_EDITOR
            if (c.revisaoUndo != revisaoUndo)
            {
                c.revisaoUndo = revisaoUndo;
                if (c.alturas != null && !c.relevoSujo)
                {
                    var alturas = LerAlturas(chave);
                    for (int z = 0; !c.relevoSujo && z < alturas.GetLength(0); z++)
                        for (int x = 0; x < alturas.GetLength(1); x++)
                            if (alturas[z, x] != c.alturas[z, x])
                            {
                                c.relevoSujo = true;
                                break;
                            }
                }
            }
#endif
            if (c.revisao == revisao && !c.relevoSujo) return c;
            float dx = tamanho.x / resolucao, dz = tamanho.z / resolucao;
            int x0 = Mathf.FloorToInt(chave.x * Celula / dx);
            int z0 = Mathf.FloorToInt(chave.y * Celula / dz);
            int largura = Mathf.Min(resolucao, Mathf.CeilToInt((chave.x + 1) * Celula / dx)) - x0;
            int altura = Mathf.Min(resolucao, Mathf.CeilToInt((chave.y + 1) * Celula / dz)) - z0;
            bool mudou = c.relevoSujo;
            if (c.mapas == null) c.mapas = new int[tiposPorCamada.Length][,];
            if (c.revisao != revisao)
            {
                for (int i = 0; i < tiposPorCamada.Length; i++)
                {
                    if (tiposPorCamada[i] < 0) continue;
                    var mapa = dados.GetDetailLayer(x0, z0, largura, altura, i);
                    mudou |= !Iguais(c.mapas[i], mapa);
                    c.mapas[i] = mapa;
                }
                c.revisao = revisao;
            }
            if (!mudou) return c;
            c.relevoSujo = false;
            c.ocupado = false;
            foreach (var lista in c.listas) lista.Clear();
            float fator = dados.detailScatterMode == DetailScatterMode.CoverageMode
                ? densidadeCobertura * dx * dz / dados.maxDetailScatterPerRes : 1f;
#if UNITY_EDITOR
            bool temPintura = false;
#endif
            for (int i = 0; i < tiposPorCamada.Length; i++)
            {
                int tipo = tiposPorCamada[i];
                if (tipo < 0) continue;
                var mapa = c.mapas[i];
                for (int z = 0; z < altura; z++)
                    for (int x = 0; x < largura; x++)
                    {
                        if (mapa[z, x] == 0) continue;
#if UNITY_EDITOR
                        temPintura = true;
#endif
                        DistribuirAmostra(c, chave, tipo, x0 + x, z0 + z, dx, dz, mapa[z, x] * fator);
                    }
            }
#if UNITY_EDITOR
            c.alturas = temPintura ? LerAlturas(chave) : null;
#endif
            return c;
        }

        void DistribuirAmostra(Chunk chunk, Vector2Int chave, int tipo, int cx, int cz,
            float dx, float dz, float densidade)
        {
            uint estado = unchecked((uint)(semente ^ cx * 73856093 ^ cz * 19349663 ^ tipo * 83492791));
            int n = Mathf.FloorToInt(densidade + Sorte(ref estado));
            for (int j = 0; j < n; j++)
            {
                var local = new Vector3((cx + Sorte(ref estado)) * dx, 0, (cz + Sorte(ref estado)) * dz);
                float s = Mathf.Lerp(escala.x, escala.y, Sorte(ref estado));
                float giro = Sorte(ref estado) * 360;
                if (Chave(local) != chave) continue;
                float u = local.x / tamanho.x, v = local.z / tamanho.z;
                if (dados.GetSteepness(u, v) > inclinacaoMaxima) continue;
                local.y = dados.GetInterpolatedHeight(u, v);
                var p = origem + local;
                float mancha = Mathf.PerlinNoise(p.x / Mathf.Max(.01f, tamanhoManchas), p.z / Mathf.Max(.01f, tamanhoManchas));
                Adicionar(chunk, tipo, p, s * Mathf.Lerp(.85f, 1.15f, mancha), giro);
            }
        }

        static float Sorte(ref uint estado)
        {
            // PCG hash: a sequência de cada célula independe dos chunks vizinhos.
            unchecked
            {
                estado = estado * 747796405u + 2891336453u;
                uint v = ((estado >> (int)((estado >> 28) + 4)) ^ estado) * 277803737u;
                return (((v >> 22) ^ v) >> 8) * (1f / 16777216f);
            }
        }

        public void DistribuirProcedural(System.Action<Vector3, int, float, float> emitir)
        {
            var rnd = new System.Random(semente);
            float R() => (float)rnd.NextDouble();
            float ox = R() * 1000, oz = R() * 1000;
            float comprimento = Mathf.Max(.01f, tamanhoManchas);
            int criados = 0;
            for (int i = 0; criados < tufos && i < (long)tufos * 8; i++)
            {
                var rel = new Vector3((R() - .5f) * area.x, 0, (R() - .5f) * area.y);
                if (rel.sqrMagnitude < raioLivreCentro * raioLivreCentro) continue;
                var p = transform.position + rel;
                float n = Mathf.PerlinNoise(ox + p.x / comprimento, oz + p.z / comprimento);
                if (n < 1 - cobertura) continue;
                float f = Mathf.InverseLerp(1 - cobertura, 1, n);
                int tipo = f > .6f && R() < .75f ? 2 : f > .25f && R() < .7f ? 1 : 0;
                tipo = Mathf.Min(tipo, malhas.Length - 1);
                if (tipo < 0 || !malhas[tipo]) continue;
                emitir(p, tipo, Mathf.Lerp(escala.x, escala.y, R()) * Mathf.Lerp(.85f, 1.15f, f), R() * 360);
                criados++;
            }
        }

        public int[] Contagem()
        {
            Preparar();
            var contagem = new int[malhas.Length];
            if (dados && temCamadas && resolucao > 0)
                for (int z = 0; z < Mathf.CeilToInt(tamanho.z / Celula); z++)
                    for (int x = 0; x < Mathf.CeilToInt(tamanho.x / Celula); x++)
                        LerChunk(new Vector2Int(x, z));
            foreach (var chunk in celulas.Values)
                for (int i = 0; i < contagem.Length; i++) contagem[i] += chunk.listas[i].Count;
            return contagem;
        }

        Terrain suprimido;
        float distanciaNativa;
        Camera cameraSuprimida;
        void AoRenderizarCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            Preparar();
            if (temCamadas && alvo && !suprimido)
            {
                distanciaNativa = alvo.detailObjectDistance;
                suprimido = alvo;
                cameraSuprimida = cam;
                alvo.detailObjectDistance = 0;
            }
            if (Application.isPlaying || mostrarNoEditor) Desenhar(cam, true);
        }

        void FimCamera(ScriptableRenderContext ctx, Camera cam)
        {
            if (cam == cameraSuprimida) RestaurarDistancia();
        }

        void RestaurarDistancia()
        {
            if (suprimido) suprimido.detailObjectDistance = distanciaNativa;
            suprimido = null;
            cameraSuprimida = null;
        }

        public void Desenhar(Camera cam, bool soParaEla)
        {
            if (!cam || !material) return;
            Preparar();
            if (dados && (!temCamadas || resolucao <= 0)) return;
            AtualizarEmpurra(cam.transform.position);
            GeometryUtility.CalculateFrustumPlanes(cam, planos);
            var centro = cam.transform.position;
            // Só a câmera consulta o collider do Terrain, para focar a superfície em vistas aéreas.
            var raio = cam.ViewportPointToRay(new Vector3(.5f, .5f, 0));
            if (raio.direction.y < -.25f && colisor && colisor.Raycast(raio, out var hit, cam.farClipPlane))
                centro = hit.point;
            var min = Chave(centro - origem - Vector3.one * distanciaDesenho);
            var max = Chave(centro - origem + Vector3.one * distanciaDesenho);
            if (dados)
            {
                min = Vector2Int.Max(Vector2Int.zero, min);
                max = Vector2Int.Min(max, new Vector2Int(Mathf.CeilToInt(tamanho.x / Celula) - 1, Mathf.CeilToInt(tamanho.z / Celula) - 1));
            }
            for (int z = min.y; z <= max.y; z++)
                for (int x = min.x; x <= max.x; x++)
                {
                    var chave = new Vector2Int(x, z);
                    Chunk chunk;
                    if (dados) chunk = LerChunk(chave);
                    else if (!celulas.TryGetValue(chave, out chunk)) continue;
                    if (!chunk.ocupado || chunk.limites.SqrDistance(centro) > distanciaDesenho * distanciaDesenho ||
                        !GeometryUtility.TestPlanesAABB(planos, chunk.limites)) continue;
                    for (int t = 0; t < chunk.listas.Length; t++)
                    {
                        var lista = chunk.listas[t];
                        for (int ini = 0; ini < lista.Count; ini += lote.Length)
                        {
                            int n = Mathf.Min(lote.Length, lista.Count - ini);
                            lista.CopyTo(ini, lote, 0, n);
                            Graphics.DrawMeshInstanced(malhas[t], 0, material, lote, n, null, ShadowCastingMode.Off, receberSombra, 0, soParaEla ? cam : null);
                        }
                    }
                }
        }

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

    }
}
