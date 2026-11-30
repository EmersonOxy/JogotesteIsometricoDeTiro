using System.Collections.Generic;
using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Cria bandidos pelo mapa: sorteia uma das variacoes (pistola, rifle, espada, sem arma) e um ponto livre da area,
    /// longe do jogador, ate um maximo de bandidos vivos. As vezes cria um grupinho (2 ou 3 juntos).
    /// </summary>
    public class BandidoSpawner : MonoBehaviour
    {
        [Tooltip("Prefabs das variacoes de bandido (sorteia uma)")]
        public GameObject[] prefabs = new GameObject[0];
        public Transform jogador;

        [Header("Quantidade")]
        public int maxVivos = 8;
        public int iniciais = 6;
        [Tooltip("Segundos entre um bandido (ou grupo) e outro")]
        public float intervalo = 18f;
        [Tooltip("Chance de vir um grupinho em vez de um so")]
        [Range(0f, 1f)] public float chanceGrupo = 0.35f;

        [Header("Onde")]
        [Tooltip("Tamanho da area (m), centrada neste objeto")]
        public Vector2 area = new Vector2(150f, 150f);
        public float distanciaMinJogador = 18f;
        public float distanciaMaxJogador = 75f;
        public float distanciaEntre = 3f;

        readonly List<InimigoBandido> vivos = new List<InimigoBandido>();
        float tempo;

        public int Vivos => vivos.Count;

        void Start()
        {
            if (!jogador)
            {
                var j = FindAnyObjectByType<ControleJogador>();
                if (j) jogador = j.transform;
            }
            int n = 0;
            while (n < iniciais) { int c = CriarGrupo(); if (c == 0) break; n += c; }
        }

        void Update()
        {
            vivos.RemoveAll(b => !b || b.Morto);
            tempo += Time.deltaTime;
            if (tempo >= intervalo)
            {
                tempo = 0f;
                if (vivos.Count < maxVivos) CriarGrupo();
            }
        }

        /// <summary>Cria um bandido (ou um grupinho). Retorna quantos criou.</summary>
        public int CriarGrupo()
        {
            int qtd = Random.value < chanceGrupo ? Random.Range(2, 4) : 1;
            qtd = Mathf.Min(qtd, Mathf.Max(1, maxVivos - vivos.Count));
            var centro = PontoLivre();
            if (!centro.HasValue) return 0;
            int criados = 0;
            for (int i = 0; i < qtd; i++)
            {
                var off = i == 0 ? Vector3.zero : Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(1.5f, 3f);
                if (Criar(centro.Value + off)) criados++;
            }
            return criados;
        }

        Vector3? PontoLivre()
        {
            for (int tentativa = 0; tentativa < 40; tentativa++)
            {
                var p = transform.position + new Vector3(Random.Range(-0.5f, 0.5f) * area.x, 0f, Random.Range(-0.5f, 0.5f) * area.y);
                if (jogador)
                {
                    var d = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(jogador.position.x, 0f, jogador.position.z));
                    if (d < distanciaMinJogador || d > distanciaMaxJogador) continue;
                }
                bool perto = false;
                foreach (var c in Combatente.Todos)
                    if (c && Vector3.Distance(c.transform.position, p) < distanciaEntre + 2f) { perto = true; break; }
                if (perto) continue;
                return p;
            }
            return null;
        }

        InimigoBandido Criar(Vector3 p)
        {
            if (prefabs == null || prefabs.Length == 0) return null;
            var prefab = prefabs[Random.Range(0, prefabs.Length)];
            if (!prefab) return null;
            if (Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
            var go = Instantiate(prefab, p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            go.name = prefab.name + "_" + Time.frameCount + "_" + vivos.Count;
            var b = go.GetComponent<InimigoBandido>();
            if (b) vivos.Add(b);
            return b;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.9f, 0.5f, 0.2f);
            Gizmos.DrawWireCube(transform.position, new Vector3(area.x, 0.1f, area.y));
        }
    }
}
