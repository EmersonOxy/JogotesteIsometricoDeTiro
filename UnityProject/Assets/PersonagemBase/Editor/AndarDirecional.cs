using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PersonagemBase.EditorTools
{
    /// <summary>
    /// Passos em 8 direcoes tambem na velocidade de andar (1.4 m/s; Scripts/animar_passos_dir.py -- andar):
    /// adiciona um segundo anel ao blend "Passos 8 direcoes" (o primeiro anel e o passo lento de 0.65 m/s).
    /// O ControleJogador manda MoveX/MoveZ com o tamanho da velocidade (0.65 a 1.4).
    /// Roda sozinho ao abrir/recompilar a Unity (uma vez e so se o FBX existir); nao mexe na cena nem nos prefabs.
    /// </summary>
    public static class AndarDirecional
    {
        const string Pasta = "Assets/PersonagemBase/Animacoes/";
        const string Fbx = Pasta + "PersonagemBase_Passos_Andar.fbx";
        static readonly string[] Dirs = { "F", "FD", "D", "TD", "T", "TE", "E", "FE" };

        [InitializeOnLoadMethod]
        static void Agendar() => EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            EditorApplication.delayCall += () => { try { Configurar(); } catch (System.Exception e) { Debug.LogException(e); } };
        };

        [MenuItem("Tools/Personagem Base/Configurar Passos Andando 8 Direcoes")]
        public static void Configurar()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Pasta + "PersonagemBase.controller");
            if (!ctrl || AssetImporter.GetAtPath(Fbx) == null) return;
            var arvore = AssetDatabase.LoadAllAssetsAtPath(Pasta + "PersonagemBase.controller").OfType<BlendTree>()
                .FirstOrDefault(b => b.name == "Passos 8 direcoes");
            if (!arvore || arvore.children.Any(c => c.motion && c.motion.name.StartsWith("Passo_Andar_"))) return;
            var avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/PersonagemBase/Modelos/PersonagemBase.fbx").OfType<Avatar>().FirstOrDefault();
            if (!avatar) return;
            var clips = PersonagemBaseSetup.ImportarClips(Fbx, Dirs.Select(d => "Passo_Andar_" + d).ToArray(), avatar);
            const float v = 1.4f, d = 1.4f * 0.7071f;
            var pos = new[] { new Vector2(0, v), new Vector2(d, d), new Vector2(v, 0), new Vector2(d, -d),
                              new Vector2(0, -v), new Vector2(-d, -d), new Vector2(-v, 0), new Vector2(-d, d) };
            for (int i = 0; i < Dirs.Length; i++) arvore.AddChild(clips["Passo_Andar_" + Dirs[i]], pos[i]);
            EditorUtility.SetDirty(arvore);
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[PersonagemBase] Passos andando em 8 direcoes adicionados (1.4 m/s)");
        }
    }
}
