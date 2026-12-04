using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PersonagemBase.EditorTools
{
    /// <summary>
    /// Camadas das pernas para andar mirando em 8 direcoes e girar no lugar (Scripts/animar_passos_dir.py).
    /// Roda sozinho quando a Unity abre/recompila (so uma vez: se as camadas ja existem, nao faz nada).
    /// Nao mexe na cena nem nos prefabs.
    ///  - "PassosDirecionais": blend 2D (MoveX = lado, MoveZ = frente, em m/s no espaco do personagem)
    ///  - "PassosGiro": blend 1D por GiroPe (-1 girando para a direita, +1 para a esquerda)
    /// O ControleJogador liga o peso de cada camada.
    /// </summary>
    public static class PassosDirecionais
    {
        const string Pasta = "Assets/PersonagemBase/Animacoes/";
        const string Fbx = Pasta + "PersonagemBase_Passos.fbx";
        static readonly string[] Nomes = { "Passo_Parado", "Passo_F", "Passo_FD", "Passo_D", "Passo_TD", "Passo_T",
                                           "Passo_TE", "Passo_E", "Passo_FE", "Girar_Esquerda", "Girar_Direita" };
        const float Vel = 0.65f;

        [InitializeOnLoadMethod]
        static void Agendar() => EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            try { Configurar(); } catch (System.Exception e) { Debug.LogException(e); }
        };

        [MenuItem("Tools/Personagem Base/Configurar Passos Direcionais")]
        public static void Configurar()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Pasta + "PersonagemBase.controller");
            if (!ctrl || ctrl.layers.Any(l => l.name == "PassosDirecionais")) return;
            if (AssetImporter.GetAtPath(Fbx) == null) return;
            var avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/PersonagemBase/Modelos/PersonagemBase.fbx").OfType<Avatar>().FirstOrDefault();
            if (!avatar) return;
            var clips = PersonagemBaseSetup.ImportarClips(Fbx, Nomes, avatar);

            foreach (var p in new[] { "MoveX", "MoveZ", "GiroPe" })
                if (!ctrl.parameters.Any(x => x.name == p)) ctrl.AddParameter(p, AnimatorControllerParameterType.Float);

            var mask = AssetDatabase.LoadAssetAtPath<AvatarMask>(Pasta + "PassosPernas.mask");
            if (!mask)
            {
                mask = new AvatarMask();
                for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                    mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, i == (int)AvatarMaskBodyPart.LeftLeg || i == (int)AvatarMaskBodyPart.RightLeg);
                AssetDatabase.CreateAsset(mask, Pasta + "PassosPernas.mask");
            }

            // ---- 8 direcoes
            var dir = new BlendTree { name = "Passos 8 direcoes", blendType = BlendTreeType.FreeformDirectional2D,
                blendParameter = "MoveX", blendParameterY = "MoveZ", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(dir, ctrl);
            dir.AddChild(clips["Passo_Parado"], Vector2.zero);
            float d = Vel * 0.7071f;
            dir.AddChild(clips["Passo_F"], new Vector2(0, Vel));
            dir.AddChild(clips["Passo_FD"], new Vector2(d, d));
            dir.AddChild(clips["Passo_D"], new Vector2(Vel, 0));
            dir.AddChild(clips["Passo_TD"], new Vector2(d, -d));
            dir.AddChild(clips["Passo_T"], new Vector2(0, -Vel));
            dir.AddChild(clips["Passo_TE"], new Vector2(-d, -d));
            dir.AddChild(clips["Passo_E"], new Vector2(-Vel, 0));
            dir.AddChild(clips["Passo_FE"], new Vector2(-d, d));
            Camada(ctrl, "PassosDirecionais", mask, dir);

            // ---- girar no lugar
            var giro = new BlendTree { name = "Girar no lugar", blendType = BlendTreeType.Simple1D,
                blendParameter = "GiroPe", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(giro, ctrl);
            giro.AddChild(clips["Girar_Direita"], -1f);
            giro.AddChild(clips["Passo_Parado"], 0f);
            giro.AddChild(clips["Girar_Esquerda"], 1f);
            Camada(ctrl, "PassosGiro", mask, giro);

            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[PersonagemBase] Camadas PassosDirecionais e PassosGiro criadas no PersonagemBase.controller");
        }

        static void Camada(AnimatorController ctrl, string nome, AvatarMask mask, Motion motion)
        {
            ctrl.AddLayer(nome);
            var layers = ctrl.layers;
            var layer = layers[layers.Length - 1];
            layer.avatarMask = mask;
            layer.defaultWeight = 0f;
            var estado = layer.stateMachine.AddState(nome);
            estado.motion = motion;
            layer.stateMachine.defaultState = estado;
            ctrl.layers = layers;
        }
    }
}
