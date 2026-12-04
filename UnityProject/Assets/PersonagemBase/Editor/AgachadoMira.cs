using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PersonagemBase.EditorTools
{
    /// <summary>
    /// Mirando agachado (Scripts/animar_agachado_mira.py): a camada "Agachado" passa a escolher, pelo parametro
    /// AgachadoMira, entre o agachado normal (0), mirando com rifle (1) e mirando com pistola (2). Pernas agachadas
    /// e tronco de pe na postura de mira de cada arma. Os bracos continuam vindo das camadas das armas.
    /// Roda sozinho ao abrir/recompilar a Unity (uma vez); nao mexe na cena nem nos prefabs.
    /// </summary>
    public static class AgachadoMira
    {
        const string Pasta = "Assets/PersonagemBase/Animacoes/";
        const string Fbx = Pasta + "PersonagemBase_Agachado_Mira.fbx";
        static readonly string[] Nomes = { "Agachado_Mira_Rifle_Idle", "Agachado_Mira_Rifle_Andar",
                                           "Agachado_Mira_Pistola_Idle", "Agachado_Mira_Pistola_Andar" };

        [InitializeOnLoadMethod]
        static void Agendar() => EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            try { Configurar(); } catch (System.Exception e) { Debug.LogException(e); }
        };

        [MenuItem("Tools/Personagem Base/Configurar Mira Agachado")]
        public static void Configurar()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Pasta + "PersonagemBase.controller");
            if (!ctrl || ctrl.parameters.Any(p => p.name == "AgachadoMira")) return;
            if (AssetImporter.GetAtPath(Fbx) == null) return;
            var layers = ctrl.layers;
            var camada = layers.FirstOrDefault(l => l.name == "Agachado");
            if (camada == null || !camada.stateMachine.defaultState) return;
            var avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/PersonagemBase/Modelos/PersonagemBase.fbx").OfType<Avatar>().FirstOrDefault();
            if (!avatar) return;
            var clips = PersonagemBaseSetup.ImportarClips(Fbx, Nomes, avatar);

            ctrl.AddParameter("AgachadoMira", AnimatorControllerParameterType.Float);
            var estado = camada.stateMachine.defaultState;
            var normal = estado.motion;
            if (normal is BlendTree velho && velho.children.Length >= 2 && velho.children[1].threshold > 0.06f)
            {
                // o andar agachado entra inteiro logo (o RitmoAgachado cuida da velocidade)
                var f = velho.children;
                f[1].threshold = 0.05f;
                velho.children = f;
                EditorUtility.SetDirty(velho);
            }
            var geral = new BlendTree { name = "Agachado (normal / rifle / pistola)", blendType = BlendTreeType.Simple1D,
                blendParameter = "AgachadoMira", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(geral, ctrl);
            geral.AddChild(normal, 0f);
            geral.AddChild(Passos(ctrl, "Agachado mirando rifle", clips["Agachado_Mira_Rifle_Idle"], clips["Agachado_Mira_Rifle_Andar"]), 1f);
            geral.AddChild(Passos(ctrl, "Agachado mirando pistola", clips["Agachado_Mira_Pistola_Idle"], clips["Agachado_Mira_Pistola_Andar"]), 2f);
            estado.motion = geral;
            EditorUtility.SetDirty(estado);
            ctrl.layers = layers;
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[PersonagemBase] Mira agachado configurada na camada Agachado (parametro AgachadoMira)");
        }

        static BlendTree Passos(AnimatorController ctrl, string nome, Motion parado, Motion andar)
        {
            var t = new BlendTree { name = nome, blendType = BlendTreeType.Simple1D, blendParameter = "Velocidade", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(t, ctrl);
            t.AddChild(parado, 0f);
            t.AddChild(andar, 0.05f);
            return t;
        }
    }
}
