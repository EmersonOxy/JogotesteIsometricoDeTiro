using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PersonagemBase.EditorTools
{
    public class ImportarModeloConsumivel : AssetPostprocessor
    {
        bool Modelo => assetPath == ConsumiveisSetup.Modelo(ConsumiveisJogador.Agua) ||
                       assetPath == ConsumiveisSetup.Modelo(ConsumiveisJogador.Barra) || assetPath == ConsumiveisSetup.Modelo(ConsumiveisJogador.Pilula);

        void OnPreprocessModel()
        {
            if (!Modelo) return;
            var imp = (ModelImporter)assetImporter;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.animationCompression = ModelImporterAnimationCompression.Off;
            imp.importBlendShapes = true;
            imp.preserveHierarchy = true;
            imp.bakeAxisConversion = true;
        }

        void OnPostprocessMaterial(Material mat)
        {
            if (!Modelo) return;
            var cor = mat.color;
            var textura = mat.mainTexture;
            mat.shader = Shader.Find("Universal Render Pipeline/Lit");
            if (mat.name == "Rotulo Serra")
                textura = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath == ConsumiveisSetup.Modelo(ConsumiveisJogador.Pilula) ? "Assets/PersonagemBase/Texturas/Rotulo_Capsulas_Serra.png" : "Assets/PersonagemBase/Texturas/Rotulo_Barra_Serra.png");
            bool pet = mat.name == "PET cristal";
            bool agua = mat.name == "Agua de nascente";
            if (pet || agua)
            {
                cor = pet ? new Color(.81f,.95f,1,.16f) : new Color(.44f,.83f,.93f,.62f);
                mat.SetFloat("_Surface", 1);
                mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetFloat("_ZWrite", 0);
                mat.SetOverrideTag("RenderType", "Transparent");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = pet ? 3001 : 3000;
            }
            mat.SetColor("_BaseColor", textura ? Color.white : cor);
            mat.SetTexture("_BaseMap", textura);
        }
    }

    public static class ConsumiveisSetup
    {
        const string Raiz = "Assets/PersonagemBase/";
        const string Player = Raiz + "Prefabs/PersonagemBase.prefab";
        const string Demo = Raiz + "Cenas/Demo_PersonagemBase.unity";
        internal static string Modelo(string nome) => Raiz + "Modelos/" + nome + ".fbx";

        static AnimationClip Clipe(string path) => AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview"));

        public static void Instalar()
        {
            var cena = EditorSceneManager.OpenScene(Demo);
            Integrar(cena);
            EditorSceneManager.SaveScene(cena);
            AssetDatabase.SaveAssets();
        }

        public static void Integrar(Scene cena)
        {
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(Raiz+"Animacoes/PersonagemBase.controller");
            var sm = ctrl.layers[0].stateMachine;
            var player = PrefabUtility.LoadPrefabContents(Player);
            try
            {
                var itens = player.GetComponent<ConsumiveisJogador>() ?? player.AddComponent<ConsumiveisJogador>();
                foreach (string id in new[]{ConsumiveisJogador.Agua, ConsumiveisJogador.Barra, ConsumiveisJogador.Pilula})
                {
                    bool agua = id == ConsumiveisJogador.Agua, pilula = id == ConsumiveisJogador.Pilula;
                    string acao = pilula ? "Tomar_Pilula" : agua ? "Beber_Agua" : "Comer_Barra";
                    var anim = Clipe(Raiz+"Animacoes/PersonagemBase_"+(pilula?"Pilula":agua?"Beber":"Comer")+".fbx");
                    if (!anim.humanMotion || anim.length < 3) throw new Exception("Clipe humanoide invalido: "+acao);
                    var state = sm.states.Select(pair=>pair.state).FirstOrDefault(st=>st.name==acao) ?? sm.AddState(acao);
                    state.motion = anim;
                    var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(Modelo(id));
                    var clip = Clipe(Modelo(id));
                    if (Mathf.Abs(clip.length-anim.length)>.1f) throw new Exception($"Duracao {acao}: {clip.length} / {anim.length}");
                    if (pilula) { itens.pote=modelo; itens.pilulaItem=clip; }
                    else if (agua) { itens.garrafa=modelo; itens.beberItem=clip; }
                    else { itens.barra=modelo; itens.comerItem=clip; }
                    var chao = new GameObject(id+"_Chao");
                    var visual = (GameObject)PrefabUtility.InstantiatePrefab(modelo,chao.transform);
                    if (visual.TryGetComponent<Animator>(out var a)) a.enabled=false;
                    clip.SampleAnimation(visual,0);
                    var bounds = visual.GetComponentsInChildren<Renderer>().First().bounds;
                    foreach (var r in visual.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
                    visual.transform.localPosition -= new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                    var coleta = chao.AddComponent<ItemChao>();
                    coleta.nomeItem=id; coleta.quantidade=pilula ? 18 : 1;
                    var prefab=PrefabUtility.SaveAsPrefabAsset(chao,Raiz+"Prefabs/"+id+"_Chao.prefab");
                    UnityEngine.Object.DestroyImmediate(chao);
                    if (!cena.GetRootGameObjects().Any(o=>o.name==id+"_Chao"))
                    {
                        var drop=(GameObject)PrefabUtility.InstantiatePrefab(prefab,cena);
                        drop.transform.position=new Vector3(pilula ? .12f : agua ? -.62f : .65f, .015f, pilula ? 1.55f : .92f);
                    }
                }
                PrefabUtility.SaveAsPrefabAsset(player,Player);
            }
            finally { PrefabUtility.UnloadPrefabContents(player); }
            EditorUtility.SetDirty(ctrl);
        }
    }
}

