using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PersonagemBase.EditorTools
{
    /// <summary>
    /// Armas em camadas (como nos jogos AAA): pernas e quadril sempre da locomocao, bracos da camada da arma e a postura
    /// do tronco da arma como camada ADITIVA (Scripts/animar_tronco_armas.py -> PersonagemBase_ArmaTronco.fbx).
    ///  - mascaras das camadas "Rifle" e "Pistola": so bracos e dedos
    ///  - nova camada aditiva "Arma_Tronco" (Body + Head): Direct blend com PesoRifleBaixo, PesoRifleMira,
    ///    PesoPistolaPronta, PesoPistolaMira (o CombatePersonagem controla)
    ///  - remove a camada "Rifle_Corpo" (substituida pela aditiva)
    /// Roda sozinho ao recompilar (uma vez e so se o FBX existir); nao mexe na cena nem nos prefabs.
    /// (Tools > Personagem Base > Configurar Armas em Camadas para rodar na mao)
    /// </summary>
    public static class ArmasCamadas
    {
        const string Pasta = "Assets/PersonagemBase/Animacoes/";
        const string Fbx = Pasta + "PersonagemBase_ArmaTronco.fbx";
        static readonly string[] Nomes = { "Tronco_Neutro_Add", "Tronco_RifleBaixo_Add", "Tronco_RifleMira_Add",
                                           "Tronco_PistolaPronta_Add", "Tronco_PistolaMira_Add" };
        static readonly string[] Pesos = { "PesoRifleBaixo", "PesoRifleMira", "PesoPistolaPronta", "PesoPistolaMira" };

        [InitializeOnLoadMethod]
        static void Agendar() => EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorApplication.delayCall += () => { try { Configurar(); } catch (System.Exception e) { Debug.LogException(e); } };
        };

        [MenuItem("Tools/Personagem Base/Configurar Armas em Camadas")]
        public static void Configurar()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Pasta + "PersonagemBase.controller");
            if (!ctrl || ctrl.layers.Any(l => l.name == "Arma_Tronco")) return;
            if (AssetImporter.GetAtPath(Fbx) == null) return;
            var avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/PersonagemBase/Modelos/PersonagemBase.fbx").OfType<Avatar>().FirstOrDefault();
            if (!avatar) return;
            var clips = PersonagemBaseSetup.ImportarClips(Fbx, Nomes, avatar);

            // bracos so: Rifle e Pistola
            var bracos = AssetDatabase.LoadAssetAtPath<AvatarMask>(Pasta + "Mascara_Bracos_Arma.mask");
            if (!bracos)
            {
                bracos = new AvatarMask();
                for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                {
                    var p = (AvatarMaskBodyPart)i;
                    bracos.SetHumanoidBodyPartActive(p, p == AvatarMaskBodyPart.LeftArm || p == AvatarMaskBodyPart.RightArm ||
                        p == AvatarMaskBodyPart.LeftFingers || p == AvatarMaskBodyPart.RightFingers ||
                        p == AvatarMaskBodyPart.LeftHandIK || p == AvatarMaskBodyPart.RightHandIK);
                }
                AssetDatabase.CreateAsset(bracos, Pasta + "Mascara_Bracos_Arma.mask");
            }
            foreach (var p in Pesos)
                if (!ctrl.parameters.Any(x => x.name == p))
                    ctrl.AddParameter(new AnimatorControllerParameter { name = p, type = AnimatorControllerParameterType.Float, defaultFloat = 0f });

            var layers = ctrl.layers.Where(l => l.name != "Rifle_Corpo").ToArray();
            foreach (var l in layers)
                if (l.name == "Rifle" || l.name == "Pistola") l.avatarMask = bracos;
            ctrl.layers = layers;

            var tronco = new AvatarMask { name = "Tronco e cabeca (arma)" };
            for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
                tronco.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, i == (int)AvatarMaskBodyPart.Body || i == (int)AvatarMaskBodyPart.Head);
            AssetDatabase.AddObjectToAsset(tronco, ctrl);
            var arvore = new BlendTree { name = "Postura do tronco das armas", blendType = BlendTreeType.Direct };
            AssetDatabase.AddObjectToAsset(arvore, ctrl);
            var filhos = new ChildMotion[Pesos.Length];
            for (int i = 0; i < Pesos.Length; i++)
                filhos[i] = new ChildMotion { motion = clips[Nomes[i + 1]], directBlendParameter = Pesos[i], timeScale = 1f };
            arvore.children = filhos;
            ctrl.AddLayer("Arma_Tronco");
            layers = ctrl.layers;
            var nova = layers[layers.Length - 1];
            nova.avatarMask = tronco;
            nova.blendingMode = AnimatorLayerBlendingMode.Additive;
            nova.defaultWeight = 1f;
            var est = nova.stateMachine.AddState("Postura");
            est.motion = arvore;
            nova.stateMachine.defaultState = est;
            ctrl.layers = layers;
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[PersonagemBase] Armas em camadas: bracos (Rifle/Pistola) + tronco aditivo (Arma_Tronco)");
        }
    }
}
