using UnityEngine;

namespace PersonagemBase
{
    [DisallowMultipleComponent]
    public class ObjetoFisico : MonoBehaviour
    {
        [Tooltip("Zero usa a massa padrão do tipo de objeto, em kg.")]
        [Min(0)] public float massa;
        [Range(0, 1)] public float atritoCaixa = .58f;
        Rigidbody corpo;
        PhysicsMaterial superficie;

        void Start()
        {
            if (corpo || (TryGetComponent<ItemChao>(out var item) && item.Coletado)) return;
            Preparar();
        }

        public void Preparar()
        {
            if (corpo) return;
            bool caixa = TryGetComponent<CaixaMadeira>(out _);
            bool redondo = name.Contains("Garrafa") || name.Contains("Pote");
            bool arma = (name.Contains("Rifle") || name.Contains("Pistola")) && !name.Contains("Municao");
            Collider forma = GetComponent<BoxCollider>();
            if (!forma || forma.isTrigger)
            {
                Bounds volume = default;
                bool primeiro = true;
                foreach (var r in GetComponentsInChildren<Renderer>())
                {
                    if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                    var b = r.localBounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var canto = new Vector3((i & 1) == 0 ? b.min.x : b.max.x,
                            (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                        var local = transform.InverseTransformPoint(r.transform.TransformPoint(canto));
                        if (primeiro) { volume = new Bounds(local, Vector3.zero); primeiro = false; }
                        else volume.Encapsulate(local);
                    }
                }
                var tamanho = Vector3.Max(volume.size, Vector3.one * .025f);
                // O trigger de sele��o continua na raiz. A forma s�lida participa apenas da f�sica.
                var solido = new GameObject("Colis�o f�sica");
                solido.transform.SetParent(transform, false);
                solido.layer = LayerMask.NameToLayer("Ignore Raycast");
                if (redondo)
                {
                    var c = solido.AddComponent<CapsuleCollider>();
                    int eixo = tamanho.y >= tamanho.x && tamanho.y >= tamanho.z ? 1 : tamanho.x >= tamanho.z ? 0 : 2;
                    c.direction = eixo;
                    c.center = volume.center;
                    c.radius = .5f * Mathf.Max(tamanho[(eixo + 1) % 3], tamanho[(eixo + 2) % 3]);
                    c.height = tamanho[eixo];
                    forma = c;
                }
                else
                {
                    var c = solido.AddComponent<BoxCollider>();
                    c.center = volume.center;
                    c.size = tamanho;
                    forma = c;
                }
            }
            superficie = new PhysicsMaterial { dynamicFriction = caixa ? atritoCaixa : redondo ? .25f : .4f };
            superficie.staticFriction = Mathf.Min(1, superficie.dynamicFriction + .1f);
            forma.sharedMaterial = superficie;
            if (!TryGetComponent(out corpo)) corpo = gameObject.AddComponent<Rigidbody>();
            corpo.mass = massa > 0 ? massa : caixa ? 12 : arma ? 2 : redondo ? .45f : .25f;
            corpo.linearDamping = .08f;
            corpo.angularDamping = caixa ? .45f : .18f;
            corpo.sleepThreshold = .01f;
            corpo.interpolation = RigidbodyInterpolation.Interpolate;
            corpo.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        }

        public void Suspender()
        {
            enabled = false;
            if (!corpo) return;
            corpo.isKinematic = true;
            corpo.detectCollisions = false;
        }

        void OnDestroy() { if (superficie) Destroy(superficie); }
    }
}
