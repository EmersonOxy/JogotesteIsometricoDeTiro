using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PersonagemBase.EditorTools
{
    /// <summary>
    /// Capturas de movimento reais (Scripts/retarget_mocap.py -> PersonagemBase_Mocap.fbx) no lugar das animacoes
    /// feitas por script:
    ///  - corrida (blend "Corrida"): Correr -> Mocap_Correr (Mixamo, 2.67 m/s)
    ///  - agachado parado/andando: Agachado_Idle/Agachado_Andar -> Mocap_Agachado_Idle/Mocap_Agachado_F
    ///  - passos agachados em 8 direcoes: frente/tras/esquerda/direita da captura (as diagonais a Unity mistura)
    ///  - entrar/sair do agachado: estados na camada Agachado (gatilhos AgacharEntrar / AgacharSair)
    /// Roda sozinho ao abrir/recompilar a Unity (cada parte so uma vez); nao mexe na cena nem nos prefabs.
    /// </summary>
    public static class MocapSetup
    {
        const string Pasta = "Assets/PersonagemBase/Animacoes/";
        const string Fbx = Pasta + "PersonagemBase_Mocap.fbx";
        internal static readonly string[] Nomes = { "Mocap_Correr", "Mocap_Sprint", "Mocap_Agachado_Idle", "Mocap_Agachado_F",
            "Mocap_Agachado_T", "Mocap_Agachado_E", "Mocap_Agachado_D", "Mocap_Agachado_Entrar", "Mocap_Agachado_Sair",
            "Mocap_Pistola_Mirar", "Mocap_CorrerTras_Parar", "Mocap_CorrerTras_Virar",
            "Mocap_Andar_A", "Mocap_Andar_B", "Mocap_Andar_C",
            "Mocap_Zumbi_Idle", "Mocap_Zumbi_Andar", "Mocap_Zumbi_Correr", "Mocap_Zumbi_Arranhar", "Mocap_Zumbi_Morder",
            "Mocap_Zumbi_Levantar", "Mocap_Zumbi_Andar_100STYLE", "Mocap_Zumbi_Idle_100STYLE", "Mocap_Zumbi_Correr_100STYLE" };
        internal static readonly string[] SemLoop = { "Mocap_Agachado_Entrar", "Mocap_Agachado_Sair", "Mocap_CorrerTras_Parar",
            "Mocap_CorrerTras_Virar", "Mocap_Zumbi_Arranhar", "Mocap_Zumbi_Morder", "Mocap_Zumbi_Levantar" };

        /// <summary>Importa todas as capturas do FBX (com os loops certos) e devolve os clips por nome.</summary>
        internal static System.Collections.Generic.Dictionary<string, AnimationClip> ImportarTudo(Avatar avatar)
        {
            var clips = PersonagemBaseSetup.ImportarClips(Fbx, Nomes, avatar);
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            var lista = imp.clipAnimations;
            bool mudou = false;
            for (int i = 0; i < lista.Length; i++)
                if (SemLoop.Contains(lista[i].name) && lista[i].loopTime) { lista[i].loopTime = false; mudou = true; }
            if (!mudou) return clips;
            imp.clipAnimations = lista;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__"))
                .ToDictionary(c => c.name, c => c);
        }

        [InitializeOnLoadMethod]
        static void Agendar() => EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            // depois das outras configuracoes (passos, agachado mirando)
            EditorApplication.delayCall += () => EditorApplication.delayCall += () =>
            { try { Configurar(); } catch (System.Exception e) { Debug.LogException(e); } };
        };

        [MenuItem("Tools/Personagem Base/Configurar Capturas (Mocap)")]
        public static void Configurar()
        {
            try { AgachadoDirecional(); } catch (System.Exception e) { Debug.LogException(e); }
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Pasta + "PersonagemBase.controller");
            if (!ctrl || AssetImporter.GetAtPath(Fbx) == null) return;
            var arvores = AssetDatabase.LoadAllAssetsAtPath(Pasta + "PersonagemBase.controller").OfType<BlendTree>().ToArray();
            bool falta = arvores.Any(b => b.children.Any(c => c.motion && (c.motion.name == "Correr" || c.motion.name == "Agachado_Idle"
                                                                                || c.motion.name == "Agachado_Passo_F")))
                         || !ctrl.parameters.Any(p => p.name == "AgacharEntrar");
            if (!falta) return;
            var avatar = AssetDatabase.LoadAllAssetsAtPath("Assets/PersonagemBase/Modelos/PersonagemBase.fbx").OfType<Avatar>().FirstOrDefault();
            if (!avatar) return;
            var clips = PersonagemBaseSetup.ImportarClips(Fbx, Nomes, avatar);
            // transicoes (entrar/sair/virar) nao repetem
            var imp = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            var lista = imp.clipAnimations;
            bool mudouImp = false;
            for (int i = 0; i < lista.Length; i++)
                if (SemLoop.Contains(lista[i].name) && lista[i].loopTime) { lista[i].loopTime = false; mudouImp = true; }
            if (mudouImp)
            {
                imp.clipAnimations = lista;
                imp.SaveAndReimport();
                clips = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__"))
                    .ToDictionary(c => c.name, c => c);
            }

            foreach (var bt in arvores)
            {
                var filhos = bt.children;
                bool mudou = false;
                for (int i = 0; i < filhos.Length; i++)
                {
                    var n = filhos[i].motion ? filhos[i].motion.name : "";
                    if (n == "Correr") { filhos[i].motion = clips["Mocap_Correr"]; mudou = true; }
                    else if (n == "Agachado_Idle") { filhos[i].motion = clips["Mocap_Agachado_Idle"]; mudou = true; }
                    else if (n == "Agachado_Andar") { filhos[i].motion = clips["Mocap_Agachado_F"]; mudou = true; }
                }
                if (bt.name == "Passos agachados 8 direcoes" && filhos.Any(c => c.motion && c.motion.name.StartsWith("Agachado_Passo_")))
                {
                    // a captura tem frente/tras a 0.73 m/s e lados a 0.49 m/s: os lados tocam mais rapido (mesma velocidade)
                    const float v = 0.65f;
                    filhos = new[]
                    {
                        Filho(clips["Mocap_Agachado_Idle"], Vector2.zero, 1f),
                        Filho(clips["Mocap_Agachado_F"], new Vector2(0, v), 1f),
                        Filho(clips["Mocap_Agachado_T"], new Vector2(0, -v), 1f),
                        Filho(clips["Mocap_Agachado_D"], new Vector2(v, 0), 0.73f / 0.49f),
                        Filho(clips["Mocap_Agachado_E"], new Vector2(-v, 0), 0.73f / 0.49f),
                    };
                    mudou = true;
                }
                if (mudou) { bt.children = filhos; EditorUtility.SetDirty(bt); }
            }

            // entrar / sair do agachado
            if (!ctrl.parameters.Any(p => p.name == "AgacharEntrar"))
            {
                ctrl.AddParameter("AgacharEntrar", AnimatorControllerParameterType.Trigger);
                ctrl.AddParameter("AgacharSair", AnimatorControllerParameterType.Trigger);
                var layers = ctrl.layers;
                var camada = layers.FirstOrDefault(l => l.name == "Agachado");
                if (camada != null && camada.stateMachine.defaultState)
                {
                    var sm = camada.stateMachine;
                    var normal = sm.defaultState;
                    var entrar = sm.AddState("Entrar agachado");
                    entrar.motion = clips["Mocap_Agachado_Entrar"];
                    var sair = sm.AddState("Sair do agachado");
                    sair.motion = clips["Mocap_Agachado_Sair"];
                    var t1 = sm.AddAnyStateTransition(entrar);
                    t1.AddCondition(AnimatorConditionMode.If, 0, "AgacharEntrar");
                    t1.duration = .08f; t1.hasFixedDuration = true; t1.canTransitionToSelf = false;
                    var t2 = entrar.AddTransition(normal);
                    t2.hasExitTime = true; t2.exitTime = .85f; t2.duration = .15f; t2.hasFixedDuration = true;
                    var t3 = sm.AddAnyStateTransition(sair);
                    t3.AddCondition(AnimatorConditionMode.If, 0, "AgacharSair");
                    t3.duration = .08f; t3.hasFixedDuration = true; t3.canTransitionToSelf = false;
                    var t4 = sair.AddTransition(normal);
                    t4.hasExitTime = true; t4.exitTime = .98f; t4.duration = .1f; t4.hasFixedDuration = true;
                    ctrl.layers = layers;
                }
            }
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[PersonagemBase] Capturas (mocap) ligadas: corrida, agachado, 8 direcoes agachado, entrar/sair");
        }

        /// <summary>
        /// Agachado andando: o corpo (camada Agachado) usa o mesmo blend 2D das pernas (frente/tras/lados da captura),
        /// assim quadril, tronco e pernas andam para o mesmo lado (antes o corpo fazia o passo de frente e as pernas o de lado).
        /// </summary>
        static void AgachadoDirecional()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Pasta + "PersonagemBase.controller");
            if (!ctrl) return;
            var todas = AssetDatabase.LoadAllAssetsAtPath(Pasta + "PersonagemBase.controller").OfType<BlendTree>().ToArray();
            var dir = todas.FirstOrDefault(b => b.name == "Passos agachados 8 direcoes");
            var geral = todas.FirstOrDefault(b => b.name == "Agachado (normal / rifle / pistola)");
            if (!dir || !geral || dir.children.Any(c => c.motion && c.motion.name.StartsWith("Agachado_Passo_"))) return;
            var filhos = geral.children;
            if (filhos.Length == 0 || filhos[0].motion == dir) return;
            var velho = filhos[0].motion;
            filhos[0].motion = dir;
            geral.children = filhos;
            EditorUtility.SetDirty(geral);
            foreach (var l in ctrl.layers)
                if (l.name == "BracosAgachados" && l.stateMachine.defaultState && l.stateMachine.defaultState.motion == velho)
                {
                    l.stateMachine.defaultState.motion = dir;
                    EditorUtility.SetDirty(l.stateMachine.defaultState);
                }
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[PersonagemBase] Agachado andando: corpo e pernas no mesmo blend de direcoes");
        }

        static ChildMotion Filho(Motion m, Vector2 pos, float tempo) =>
            new ChildMotion { motion = m, position = pos, timeScale = tempo, directBlendParameter = "Blend" };
    }
}
