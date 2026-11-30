using UnityEngine;

namespace PersonagemBase
{
    // Marca plana presa ao receptor. A área cresce com o volume recebido.
    public sealed class MarcaSangue : MonoBehaviour
    {
        internal Collider superficie;
        internal bool molhada;
        internal float diametro;
        internal float validade, depositada;
        float largura, comprimento, idade, forma;
        Vector3 escalaInicial, contatoLocal;
        MeshRenderer desenho;
        MaterialPropertyBlock propriedades;

        internal void Preparar(Mesh quad, Material material)
        {
            gameObject.AddComponent<MeshFilter>().sharedMesh = quad;
            desenho = gameObject.AddComponent<MeshRenderer>();
            desenho.sharedMaterial = material;
            desenho.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            propriedades = new MaterialPropertyBlock();
        }

        internal void Depositar(RaycastHit h, float tamanho, bool pegada, Vector3 direcao, float tinta)
        {
            superficie = h.collider;
            molhada = !pegada && h.normal.y > .65f;
            diametro = tamanho;
            forma = pegada ? 2 : molhada ? 0 : 1;
            idade = 0;
            depositada = Time.time;
            validade = depositada + (pegada ? 180 : 360);
            Vector3 cima = Vector3.ProjectOnPlane(pegada ? direcao : Vector3.up, h.normal);
            if (cima.sqrMagnitude < .001f) cima = Vector3.ProjectOnPlane(Vector3.forward,h.normal);
            var rotacao = Quaternion.LookRotation(-h.normal, cima);
            if (molhada) rotacao *= Quaternion.Euler(0,0,Random.Range(0f,360f));
            transform.SetParent(null, false);
            transform.SetPositionAndRotation(h.point + h.normal * .008f, rotacao);
            transform.localScale = Vector3.one;
            transform.SetParent(h.collider.transform, true);
            escalaInicial = transform.localScale;
            contatoLocal = transform.localPosition;
            largura = pegada ? tamanho * .46f : tamanho * .36f;
            comprimento = pegada ? tamanho : largura;
            propriedades.SetVector("_Marca",new Vector4(Random.Range(.1f,64f), forma, tinta, 0));
            desenho.SetPropertyBlock(propriedades);
            Crescer(0);
            gameObject.SetActive(true);
        }

        internal void Somar(float d)
        {
            diametro = Mathf.Min(1.65f, Mathf.Sqrt(diametro * diametro + d * d));
            depositada = Time.time;
            validade = depositada + 360;
        }

        internal void Crescer(float dt)
        {
            if (dt > 0 && idade >= 2 && largura >= diametro * (forma == 2 ? .46f : 1f) &&
                comprimento >= diametro * (forma == 1 ? 1.95f : 1f)) return;
            idade += dt;
            float escoamento = forma == 1 ? Mathf.Clamp01(idade / 1.4f) * .95f : 0;
            largura = Mathf.MoveTowards(largura, diametro * (forma == 2 ? .46f : 1f), dt * .9f);
            comprimento = Mathf.MoveTowards(comprimento, diametro * (1 + escoamento), dt * .9f);
            if (forma == 1 && superficie)
            {
                // Mantém a origem do impacto enquanto a ponta escorre no sentido da gravidade.
                Vector3 origem = superficie.transform.TransformPoint(contatoLocal);
                transform.position = origem - transform.up * (comprimento - largura) * .32f;
            }
            transform.localScale = Vector3.Scale(escalaInicial, new Vector3(largura, comprimento, 1));
        }
    }
}
