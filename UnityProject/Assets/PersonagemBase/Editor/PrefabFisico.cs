using UnityEditor;
using UnityEngine;

namespace PersonagemBase.EditorTools
{
    static class PrefabFisico
    {
        public static GameObject Salvar(GameObject raiz, string caminho)
        {
            var anterior = AssetDatabase.LoadAssetAtPath<GameObject>(caminho);
            if (anterior)
            {
                if (anterior.TryGetComponent<CaixaMadeira>(out var original) && raiz.TryGetComponent<CaixaMadeira>(out var caixa))
                    caixa.simularTabuas = original.simularTabuas;
                Preservar<ObjetoFisico>(anterior, raiz);
                Preservar<RagdollHumano>(anterior, raiz);
            }
            return PrefabUtility.SaveAsPrefabAsset(raiz, caminho);
        }

        static void Preservar<T>(GameObject anterior, GameObject raiz) where T : Component
        {
            if (anterior.TryGetComponent<T>(out var de) && raiz.TryGetComponent<T>(out var para))
                EditorUtility.CopySerialized(de, para);
        }
    }
}
