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
            if (cam.cameraType == CameraType.Game && cam.TryGetComponent<CameraIsometrica>(out var cameraJogo) && cameraJogo.Ombro) return;
            if (!jogador || !jogador.isActiveAndEnabled)
                jogador = Object.FindFirstObjectByType<ControleJogador>();
            if (!jogador || (jogador.forcaNevoa <= 0 && !jogador.usarCone)) return;
            if (!material)
            {
                var shader = Resources.Load<Shader>("NevoaDeVisao");
                if (!shader) return;
                material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            }
            var frente = jogador.transform.forward;
            float meio = jogador.anguloCone * .5f;
            float externo = Mathf.Cos(meio * Mathf.Deg2Rad);
            float interno = Mathf.Cos(Mathf.Max(0, meio - jogador.suavidadeCone) * Mathf.Deg2Rad);
            material.SetVector("_Direcao", new Vector4(frente.x, frente.z, externo, Mathf.Max(interno, externo + .00001f)));
            material.SetVector("_Cone", new Vector4(jogador.raioLivreCone, jogador.alcanceCone, jogador.usarCone ? jogador.opacidadeExterior : 0, meio < 180 ? 1 : 0));
            material.SetColor("_Exterior", jogador.corExterior);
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
