using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PersonagemBase.EditorTools
{
    public static class PassosDuranteAcao
    {
        const string Pasta = "Assets/PersonagemBase/Animacoes/";
        [InitializeOnLoadMethod]
        static void Agendar() => EditorApplication.delayCall += Configurar;

        public static void Configurar()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Pasta + "PersonagemBase.controller");
            if (!ctrl || ctrl.layers.Any(l => l.name == "PassosDuranteAcao")) return;
            var andar = ctrl.animationClips.FirstOrDefault(c => c.name == "Andar");
            if (!andar) return;
            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(Pasta + "PassosPernas.mask");
            if (!mask)
            {
                mask = new AvatarMask();
                for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                    mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, i == (int)AvatarMaskBodyPart.LeftLeg || i == (int)AvatarMaskBodyPart.RightLeg);
                AssetDatabase.CreateAsset(mask, Pasta + "PassosPernas.mask");
            }
            ctrl.AddLayer("PassosDuranteAcao");
            var layers = ctrl.layers;
            var layer = layers[layers.Length-1];
            layer.avatarMask = mask;
            layer.defaultWeight = 0;
            var passo = layer.stateMachine.AddState("Passo lento");
            passo.motion = andar;
            passo.speed = .48f;
            layer.stateMachine.defaultState = passo;
            ctrl.layers = layers;
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssetIfDirty(ctrl);
        }
    }
}
