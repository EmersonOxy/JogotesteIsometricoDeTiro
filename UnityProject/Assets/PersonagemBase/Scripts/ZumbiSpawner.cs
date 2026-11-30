using System.Collections.Generic;
using UnityEngine;

namespace PersonagemBase
{
    /// <summary>
    /// Cria zumbis automaticamente pelo mapa: em pontos aleatorios da area, longe do jogador (mas nao longe demais),
    /// ate um maximo de zumbis vivos. Os zumbis saem do chao e, quando morrem, afundam e somem depois de um tempo.
    /// </summary>
    public class ZumbiSpawner : MonoBehaviour
    {
        public GameObject prefabZumbi;
        [Tooltip("Moedas que os zumbis soltam ao morrer (vazio = usa o que estiver no prefab do zumbi)")]
        public GameObject dropMoedas;
        public Transform jogador;

        [Header("Quantidade")]
        public int maxVivos = 6;
        [Tooltip("Zumbis criados logo no inicio")]
        public int iniciais = 2;
        [Tooltip("Segundos entre um zumbi e outro")]
        public float intervalo = 6f;

        [Header("Onde")]
        [Tooltip("Tamanho da area de spawn (m), centrada neste objeto")]
        public Vector2 area = new Vector2(40f, 40f);
        public float distanciaMinJogador = 8f;
        public float distanciaMaxJogador = 20f;
        public float distanciaEntreZumbis = 2f;

        [Header("Zumbis criados")]
        [Tooltip("Segundos caido antes de afundar e sumir")]
        public float sumirDepoisDe = 6f;
        public bool nascerDoChao = true;

        readonly List<InimigoZumbi> vivos = new List<InimigoZumbi>();
        float tempo;

        public int Vivos => vivos.Count;

        void Start()
        {
            if (!jogador)
            {
                var j = FindAnyObjectByType<ControleJogador>();
                if (j) jogador = j.transform;
            }
            for (int i = 0; i < iniciais; i++) Criar();
        }

        void Update()
        {
            vivos.RemoveAll(z => !z || z.Morto);
            tempo += Time.deltaTime;
            if (tempo >= intervalo)
            {
                tempo = 0f;
                if (vivos.Count < maxVivos) Criar();
            }
        }

        /// <summary>Cria um zumbi num ponto livre. Retorna null se nao achou lugar.</summary>
        public InimigoZumbi Criar()
        {
            if (!prefabZumbi) return null;
            var outros = FindObjectsByType<InimigoZumbi>();
            for (int tentativa = 0; tentativa < 30; tentativa++)
            {
                var p = transform.position + new Vector3(Random.Range(-0.5f, 0.5f) * area.x, 0f, Random.Range(-0.5f, 0.5f) * area.y);
                if (jogador)
                {
                    var d = Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(jogador.position.x, 0f, jogador.position.z));
                    if (d < distanciaMinJogador || d > distanciaMaxJogador) continue;
                }
                bool perto = false;
                foreach (var o in outros)
                    if (o && !o.Morto && Vector3.Distance(o.transform.position, p) < distanciaEntreZumbis) { perto = true; break; }
                if (perto) continue;
                // altura do chao
                if (Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore))
                    p.y = hit.point.y;
                var olhar = jogador ? jogador.position - p : Vector3.forward;
                olhar.y = 0f;
                var go = Instantiate(prefabZumbi, p, Quaternion.LookRotation(olhar.sqrMagnitude > 0.01f ? olhar : Vector3.forward));
                go.name = "Zumbi_" + Time.frameCount;
                var z = go.GetComponent<InimigoZumbi>();
                if (z)
                {
                    z.voltarDepoisDe = 0f;
                    z.sumirDepoisDe = sumirDepoisDe;
                    z.nascerAoSurgir = nascerDoChao;
                    if (dropMoedas) z.dropMoedas = dropMoedas;
                    if (jogador) z.alvo = jogador;
                    vivos.Add(z);
                }
                return z;
            }
            return null;
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0.4f, 0.9f, 0.3f);
            Gizmos.DrawWireCube(transform.position, new Vector3(area.x, 0.1f, area.y));
        }
    }
}
