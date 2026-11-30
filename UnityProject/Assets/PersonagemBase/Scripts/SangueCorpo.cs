using UnityEngine;
using UnityEngine.Rendering;

namespace PersonagemBase
{
    [DefaultExecutionOrder(150)]
    public sealed class SangueCorpo : MonoBehaviour
    {
        readonly Transform[] ossos = new Transform[8];
        readonly Vector3[] locais = new Vector3[8];
        readonly Vector4[] manchas = new Vector4[8];
        MaterialPropertyBlock bloco;
        readonly System.Collections.Generic.List<SkinnedMeshRenderer> peles = new();
        int indice;
        static Material material;
        Animator anim;
        void Awake()
        {
            bloco = new MaterialPropertyBlock();
            anim=GetComponent<Animator>();
            if (!material) material=new Material(Resources.Load<Shader>("ManchasDeSangue"));
            foreach(var pele in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!pele.sharedMesh || !pele.name.StartsWith("Corpo_")) continue;
                var go=new GameObject("Manchas");
                go.transform.SetParent(pele.transform,false);
                var r=go.AddComponent<SkinnedMeshRenderer>();
                r.sharedMesh=pele.sharedMesh; r.rootBone=pele.rootBone; r.bones=pele.bones;
                r.localBounds=pele.localBounds; r.sharedMaterial=material;
                r.shadowCastingMode=ShadowCastingMode.Off;
                for(int i=0;i<r.sharedMesh.blendShapeCount;i++) r.SetBlendShapeWeight(i,pele.GetBlendShapeWeight(i));
                peles.Add(r);
            }
        }
        public void Marcar(Vector3 ponto,float raio)
        {
            Sujo = true;
            Transform osso=transform;
            float melhor=float.MaxValue;
            if(anim && anim.isHuman)
                for(int i=0;i<(int)HumanBodyBones.LastBone;i++)
                {
                    var b=anim.GetBoneTransform((HumanBodyBones)i);
                    if(!b) continue;
                    float d=(b.position-ponto).sqrMagnitude;
                    if(d<melhor){melhor=d;osso=b;}
                }
            ossos[indice]=osso;
            locais[indice]=osso.InverseTransformPoint(ponto);
            manchas[indice].w=raio;
            indice=(indice+1)%ossos.Length;
        }
        Transform ferida;
        Vector3 feridaLocal;
        int gotasRestantes;
        float proximaGota, tamanhoGota;
        public bool Sujo { get; private set; }

        public void Zerar()
        {
            System.Array.Clear(ossos,0,ossos.Length);
            System.Array.Clear(manchas,0,manchas.Length);
            gotasRestantes = 0;
            Sujo = false;
        }

        public void Sangrar(Vector3 ponto,float intensidade)
        {
            int recente = (indice + ossos.Length - 1) % ossos.Length;
            ferida = ossos[recente];
            feridaLocal = ferida.InverseTransformPoint(ponto);
            gotasRestantes = 4 + Mathf.RoundToInt(8 * intensidade);
            tamanhoGota = Mathf.Lerp(.16f,.36f,intensidade);
            proximaGota = Time.time;
        }

        void LateUpdate()
        {
            for(int i=0;i<ossos.Length;i++) if(ossos[i])
            {
                Vector3 p=ossos[i].TransformPoint(locais[i]);
                manchas[i]=new Vector4(p.x,p.y,p.z,manchas[i].w);
            }
            if (ferida && gotasRestantes > 0 && Time.time >= proximaGota)
            {
                Respingos.Pingar(transform,ferida.TransformPoint(feridaLocal),tamanhoGota);
                proximaGota = Time.time + .32f;
                gotasRestantes--;
            }
            bloco.SetVectorArray("_Manchas",manchas);
            foreach(var r in peles) r.SetPropertyBlock(bloco);
        }
    }
}
