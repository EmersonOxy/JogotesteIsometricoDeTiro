using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace PersonagemBase.EditorTools
{
    /// <summary>
    /// Pes sem escorregar em qualquer velocidade: os ciclos de andar tocam mais devagar quando o personagem anda mais
    /// devagar que a animacao (antes o ciclo inteiro tocava varias vezes enquanto ele avancava pouco).
    ///  - estado "Locomocao" (camada base): multiplicador RitmoPasso
    ///  - camada "Agachado": o andar agachado entra logo (sem misturar com o parado) e usa RitmoAgachado
    ///  - camada "PassosDirecionais": multiplicador RitmoDirecional
    /// O ControleJogador calcula os ritmos (velocidade real / velocidade da animacao).
    /// Roda sozinho ao abrir/recompilar a Unity; nao mexe na cena nem nos prefabs.
    /// </summary>
    public static class RitmoPassos
    {
        const string Controller = "Assets/PersonagemBase/Animacoes/PersonagemBase.controller";

        [InitializeOnLoadMethod]
        static void Agendar() => EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            // depois das camadas de passos (que tambem sao criadas no delayCall)
            EditorApplication.delayCall += () => { try { Configurar(); } catch (System.Exception e) { Debug.LogException(e); } };
        };

        [MenuItem("Tools/Personagem Base/Configurar Ritmo dos Passos")]
        public static void Configurar()
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Controller);
            if (!ctrl) return;
            bool mudou = false;
            foreach (var p in new[] { "RitmoPasso", "RitmoAgachado", "RitmoDirecional", "RitmoPegar" })
                if (!ctrl.parameters.Any(x => x.name == p))
                {
                    ctrl.AddParameter(new AnimatorControllerParameter { name = p, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
                    mudou = true;
                }
            foreach (var layer in ctrl.layers)
            {
                if (layer.name == ctrl.layers[0].name)
                    foreach (var s in layer.stateMachine.states)
                    {
                        if (s.state.name == "Locomocao") mudou |= Ritmo(s.state, "RitmoPasso");
                        if (s.state.tag == "Pegar") mudou |= Ritmo(s.state, "RitmoPegar");      // pegar item mais rapido
                    }
                if (layer.name == "Agachado" && layer.stateMachine.defaultState)
                {
                    var st = layer.stateMachine.defaultState;
                    mudou |= Ritmo(st, "RitmoAgachado");
                    if (st.motion is BlendTree bt && bt.children.Length >= 2 && bt.children[1].motion is AnimationClip && bt.children[1].threshold > 0.06f)
                    {
                        // o andar agachado entra inteiro a partir de 5 cm/s (o ritmo cuida da velocidade)
                        var filhos = bt.children;
                        filhos[1].threshold = 0.05f;
                        bt.children = filhos;
                        EditorUtility.SetDirty(bt);
                        mudou = true;
                    }
                }
                if (layer.name == "PassosDirecionais" && layer.stateMachine.defaultState)
                    mudou |= Ritmo(layer.stateMachine.defaultState, "RitmoDirecional");
            }
            if (!mudou) return;
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            Debug.Log("[PersonagemBase] Ritmo dos passos configurado (os pes acompanham a velocidade)");
        }

        static bool Ritmo(AnimatorState st, string parametro)
        {
            if (st.speedParameterActive && st.speedParameter == parametro) return false;
            st.speedParameterActive = true;
            st.speedParameter = parametro;
            EditorUtility.SetDirty(st);
            return true;
        }
    }
}
