using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PersonagemBase.EditorTools
{
    /// <summary>
    /// Correr/andar com o rifle: a camada "Rifle" mexia tambem no quadril e na coluna (Root + Body da mascara), entao
    /// correndo o quadril ficava parado na pose do rifle enquanto as pernas corriam (corpo duro, pes flutuando/afundando).
    ///  - Mascara_Rifle passa a ter so cabeca e bracos
    ///  - nova camada "Rifle_Corpo" (sincronizada com a "Rifle", so Root + Body) que o CombatePersonagem liga apenas
    ///    mirando/atirando com o rifle em pe (a pose de tiro de lado continua igual)
    /// Roda sozinho ao abrir/recompilar a Unity (uma vez); nao mexe na cena nem nos prefabs.
    /// </summary>
    public static class RifleCorpo
    {
        const string Pasta = "Assets/PersonagemBase/Animacoes/";

        [InitializeOnLoadMethod]
        static void Agendar() => EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            try { Configurar(); } catch (System.Exception e) { Debug.LogException(e); }
        };

        [MenuItem("Tools/Personagem Base/Configurar Rifle (corpo so mirando)")]
        public static void Configurar()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Pasta + "PersonagemBase.controller");
            if (!ctrl || ctrl.layers.Any(l => l.name == "Rifle_Corpo")) return;
            var layers = ctrl.layers;
            int iRifle = System.Array.FindIndex(layers, l => l.name == "Rifle");
            if (iRifle < 0) return;
            var mascara = layers[iRifle].avatarMask;
            if (mascara)
            {
                mascara.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Root, false);
                mascara.SetHumanoidBodyPartActive(AvatarMaskBodyPart.Body, false);
                EditorUtility.SetDirty(mascara);
            }
            var corpo = new AvatarMask { name = "Rifle - quadril e coluna" };
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                corpo.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i,
                    i == (int)AvatarMaskBodyPart.Root || i == (int)AvatarMaskBodyPart.Body);
            AssetDatabase.AddObjectToAsset(corpo, ctrl);
            ctrl.AddLayer("Rifle_Corpo");
            layers = ctrl.layers;
            var novo = layers[layers.Length - 1];
            novo.avatarMask = corpo;
            novo.defaultWeight = 0f;
            novo.syncedLayerIndex = iRifle;
            novo.blendingMode = AnimatorLayerBlendingMode.Override;
            ctrl.layers = layers;
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[PersonagemBase] Rifle: quadril/coluna so mirando (camada Rifle_Corpo)");
        }
    }
}
