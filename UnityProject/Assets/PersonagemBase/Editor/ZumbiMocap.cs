using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PersonagemBase.EditorTools
{
    /// <summary>
    /// Zumbis com capturas reais (Quaternius UAL, CC0): parado + andando num blend (parametro Mov 0..1, ritmo
    /// RitmoZumbi), surgir do chao (gatilho Surgir) e variacoes por zumbi (Espelho = espelhado, Fase = ponto do ciclo).
    /// O "Nascimento" (levantar depois de cair) continua o mesmo. Roda sozinho ao recompilar (uma vez);
    /// nao mexe na cena nem nos prefabs.
    /// </summary>
    public static class ZumbiMocap
    {
        const string Controller = "Assets/PersonagemBase/Animacoes/Zumbi.controller";

        [InitializeOnLoadMethod]
        static void Agendar() => EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorApplication.delayCall += () => { try { Configurar(); } catch (System.Exception e) { Debug.LogException(e); } };
        };

        [MenuItem("Tools/Personagem Base/Configurar Zumbis (Mocap)")]
        public static void Configurar()
        {
            Base();
            Ataques();
        }

        /// <summary>Ataque: sorteia entre arranhar (0) e morder (1) pelo parametro TipoAtaque.</summary>
        static void Ataques()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (!ctrl || ctrl.parameters.Any(p => p.name == "TipoAtaque")) return;
            if (AssetImporter.GetAtPath("Assets/PersonagemBase/Animacoes/PersonagemBase_Mocap.fbx") == null) return;
            var avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/PersonagemBase/Modelos/PersonagemBase.fbx").OfType<Avatar>().FirstOrDefault();
            if (!avatar) return;
            var clips = MocapSetup.ImportarTudo(avatar);
            if (!clips.ContainsKey("Mocap_Zumbi_Arranhar") || !clips.ContainsKey("Mocap_Zumbi_Morder")) return;
            var layers = ctrl.layers;
            var ataque = layers[0].stateMachine.states.Select(x => x.state).FirstOrDefault(x => x.name == "Ataque");
            if (!ataque) return;
            ctrl.AddParameter(new AnimatorControllerParameter { name = "TipoAtaque", type = AnimatorControllerParameterType.Float, defaultFloat = 0f });
            var arvore = new BlendTree { name = "Zumbi ataques", blendType = BlendTreeType.Simple1D,
                blendParameter = "TipoAtaque", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(arvore, ctrl);
            arvore.AddChild(clips["Mocap_Zumbi_Arranhar"], 0f);
            arvore.AddChild(clips["Mocap_Zumbi_Morder"], 1f);
            ataque.motion = arvore;
            ataque.mirrorParameterActive = true;
            ataque.mirrorParameter = "Espelho";
            ctrl.layers = layers;
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[PersonagemBase] Zumbis: ataques arranhar/morder (TipoAtaque)");
        }

        static void Base()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (!ctrl || ctrl.parameters.Any(p => p.name == "Surgir")) return;
            if (AssetImporter.GetAtPath("Assets/PersonagemBase/Animacoes/PersonagemBase_Mocap.fbx") == null) return;
            var avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/PersonagemBase/Modelos/PersonagemBase.fbx").OfType<Avatar>().FirstOrDefault();
            if (!avatar) return;
            var clips = MocapSetup.ImportarTudo(avatar);
            if (!clips.ContainsKey("Mocap_Zumbi_Andar") || !clips.ContainsKey("Mocap_Zumbi_Levantar")) return;

            ctrl.AddParameter(new AnimatorControllerParameter { name = "Mov", type = AnimatorControllerParameterType.Float, defaultFloat = 0f });
            ctrl.AddParameter(new AnimatorControllerParameter { name = "RitmoZumbi", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            ctrl.AddParameter(new AnimatorControllerParameter { name = "Fase", type = AnimatorControllerParameterType.Float, defaultFloat = 0f });
            ctrl.AddParameter("Espelho", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("Surgir", AnimatorControllerParameterType.Trigger);

            var layers = ctrl.layers;
            var sm = layers[0].stateMachine;
            var andar = sm.states.Select(s => s.state).FirstOrDefault(s => s.name == "Andar");
            if (!andar) return;
            var arvore = new BlendTree { name = "Zumbi parado / andando", blendType = BlendTreeType.Simple1D,
                blendParameter = "Mov", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(arvore, ctrl);
            arvore.AddChild(clips["Mocap_Zumbi_Idle"], 0f);
            arvore.AddChild(clips["Mocap_Zumbi_Andar"], 1f);
            andar.motion = arvore;
            andar.speedParameterActive = true;
            andar.speedParameter = "RitmoZumbi";
            andar.mirrorParameterActive = true;
            andar.mirrorParameter = "Espelho";
            andar.cycleOffsetParameterActive = true;
            andar.cycleOffsetParameter = "Fase";

            var surgir = sm.AddState("Surgir", new Vector3(250, 280));
            surgir.motion = clips["Mocap_Zumbi_Levantar"];
            surgir.mirrorParameterActive = true;
            surgir.mirrorParameter = "Espelho";
            var t = sm.AddAnyStateTransition(surgir);
            t.AddCondition(AnimatorConditionMode.If, 0, "Surgir");
            t.canTransitionToSelf = false;
            t.hasFixedDuration = true;
            t.duration = 0f;
            var volta = surgir.AddTransition(andar);
            volta.hasExitTime = true;
            volta.exitTime = 0.94f;
            volta.hasFixedDuration = true;
            volta.duration = 0.3f;
            ctrl.layers = layers;
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[PersonagemBase] Zumbis: andar/parado e surgir do chao com capturas, com variacoes");
        }
    }
}
