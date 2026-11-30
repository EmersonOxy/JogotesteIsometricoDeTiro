using UnityEngine;
using UnityEngine.Rendering;

namespace PersonagemBase
{
    public static class NevoaDeVisao
    {
        static ControleJogador jogador;
        static Mesh quad;
        static Material material;

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Registrar()
        {
            RenderPipelineManager.beginCameraRendering -= Desenhar;
            RenderPipelineManager.beginCameraRendering += Desenhar;
        }

        static void Desenhar(ScriptableRenderContext contexto, Camera cam)
        {
            if (cam.cameraType != CameraType.SceneView &&
                (cam.cameraType != CameraType.Game || !cam.CompareTag("MainCamera"))) return;
            if (!jogador || !jogador.isActiveAndEnabled)
                jogador = Object.FindFirstObjectByType<ControleJogador>();
            if (!jogador || jogador.forcaNevoa <= 0) return;
            if (!material)
            {
                var shader = Resources.Load<Shader>("NevoaDeVisao");
                if (!shader) return;
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            }
            var centro = jogador.transform.position;
            float inicio = Mathf.Max(0, jogador.inicioNevoa);
            material.SetVector("_Centro", new Vector4(centro.x, centro.y, centro.z, inicio));
            var cor = jogador.corNevoa * CicloDiaNoite.LuzDaNevoa;
            material.SetVector("_Nevoa", new Vector4(cor.r,cor.g,cor.b,Mathf.Max(inicio+.01f,jogador.limiteNevoa)));
            material.SetFloat("_Forca", jogador.forcaNevoa);
            var pos = cam.transform.position + cam.transform.forward * (cam.nearClipPlane + 1);
            var parametros = new RenderParams(material) { camera = cam, worldBounds = new Bounds(pos, Vector3.one * 2),
                shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false };
            Graphics.RenderMesh(parametros, quad, 0, Matrix4x4.Translate(pos));
        }
    }
}
