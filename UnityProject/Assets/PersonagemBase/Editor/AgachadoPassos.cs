using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PersonagemBase.EditorTools
{
    /// <summary>
    /// Agachado em 8 direcoes (Scripts/animar_passos_dir.py -- agachado): a camada "PassosDirecionais" passa a
    /// escolher, pelo parametro AgachadoPeso (0 em pe, 1 agachado), entre os passos em pe e os passos agachados.
    /// Roda sozinho ao abrir/recompilar a Unity (uma vez, depois das camadas de passos e quando o FBX existir);
    /// nao mexe na cena nem nos prefabs.
    /// </summary>
    public static class AgachadoPassos
    {
        const string Pasta = "Assets/PersonagemBase/Animacoes/";
        const string Fbx = Pasta + "PersonagemBase_Agachado_Passos.fbx";
        static readonly string[] Dirs = { "F", "FD", "D", "TD", "T", "TE", "E", "FE" };
        const float Vel = 0.72f;

        [InitializeOnLoadMethod]
        static void Agendar() => EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorApplication.delayCall += () => { try { Configurar(); } catch (System.Exception e) { Debug.LogException(e); } };
        };

        [MenuItem("Tools/Personagem Base/Configurar Agachado 8 Direcoes")]
        public static void Configurar()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Pasta + "PersonagemBase.controller");
            if (!ctrl || ctrl.parameters.Any(p => p.name == "AgachadoPeso")) return;
            if (AssetImporter.GetAtPath(Fbx) == null) return;
            var layers = ctrl.layers;
            var camada = layers.FirstOrDefault(l => l.name == "PassosDirecionais");
            if (camada == null || !camada.stateMachine.defaultState) return;
            var avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/PersonagemBase/Modelos/PersonagemBase.fbx").OfType<Avatar>().FirstOrDefault();
            if (!avatar) return;
            var nomes = new[] { "Agachado_Passo_Parado" }.Concat(Dirs.Select(d => "Agachado_Passo_" + d)).ToArray();
            var clips = PersonagemBaseSetup.ImportarClips(Fbx, nomes, avatar);

            ctrl.AddParameter("AgachadoPeso", AnimatorControllerParameterType.Float);
            var agachado = new BlendTree { name = "Passos agachados 8 direcoes", blendType = BlendTreeType.FreeformDirectional2D,
                blendParameter = "MoveX", blendParameterY = "MoveZ", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(agachado, ctrl);
            // mesmas posicoes do blend em pe (MoveX/MoveZ chegam normalizados em 0.65)
            const float v = 0.65f, d = 0.65f * 0.7071f;
            agachado.AddChild(clips["Agachado_Passo_Parado"], Vector2.zero);
            agachado.AddChild(clips["Agachado_Passo_F"], new Vector2(0, v));
            agachado.AddChild(clips["Agachado_Passo_FD"], new Vector2(d, d));
            agachado.AddChild(clips["Agachado_Passo_D"], new Vector2(v, 0));
            agachado.AddChild(clips["Agachado_Passo_TD"], new Vector2(d, -d));
            agachado.AddChild(clips["Agachado_Passo_T"], new Vector2(0, -v));
            agachado.AddChild(clips["Agachado_Passo_TE"], new Vector2(-d, -d));
            agachado.AddChild(clips["Agachado_Passo_E"], new Vector2(-v, 0));
            agachado.AddChild(clips["Agachado_Passo_FE"], new Vector2(-d, d));

            var estado = camada.stateMachine.defaultState;
            var geral = new BlendTree { name = "Passos (em pe / agachado)", blendType = BlendTreeType.Simple1D,
                blendParameter = "AgachadoPeso", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(geral, ctrl);
            geral.AddChild(estado.motion, 0f);
            geral.AddChild(agachado, 1f);
            estado.motion = geral;
            EditorUtility.SetDirty(estado);
            ctrl.layers = layers;
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[PersonagemBase] Passos agachados em 8 direcoes configurados (parametro AgachadoPeso)");
        }
    }
}
