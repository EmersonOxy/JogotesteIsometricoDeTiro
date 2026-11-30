using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PersonagemBase.EditorTools
{
    public static class AgachadoSetup
    {
        const string Pasta = "Assets/PersonagemBase/Animacoes/";
        public static void Configurar()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Pasta + "PersonagemBase.controller");
            var existente = ctrl.layers.FirstOrDefault(l => l.name == "Agachado");
            if (existente != null)
            {
                ConfigurarBracos(ctrl);
                return;
            }
            var avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/PersonagemBase/Modelos/PersonagemBase.fbx").OfType<Avatar>().First();
            var clips = PersonagemBaseSetup.ImportarClips(Pasta + "PersonagemBase_Agachado.fbx",
                new[] { "Agachado_Idle", "Agachado_Andar" }, avatar);
            ctrl.AddLayer("Agachado");
            var layers = ctrl.layers;
            var layer = layers[layers.Length - 1];
            // As mãos continuam disponíveis para armas e consumíveis.
            var mask = new AvatarMask { name = "Agachado - corpo e pernas" };
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
            {
                var parte = (AvatarMaskBodyPart)i;
                mask.SetHumanoidBodyPartActive(parte, parte == AvatarMaskBodyPart.Root || parte == AvatarMaskBodyPart.Body ||
                    parte == AvatarMaskBodyPart.Head || parte == AvatarMaskBodyPart.LeftLeg || parte == AvatarMaskBodyPart.RightLeg);
            }
            AssetDatabase.AddObjectToAsset(mask, ctrl);
            layer.avatarMask = mask;
            layer.defaultWeight = 0;
            var mistura = new BlendTree { name = "Passos agachados", blendType = BlendTreeType.Simple1D,
                blendParameter = "Velocidade", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(mistura, ctrl);
            mistura.AddChild(clips["Agachado_Idle"], 0);
            mistura.AddChild(clips["Agachado_Andar"], .72f);
            layer.stateMachine.defaultState = layer.stateMachine.AddState("Locomocao agachada");
            layer.stateMachine.defaultState.motion = mistura;
            ctrl.layers = layers;
            ConfigurarBracos(ctrl);
        }

        static void ConfigurarBracos(AnimatorController ctrl)
        {
            if (ctrl.layers.Any(l => l.name == "BracosAgachados")) return;
            ctrl.AddLayer("BracosAgachados");
            var layers = ctrl.layers;
            var layer = layers[layers.Length - 1];
            var mask = new AvatarMask { name = "Cotovelos agachados" };
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i,
                    i == (int)AvatarMaskBodyPart.LeftArm || i == (int)AvatarMaskBodyPart.RightArm);
            AssetDatabase.AddObjectToAsset(mask, ctrl);
            layer.avatarMask = mask;
            layer.defaultWeight = 0;
            var corpo = layers.First(l => l.name == "Agachado");
            var estado = layer.stateMachine.AddState("Bracos agachados");
            estado.motion = corpo.stateMachine.defaultState.motion;
            layer.stateMachine.defaultState = estado;
            ctrl.layers = layers;
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
        }
    }
}
