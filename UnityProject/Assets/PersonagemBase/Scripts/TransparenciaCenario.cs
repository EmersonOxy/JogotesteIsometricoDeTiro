using System.Collections.Generic;
using UnityEngine;

namespace PersonagemBase
{
    // Só troca os materiais das malhas de cenário que cruzam o corredor de visão.
    sealed class TransparenciaCenario : MonoBehaviour
    {
        readonly Dictionary<MeshRenderer, Material[]> alterados = new();
        readonly Dictionary<(Material, bool), Material> variantes = new();
        readonly List<MeshRenderer> remover = new();
        readonly HashSet<MeshRenderer> candidatos = new();
        MeshRenderer[] cena;
        float renovar;
        Shader shader;

        public void Atualizar(CameraIsometrica cameraIso)
        {
            var alvo = cameraIso.alvo;
            if (!cameraIso.abrirVisao || cameraIso.opacidadeCentral >= 1 || !alvo) { Restaurar(); return; }
            var centro = alvo.position + cameraIso.deslocamentoAlvo;
            float raio = Mathf.Max(.05f, cameraIso.raioAbertura);
            Shader.SetGlobalVector("_VisaoAbertura", new Vector4(raio, cameraIso.suavidadeBorda, cameraIso.opacidadeCentral, 0));
            if (!shader) shader = Resources.Load<Shader>("CenarioTranslucido");
            if (!shader) { Restaurar(); return; }
            if (cena == null || Time.unscaledTime >= renovar)
            {
                cena = FindObjectsByType<MeshRenderer>();
                renovar = Time.unscaledTime + 1;
            }

            Vector3 linha = centro - transform.position;
            Shader.SetGlobalVector("_VisaoCentro", centro);
            Shader.SetGlobalVector("_VisaoOrigem", transform.position);
            Ray linhaDeVisao = new Ray(transform.position, linha.normalized);
            candidatos.Clear();
            foreach (var r in cena)
            {
                if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                Bounds b = r.bounds;
                if (b.max.y < alvo.position.y + .12f) continue;
                b.Expand(2f * raio);
                if (!b.IntersectRay(linhaDeVisao, out float distancia) || distancia > linha.magnitude) continue;
                if (r.transform.IsChildOf(alvo) || r.GetComponentInParent<Combatente>() ||
                    r.GetComponentInParent<ItemChao>() || r.GetComponentInParent<Respingos>() ||
                    r.GetComponent<MarcaSangue>()) continue;
                candidatos.Add(r);
                if (alterados.ContainsKey(r)) continue;
                var originais = r.sharedMaterials;
                var novos = (Material[])originais.Clone();
                bool pequeno = r.bounds.size.magnitude < 2.6f;
                bool mudou = false;
                for (int i = 0; i < novos.Length; i++)
                {
                    var m = novos[i];
                    if (!m || m.renderQueue > 2500 || (!m.HasProperty("_BaseMap") && !m.HasProperty("_MainTex"))) continue;
                    var chave = (m, pequeno);
                    if (!variantes.TryGetValue(chave, out var v))
                    {
                        v = new Material(shader);
                        string mapa = m.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
                        v.mainTexture = m.GetTexture(mapa);
                        v.mainTextureOffset = m.GetTextureOffset(mapa);
                        v.mainTextureScale = m.GetTextureScale(mapa);
                        v.color = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.color : Color.white;
                        v.SetFloat("_Inteiro", pequeno ? 1 : 0);
                        variantes.Add(chave, v);
                    }
                    novos[i] = v;
                    mudou = true;
                }
                if (mudou) { alterados.Add(r, originais); r.sharedMaterials = novos; }
            }
            remover.Clear();
            foreach (var par in alterados)
                if (!candidatos.Contains(par.Key)) remover.Add(par.Key);
            foreach (var r in remover)
            {
                if (r) r.sharedMaterials = alterados[r];
                alterados.Remove(r);
            }
        }

        public void Restaurar()
        {
            foreach (var par in alterados) if (par.Key) par.Key.sharedMaterials = par.Value;
            alterados.Clear();
        }

        void OnDestroy()
        {
            Restaurar();
            foreach (var v in variantes.Values) Destroy(v);
        }
    }
}
