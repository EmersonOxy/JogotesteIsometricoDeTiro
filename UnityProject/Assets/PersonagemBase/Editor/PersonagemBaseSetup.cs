using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace PersonagemBase.EditorTools
{
    /// <summary>
    /// Configura o FBX do personagem (Humanoid, blend shapes, materiais), as animacoes (idle e locomocao),
    /// o Animator Controller, o prefab e a cena de demonstracao.
    /// Menu: Tools > Personagem Base > Configurar Personagem
    /// </summary>
    public static class PersonagemBaseSetup
    {
        const string Raiz = "Assets/PersonagemBase";
        const string Modelo = Raiz + "/Modelos/PersonagemBase.fbx";
        const string PastaMateriais = Raiz + "/Materiais";
        const string PrefabPath = Raiz + "/Prefabs/PersonagemBase.prefab";
        const string CenaPath = Raiz + "/Cenas/Demo_PersonagemBase.unity";

        const string IdlesFbx = Raiz + "/Animacoes/PersonagemBase_Idles.fbx";
        const string LocoFbx = Raiz + "/Animacoes/PersonagemBase_Locomocao.fbx";
        const string ControllerPath = Raiz + "/Animacoes/PersonagemBase.controller";
        const string ControllerAntigo = Raiz + "/Animacoes/PersonagemBase_Idle.controller";

        static readonly string[] NomesIdles = { "Idle_Padrao", "Idle_OlharLados", "Idle_BalancarPe" };
        const string AtaquesFbx = Raiz + "/Animacoes/PersonagemBase_Ataques.fbx";
        const string DanoFbx = Raiz + "/Animacoes/PersonagemBase_Dano.fbx";
        static readonly string[] NomesLoco = { "Andar", "Correr", "Andar_Inicio", "Andar_Parar", "Correr_Inicio", "Correr_Parar" };
        static readonly string[] NomesAtaques = { "Ataque_Soco", "Ataque_Chute", "Ataque_Cruzado", "Ataque_Chute_Lateral" };
        const string VirarFbx = Raiz + "/Animacoes/PersonagemBase_Virar.fbx";
        static readonly string[] NomesVirar = { "Virar_Neutro", "Virar_Esquerda", "Virar_Direita" };
        static readonly string[] NomesDano = { "Dano_Fraco", "Dano_Forte" };
        const string MorteFbx = Raiz + "/Animacoes/PersonagemBase_MorteNascimento.fbx";
        // espada (modelo + animacoes de ataque com espada, correr com espada e pegar item)
        const string EspadaModelo = Raiz + "/Modelos/Espada_Quebrada.fbx";
        const string EspadaPrefabPath = Raiz + "/Prefabs/Espada_Quebrada.prefab";
        const string EspadaFbx = Raiz + "/Animacoes/PersonagemBase_Espada.fbx";
        // pistola (modelo com pecas animadas + animacoes do personagem com ela)
        const string PistolaModelo = Raiz + "/Modelos/Pistola.fbx";
        const string PistolaPrefabPath = Raiz + "/Prefabs/Pistola.prefab";
        const string PistolaControllerPath = Raiz + "/Animacoes/Pistola.controller";
        const string PistolaAnimFbx = Raiz + "/Animacoes/PersonagemBase_Pistola.fbx";
        static readonly string[] NomesPistola = { "Pistola_Pronta", "Pistola_Andar", "Pistola_Correr", "Pistola_Mirar", "Pistola_Atirar", "Pistola_Recarregar" };
        // rifle de caca (modelo com ferrolho/capsula/cartucho animados + animacoes do personagem com ele)
        const string RifleModelo = Raiz + "/Modelos/Rifle.fbx";
        const string RiflePrefabPath = Raiz + "/Prefabs/Rifle.prefab";
        const string RifleControllerPath = Raiz + "/Animacoes/Rifle.controller";
        const string RifleAnimFbx = Raiz + "/Animacoes/PersonagemBase_Rifle.fbx";
        /// <summary>Pose do rifle em relacao ao peito, quadro a quadro (Scripts/rifle_poses_unity.py).</summary>
        const string RiflePosesJson = Raiz + "/Animacoes/Rifle_Poses.json";
        static readonly string[] NomesRifle = { "Rifle_Baixo", "Rifle_Erguer", "Rifle_Mirar", "Rifle_Baixar", "Rifle_Atirar", "Rifle_Recarregar" };
        // itens que os zumbis podem soltar: caixas de municao e caixa medica; animacao de se curar
        const string CaixaPistolaModelo = Raiz + "/Modelos/Caixa_Municao_Pistola.fbx";
        const string CaixaRifleModelo = Raiz + "/Modelos/Caixa_Municao_Rifle.fbx";
        const string CaixaPistolaTextura = Raiz + "/Texturas/Caixa_Municao_Pistola.png";
        const string CaixaRifleTextura = Raiz + "/Texturas/Caixa_Municao_Rifle.png";
        const string CaixaPistolaPrefabPath = Raiz + "/Prefabs/Caixa_Municao_Pistola.prefab";
        const string CaixaRiflePrefabPath = Raiz + "/Prefabs/Caixa_Municao_Rifle.prefab";
        const string CaixaMedicaModelo = Raiz + "/Modelos/Caixa_Medica.fbx";
        const string CaixaMedicaPrefabPath = Raiz + "/Prefabs/Caixa_Medica.prefab";
        const string CaixaMedicaControllerPath = Raiz + "/Animacoes/Caixa_Medica.controller";
        const string CurarFbx = Raiz + "/Animacoes/PersonagemBase_Curar.fbx";
        static readonly string[] NomesCurar = { "Curar" };
        /// <summary>Itens um pouco maiores que o real, para aparecer melhor na camera isometrica.</summary>
        const float EscalaItens = 1.3f;
        /// <summary>Chance de cada item cair de um zumbi.</summary>
        const float ChanceMunicaoPistola = 0.12f, ChanceMunicaoRifle = 0.08f, ChanceCaixaMedica = 0.06f;
        // moedas (item que cai dos zumbis)
        const string MoedasModelo = Raiz + "/Modelos/Moedas.fbx";
        const string MoedasPrefabPath = Raiz + "/Prefabs/Moedas.prefab";
        static readonly string[] NomesEspada = { "Ataque_Espada", "Correr_Espada", "Pegar_Item" };
        static readonly string[] NomesMorte = { "Morte", "Morte_Para_Nascimento", "Nascimento" };
        // inimigo zumbi: mesmo corpo e esqueleto, pele verde, controller proprio
        const string ZumbiFbx = Raiz + "/Animacoes/PersonagemBase_Zumbi.fbx";
        static readonly string[] NomesZumbi = { "Zumbi_Andar", "Zumbi_Ataque", "Zumbi_Morte" };
        const string ZumbiControllerPath = Raiz + "/Animacoes/Zumbi.controller";
        const string ZumbiPrefabPath = Raiz + "/Prefabs/Zumbi.prefab";
        public const float VelocidadeZumbi = 0.35f;
        /// <summary>Tamanho do mapa (m): chao quadrado.</summary>
        const float TamanhoMapa = 200f;
        static readonly Color CorZumbi = new Color(0.36f, 0.55f, 0.30f);
        static readonly HashSet<string> SemLoop = new HashSet<string>
        {
            "Andar_Inicio", "Andar_Parar", "Correr_Inicio", "Correr_Parar",
            "Ataque_Soco", "Ataque_Chute", "Ataque_Cruzado", "Ataque_Chute_Lateral", "Dano_Fraco", "Dano_Forte",
            "Virar_Neutro", "Virar_Esquerda", "Virar_Direita",
            "Morte", "Morte_Para_Nascimento", "Nascimento",
            "Zumbi_Ataque", "Zumbi_Morte",
            "Ataque_Espada", "Pegar_Item",
            "Pistola_Atirar", "Pistola_Recarregar",
            "Rifle_Erguer", "Rifle_Baixar", "Rifle_Atirar", "Rifle_Recarregar",
            "Curar",
        };
        /// <summary>Acima desta VelocidadeAlvo (m/s) o personagem quer correr.</summary>
        const float LimiteCorrer = 1.8f;

        /// <summary>Velocidades (m/s) em que as animacoes foram feitas: o pe nao escorrega nelas.</summary>
        public const float VelocidadeAndar = 1.4f;
        /// <summary>Andar_Inicio: aceleracao constante ate VelocidadeAndar; termina igual ao Andar na fase 0.1.</summary>
        public const float TempoInicioAndar = 0.54f;
        const float FaseFimInicioAndar = 0.1f;
        const float CicloAndar = 0.9f;
        /// <summary>Andar_Parar: desaceleracao constante (o pe esquerdo vai de 0 a 0.3 do apoio).</summary>
        public const float DesaceleracaoAndar = VelocidadeAndar / (0.6f * CicloAndar);
        public const float VelocidadeCorrer = 2.7f;

        static readonly StringBuilder relatorio = new StringBuilder();

        static void Log(string msg)
        {
            relatorio.AppendLine(msg);
            Debug.Log("[PersonagemBase] " + msg);
        }

        public static void ConfigurarBatch()
        {
            try
            {
                Configurar();
                EditorApplication.Exit(0);
            }
            catch (System.Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        [MenuItem("Tools/Personagem Base/Configurar Personagem")]
        public static void Configurar()
        {
            // pelo menu: pergunta se quer salvar a cena aberta antes de recriar a cena de demonstracao
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            relatorio.Clear();
            foreach (var p in new[] { "Materiais", "Prefabs", "Cenas", "Animacoes" })
                if (!AssetDatabase.IsValidFolder(Raiz + "/" + p)) AssetDatabase.CreateFolder(Raiz, p);

            // ---------------------------------------------------------------- materiais
            var pele = CriarMaterial("M_Pele", new Color(0.80f, 0.58f, 0.46f), 0.30f);

            // ---------------------------------------------------------------- importacao do FBX
            var imp = (ModelImporter)AssetImporter.GetAtPath(Modelo);
            if (imp == null) throw new System.Exception("FBX nao encontrado em " + Modelo);
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.preserveHierarchy = true;     // mesma hierarquia dos FBX de animacao
            imp.bakeAxisConversion = false;   // o FBX ja vem com eixos da Unity (frente +Z)
            imp.importBlendShapes = true;
            imp.importBlendShapeNormals = ModelImporterNormals.None;
            imp.importNormals = ModelImporterNormals.Import;
            imp.importTangents = ModelImporterTangents.CalculateMikk;
            imp.meshCompression = ModelImporterMeshCompression.Off;
            imp.isReadable = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importAnimation = false;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.optimizeGameObjects = false;              // mantem os ossos/sockets acessiveis
            imp.skinWeights = ModelImporterSkinWeights.Standard;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_Pele"), pele);
            imp.SaveAndReimport();

            // ---------------------------------------------------------------- avatar humanoide
            if (!VerificarAvatar(imp, out int divergencias) || divergencias > 0)
            {
                Log("Aplicando mapeamento Humanoid explicito...");
                AplicarMapeamentoExplicito(imp);
                imp.SaveAndReimport();
                if (!VerificarAvatar(imp, out divergencias))
                    throw new System.Exception("Avatar Humanoid invalido mesmo apos o mapeamento explicito.");
            }

            // ---------------------------------------------------------------- animacoes
            var avatar = AssetDatabase.LoadAllAssetsAtPath(Modelo).OfType<Avatar>().First();
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var kv in ImportarClips(IdlesFbx, NomesIdles, avatar)) clips[kv.Key] = kv.Value;
            foreach (var kv in ImportarClips(LocoFbx, NomesLoco, avatar)) clips[kv.Key] = kv.Value;
            foreach (var kv in ImportarClips(AtaquesFbx, NomesAtaques, avatar)) clips[kv.Key] = kv.Value;
            foreach (var kv in ImportarClips(DanoFbx, NomesDano, avatar)) clips[kv.Key] = kv.Value;
            foreach (var kv in ImportarClips(MorteFbx, NomesMorte, avatar)) clips[kv.Key] = kv.Value;
            foreach (var kv in ImportarClips(VirarFbx, NomesVirar, avatar)) clips[kv.Key] = kv.Value;
            foreach (var kv in ImportarClips(EspadaFbx, NomesEspada, avatar)) clips[kv.Key] = kv.Value;
            foreach (var kv in ImportarClips(PistolaAnimFbx, NomesPistola, avatar)) clips[kv.Key] = kv.Value;
            foreach (var kv in ImportarClips(RifleAnimFbx, NomesRifle, avatar)) clips[kv.Key] = kv.Value;
            AssetDatabase.ImportAsset(RiflePosesJson);
            foreach (var kv in ImportarClips(CurarFbx, NomesCurar, avatar)) clips[kv.Key] = kv.Value;
            var controller = CriarController(clips);
            var espadaPrefab = CriarPrefabEspada();
            var pistolaPrefab = CriarPrefabPistola();
            var riflePrefab = CriarPrefabRifle();
            var moedasPrefab = CriarPrefabMoedas();
            var caixaPistolaPrefab = CriarPrefabCaixaMunicao(CaixaPistolaModelo, CaixaPistolaTextura, CaixaPistolaPrefabPath, "Municao_Pistola", 30);
            var caixaRiflePrefab = CriarPrefabCaixaMunicao(CaixaRifleModelo, CaixaRifleTextura, CaixaRiflePrefabPath, "Municao_Rifle", 20);
            var caixaMedicaPrefab = CriarPrefabCaixaMedica();
            var brilho = CriarMaterialBrilho();
            var pistolaChaoPrefab = CriarPrefabArmaChao("Pistola_Chao", PistolaModelo, "Arma_Pistola", 0.3f, brilho);
            var rifleChaoPrefab = CriarPrefabArmaChao("Rifle_Chao", RifleModelo, "Arma_Rifle", 0.45f, brilho);
            CriarConfigLinha();
            foreach (var kv in ImportarClips(ZumbiFbx, NomesZumbi, avatar)) clips[kv.Key] = kv.Value;
            var controllerZumbi = CriarControllerZumbi(clips);

            // ---------------------------------------------------------------- prefab
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(Modelo);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelo);
            inst.name = "PersonagemBase";
            var pm = inst.AddComponent<PersonagemModular>();
            pm.ConfigurarAutomaticamente();
            pm.Aplicar();
            var anim = inst.GetComponent<Animator>();
            anim.applyRootMotion = false;
            if (controller)
            {
                anim.runtimeAnimatorController = controller;
                inst.AddComponent<IdleVariacoes>();
                var comb = inst.AddComponent<CombatePersonagem>();
                comb.espada = AnexarEspada(inst, espadaPrefab);
                comb.pistola = AnexarPistola(inst, pistolaPrefab);
                var atirador = inst.AddComponent<AtiradorPistola>();
                if (comb.pistola) atirador.pistola = comb.pistola.GetComponent<PistolaArma>();
                ConfigurarMaoApoio(inst, atirador.pistola);
                comb.rifle = AnexarRifle(inst, riflePrefab);
                var atiradorRifle = inst.AddComponent<AtiradorRifle>();
                if (comb.rifle) atiradorRifle.rifle = comb.rifle.GetComponent<RifleArma>();
                ConfigurarRifleNoPeito(inst, atiradorRifle.rifle);
                // armas que aparecem presas no corpo depois de pegar (pistola na coxa, rifle nas costas)
                comb.pistolaCoxa = CriarArmaNoCorpo(inst, PistolaModelo, HumanBodyBones.RightUpperLeg, PistolaCoxaPos, PistolaCoxaCano, PistolaCoxaCima, "Pistola_Coxa");
                var peito = inst.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.UpperChest) ? HumanBodyBones.UpperChest : HumanBodyBones.Chest;
                comb.rifleCostas = CriarArmaNoCorpo(inst, RifleModelo, peito, RifleCostasPos, RifleCostasCano, RifleCostasCima, "Rifle_Costas");
                comb.espadaCintura = CriarArmaNoCorpo(inst, EspadaModelo, HumanBodyBones.Hips, EspadaCinturaPos, EspadaCinturaFace, EspadaCinturaLamina, "Espada_Cintura");
                comb.temEspada = true;
                comb.temPistola = false;                          // pistola e rifle: pegar do chao
                comb.temRifle = false;
                inst.AddComponent<Carteira>();
                inst.AddComponent<VidaJogador>();
                inst.AddComponent<MiraTela>();                 // mira na tela com pistola/rifle
                var atadura = inst.AddComponent<AtaduraCura>();
                atadura.material = CriarMaterial("M_Atadura", new Color(0.95f, 0.94f, 0.90f), 0.1f);
            }
            PrefabUtility.SaveAsPrefabAsset(inst, PrefabPath);
            Object.DestroyImmediate(inst);
            Log("Prefab criado: " + PrefabPath);
            var bandidosPrefabs = new List<GameObject>();
            foreach (var (nomeB, corB, armaB) in Bandidos)
            {
                var extrasB = new List<InimigoZumbi.DropExtra> { new InimigoZumbi.DropExtra { prefab = caixaMedicaPrefab, chance = 0.10f } };
                if (armaB == CombatePersonagem.Arma.Pistola)
                {
                    extrasB.Add(new InimigoZumbi.DropExtra { prefab = caixaPistolaPrefab, chance = 0.35f });
                    extrasB.Add(new InimigoZumbi.DropExtra { prefab = pistolaChaoPrefab, chance = 0.15f });
                }
                else if (armaB == CombatePersonagem.Arma.Rifle)
                {
                    extrasB.Add(new InimigoZumbi.DropExtra { prefab = caixaRiflePrefab, chance = 0.35f });
                    extrasB.Add(new InimigoZumbi.DropExtra { prefab = rifleChaoPrefab, chance = 0.15f });
                }
                else extrasB.Add(new InimigoZumbi.DropExtra { prefab = caixaPistolaPrefab, chance = 0.12f });
                bandidosPrefabs.Add(CriarPrefabBandido(nomeB, corB, armaB, moedasPrefab, extrasB.ToArray()));
            }
            CriarPrefabZumbi(controllerZumbi, null, new InimigoZumbi.DropExtra[0]);       // zumbis nao soltam nada
            // caixas de madeira: o drop que os zumbis tinham agora vem delas
            var caixaMadeiraPrefab = CriarPrefabCaixaMadeira(moedasPrefab, new[]
            {
                new InimigoZumbi.DropExtra { prefab = caixaPistolaPrefab, chance = 0.25f },
                new InimigoZumbi.DropExtra { prefab = caixaRiflePrefab, chance = 0.15f },
                new InimigoZumbi.DropExtra { prefab = caixaMedicaPrefab, chance = 0.12f },
                new InimigoZumbi.DropExtra { prefab = pistolaChaoPrefab, chance = 0.04f },
                new InimigoZumbi.DropExtra { prefab = rifleChaoPrefab, chance = 0.03f },
            });

            // ---------------------------------------------------------------- cena demo (jogabilidade isometrica)
            var cena = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var chao = GameObject.CreatePrimitive(PrimitiveType.Plane);
            chao.name = "Chao";
            chao.transform.localScale = new Vector3(TamanhoMapa / 10f, 1f, TamanhoMapa / 10f);   // 200 x 200 m
            chao.GetComponent<Renderer>().sharedMaterial = CriarMaterialChao();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            var personagem = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            personagem.transform.position = Vector3.zero;
            var cc = personagem.AddComponent<CharacterController>();          // colisao (nao atravessa o inimigo)
            cc.center = new Vector3(0f, 0.86f, 0f);
            cc.height = 1.7f;
            cc.radius = 0.28f;
            cc.stepOffset = 0.3f;
            cc.skinWidth = 0.02f;
            personagem.AddComponent<Combatente>().faccao = Faccao.Jogador;
            var controle = personagem.AddComponent<ControleJogador>();
            controle.velocidadeAndar = VelocidadeAndar;
            controle.aceleracaoAndar = VelocidadeAndar / TempoInicioAndar;
            controle.desaceleracaoAndar = DesaceleracaoAndar;
            controle.velocidadeCorrer = VelocidadeCorrer;

            // inimigo de teste: cilindro parado
            var inimigoGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            inimigoGo.name = "Inimigo_Teste";
            inimigoGo.transform.position = new Vector3(1.8f, 1f, 2.6f);
            inimigoGo.transform.localScale = new Vector3(0.7f, 1f, 0.7f);    // 2 m de altura
            inimigoGo.GetComponent<Renderer>().sharedMaterial = CriarMaterial("M_Inimigo", new Color(0.75f, 0.22f, 0.15f), 0.2f);
            var inimigo = inimigoGo.AddComponent<InimigoTeste>();

            // inimigo zumbi: anda ate o jogador e ataca
            var zumbi = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ZumbiPrefabPath));
            zumbi.transform.position = new Vector3(-2.5f, 0f, 4.5f);
            zumbi.transform.rotation = Quaternion.LookRotation(-zumbi.transform.position);

            // moedas no chao para testar (clique nelas para pegar)
            // pistola e rifle no chao perto do inicio (clique para pegar; Q coloca na mao)
            foreach (var (pf, pi, ang) in new[] { (pistolaChaoPrefab, new Vector3(1.3f, 0f, 1.9f), 35f), (rifleChaoPrefab, new Vector3(-1.1f, 0f, 2.3f), -25f) })
                if (pf) ((GameObject)PrefabUtility.InstantiatePrefab(pf)).transform.SetPositionAndRotation(pi, Quaternion.Euler(0f, ang, 0f));
            // caixas de municao e caixa medica perto do inicio, para testar (clique nelas para pegar; H usa o kit)
            foreach (var (pf, pi, ang) in new[] { (caixaPistolaPrefab, new Vector3(2.3f, 0f, -0.6f), 20f), (caixaRiflePrefab, new Vector3(2.8f, 0f, -1.5f), -35f),
                                                  (caixaMedicaPrefab, new Vector3(-1.6f, 0f, -2.2f), 160f) })
                if (pf) ((GameObject)PrefabUtility.InstantiatePrefab(pf)).transform.SetPositionAndRotation(pi, Quaternion.Euler(0f, ang, 0f));
            foreach (var (pm2, qtd) in new[] { (new Vector3(1.4f, 0f, -1.2f), 5), (new Vector3(-1.8f, 0f, 1.0f), 12) })
            {
                var m = (GameObject)PrefabUtility.InstantiatePrefab(moedasPrefab);
                m.transform.position = pm2;
                m.GetComponent<ItemChao>().quantidade = qtd;
            }

            // spawn automatico de zumbis pelo mapa
            var spawn = new GameObject("SpawnZumbis");
            var sp = spawn.AddComponent<ZumbiSpawner>();
            sp.prefabZumbi = AssetDatabase.LoadAssetAtPath<GameObject>(ZumbiPrefabPath);
            sp.dropMoedas = null;                                           // zumbis nao soltam nada
            Log($"Caixas de madeira no mapa: {EspalharCaixas(caixaMadeiraPrefab)}");
            sp.jogador = personagem.transform;
            sp.area = new Vector2(TamanhoMapa * 0.75f, TamanhoMapa * 0.75f);
            sp.maxVivos = 16;
            sp.iniciais = 10;
            sp.intervalo = 5f;
            sp.distanciaMinJogador = 12f;
            sp.distanciaMaxJogador = 70f;
            // grama/capim espalhado pelo mapa (vento + personagens empurrando)
            var (malhasGrama, matGrama) = PrepararGrama();
            if (matGrama)
            {
                var grama = new GameObject("Grama");
                var cg = grama.AddComponent<CampoGrama>();
                cg.malhas = malhasGrama;
                cg.material = matGrama;
                cg.area = new Vector2(TamanhoMapa * 0.95f, TamanhoMapa * 0.95f);
            }
            var spawnB = new GameObject("SpawnBandidos");
            var sb = spawnB.AddComponent<BandidoSpawner>();
            sb.prefabs = bandidosPrefabs.ToArray();
            sb.jogador = personagem.transform;
            sb.area = new Vector2(TamanhoMapa * 0.75f, TamanhoMapa * 0.75f);
            Log($"Mapa {TamanhoMapa} x {TamanhoMapa} m | zumbis: ate {sp.maxVivos} ({sp.iniciais} no inicio) | bandidos: ate {sb.maxVivos} ({sb.iniciais} no inicio), {sb.prefabs.Length} tipos");

            // camera isometrica 3/4 (perspectiva) que segue o personagem, zoom no scroll
            var cam = Camera.main;
            cam.orthographic = false;
            cam.fieldOfView = 35f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            var iso = cam.gameObject.AddComponent<CameraIsometrica>();
            iso.alvo = personagem.transform;
            PosicionarCameraIso(cam, iso);
            var luz = Object.FindAnyObjectByType<Light>();
            if (luz) luz.transform.rotation = Quaternion.Euler(50f, 150f, 0f);
            ConsumiveisSetup.Integrar(cena);
            PassosDuranteAcao.Configurar();
            AgachadoSetup.Configurar();
            EditorSceneManager.SaveScene(cena, CenaPath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(CenaPath, true) };
            Log("Cena criada: " + CenaPath + " (botao esquerdo = andar, duplo/Shift = correr, direito = atacar, scroll = zoom)");

            Relatorio(personagem);
            VerificarAnimacoes(personagem, clips);
            CapturarCombate(personagem, cam);
            VerificarMorteNascimento(personagem, cam);
            VerificarZumbi(zumbi, cam);
            VerificarEspada(personagem, cam);
            VerificarPistola(personagem, cam);
            VerificarRifle(personagem, cam);
            FotoMoedas(cam);
            FotoItensNovos(cam);
            FotoCurar(personagem, cam);
            FotoArmasCorpo(personagem, cam);
            TestarIAZumbi();
            TestarBandidos();
            FotoBandidos(cam);
            FotoGrama(cam);

            AssetDatabase.SaveAssets();
            var rel = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Logs/unity_relatorio.txt"));
            Directory.CreateDirectory(Path.GetDirectoryName(rel));
            File.WriteAllText(rel, relatorio.ToString(), Encoding.UTF8);
        }

        // ------------------------------------------------------------------ animacoes

        internal static Dictionary<string, AnimationClip> ImportarClips(string path, string[] nomes, Avatar avatar)
        {
            var resultado = new Dictionary<string, AnimationClip>();
            var imp = (ModelImporter)AssetImporter.GetAtPath(path);
            if (imp == null) { Log("Sem FBX de animacoes em " + path); return resultado; }
            imp.preserveHierarchy = true;     // mantem o no "Armature" (igual ao FBX do modelo)
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            imp.sourceAvatar = avatar;
            imp.importAnimation = true;
            imp.importBlendShapes = false;
            imp.bakeAxisConversion = false;
            imp.clipAnimations = new ModelImporterClipAnimation[0];
            imp.SaveAndReimport();      // gera os clips padrao a partir das takes do FBX

            var lista = new List<ModelImporterClipAnimation>();
            foreach (var c in imp.defaultClipAnimations)
            {
                string nome = c.takeName.Split('|').Last();
                if (!nomes.Contains(nome) || lista.Any(x => x.name == nome)) continue;
                c.name = nome;
                c.loopTime = !SemLoop.Contains(nome);
                // animacoes "no lugar": raiz fixa, tudo vai para a pose
                c.lockRootRotation = true; c.keepOriginalOrientation = true;
                c.lockRootHeightY = true; c.keepOriginalPositionY = true;
                c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
                lista.Add(c);
            }
            imp.clipAnimations = lista.ToArray();
            imp.SaveAndReimport();

            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>())
                if (!c.name.StartsWith("__preview__")) resultado[c.name] = c;
            Log($"Clips de {Path.GetFileName(path)}: " + string.Join(", ", resultado.Values.Select(c => $"{c.name} ({c.length:F2}s, loop={c.isLooping})")));
            var faltando = nomes.Where(n => !resultado.ContainsKey(n)).ToArray();
            if (faltando.Length > 0) throw new System.Exception("Clips ausentes: " + string.Join(", ", faltando));
            return resultado;
        }

        static AnimatorStateTransition Transicao(AnimatorState de, AnimatorState para, float duracao, bool exitTime = false, float tempoSaida = 0f)
        {
            var t = de.AddTransition(para);
            t.hasExitTime = exitTime;
            t.exitTime = tempoSaida;
            t.hasFixedDuration = true;
            t.duration = duracao;
            return t;
        }

        static AnimatorController CriarController(Dictionary<string, AnimationClip> clips)
        {
            AssetDatabase.DeleteAsset(ControllerAntigo);
            AssetDatabase.DeleteAsset(ControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            ctrl.AddParameter("Velocidade", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("VelocidadeAlvo", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("OlharLados", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("BalancarPe", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Atacar", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("TipoAtaque", AnimatorControllerParameterType.Int);
            var sm = ctrl.layers[0].stateMachine;
            const AnimatorConditionMode Maior = AnimatorConditionMode.Greater, Menor = AnimatorConditionMode.Less;

            // ---------------------------------------------------------------- idles
            var padrao = sm.AddState("Idle_Padrao", new Vector3(250, 0));
            padrao.motion = clips["Idle_Padrao"];
            sm.defaultState = padrao;
            var idles = new List<AnimatorState> { padrao };
            foreach (var (nome, trigger, pos) in new[] { ("Idle_OlharLados", "OlharLados", new Vector3(250, -120)), ("Idle_BalancarPe", "BalancarPe", new Vector3(250, 120)) })
            {
                var st = sm.AddState(nome, pos);
                st.motion = clips[nome];
                Transicao(padrao, st, 0.4f).AddCondition(AnimatorConditionMode.If, 0, trigger);
                Transicao(st, padrao, 0.4f, true, 0.95f);
                idles.Add(st);
            }

            // ---------------------------------------------------------------- locomocao
            var andarIni = sm.AddState("Andar_Inicio", new Vector3(550, -60));
            andarIni.motion = clips["Andar_Inicio"];
            var correrIni = sm.AddState("Correr_Inicio", new Vector3(550, -160));
            correrIni.motion = clips["Correr_Inicio"];
            var loco = ctrl.CreateBlendTreeInController("Locomocao", out BlendTree arvore, 0);
            arvore.blendType = BlendTreeType.Simple1D;
            arvore.blendParameter = "Velocidade";
            arvore.useAutomaticThresholds = false;
            arvore.AddChild(clips["Andar"], VelocidadeAndar);
            // corrida: sem arma = Correr; com a espada = Correr_Espada (parametro ArmadoPeso 0/1, o script controla)
            ctrl.AddParameter(new AnimatorControllerParameter { name = "ArmadoPeso", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            var corrida = new BlendTree { name = "Corrida", blendType = BlendTreeType.Simple1D, blendParameter = "ArmadoPeso", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(corrida, ctrl);
            corrida.AddChild(clips["Correr"], 0f);
            corrida.AddChild(clips["Correr_Espada"], 1f);
            arvore.AddChild(corrida, VelocidadeCorrer);
            var andarPar = sm.AddState("Andar_Parar", new Vector3(550, 60));
            andarPar.motion = clips["Andar_Parar"];
            var correrPar = sm.AddState("Correr_Parar", new Vector3(550, 160));
            correrPar.motion = clips["Correr_Parar"];

            foreach (var st in idles)
            {
                // a primeira transicao tem prioridade: se quer correr, comeca correndo
                Transicao(st, correrIni, 0.12f).AddCondition(Maior, LimiteCorrer, "VelocidadeAlvo");
                Transicao(st, andarIni, 0.15f).AddCondition(Maior, 0.1f, "VelocidadeAlvo");
            }
            // os fins de Andar_Inicio / Correr_Inicio sao iguais ao comeco dos ciclos: troca alinhada
            // Andar_Inicio termina igual ao Andar na fase 0.1: sai em 90% e entra no ciclo na fase equivalente
            float restante = 0.1f * TempoInicioAndar;
            var tA = Transicao(andarIni, loco, restante, true, 0.9f);
            tA.offset = FaseFimInicioAndar - restante / CicloAndar;
            var tC = Transicao(correrIni, loco, 0.06f, true, 0.90f);
            tC.offset = 0.91f;
            Transicao(andarIni, andarPar, 0.25f).AddCondition(Menor, 0.1f, "VelocidadeAlvo");
            Transicao(correrIni, correrPar, 0.2f).AddCondition(Menor, 0.1f, "VelocidadeAlvo");

            var pc = Transicao(loco, correrPar, 0.15f);
            pc.AddCondition(Menor, 0.1f, "VelocidadeAlvo");
            pc.AddCondition(Maior, LimiteCorrer, "Velocidade");
            Transicao(loco, andarPar, 0.25f).AddCondition(Menor, 0.1f, "VelocidadeAlvo");

            foreach (var par in new[] { andarPar, correrPar })
            {
                Transicao(par, padrao, 0.15f, true, 0.9f);
                Transicao(par, correrIni, 0.2f).AddCondition(Maior, LimiteCorrer, "VelocidadeAlvo");
                Transicao(par, andarIni, 0.2f).AddCondition(Maior, 0.1f, "VelocidadeAlvo");
            }

            // ---------------------------------------------------------------- ataques (alternados pelo script CombatePersonagem)
            var soco = sm.AddState("Ataque_Soco", new Vector3(250, 280));
            soco.motion = clips["Ataque_Soco"];
            soco.tag = "Ataque";
            var chute = sm.AddState("Ataque_Chute", new Vector3(550, 280));
            chute.motion = clips["Ataque_Chute"];
            chute.tag = "Ataque";
            var cruzado = sm.AddState("Ataque_Cruzado", new Vector3(250, 360));
            cruzado.motion = clips["Ataque_Cruzado"];
            cruzado.tag = "Ataque";
            var lateral = sm.AddState("Ataque_Chute_Lateral", new Vector3(550, 360));
            lateral.motion = clips["Ataque_Chute_Lateral"];
            lateral.tag = "Ataque";
            var golpeEspada = sm.AddState("Ataque_Espada", new Vector3(850, 360));
            golpeEspada.motion = clips["Ataque_Espada"];
            golpeEspada.tag = "Ataque";
            foreach (var (st, tipo) in new[] { (soco, 0), (chute, 1), (cruzado, 2), (lateral, 3), (golpeEspada, 4) })
            {
                var t = sm.AddAnyStateTransition(st);
                t.AddCondition(AnimatorConditionMode.If, 0, "Atacar");
                t.AddCondition(AnimatorConditionMode.Equals, tipo, "TipoAtaque");
                t.canTransitionToSelf = false;
                t.hasFixedDuration = true;
                t.duration = 0.08f;
                Transicao(st, padrao, 0.12f, true, 0.95f);
            }

            // ---------------------------------------------------------------- pegar item do chao
            ctrl.AddParameter("Pegar", AnimatorControllerParameterType.Trigger);
            var pegar = sm.AddState("Pegar_Item", new Vector3(850, 440));
            pegar.motion = clips["Pegar_Item"];
            pegar.tag = "Pegar";
            var tPega = sm.AddAnyStateTransition(pegar);
            tPega.AddCondition(AnimatorConditionMode.If, 0, "Pegar");
            tPega.canTransitionToSelf = false;
            tPega.hasFixedDuration = true;
            tPega.duration = 0.15f;
            Transicao(pegar, padrao, 0.15f, true, 0.95f);

            // ---------------------------------------------------------------- curar (enfaixa o braco)
            ctrl.AddParameter("Curar", AnimatorControllerParameterType.Trigger);
            var curar = sm.AddState("Curar", new Vector3(850, 520));
            curar.motion = clips["Curar"];
            curar.tag = "Curar";
            var tCura = sm.AddAnyStateTransition(curar);
            tCura.AddCondition(AnimatorConditionMode.If, 0, "Curar");
            tCura.canTransitionToSelf = false;
            tCura.hasFixedDuration = true;
            tCura.duration = 0.15f;
            Transicao(curar, padrao, 0.15f, true, 0.96f);

            // ---------------------------------------------------------------- morte, transicao e nascimento
            ctrl.AddParameter("Morrer", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Renascer", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Nascer", AnimatorControllerParameterType.Trigger);
            var morte = sm.AddState("Morte", new Vector3(850, 280));
            morte.motion = clips["Morte"];
            morte.tag = "Vida";
            var levantar = sm.AddState("Morte_Para_Nascimento", new Vector3(850, 380));
            levantar.motion = clips["Morte_Para_Nascimento"];
            levantar.tag = "Vida";
            var nascer = sm.AddState("Nascimento", new Vector3(550, 380));
            nascer.motion = clips["Nascimento"];
            nascer.tag = "Vida";

            var tMorre = sm.AddAnyStateTransition(morte);
            tMorre.AddCondition(AnimatorConditionMode.If, 0, "Morrer");
            tMorre.canTransitionToSelf = false;
            tMorre.hasFixedDuration = true;
            tMorre.duration = 0.15f;
            // deitado: so levanta quando pedir (Renascer); fim da morte = inicio da transicao (troca sem mistura)
            Transicao(morte, levantar, 0f, true, 0.99f).AddCondition(AnimatorConditionMode.If, 0, "Renascer");
            Transicao(levantar, nascer, 0f, true, 0.999f);
            Transicao(nascer, padrao, 0.12f, true, 0.95f);
            // nascer direto (ex.: ao entrar no jogo): comeca ajoelhado
            var tNasce = sm.AddAnyStateTransition(nascer);
            tNasce.AddCondition(AnimatorConditionMode.If, 0, "Nascer");
            tNasce.canTransitionToSelf = false;
            tNasce.hasFixedDuration = true;
            tNasce.duration = 0f;

            // ---------------------------------------------------------------- pistola (logo depois da camada base)
            CriarCamadasPistola(ctrl, clips);
            CriarCamadaRifle(ctrl, clips);

            // ---------------------------------------------------------------- camadas de dano (ADITIVAS)
            // somam a reacao de dano por cima do que estiver tocando (ataque, andar, idle).
            //  Dano_Tronco  : tronco e cabeca - sempre ativa
            //  Dano_Membros : bracos e pernas - o script CombatePersonagem desliga durante os ataques,
            //                 para o soco e o chute manterem a forma enquanto ele leva dano
            var mTronco = CriarMascara("Mascara_Tronco", AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head);
            var mMembros = CriarMascara("Mascara_Membros",
                AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.LeftLeg, AvatarMaskBodyPart.RightLeg,
                AvatarMaskBodyPart.LeftHandIK, AvatarMaskBodyPart.RightHandIK, AvatarMaskBodyPart.LeftFootIK, AvatarMaskBodyPart.RightFootIK,
                AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers);
            CriarCamadaDano(ctrl, clips, "Dano_Tronco", mTronco, "");
            CriarCamadaDano(ctrl, clips, "Dano_Membros", mMembros, "_Membros");

            // ---------------------------------------------------------------- camada "Virar" (ADITIVA)
            // o tronco (cabeca primeiro) vira para o novo lado antes do corpo terminar de girar.
            // Giro: -1 = direita, 0 = reto, +1 = esquerda (o ControleJogador calcula pela diferenca de direcao)
            ctrl.AddParameter("Giro", AnimatorControllerParameterType.Float);
            ctrl.AddParameter(new AnimatorControllerParameter { name = "TempoVirar", type = AnimatorControllerParameterType.Float, defaultFloat = 0.99f });
            var camadaVirar = new AnimatorControllerLayer
            {
                name = "Virar",
                defaultWeight = 1f,
                blendingMode = AnimatorLayerBlendingMode.Additive,
                avatarMask = mTronco,
                stateMachine = new AnimatorStateMachine { name = "Virar", hideFlags = HideFlags.HideInHierarchy },
            };
            AssetDatabase.AddObjectToAsset(camadaVirar.stateMachine, ctrl);
            ctrl.AddLayer(camadaVirar);
            var smV = ctrl.layers[ctrl.layers.Length - 1].stateMachine;
            var arvoreVirar = new BlendTree { name = "Virar", blendType = BlendTreeType.Simple1D, blendParameter = "Giro", useAutomaticThresholds = false, hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(arvoreVirar, ctrl);
            arvoreVirar.AddChild(clips["Virar_Direita"], -1f);
            arvoreVirar.AddChild(clips["Virar_Neutro"], 0f);
            arvoreVirar.AddChild(clips["Virar_Esquerda"], 1f);
            var estadoVirar = smV.AddState("Virar", new Vector3(250, 0));
            estadoVirar.motion = arvoreVirar;
            estadoVirar.timeParameterActive = true;          // fica parado no ultimo quadro (pose virada)
            estadoVirar.timeParameter = "TempoVirar";
            smV.defaultState = estadoVirar;

            AssetDatabase.SaveAssets();
            Log("Animator Controller criado: " + ControllerPath + " (camadas: Base + Dano_Tronco + Dano_Membros, aditivas)");
            return ctrl;
        }

        // ------------------------------------------------------------------ teste da IA do zumbi (simulado no editor)

        /// <summary>Simula a IA dos zumbis numa area separada (x = 200) e escreve o resultado no relatorio.</summary>
        static void TestarIAZumbi()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ZumbiPrefabPath);
            var lixo = new List<GameObject>();
            var origem = new Vector3(200f, 0f, 0f);
            Random.InitState(7);
            try
            {
                var chao = GameObject.CreatePrimitive(PrimitiveType.Plane);
                chao.transform.position = origem;
                chao.transform.localScale = new Vector3(6f, 1f, 6f);
                lixo.Add(chao);
                var alvo = new GameObject("AlvoTeste");
                alvo.transform.position = origem;
                var cap = alvo.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 0.86f, 0f);
                cap.height = 1.7f;
                cap.radius = 0.28f;
                alvo.AddComponent<Combatente>().faccao = Faccao.Jogador;
                alvo.SendMessage("OnEnable", SendMessageOptions.DontRequireReceiver);
                lixo.Add(alvo);

                InimigoZumbi Criar(Vector3 rel, Vector3 olhar)
                {
                    var go = (GameObject)Object.Instantiate(prefab, origem + rel, Quaternion.LookRotation(olhar));
                    lixo.Add(go);
                    var z = go.GetComponent<InimigoZumbi>();
                    z.alvo = alvo.transform;
                    z.voltarDepoisDe = 0f;
                    z.SendMessage("Awake");
                    z.SendMessage("OnEnable");
                    var a = go.GetComponent<Animator>();
                    a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    a.Rebind();
                    a.Update(0f);
                    return z;
                }
                void Simular(IEnumerable<InimigoZumbi> zs, float segundos, System.Action<float> cada = null)
                {
                    const float dt = 1f / 30f;
                    for (float t = 0f; t < segundos; t += dt)
                    {
                        foreach (var z in zs)
                        {
                            if (!z) continue;
                            z.Tick(dt);
                            z.GetComponent<Animator>().Update(dt);
                        }
                        Physics.SyncTransforms();
                        cada?.Invoke(t);
                    }
                }
                void Limpar(params InimigoZumbi[] zs)
                {
                    foreach (var z in zs) { InimigoZumbi.Todos.Remove(z); Object.DestroyImmediate(z.gameObject); }
                }

                // A) visao: de frente a 6 m percebe; de costas a 6 m nao percebe
                var frente = Criar(new Vector3(0f, 0f, 6f), Vector3.back);
                var costas = Criar(new Vector3(6f, 0f, 0f), Vector3.right);
                Simular(new[] { frente, costas }, 1.0f);
                Log($"IA zumbi | visao: de frente a 6 m -> {frente.Estado} | de costas a 6 m -> {costas.Estado} (esperado Perseguindo / Vagando)");
                Limpar(frente, costas);

                // B) chamar o grupo: A ve o jogador, B (de costas, a 3 m de A) e chamado
                var za = Criar(new Vector3(0f, 0f, 7f), Vector3.back);
                var zb = Criar(new Vector3(2.5f, 0f, 8.5f), Vector3.forward);
                Simular(new[] { za, zb }, 0.6f);
                Log($"IA zumbi | grupo: quem viu -> {za.Estado} | chamado (de costas) -> {zb.Estado} (esperado Perseguindo / Perseguindo)");
                Limpar(za, zb);

                // C) cercar: 4 zumbis saindo juntos do mesmo lado
                var grupo = new List<InimigoZumbi>();
                for (int i = 0; i < 4; i++)
                    grupo.Add(Criar(new Vector3(-0.6f + i * 0.4f, 0f, 6f + (i % 2) * 0.5f), Vector3.back));
                int ataques = 0;
                var atacandoAntes = new bool[4];
                Simular(grupo, 16f, t =>
                {
                    for (int i = 0; i < 4; i++)
                    {
                        if (grupo[i].Atacando && !atacandoAntes[i]) ataques++;
                        atacandoAntes[i] = grupo[i].Atacando;
                    }
                });
                float menorEntre = 99f, maisLonge = 0f;
                var angulos = new List<float>();
                for (int i = 0; i < 4; i++)
                {
                    var p = grupo[i].transform.position;
                    var d = new Vector3(p.x - origem.x, 0f, p.z - origem.z);
                    maisLonge = Mathf.Max(maisLonge, d.magnitude);
                    angulos.Add(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
                    for (int j = i + 1; j < 4; j++)
                        menorEntre = Mathf.Min(menorEntre, Vector3.Distance(p, grupo[j].transform.position));
                }
                angulos.Sort();
                Log($"IA zumbi | cercar: distancia ao jogador ate {maisLonge:F2} m | menor distancia entre zumbis {menorEntre:F2} m | " +
                    $"angulos em volta do jogador {string.Join(", ", angulos.Select(a => a.ToString("F0")))} | ataques {ataques} | " +
                    $"velocidades {string.Join(", ", grupo.Select(z => z.VelocidadeEste.ToString("F2")))}");
                Limpar(grupo.ToArray());

                // D) golpe forte durante a armacao do ataque: cancela, empurra e atordoa
                var zg = Criar(new Vector3(0f, 0f, 0.95f), Vector3.back);
                zg.Alertar(alvo.transform.position, false);
                float tAtaque = -1f;
                Simular(new[] { zg }, 3f, t => { if (zg.Atacando && tAtaque < 0f) tAtaque = t; });
                Vector3 antes = zg.transform.position, depois = antes;
                bool atacandoAntesGolpe = false, canceladoLog = false;
                float tGolpe = -1f;
                var estadoAposGolpe = InimigoZumbi.EstadoIA.Vagando;
                // espera o proximo ataque e acerta 0.3 s depois de comecar
                float t0 = -1f;
                Simular(new[] { zg }, 4f, t =>
                {
                    if (t0 < 0f && zg.Atacando) t0 = t;
                    if (t0 >= 0f && t - t0 >= 0.3f && t - t0 < 0.3f + 1f / 30f)
                    {
                        atacandoAntesGolpe = zg.Atacando;
                        antes = zg.transform.position;
                        zg.ReceberGolpe(20, alvo.transform.position, true);
                        canceladoLog = !zg.Atacando;
                        estadoAposGolpe = zg.Estado;
                        tGolpe = t;
                    }
                    if (tGolpe >= 0f && t - tGolpe >= 0.3f && t - tGolpe < 0.3f + 1f / 30f) depois = zg.transform.position;
                });
                Log($"IA zumbi | golpe forte: estava atacando {atacandoAntesGolpe} -> ataque cancelado {canceladoLog} | estado {estadoAposGolpe} | empurrado {Vector3.Distance(antes, depois):F2} m | estado no fim {zg.Estado} | primeiro ataque aos {tAtaque:F2} s");
                Limpar(zg);

                // E) obstaculo entre o zumbi e o jogador: desvia e chega
                var caixa = GameObject.CreatePrimitive(PrimitiveType.Cube);
                caixa.transform.position = origem + new Vector3(0f, 0.75f, 3f);
                caixa.transform.localScale = new Vector3(2.4f, 1.5f, 0.6f);
                lixo.Add(caixa);
                var zo = Criar(new Vector3(0.2f, 0f, 6f), Vector3.back);
                zo.Alertar(alvo.transform.position, false);
                float chegou = -1f;
                Simular(new[] { zo }, 25f, t =>
                {
                    var p = zo.transform.position;
                    if (chegou < 0f && new Vector2(p.x - origem.x, p.z - origem.z).magnitude <= 1.3f) chegou = t;
                });
                Log($"IA zumbi | obstaculo: {(chegou >= 0f ? $"contornou e chegou em {chegou:F1} s" : "NAO chegou")} | estado {zo.Estado}");
                Limpar(zo);
            }
            catch (System.Exception e)
            {
                Log("IA zumbi | teste falhou: " + e.Message);
                Debug.LogException(e);
            }
            finally
            {
                InimigoZumbi.Todos.Clear();
                foreach (var g in lixo) if (g) Object.DestroyImmediate(g);
            }
        }

        // ------------------------------------------------------------------ moedas

        /// <summary>Foto das moedas com a linha vertical (objeto temporario, nao fica salvo na cena).</summary>
        static void FotoMoedas(Camera cam)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MoedasPrefabPath);
            var m = (GameObject)Object.Instantiate(prefab, new Vector3(30f, 0f, 30f), Quaternion.identity);
            m.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);       // cria a linha fora do Play
            var item = m.GetComponent<ItemChao>();
            int linhas = m.GetComponentsInChildren<LineRenderer>().Length;
            var lr = m.GetComponentInChildren<LineRenderer>();
            Log($"Moedas: {linhas} linhas (nucleo + clarao) | shader da linha: {(lr && lr.sharedMaterial ? lr.sharedMaterial.shader.name : "nenhum")} | centro {item.Centro.ToString("F3")}");
            var pos = cam.transform.position;
            var rot = cam.transform.rotation;
            bool orto = cam.orthographic;
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            foreach (var (off, arq) in new[] { (new Vector3(0.45f, 0.35f, -0.55f), "unity_moedas_perto.png"), (new Vector3(4.5f, 6f, -4.5f), "unity_moedas_iso.png") })
            {
                cam.transform.position = item.Centro + off;
                cam.transform.LookAt(item.Centro + Vector3.up * 0.1f);
                item.Aplicar();
                Capturar(cam, arq);
            }
            Object.DestroyImmediate(m);
            cam.orthographic = orto;
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        /// <summary>Cria a configuracao compartilhada da linha dos itens (so se ainda nao existir: guarda os ajustes).</summary>
        static void CriarConfigLinha()
        {
            var pasta = Raiz + "/Resources";
            if (!AssetDatabase.IsValidFolder(pasta)) AssetDatabase.CreateFolder(Raiz, "Resources");
            var path = pasta + "/" + ConfigLinhaItem.NomeResources + ".asset";
            var cfg = AssetDatabase.LoadAssetAtPath<ConfigLinhaItem>(path);
            if (cfg) { Log($"Config da linha dos itens: {path} (mantida: comprimento {cfg.linha.comprimento:F2} m)"); return; }
            cfg = ScriptableObject.CreateInstance<ConfigLinhaItem>();
            cfg.linha.comprimento = 1f;
            AssetDatabase.CreateAsset(cfg, path);
            AssetDatabase.SaveAssets();
            Log("Config da linha dos itens criada: " + path);
        }

        static GameObject CriarPrefabMoedas()
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(MoedasModelo);
            if (imp == null) throw new System.Exception("FBX das moedas nao encontrado em " + MoedasModelo);
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.bakeAxisConversion = false;
            imp.importAnimation = false;
            imp.animationType = ModelImporterAnimationType.None;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importBlendShapes = false;
            imp.importNormals = ModelImporterNormals.Import;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach (var (nome, cor, suave) in new[] { ("M_Ouro", new Color(0.95f, 0.70f, 0.18f), 0.65f), ("M_Ouro_Escuro", new Color(0.62f, 0.42f, 0.10f), 0.50f) })
            {
                var m = CriarMaterial(nome, cor, suave);
                m.SetFloat("_Metallic", 0.8f);
                EditorUtility.SetDirty(m);
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), nome), m);
            }
            imp.SaveAndReimport();
            var raiz = new GameObject("Moedas");
            var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(MoedasModelo));
            modelo.name = "Modelo";
            modelo.transform.SetParent(raiz.transform, false);
            foreach (var r in modelo.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
            var item = raiz.AddComponent<ItemChao>();
            item.nomeItem = "Moedas";
            item.quantidade = 5;
            var prefab = PrefabUtility.SaveAsPrefabAsset(raiz, MoedasPrefabPath);
            var mf = modelo.GetComponentInChildren<MeshFilter>();
            Log($"Prefab das moedas criado: {MoedasPrefabPath} ({mf.sharedMesh.triangles.Length / 3} triangulos, tamanho {mf.sharedMesh.bounds.size.ToString("F2")})");
            Object.DestroyImmediate(raiz);
            return prefab;
        }

        // ------------------------------------------------------------------ pistola

        /// <summary>Direcoes da pistola na pose T (espaco da Unity), calculadas no Blender: cano (+Z local) e cima (+Y local).</summary>
        static readonly Vector3 PistolaCano = new Vector3(0.9855f, -0.0376f, -0.1653f);
        static readonly Vector3 PistolaCima = new Vector3(0.1661f, 0.0199f, 0.9859f);

        /// <summary>Camadas do Animator para a pistola: "Pistola" (corpo todo) e "Pistola_Recarga" (tronco e bracos).</summary>
        static void CriarCamadasPistola(AnimatorController ctrl, Dictionary<string, AnimationClip> clips)
        {
            ctrl.AddParameter("Mirando", AnimatorControllerParameterType.Bool);
            ctrl.AddParameter("AtirarPistola", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("RecarregarPistola", AnimatorControllerParameterType.Trigger);

            // ---- corpo todo: pronta/andar/correr com a pistola, mirar e atirar (o script liga o peso)
            var camada = new AnimatorControllerLayer
            {
                name = "Pistola",
                defaultWeight = 0f,
                blendingMode = AnimatorLayerBlendingMode.Override,
                iKPass = true,                               // IK da mao esquerda presa na pistola (MaoApoioPistola)
                stateMachine = new AnimatorStateMachine { name = "Pistola", hideFlags = HideFlags.HideInHierarchy },
            };
            AssetDatabase.AddObjectToAsset(camada.stateMachine, ctrl);
            ctrl.AddLayer(camada);
            int iP = ctrl.layers.Length - 1;
            var sm = ctrl.layers[iP].stateMachine;
            var loco = ctrl.CreateBlendTreeInController("Locomocao_Pistola", out BlendTree arvore, iP);
            arvore.blendType = BlendTreeType.Simple1D;
            arvore.blendParameter = "Velocidade";
            arvore.useAutomaticThresholds = false;
            arvore.AddChild(clips["Pistola_Pronta"], 0f);
            arvore.AddChild(clips["Pistola_Andar"], VelocidadeAndar);
            arvore.AddChild(clips["Pistola_Correr"], VelocidadeCorrer);
            sm = ctrl.layers[iP].stateMachine;
            sm.defaultState = loco;
            var mirar = sm.AddState("Mirar", new Vector3(550, -80));
            mirar.motion = clips["Pistola_Mirar"];
            var atirar = sm.AddState("Atirar", new Vector3(550, 80));
            atirar.motion = clips["Pistola_Atirar"];
            Transicao(loco, mirar, 0.12f).AddCondition(AnimatorConditionMode.If, 0, "Mirando");
            Transicao(mirar, loco, 0.2f).AddCondition(AnimatorConditionMode.IfNot, 0, "Mirando");
            var tTiro = sm.AddAnyStateTransition(atirar);
            tTiro.AddCondition(AnimatorConditionMode.If, 0, "AtirarPistola");
            tTiro.canTransitionToSelf = true;          // atirar de novo reinicia o coice
            tTiro.hasFixedDuration = true;
            tTiro.duration = 0f;
            Transicao(atirar, mirar, 0.08f, true, 0.95f).AddCondition(AnimatorConditionMode.If, 0, "Mirando");
            Transicao(atirar, loco, 0.2f, true, 0.95f).AddCondition(AnimatorConditionMode.IfNot, 0, "Mirando");

            // ---- recarga so no tronco e bracos (as pernas continuam andando)
            var mSup = CriarMascara("Mascara_Pistola_Superior", AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head,
                AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers,
                AvatarMaskBodyPart.LeftHandIK, AvatarMaskBodyPart.RightHandIK);
            var camadaR = new AnimatorControllerLayer
            {
                name = "Pistola_Recarga",
                defaultWeight = 0f,
                blendingMode = AnimatorLayerBlendingMode.Override,
                avatarMask = mSup,
                stateMachine = new AnimatorStateMachine { name = "Pistola_Recarga", hideFlags = HideFlags.HideInHierarchy },
            };
            AssetDatabase.AddObjectToAsset(camadaR.stateMachine, ctrl);
            ctrl.AddLayer(camadaR);
            var smR = ctrl.layers[ctrl.layers.Length - 1].stateMachine;
            // um estado so: fica parado no ultimo quadro (pose pronta) enquanto o peso volta a 0
            var rec = smR.AddState("Recarregar", new Vector3(250, 0));
            rec.motion = clips["Pistola_Recarregar"];
            smR.defaultState = rec;
            var tRec = smR.AddAnyStateTransition(rec);
            tRec.AddCondition(AnimatorConditionMode.If, 0, "RecarregarPistola");
            tRec.canTransitionToSelf = true;
            tRec.hasFixedDuration = true;
            tRec.duration = 0.05f;
        }

        /// <summary>Importa a pistola (esqueleto proprio com as pecas e as animacoes delas) e cria o prefab.</summary>
        static GameObject CriarPrefabPistola()
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(PistolaModelo);
            if (imp == null) throw new System.Exception("FBX da pistola nao encontrado em " + PistolaModelo);
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.bakeAxisConversion = false;
            imp.preserveHierarchy = true;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importBlendShapes = false;
            imp.importNormals = ModelImporterNormals.Import;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach (var (nome, cor, metal, suave) in new[]
            {
                ("M_Pistola_Metal", new Color(0.20f, 0.21f, 0.23f), 0.8f, 0.55f),
                ("M_Pistola_Ferrolho", new Color(0.30f, 0.31f, 0.34f), 0.8f, 0.65f),
                ("M_Pistola_Escuro", new Color(0.08f, 0.08f, 0.09f), 0.4f, 0.35f),
                ("M_Pistola_Madeira", new Color(0.42f, 0.22f, 0.10f), 0f, 0.30f),
                ("M_Pistola_Latao", new Color(0.85f, 0.62f, 0.22f), 0.9f, 0.70f),
            })
            {
                var m = CriarMaterial(nome, cor, suave);
                m.SetFloat("_Metallic", metal);
                EditorUtility.SetDirty(m);
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), nome), m);
            }
            // clarao do tiro: sem luz (sempre brilhante)
            var pathClarao = PastaMateriais + "/M_Pistola_Clarao.mat";
            var clarao = AssetDatabase.LoadAssetAtPath<Material>(pathClarao);
            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (!clarao) { clarao = new Material(unlit); AssetDatabase.CreateAsset(clarao, pathClarao); }
            clarao.shader = unlit;
            clarao.SetColor("_BaseColor", new Color(1f, 0.85f, 0.3f));
            clarao.SetColor("_Color", new Color(1f, 0.85f, 0.3f));
            EditorUtility.SetDirty(clarao);
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_Pistola_Clarao"), clarao);
            imp.clipAnimations = new ModelImporterClipAnimation[0];
            imp.SaveAndReimport();
            var lista = new List<ModelImporterClipAnimation>();
            foreach (var c in imp.defaultClipAnimations)
            {
                var nome = c.takeName.Split('|').Last();
                if (!nome.StartsWith("Pistola_") || lista.Any(x => x.name == nome)) continue;
                c.name = nome;
                c.loopTime = nome == "Pistola_Pronta";
                lista.Add(c);
            }
            imp.clipAnimations = lista.ToArray();
            imp.SaveAndReimport();
            var clipsP = AssetDatabase.LoadAllAssetsAtPath(PistolaModelo).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            Log("Clips da pistola: " + string.Join(", ", clipsP.Values.Select(c => $"{c.name} ({c.length:F2}s)")));
            foreach (var n in new[] { "Pistola_Pronta", "Pistola_Disparo", "Pistola_Recarga" })
                if (!clipsP.ContainsKey(n)) throw new System.Exception("Clip da pistola ausente: " + n);

            // controller da propria pistola (o script PistolaArma toca os estados)
            AssetDatabase.DeleteAsset(PistolaControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(PistolaControllerPath);
            var sm = ctrl.layers[0].stateMachine;
            var pronta = sm.AddState("Pronta", new Vector3(250, 0));
            pronta.motion = clipsP["Pistola_Pronta"];
            sm.defaultState = pronta;
            foreach (var (estado, clip, pos) in new[] { ("Disparo", "Pistola_Disparo", new Vector3(550, -60)), ("Recarga", "Pistola_Recarga", new Vector3(550, 60)) })
            {
                var st = sm.AddState(estado, pos);
                st.motion = clipsP[clip];
                Transicao(st, pronta, 0f, true, 1f);
            }

            var raiz = new GameObject("Pistola");
            var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PistolaModelo));
            modelo.name = "Modelo";
            modelo.transform.SetParent(raiz.transform, false);
            var anim = modelo.GetComponent<Animator>() ?? modelo.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            raiz.AddComponent<PistolaArma>();
            int tris = modelo.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.triangles.Length / 3);
            int pecas = modelo.GetComponentsInChildren<MeshFilter>().Length;
            var prefab = PrefabUtility.SaveAsPrefabAsset(raiz, PistolaPrefabPath);
            Object.DestroyImmediate(raiz);
            Log($"Prefab da pistola criado: {PistolaPrefabPath} ({pecas} pecas, {tris} triangulos)");
            return prefab;
        }

        /// <summary>Fotos do personagem com a pistola (camadas da pistola ligadas) e direcao do cano na mira.</summary>
        static void VerificarPistola(GameObject personagem, Camera cam)
        {
            var anim = personagem.GetComponent<Animator>();
            var comb = personagem.GetComponent<CombatePersonagem>();
            if (!comb || !comb.pistola) { Log("Pistola: nao encontrada no personagem"); return; }
            int iP = anim.GetLayerIndex("Pistola"), iR = anim.GetLayerIndex("Pistola_Recarga");
            var culling = anim.cullingMode;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            bool espadaAtiva = comb.espada && comb.espada.activeSelf;
            if (comb.espada) comb.espada.SetActive(false);
            comb.pistola.SetActive(true);
            var pAnim = comb.pistola.GetComponentInChildren<Animator>();
            var origem = personagem.transform.position;
            void Amostra(string estado, float t, float vel, bool recarga, string estadoPistola, float tPistola)
            {
                anim.Rebind();
                anim.SetFloat("Velocidade", vel);
                anim.SetFloat("ArmadoPeso", 0f);
                anim.SetLayerWeight(iP, 1f);
                anim.SetLayerWeight(iR, recarga ? 1f : 0f);
                anim.Play("Idle_Padrao", 0, 0f);
                for (int c = 1; c < anim.layerCount; c++)
                {
                    var n = anim.GetLayerName(c);
                    if (n == "Virar") anim.Play("Virar", c, 0f);
                    else if (n.StartsWith("Dano")) anim.Play("Sem_Dano", c, 0f);
                }
                anim.Play(estado, iP, t);
                if (recarga) anim.Play("Recarregar", iR, t);
                anim.Update(0f);
                if (pAnim) { pAnim.Rebind(); pAnim.Play(estadoPistola, 0, tPistola); pAnim.Update(0f); }
            }
            Amostra("Mirar", 0f, 0f, false, "Pronta", 0f);
            var apoio = personagem.GetComponent<MaoApoioPistola>();
            if (apoio)
            {
                var maoE = anim.GetBoneTransform(HumanBodyBones.LeftHand);
                var centro = maoE.position + maoE.rotation * apoio.dedosNoOsso.normalized * apoio.centroDaMao;
                var alvoC = comb.pistola.transform.TransformPoint(apoio.centroPalma);
                Log($"  Mao esquerda (mirando, com IK): centro da mao a {Vector3.Distance(centro, alvoC) * 100:F1} cm do lado do cabo");
                Amostra("Locomocao_Pistola", 0f, 0f, false, "Pronta", 0f);
                centro = maoE.position + maoE.rotation * apoio.dedosNoOsso.normalized * apoio.centroDaMao;
                alvoC = comb.pistola.transform.TransformPoint(apoio.centroPalma);
                Log($"  Mao esquerda (pronta, com IK): centro da mao a {Vector3.Distance(centro, alvoC) * 100:F1} cm do lado do cabo");
                Amostra("Mirar", 0f, 0f, false, "Pronta", 0f);
            }
            var cano = comb.pistola.transform.forward;
            Log($"  Pistola mirando: cano {cano.ToString("F2")} (frente do personagem {personagem.transform.forward.ToString("F2")}) | angulo {Vector3.Angle(cano, personagem.transform.forward):F0} graus | altura {comb.pistola.transform.position.y - origem.y:F2} m");
            Amostra("Locomocao_Pistola", 0f, 0f, false, "Pronta", 0f);
            Log($"  Pistola pronta: cano {comb.pistola.transform.forward.ToString("F2")} (deve apontar para cima) | altura {comb.pistola.transform.position.y - origem.y:F2} m");

            bool orto = cam.orthographic;
            var pos = cam.transform.position;
            var rot = cam.transform.rotation;
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            var renderers = personagem.GetComponentsInChildren<SkinnedMeshRenderer>();
            var fotos = new (string estado, float t, float vel, bool rec, string ep, float tp, string arquivo)[]
            {
                ("Locomocao_Pistola", 0f, 0f, false, "Pronta", 0f, "unity_pistola_1_pronta.png"),
                ("Locomocao_Pistola", 0.3f, VelocidadeCorrer, false, "Pronta", 0f, "unity_pistola_2_correndo.png"),
                ("Mirar", 0f, 0f, false, "Pronta", 0f, "unity_pistola_3_mirando.png"),
                ("Atirar", 0.15f, 0f, false, "Disparo", 0.1f, "unity_pistola_4_coice.png"),
                ("Locomocao_Pistola", 0f, 0f, true, "Recarga", 0.3f, "unity_pistola_5_recarga.png"),
            };
            foreach (var f in fotos)
            {
                Amostra(f.estado, f.t, f.vel, f.rec, f.ep, f.tp);
                cam.transform.position = origem + new Vector3(-1.5f, 1.55f, 1.9f);
                cam.transform.LookAt(origem + new Vector3(0f, 1.05f, 0.25f));
                var temporarios = new List<GameObject>();
                foreach (var smr in renderers)
                {
                    if (!smr.enabled || !smr.gameObject.activeInHierarchy) continue;
                    if (smr.transform.IsChildOf(comb.pistola.transform)) continue;
                    var m = new Mesh();
                    smr.BakeMesh(m, true);
                    var go = new GameObject("_foto_" + smr.name);
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    temporarios.Add(go);
                    smr.enabled = false;
                }
                Capturar(cam, f.arquivo);
                foreach (var go in temporarios)
                {
                    Object.DestroyImmediate(go.GetComponent<MeshFilter>().sharedMesh);
                    Object.DestroyImmediate(go);
                }
                foreach (var smr in renderers) smr.enabled = true;
            }
            if (comb.espada) comb.espada.SetActive(espadaAtiva);
            anim.SetLayerWeight(iP, 0f);
            anim.SetLayerWeight(iR, 0f);
            anim.cullingMode = culling;
            anim.Rebind();
            cam.orthographic = orto;
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        /// <summary>IK da mao esquerda na pistola: eixos do osso da mao (pose T) e o giro do objetivo de IK do Humanoid.</summary>
        static void ConfigurarMaoApoio(GameObject personagem, PistolaArma pistola)
        {
            var anim = personagem.GetComponent<Animator>();
            var mao = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            var apoio = personagem.AddComponent<MaoApoioPistola>();
            apoio.pistola = pistola;
            // na pose T a mao esquerda aponta para a esquerda do personagem e a palma para baixo
            apoio.dedosNoOsso = Quaternion.Inverse(mao.rotation) * (personagem.transform.rotation * Vector3.left);
            apoio.palmaNoOsso = Quaternion.Inverse(mao.rotation) * (personagem.transform.rotation * Vector3.down);
            // giro entre o objetivo de IK do Humanoid e o osso (constante): mede com a animacao, sem IK
            int iP = anim.GetLayerIndex("Pistola");
            apoio.medindo = true;
            anim.Rebind();
            if (iP >= 0) anim.SetLayerWeight(iP, 1f);
            anim.Update(0f);
            if (apoio.mediu)
            {
                apoio.giroIK = Quaternion.Inverse(apoio.ultimoObjetivo) * mao.rotation;
                apoio.giroIKMedido = true;
                Log($"Mao de apoio (IK): giro do objetivo de IK medido {apoio.giroIK.eulerAngles.ToString("F0")}");
            }
            else Log("Mao de apoio (IK): giro NAO medido (o IK calcula durante o jogo)");
            apoio.medindo = false;
            if (iP >= 0) anim.SetLayerWeight(iP, 0f);
            anim.Rebind();
        }

        /// <summary>Prende a pistola no Socket_Mao_R (personagem na pose T, sem animacao aplicada).</summary>
        static GameObject AnexarPistola(GameObject personagem, GameObject pistolaPrefab)
        {
            var sock = personagem.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Socket_Mao_R");
            if (!sock) { Log("Socket_Mao_R nao encontrado: pistola nao anexada"); return null; }
            var p = (GameObject)PrefabUtility.InstantiatePrefab(pistolaPrefab, sock);
            p.name = "Pistola";
            p.transform.SetPositionAndRotation(sock.position + personagem.transform.rotation * EspadaDesloc,
                personagem.transform.rotation * Quaternion.LookRotation(PistolaCano, PistolaCima));
            return p;
        }

        // ------------------------------------------------------------------ caixas de municao e caixa medica (itens)

        /// <summary>Caixa de municao: modelo (6 faces) + textura propria (atlas de papelao impresso) + ItemChao.</summary>
        static GameObject CriarPrefabCaixaMunicao(string modeloPath, string texturaPath, string prefabPath, string nomeItem, int quantidade)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(modeloPath);
            if (imp == null) throw new System.Exception("FBX nao encontrado em " + modeloPath);
            var nome = Path.GetFileNameWithoutExtension(modeloPath);
            var ti = (TextureImporter)AssetImporter.GetAtPath(texturaPath);
            if (ti != null)
            {
                ti.sRGBTexture = true;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 4;
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturaPath);
            var mat = CriarMaterial("M_" + nome, Color.white, 0.18f);
            mat.SetTexture("_BaseMap", tex);
            mat.SetTexture("_MainTex", tex);
            EditorUtility.SetDirty(mat);
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.bakeAxisConversion = false;
            imp.importAnimation = false;
            imp.animationType = ModelImporterAnimationType.None;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importBlendShapes = false;
            imp.importNormals = ModelImporterNormals.Import;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_" + nome), mat);
            imp.SaveAndReimport();
            var raiz = new GameObject(nome);
            var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modeloPath));
            modelo.name = "Modelo";
            modelo.transform.SetParent(raiz.transform, false);
            modelo.transform.localScale = Vector3.one * EscalaItens;
            foreach (var r in modelo.GetComponentsInChildren<Renderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.sharedMaterial = mat;
            }
            var item = raiz.AddComponent<ItemChao>();
            item.nomeItem = nomeItem;
            item.quantidade = quantidade;
            var prefab = PrefabUtility.SaveAsPrefabAsset(raiz, prefabPath);
            Object.DestroyImmediate(raiz);
            Log($"Prefab {prefabPath} criado ({nomeItem} x{quantidade}, textura {(tex ? tex.width + " px" : "NAO ENCONTRADA")})");
            return prefab;
        }

        /// <summary>Caixa medica: esqueleto proprio (tampa e travas), controller com Fechada/Abrir/Aberta/Fechar, ItemChao e CaixaMedicaItem.</summary>
        static GameObject CriarPrefabCaixaMedica()
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(CaixaMedicaModelo);
            if (imp == null) throw new System.Exception("FBX da caixa medica nao encontrado em " + CaixaMedicaModelo);
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.bakeAxisConversion = false;
            imp.preserveHierarchy = true;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importBlendShapes = false;
            imp.importNormals = ModelImporterNormals.Import;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach (var (nome, cor, metal, suave) in new[]
            {
                ("M_Med_Branco", new Color(0.93f, 0.94f, 0.93f), 0f, 0.55f),
                ("M_Med_Branco_Sujo", new Color(0.84f, 0.84f, 0.82f), 0f, 0.40f),
                ("M_Med_Vermelho", new Color(0.80f, 0.10f, 0.10f), 0f, 0.55f),
                ("M_Med_Cinza", new Color(0.45f, 0.46f, 0.48f), 0.6f, 0.55f),
                ("M_Med_Interior", new Color(0.76f, 0.78f, 0.79f), 0f, 0.30f),
                ("M_Med_Atadura", new Color(0.96f, 0.95f, 0.91f), 0f, 0.10f),
                ("M_Med_Gaze", new Color(0.45f, 0.66f, 0.88f), 0f, 0.40f),
                ("M_Med_Frasco", new Color(0.70f, 0.42f, 0.17f), 0.1f, 0.75f),
            })
            {
                var m = CriarMaterial(nome, cor, suave);
                m.SetFloat("_Metallic", metal);
                EditorUtility.SetDirty(m);
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), nome), m);
            }
            imp.clipAnimations = new ModelImporterClipAnimation[0];
            imp.SaveAndReimport();
            var lista = new List<ModelImporterClipAnimation>();
            foreach (var c in imp.defaultClipAnimations)
            {
                var nome = c.takeName.Split('|').Last();
                if (!nome.StartsWith("Caixa_") || lista.Any(x => x.name == nome)) continue;
                c.name = nome;
                c.loopTime = false;
                lista.Add(c);
            }
            imp.clipAnimations = lista.ToArray();
            imp.SaveAndReimport();
            var clipsC = AssetDatabase.LoadAllAssetsAtPath(CaixaMedicaModelo).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            Log("Clips da caixa medica: " + string.Join(", ", clipsC.Values.Select(c => $"{c.name} ({c.length:F2}s)")));
            foreach (var n in new[] { "Caixa_Fechada", "Caixa_Abrir", "Caixa_Aberta", "Caixa_Fechar" })
                if (!clipsC.ContainsKey(n)) throw new System.Exception("Clip da caixa medica ausente: " + n);

            AssetDatabase.DeleteAsset(CaixaMedicaControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(CaixaMedicaControllerPath);
            var sm = ctrl.layers[0].stateMachine;
            var fechada = sm.AddState("Fechada", new Vector3(250, 0));
            fechada.motion = clipsC["Caixa_Fechada"];
            var abrir = sm.AddState("Abrir", new Vector3(500, -80));
            abrir.motion = clipsC["Caixa_Abrir"];
            var aberta = sm.AddState("Aberta", new Vector3(750, 0));
            aberta.motion = clipsC["Caixa_Aberta"];
            var fechar = sm.AddState("Fechar", new Vector3(500, 80));
            fechar.motion = clipsC["Caixa_Fechar"];
            sm.defaultState = fechada;
            Transicao(abrir, aberta, 0f, true, 1f);
            Transicao(fechar, fechada, 0f, true, 1f);

            var raiz = new GameObject("Caixa_Medica");
            var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CaixaMedicaModelo));
            modelo.name = "Modelo";
            modelo.transform.SetParent(raiz.transform, false);
            modelo.transform.localScale = Vector3.one * EscalaItens;
            var anim = modelo.GetComponent<Animator>() ?? modelo.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var r in modelo.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
            var item = raiz.AddComponent<ItemChao>();
            item.nomeItem = "Kit_Medico";
            item.quantidade = 1;
            item.raioClique = 0.35f;
            raiz.AddComponent<CaixaMedicaItem>();
            int tris = modelo.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.triangles.Length / 3);
            var prefab = PrefabUtility.SaveAsPrefabAsset(raiz, CaixaMedicaPrefabPath);
            Object.DestroyImmediate(raiz);
            Log($"Prefab da caixa medica criado: {CaixaMedicaPrefabPath} ({tris} triangulos)");
            return prefab;
        }

        /// <summary>Fotos das caixas de municao e da caixa medica (fechada e aberta) no chao.</summary>
        static void FotoItensNovos(Camera cam)
        {
            var pos = cam.transform.position;
            var rot = cam.transform.rotation;
            bool orto = cam.orthographic;
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            var centro = new Vector3(12f, 0f, -14f);              // area livre do chao
            var objs = new List<GameObject>();
            foreach (var (path, off) in new[] { (CaixaPistolaPrefabPath, new Vector3(-0.30f, 0f, 0.05f)), (CaixaRiflePrefabPath, new Vector3(0.0f, 0f, 0.25f)),
                                                (CaixaMedicaPrefabPath, new Vector3(0.38f, 0f, -0.05f)) })
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!p) continue;
                var o = (GameObject)Object.Instantiate(p, centro + off, Quaternion.Euler(0f, 15f, 0f));
                o.SendMessage("Awake", SendMessageOptions.DontRequireReceiver);
                objs.Add(o);
            }
            cam.transform.position = centro + new Vector3(0.1f, 0.85f, 1.15f);                // na frente (+Z) das caixas
            cam.transform.LookAt(centro + new Vector3(0f, 0.05f, 0.05f));
            Capturar(cam, "unity_itens_fechados.png");
            var med = objs.FirstOrDefault(o => o.GetComponent<CaixaMedicaItem>());
            var a = med ? med.GetComponentInChildren<Animator>() : null;
            if (a) { a.Play("Aberta", 0, 0f); a.Update(0f); }
            cam.transform.position = centro + new Vector3(0.55f, 0.80f, 0.85f);
            cam.transform.LookAt(centro + new Vector3(0.38f, 0.05f, -0.05f));
            Capturar(cam, "unity_caixa_medica_aberta.png");
            foreach (var o in objs) Object.DestroyImmediate(o);
            cam.orthographic = orto;
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        /// <summary>Fotos da animacao Curar (sem a atadura, que so aparece jogando).</summary>
        static void FotoCurar(GameObject personagem, Camera cam)
        {
            var anim = personagem.GetComponent<Animator>();
            var comb = personagem.GetComponent<CombatePersonagem>();
            var pos = cam.transform.position;
            var rot = cam.transform.rotation;
            bool orto = cam.orthographic;
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            var culling = anim.cullingMode;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            bool espada = comb && comb.espada && comb.espada.activeSelf;
            if (comb && comb.espada) comb.espada.SetActive(false);
            var origem = personagem.transform.position;
            var renderers = personagem.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var (t, arq) in new[] { (0.06f, "unity_curar_1.png"), (0.35f, "unity_curar_2.png"), (0.62f, "unity_curar_3.png") })
            {
                anim.Rebind();
                for (int c = 1; c < anim.layerCount; c++)
                {
                    var n = anim.GetLayerName(c);
                    if (n == "Virar") anim.Play("Virar", c, 0f);
                    else if (n.StartsWith("Dano")) anim.Play("Sem_Dano", c, 0f);
                    else anim.SetLayerWeight(c, 0f);
                }
                anim.Play("Curar", 0, t);
                anim.Update(0f);
                cam.transform.position = origem + new Vector3(-1.2f, 1.7f, 1.6f);
                cam.transform.LookAt(origem + new Vector3(0f, 1.15f, 0.15f));
                var temporarios = new List<GameObject>();
                foreach (var smr in renderers)
                {
                    if (!smr.enabled || !smr.gameObject.activeInHierarchy) continue;
                    var m = new Mesh();
                    smr.BakeMesh(m, true);
                    var go = new GameObject("_foto_" + smr.name);
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    temporarios.Add(go);
                    smr.enabled = false;
                }
                Capturar(cam, arq);
                foreach (var go in temporarios) { Object.DestroyImmediate(go.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(go); }
                foreach (var smr in renderers) smr.enabled = true;
            }
            if (comb && comb.espada) comb.espada.SetActive(espada);
            anim.cullingMode = culling;
            anim.Rebind();
            cam.orthographic = orto;
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        // ------------------------------------------------------------------ armas no chao e presas no corpo

        /// <summary>Pistola na coxa direita (pose T, espaco do personagem): cano para o chao, cabo para tras.</summary>
        static readonly Vector3 PistolaCoxaPos = new Vector3(0.215f, 0.80f, -0.02f);
        static readonly Vector3 PistolaCoxaCano = new Vector3(0f, -1f, 0f);
        static readonly Vector3 PistolaCoxaCima = new Vector3(0f, 0f, 1f);
        /// <summary>Rifle nas costas, atras do ombro direito: na vertical (cano para cima), luneta para tras.</summary>
        static readonly Vector3 RifleCostasPos = new Vector3(0.05f, 1.00f, -0.15f);
        static readonly Vector3 RifleCostasCano = new Vector3(0.12f, 1f, 0f);
        static readonly Vector3 RifleCostasCima = new Vector3(0f, 0f, -1f);
        /// <summary>Espada no quadril esquerdo: cabo na cintura (frente), lamina para baixo e para tras, face da lamina para fora.</summary>
        static readonly Vector3 EspadaCinturaPos = new Vector3(-0.19f, 0.95f, 0.07f);
        static readonly Vector3 EspadaCinturaFace = new Vector3(-1f, 0f, 0f);
        static readonly Vector3 EspadaCinturaLamina = new Vector3(0.05f, -1f, -0.55f);
        const string PistolaChaoPrefabPath = Raiz + "/Prefabs/Pistola_Chao.prefab";
        const string RifleChaoPrefabPath = Raiz + "/Prefabs/Rifle_Chao.prefab";
        const string MaterialBrilhoPath = Raiz + "/Materiais/M_BrilhoItem.mat";

        static Material CriarMaterialBrilho()
        {
            var sh = Shader.Find("PersonagemBase/BrilhoItem");
            if (!sh) { Log("ATENCAO: shader PersonagemBase/BrilhoItem nao encontrado"); return null; }
            var m = AssetDatabase.LoadAssetAtPath<Material>(MaterialBrilhoPath);
            if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, MaterialBrilhoPath); }
            m.shader = sh;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Arma deitada de lado no chao, para pegar: sem a linha de luz, com o reflexo percorrendo o corpo.</summary>
        static GameObject CriarPrefabArmaChao(string nome, string modeloPath, string nomeItem, float raioClique, Material brilho)
        {
            var raiz = new GameObject(nome);
            var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modeloPath));
            modelo.name = "Modelo";
            modelo.transform.SetParent(raiz.transform, false);
            modelo.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);           // deitada de lado
            EsconderPecasDeAnimacao(modelo);
            foreach (var r in modelo.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
            // encosta no chao
            var rs = modelo.GetComponentsInChildren<Renderer>().Where(r => r.enabled).ToArray();
            if (rs.Length > 0)
            {
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                modelo.transform.position += Vector3.up * (-b.min.y + 0.002f) - new Vector3(b.center.x, 0f, b.center.z);
            }
            var item = raiz.AddComponent<ItemChao>();
            item.nomeItem = nomeItem;
            item.quantidade = 1;
            item.raioClique = raioClique;
            item.usarConfigCompartilhada = false;
            item.linhaPropria.mostrarLinha = false;                                   // arma: reflexo em vez da linha
            var bri = raiz.AddComponent<BrilhoArmaChao>();
            bri.material = brilho;
            var path = Raiz + "/Prefabs/" + nome + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(raiz, path);
            Object.DestroyImmediate(raiz);
            Log($"Prefab {path} criado ({nomeItem}, reflexo de luz no lugar da linha)");
            return prefab;
        }

        /// <summary>Sem a animacao da arma, o clarao do tiro, a capsula e o cartucho solto ficariam aparecendo: esconde.</summary>
        static void EsconderPecasDeAnimacao(GameObject modelo)
        {
            foreach (var r in modelo.GetComponentsInChildren<Renderer>(true))
                if (r.name.Contains("Clarao") || r.name.Contains("Capsula") || r.name.Contains("Municao")) r.enabled = false;
        }

        /// <summary>Copia (so o visual) de uma arma presa num osso do corpo. Pose T, espaco do personagem.</summary>
        static GameObject CriarArmaNoCorpo(GameObject personagem, string modeloPath, HumanBodyBones osso, Vector3 pos, Vector3 cano, Vector3 cima, string nome)
        {
            var anim = personagem.GetComponent<Animator>();
            var o = anim.GetBoneTransform(osso);
            if (!o) { Log("Osso " + osso + " nao encontrado: " + nome + " nao criado"); return null; }
            // objeto vazio no osso + modelo dentro (o modelo importado pode ter um giro proprio na raiz: mantem)
            var go = new GameObject(nome);
            go.transform.SetParent(o, false);
            var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modeloPath));
            modelo.name = "Modelo";
            modelo.transform.SetParent(go.transform, false);
            var t = personagem.transform;
            go.transform.SetPositionAndRotation(t.TransformPoint(pos), t.rotation * Quaternion.LookRotation(cano.normalized, cima.normalized));
            EsconderPecasDeAnimacao(go);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
            go.SetActive(false);
            return go;
        }

        /// <summary>Fotos das armas presas no corpo (coxa e costas) e das armas no chao.</summary>
        static void FotoArmasCorpo(GameObject personagem, Camera cam)
        {
            var anim = personagem.GetComponent<Animator>();
            var comb = personagem.GetComponent<CombatePersonagem>();
            if (!comb) return;
            var pos = cam.transform.position;
            var rot = cam.transform.rotation;
            bool orto = cam.orthographic;
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            var culling = anim.cullingMode;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            bool espada = comb.espada && comb.espada.activeSelf;
            bool pistolaMao = comb.pistola && comb.pistola.activeSelf, rifleMao = comb.rifle && comb.rifle.activeSelf;
            if (comb.espada) comb.espada.SetActive(false);
            if (comb.pistola) comb.pistola.SetActive(false);                 // sem armas na mao nas fotos
            if (comb.rifle) comb.rifle.SetActive(false);
            if (comb.pistolaCoxa) comb.pistolaCoxa.SetActive(true);
            if (comb.rifleCostas) comb.rifleCostas.SetActive(true);
            if (comb.espadaCintura) comb.espadaCintura.SetActive(true);
            var origem = personagem.transform.position;
            var renderers = personagem.GetComponentsInChildren<SkinnedMeshRenderer>();
            foreach (var (estado, vel, camPos, alvo, arq) in new[]
            {
                ("Idle_Padrao", 0f, new Vector3(-1.3f, 1.5f, -1.8f), new Vector3(0f, 1.0f, 0f), "unity_armas_corpo_costas.png"),
                ("Idle_Padrao", 0f, new Vector3(1.9f, 1.2f, 0.9f), new Vector3(0f, 0.95f, 0f), "unity_armas_corpo_lado.png"),
                ("Idle_Padrao", 0f, new Vector3(-0.9f, 1.4f, 2.1f), new Vector3(0f, 1.0f, 0f), "unity_armas_corpo_frente.png"),
            })
            {
                anim.Rebind();
                for (int c = 1; c < anim.layerCount; c++)
                {
                    var n = anim.GetLayerName(c);
                    if (n == "Virar") anim.Play("Virar", c, 0f);
                    else if (n.StartsWith("Dano")) anim.Play("Sem_Dano", c, 0f);
                    else anim.SetLayerWeight(c, 0f);
                }
                anim.SetFloat("Velocidade", vel);
                anim.Play(estado, 0, 0.1f);
                anim.Update(0f);
                cam.transform.position = origem + camPos;
                cam.transform.LookAt(origem + alvo);
                var temporarios = new List<GameObject>();
                foreach (var smr in renderers)
                {
                    if (!smr.enabled || !smr.gameObject.activeInHierarchy) continue;
                    var m = new Mesh();
                    smr.BakeMesh(m, true);
                    var go = new GameObject("_foto_" + smr.name);
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    temporarios.Add(go);
                    smr.enabled = false;
                }
                Capturar(cam, arq);
                foreach (var go in temporarios) { Object.DestroyImmediate(go.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(go); }
                foreach (var smr in renderers) smr.enabled = true;
            }
            if (comb.pistolaCoxa) comb.pistolaCoxa.SetActive(false);
            if (comb.rifleCostas) comb.rifleCostas.SetActive(false);
            if (comb.espadaCintura) comb.espadaCintura.SetActive(false);
            if (comb.espada) comb.espada.SetActive(espada);
            if (comb.pistola) comb.pistola.SetActive(pistolaMao);
            if (comb.rifle) comb.rifle.SetActive(rifleMao);
            anim.cullingMode = culling;
            anim.Rebind();
            // armas no chao
            var centro = new Vector3(14f, 0f, -10f);
            var objs = new List<GameObject>();
            foreach (var (path, off, ang) in new[] { (PistolaChaoPrefabPath, new Vector3(-0.35f, 0f, 0f), 30f), (RifleChaoPrefabPath, new Vector3(0.25f, 0f, 0.1f), -20f) })
            {
                var p = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!p) continue;
                objs.Add((GameObject)Object.Instantiate(p, centro + off, Quaternion.Euler(0f, ang, 0f)));
            }
            cam.transform.position = centro + new Vector3(0f, 1.0f, 1.3f);
            cam.transform.LookAt(centro + new Vector3(0f, 0.02f, 0.05f));
            Capturar(cam, "unity_armas_chao.png");
            foreach (var o in objs) Object.DestroyImmediate(o);
            cam.orthographic = orto;
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        // ------------------------------------------------------------------ bandidos

        static readonly (string nome, Color cor, CombatePersonagem.Arma arma)[] Bandidos =
        {
            ("Bandido_Pistola", new Color(0.50f, 0.22f, 0.70f), CombatePersonagem.Arma.Pistola),   // roxo
            ("Bandido_Rifle", new Color(0.78f, 0.14f, 0.12f), CombatePersonagem.Arma.Rifle),       // vermelho
            ("Bandido_Espada", new Color(0.95f, 0.50f, 0.12f), CombatePersonagem.Arma.Espada),     // laranja
            ("Bandido_SemArma", new Color(0.95f, 0.82f, 0.18f), CombatePersonagem.Arma.Nenhuma),   // amarelo
        };

        /// <summary>Bandido: copia do prefab do jogador (mesmo corpo, animacoes, armas e IK), outra cor, IA de bandido.</summary>
        static GameObject CriarPrefabBandido(string nome, Color cor, CombatePersonagem.Arma arma, GameObject moedas, InimigoZumbi.DropExtra[] extras)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.OutermostRoot, InteractionMode.AutomatedAction);
            inst.name = nome;
            // so o que e do jogador sai (HUD, mira, carteira, vida do jogador, atadura)
            foreach (var tipo in new[] { typeof(MiraTela), typeof(AtaduraCura), typeof(VidaJogador), typeof(Carteira) })
            {
                var c = inst.GetComponent(tipo);
                if (c) Object.DestroyImmediate(c);
            }
            var mat = CriarMaterial("M_" + nome, cor, 0.3f);
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mats = smr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] && mats[i].name.StartsWith("M_Pele")) mats[i] = mat;
                smr.sharedMaterials = mats;
            }
            var comb = inst.GetComponent<CombatePersonagem>();
            comb.temEspada = arma == CombatePersonagem.Arma.Espada;
            comb.temPistola = arma == CombatePersonagem.Arma.Pistola;
            comb.temRifle = arma == CombatePersonagem.Arma.Rifle;
            comb.ArmaAtual = arma;
            var ap = inst.GetComponent<AtiradorPistola>();
            if (ap) { ap.mostrarNaTela = false; ap.dano = 8; ap.reservaMaxima = 9999; ap.reserva = 9999; }
            var ar = inst.GetComponent<AtiradorRifle>();
            if (ar) { ar.mostrarNaTela = false; ar.dano = 25; ar.reservaMaxima = 9999; ar.reserva = 9999; }
            var cc = inst.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.86f, 0f);
            cc.height = 1.7f;
            cc.radius = 0.28f;
            cc.stepOffset = 0.3f;
            cc.skinWidth = 0.02f;
            var b = inst.AddComponent<InimigoBandido>();
            b.dropMoedas = moedas;
            b.dropsExtras = extras;
            inst.AddComponent<Combatente>().faccao = Faccao.Bandido;
            var path = Raiz + "/Prefabs/" + nome + ".prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(inst, path);
            Object.DestroyImmediate(inst);
            Log($"Prefab do bandido criado: {path} (arma {arma}, cor {cor})");
            return prefab;
        }

        /// <summary>Prepara um personagem instanciado no editor para simular (Awake/OnEnable e Animator).</summary>
        static void PrepararParaSimular(GameObject go)
        {
            go.BroadcastMessage("Awake", SendMessageOptions.DontRequireReceiver);
            go.BroadcastMessage("OnEnable", SendMessageOptions.DontRequireReceiver);
            var a = go.GetComponent<Animator>();
            a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.Rebind();
            a.Update(0f);
        }

        /// <summary>Simula no editor: bandido x zumbi (percebem um ao outro, atiram/batem, tiram vida).</summary>
        static void TestarBandidos()
        {
            var origem = new Vector3(300f, 0f, 0f);
            var lixo = new List<GameObject>();
            Random.InitState(11);
            try
            {
                var chao = GameObject.CreatePrimitive(PrimitiveType.Plane);
                chao.transform.position = origem;
                chao.transform.localScale = new Vector3(6f, 1f, 6f);
                lixo.Add(chao);
                int nTeste = 0;
                foreach (var (nomeB, dist) in new[] { ("Bandido_Pistola", 7f), ("Bandido_Espada", 6f), ("Bandido_Rifle", 12f),
                                                      ("Bandido_Pistola", 2.2f), ("Bandido_Rifle", 3.5f) })
                {
                    var origemT = origem + new Vector3(0f, 0f, 60f * nTeste++);          // cada luta longe das outras
                    var lixoT = new List<GameObject>();
                    var chaoT = GameObject.CreatePrimitive(PrimitiveType.Plane);            // chao embaixo de cada luta
                    chaoT.transform.position = origemT;
                    chaoT.transform.localScale = new Vector3(4f, 1f, 4f);
                    lixoT.Add(chaoT);
                    var pb = AssetDatabase.LoadAssetAtPath<GameObject>(Raiz + "/Prefabs/" + nomeB + ".prefab");
                    var pz = AssetDatabase.LoadAssetAtPath<GameObject>(ZumbiPrefabPath);
                    if (!pb || !pz) { Log("Teste bandido: prefab nao encontrado " + nomeB); continue; }
                    var bgo = (GameObject)Object.Instantiate(pb, origemT, Quaternion.LookRotation(Vector3.forward));
                    var zgo = (GameObject)Object.Instantiate(pz, origemT + Vector3.forward * dist, Quaternion.LookRotation(Vector3.back));
                    lixoT.Add(bgo);
                    lixoT.Add(zgo);
                    PrepararParaSimular(bgo);
                    PrepararParaSimular(zgo);
                    var band = bgo.GetComponent<InimigoBandido>();
                    var comb = bgo.GetComponent<CombatePersonagem>();
                    var armas = bgo.GetComponents<ArmaDeFogo>();
                    var zum = zgo.GetComponent<InimigoZumbi>();
                    zum.voltarDepoisDe = 0f;
                    int tiros = 0, acertosGolpe = 0;
                    foreach (var a in armas) a.AoAtirar += () => tiros++;
                    comb.AoAcertar += (alvoG, tipoG) => acertosGolpe++;
                    var animB = bgo.GetComponent<Animator>();
                    var animZ = zgo.GetComponent<Animator>();
                    var rn = bgo.GetComponent<RifleNoPeito>();
                    const float dt = 1f / 30f;
                    string estadoInicial = null;
                    float menorDist = 99f, maiorDist = 0f;
                    bool recuou = false;
                    var linha = new System.Text.StringBuilder();
                    float proxLinha = 0f;
                    for (float t = 0f; t < 9f; t += dt)
                    {
                        if (t >= proxLinha)
                        {
                            proxLinha += 1f;
                            var dd = zgo.transform.position - bgo.transform.position;
                            dd.y = 0f;
                            var stB = animB.GetCurrentAnimatorStateInfo(0);
                            linha.Append($" [{t:F0}s d={dd.magnitude:F2} {band.Estado}{(band.Recuando ? "/recuando" : "")} v={band.VelocidadeAtual:F2} atk={comb.Atacando} vida/morte={comb.EmMorteOuNascimento} parado={comb.ParadoPorDano} base={stB.shortNameHash} z={zum.Estado}/{zum.NoAlcance}]");
                        }
                        band.Tick(dt);
                        comb.Tick(dt);
                        foreach (var a in armas)
                        {
                            if (a is AtiradorPistola p) p.Tick(dt);
                            else if (a is AtiradorRifle r) r.Tick(dt);
                        }
                        zum.Tick(dt);
                        animB.Update(dt);
                        animZ.Update(dt);
                        if (rn) rn.Aplicar(dt);
                        Physics.SyncTransforms();
                        {
                            var dz = zgo.transform.position - bgo.transform.position;
                            dz.y = 0f;
                            menorDist = Mathf.Min(menorDist, dz.magnitude);
                            maiorDist = Mathf.Max(maiorDist, dz.magnitude);
                            recuou |= band.Recuando;
                        }
                        if (t > 0.5f && estadoInicial == null) estadoInicial = $"{band.Estado} (alvo {(band.Alvo ? band.Alvo.name : "nenhum")}) / zumbi {zum.Estado} (alvo {(zum.alvo ? zum.alvo.name : "nenhum")})";
                        if (zum.Morto || band.Morto) break;
                    }
                    Log($"Teste {nomeB} linha do tempo:{linha}");
                    if (comb.ArmaAtual == CombatePersonagem.Arma.Espada && !zum.Morto)
                    {
                        // sonda: zumbi 1,1 m bem na frente, golpe aplicado direto
                        bgo.transform.rotation = Quaternion.LookRotation(Vector3.forward);
                        zgo.transform.position = bgo.transform.position + Vector3.forward * 1.1f;
                        Physics.SyncTransforms();
                        var cols = Physics.OverlapSphere(bgo.transform.position + Vector3.forward * 0.77f + Vector3.up, 0.84f, ~0, QueryTriggerInteraction.Collide);
                        int n = comb.AplicarGolpe(CombatePersonagem.TipoAtaque.Espada);
                        Log($"Teste {nomeB} sonda: colliders na esfera {cols.Length} ({string.Join(", ", cols.Select(c => c.name))}) | acertou {n} | golpes que acertaram na luta {acertosGolpe}");
                    }
                    Log($"Teste {nomeB} x zumbi a {dist} m | recuou: {recuou} | distancia entre {menorDist:F1} e {maiorDist:F1} m (fim {Vector3.Distance(new Vector3(zgo.transform.position.x, 0f, zgo.transform.position.z), new Vector3(bgo.transform.position.x, 0f, bgo.transform.position.z)):F1} m)");
                    Log($"Teste {nomeB} x zumbi a {dist} m | depois de 0,5 s: bandido {estadoInicial} | tiros {tiros} | vida zumbi {zum.Vida}/{zum.vidaMaxima} | vida bandido {band.Vida}/{band.vidaMaxima} | zumbi morto: {zum.Morto}");
                    Combatente.Todos.RemoveAll(c => !c || c.transform.IsChildOf(bgo.transform) || c.transform.IsChildOf(zgo.transform));
                    InimigoBandido.Todos.Remove(band);
                    InimigoZumbi.Todos.Remove(zum);
                    foreach (var go in lixoT) if (go) Object.DestroyImmediate(go);
                }
            }
            catch (System.Exception e) { Log("Teste bandido FALHOU: " + e); }
            // tiro nas pernas: zumbi cai e levanta; tiro na cabeca: dano dobrado
            try
            {
                var pz = AssetDatabase.LoadAssetAtPath<GameObject>(ZumbiPrefabPath);
                var o = new Vector3(300f, 0f, -80f);
                var chaoZ = GameObject.CreatePrimitive(PrimitiveType.Plane);
                chaoZ.transform.position = o;
                lixo.Add(chaoZ);
                var zgo = (GameObject)Object.Instantiate(pz, o, Quaternion.identity);
                lixo.Add(zgo);
                PrepararParaSimular(zgo);
                var z = zgo.GetComponent<InimigoZumbi>();
                z.voltarDepoisDe = 0f;
                var anim = zgo.GetComponent<Animator>();
                var zonaCab = Tiros.Zona(zgo.transform, zgo.transform.position + Vector3.up * 1.55f);
                var zonaPer = Tiros.Zona(zgo.transform, zgo.transform.position + Vector3.up * 0.4f);
                z.ReceberTiro(5, o + Vector3.forward * 5f, false, ZonaTiro.Pernas, 1f);
                bool caiu = z.Caido, lento = z.Lento;
                const float dt = 1f / 30f;
                for (float t = 0f; t < 4f; t += dt) { z.Tick(dt); anim.Update(dt); }
                Log($"Teste zonas | ponto a 1,55 m = {zonaCab}, a 0,4 m = {zonaPer} | tiro na perna: caiu {caiu}, lento {lento} | 4 s depois: caido {z.Caido} (esperado False), vida {z.Vida}/{z.vidaMaxima}");
                InimigoZumbi.Todos.Remove(z);
            }
            catch (System.Exception e) { Log("Teste zonas FALHOU: " + e); }
            finally
            {
                foreach (var go in lixo) if (go) Object.DestroyImmediate(go);
                foreach (var nomeLixo in new[] { "RiscoTiro", "RiscoTiroRifle", "Carregador_Mao" })
                    foreach (var go in Object.FindObjectsByType<GameObject>())
                        if (go && go.name == nomeLixo) Object.DestroyImmediate(go);
            }
        }

        /// <summary>Foto das 4 variacoes de bandido lado a lado.</summary>
        static void FotoBandidos(Camera cam)
        {
            var pos = cam.transform.position;
            var rot = cam.transform.rotation;
            bool orto = cam.orthographic;
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            var centro = new Vector3(-14f, 0f, -12f);
            var objs = new List<GameObject>();
            for (int i = 0; i < Bandidos.Length; i++)
            {
                var pb = AssetDatabase.LoadAssetAtPath<GameObject>(Raiz + "/Prefabs/" + Bandidos[i].nome + ".prefab");
                if (!pb) continue;
                var go = (GameObject)Object.Instantiate(pb, centro + new Vector3(-1.5f + i * 1.0f, 0f, 0f), Quaternion.Euler(0f, 160f, 0f));
                PrepararParaSimular(go);
                var comb = go.GetComponent<CombatePersonagem>();
                for (int k = 0; k < 8; k++) { comb.Tick(1f / 30f); go.GetComponent<Animator>().Update(1f / 30f); }
                var rn = go.GetComponent<RifleNoPeito>();
                if (rn) rn.Aplicar(0f);
                objs.Add(go);
                // diagnostico do braco esquerdo
                var an = go.GetComponent<Animator>();
                string L(HumanBodyBones o) { var t = an.GetBoneTransform(o); return t ? go.transform.InverseTransformPoint(t.position).ToString("F2") : "-"; }
                string pesos = "";
                for (int c = 0; c < an.layerCount; c++) pesos += $" {an.GetLayerName(c)}={an.GetLayerWeight(c):F2}";
                string extra = "";
                if (rn && comb.rifle && comb.rifle.activeInHierarchy)
                {
                    var me = an.GetBoneTransform(HumanBodyBones.LeftHand);
                    var cm = me.position + me.rotation * rn.dedosNoOssoE.normalized * rn.centroDaMao;
                    extra += $" | mao esq a {Vector3.Distance(cm, comb.rifle.transform.TransformPoint(rn.CentroEsquerda)) * 100f:F1} cm da madeira";
                }
                var apoio = go.GetComponent<MaoApoioPistola>();
                if (apoio && comb.pistola && comb.pistola.activeInHierarchy)
                {
                    var me = an.GetBoneTransform(HumanBodyBones.LeftHand);
                    var cm = me.position + me.rotation * apoio.dedosNoOsso.normalized * apoio.centroDaMao;
                    extra += $" | mao esq a {Vector3.Distance(cm, comb.pistola.transform.TransformPoint(apoio.centroPalma)) * 100f:F1} cm do cabo (giroIK medido {apoio.giroIKMedido})";
                }
                Log($"Bandido {Bandidos[i].nome}: ombro E {L(HumanBodyBones.LeftUpperArm)} cotovelo E {L(HumanBodyBones.LeftLowerArm)} mao E {L(HumanBodyBones.LeftHand)} | mao D {L(HumanBodyBones.RightHand)} | estado base {an.GetCurrentAnimatorStateInfo(0).shortNameHash} |{pesos}{extra}");
            }
            var temporarios = new List<GameObject>();
            foreach (var go in objs)
                foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    if (!smr.enabled || !smr.gameObject.activeInHierarchy) continue;
                    var m = new Mesh();
                    smr.BakeMesh(m, true);
                    var t = new GameObject("_foto_" + smr.name);
                    t.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    t.AddComponent<MeshFilter>().sharedMesh = m;
                    t.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    temporarios.Add(t);
                    smr.enabled = false;
                }
            cam.transform.position = centro + new Vector3(-0.6f, 1.6f, -4.2f);
            cam.transform.LookAt(centro + new Vector3(0f, 0.9f, 0f));
            Capturar(cam, "unity_bandidos.png");
            cam.transform.position = centro + new Vector3(-4.5f, 1.5f, 0.6f);         // do lado esquerdo deles
            cam.transform.LookAt(centro + new Vector3(-1.0f, 1.0f, 0f));
            Capturar(cam, "unity_bandidos_lado.png");
            foreach (var t in temporarios) { Object.DestroyImmediate(t.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(t); }
            foreach (var go in objs)
            {
                Combatente.Todos.RemoveAll(c => !c || c.transform.IsChildOf(go.transform));
                InimigoBandido.Todos.Remove(go.GetComponent<InimigoBandido>());
                Object.DestroyImmediate(go);
            }
            foreach (var nomeLixo in new[] { "RiscoTiro", "RiscoTiroRifle", "Carregador_Mao" })
                foreach (var go in Object.FindObjectsByType<GameObject>())
                    if (go && go.name == nomeLixo) Object.DestroyImmediate(go);
            cam.orthographic = orto;
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        // ------------------------------------------------------------------ grama

        static readonly string[] GramaModelos = { Raiz + "/Modelos/Grama_Baixa.fbx", Raiz + "/Modelos/Grama_Media.fbx", Raiz + "/Modelos/Grama_Alta.fbx" };

        /// <summary>Importa os tufos (malha com eixos da Unity: e desenhada direto, sem objeto) e cria o material da grama.</summary>
        static (Mesh[] malhas, Material mat) PrepararGrama()
        {
            var malhas = new Mesh[GramaModelos.Length];
            for (int i = 0; i < GramaModelos.Length; i++)
            {
                var imp = (ModelImporter)AssetImporter.GetAtPath(GramaModelos[i]);
                if (imp == null) { Log("Grama: FBX nao encontrado " + GramaModelos[i]); continue; }
                imp.globalScale = 1f;
                imp.useFileScale = true;
                imp.bakeAxisConversion = true;               // a malha ja vem em pe (Y para cima)
                imp.importAnimation = false;
                imp.animationType = ModelImporterAnimationType.None;
                imp.importCameras = false;
                imp.importLights = false;
                imp.importBlendShapes = false;
                imp.importNormals = ModelImporterNormals.Import;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.SaveAndReimport();
                malhas[i] = AssetDatabase.LoadAllAssetsAtPath(GramaModelos[i]).OfType<Mesh>().FirstOrDefault();
                if (malhas[i]) Log($"Grama {Path.GetFileNameWithoutExtension(GramaModelos[i])}: {malhas[i].triangles.Length / 3} triangulos, altura {malhas[i].bounds.size.y:F2} m");
            }
            var sh = Shader.Find("PersonagemBase/Grama");
            if (!sh) { Log("ATENCAO: shader PersonagemBase/Grama nao encontrado"); return (malhas, null); }
            var path = PastaMateriais + "/M_Grama.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) { mat = new Material(sh); AssetDatabase.CreateAsset(mat, path); }
            mat.shader = sh;
            mat.enableInstancing = true;
            // vento e empurrao suaves (o material guarda os valores: escreve sempre os do setup)
            mat.SetFloat("_VentoForca", 0.045f);
            mat.SetFloat("_VentoVelocidade", 1.3f);
            mat.SetFloat("_Rajada", 0.025f);
            mat.SetFloat("_Empurrao", 0.45f);
            mat.SetFloat("_Achatar", 0.3f);
            EditorUtility.SetDirty(mat);
            return (malhas, mat);
        }

        /// <summary>Foto da grama perto do inicio (no editor, sem vento andando).</summary>
        static void FotoGrama(Camera cam)
        {
            var campo = Object.FindAnyObjectByType<CampoGrama>();
            if (!campo) return;
            campo.Gerar();
            var c = campo.Contagem();
            Log($"Grama: baixa {c[0]} | media {c[1]} | alta {c[2]} tufos");
            var pos = cam.transform.position;
            var rot = cam.transform.rotation;
            bool orto = cam.orthographic;
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            foreach (var (camPos, alvo, arq) in new[] { (new Vector3(0f, 9f, -11f), new Vector3(0f, 0f, 2f), "unity_grama_iso.png"),
                                                       (new Vector3(1.5f, 1.4f, -4f), new Vector3(3f, 0.4f, 3f), "unity_grama_perto.png") })
            {
                cam.transform.position = camPos;
                cam.transform.LookAt(alvo);
                campo.Desenhar(cam, true);
                Capturar(cam, arq);
            }
            cam.orthographic = orto;
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        // ------------------------------------------------------------------ caixa de madeira (quebravel)

        const string CaixaMadeiraModelo = Raiz + "/Modelos/Caixa_Madeira.fbx";
        const string CaixaMadeiraPrefabPath = Raiz + "/Prefabs/Caixa_Madeira.prefab";
        const string CaixaMadeiraControllerPath = Raiz + "/Animacoes/Caixa_Madeira.controller";

        static GameObject CriarPrefabCaixaMadeira(GameObject moedas, InimigoZumbi.DropExtra[] extras)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(CaixaMadeiraModelo);
            if (imp == null) { Log("Caixa de madeira: FBX nao encontrado"); return null; }
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.bakeAxisConversion = false;
            imp.preserveHierarchy = true;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importBlendShapes = false;
            imp.importNormals = ModelImporterNormals.Import;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach (var (nome, cor, suave) in new[]
            {
                ("M_Madeira_Clara", new Color(0.68f, 0.52f, 0.34f), 0.15f),
                ("M_Madeira", new Color(0.60f, 0.44f, 0.29f), 0.15f),
                ("M_Madeira_Escura", new Color(0.45f, 0.33f, 0.22f), 0.10f),
            })
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), nome), CriarMaterial(nome, cor, suave));
            imp.clipAnimations = new ModelImporterClipAnimation[0];
            imp.SaveAndReimport();
            var lista = new List<ModelImporterClipAnimation>();
            foreach (var c in imp.defaultClipAnimations)
            {
                var nome = c.takeName.Split('|').Last();
                if (!nome.StartsWith("Caixa_") || lista.Any(x => x.name == nome)) continue;
                c.name = nome;
                c.loopTime = false;
                lista.Add(c);
            }
            imp.clipAnimations = lista.ToArray();
            imp.SaveAndReimport();
            var clips = AssetDatabase.LoadAllAssetsAtPath(CaixaMadeiraModelo).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            Log("Clips da caixa de madeira: " + string.Join(", ", clips.Values.Select(c => $"{c.name} ({c.length:F2}s)")));
            AssetDatabase.DeleteAsset(CaixaMadeiraControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(CaixaMadeiraControllerPath);
            var sm = ctrl.layers[0].stateMachine;
            var inteira = sm.AddState("Inteira", new Vector3(250, 0));
            inteira.motion = clips["Caixa_Inteira"];
            sm.defaultState = inteira;
            var golpe = sm.AddState("Golpe", new Vector3(500, -60));
            golpe.motion = clips["Caixa_Golpe"];
            Transicao(golpe, inteira, 0f, true, 1f);
            var quebrar = sm.AddState("Quebrar", new Vector3(500, 60));
            quebrar.motion = clips["Caixa_Quebrar"];

            var raiz = new GameObject("Caixa_Madeira");
            var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(CaixaMadeiraModelo));
            modelo.name = "Modelo";
            modelo.transform.SetParent(raiz.transform, false);
            var anim = modelo.GetComponent<Animator>() ?? modelo.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            foreach (var r in modelo.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
            var col = raiz.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.31f, 0f);
            col.size = new Vector3(0.64f, 0.62f, 0.64f);
            var cx = raiz.AddComponent<CaixaMadeira>();
            cx.dropMoedas = moedas;
            cx.dropsExtras = extras;
            var prefab = PrefabUtility.SaveAsPrefabAsset(raiz, CaixaMadeiraPrefabPath);
            Object.DestroyImmediate(raiz);
            Log("Prefab da caixa de madeira criado: " + CaixaMadeiraPrefabPath);
            return prefab;
        }

        /// <summary>Espalha caixas pelo mapa (grupinhos de 1 a 3) e algumas perto do inicio.</summary>
        static int EspalharCaixas(GameObject prefab)
        {
            if (!prefab) return 0;
            var pai = new GameObject("Caixas");
            Random.InitState(21);
            int n = 0;
            void Por(Vector3 p, float ang)
            {
                var c = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pai.transform);
                c.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, ang, 0f));
                n++;
            }
            Por(new Vector3(3.2f, 0f, 1.0f), 10f);
            Por(new Vector3(3.9f, 0f, 1.6f), -25f);
            Por(new Vector3(-3.0f, 0f, -0.8f), 40f);
            for (int g = 0; g < 45; g++)
            {
                var c = new Vector3(Random.Range(-0.45f, 0.45f) * TamanhoMapa, 0f, Random.Range(-0.45f, 0.45f) * TamanhoMapa);
                if (c.magnitude < 8f) continue;
                int qtd = Random.Range(1, 4);
                for (int i = 0; i < qtd; i++)
                    Por(c + new Vector3(Random.Range(-1.2f, 1.2f), 0f, Random.Range(-1.2f, 1.2f)) * (i == 0 ? 0f : 1f), Random.Range(0f, 360f));
            }
            return n;
        }

        // ------------------------------------------------------------------ rifle

        /// <summary>Rifle na pose T (espaco da Unity), calculado no Blender (Scripts/rifle_dados_unity.py):
        /// posicao do punho da coronha e direcoes do cano (+Z local) e de cima (+Y local) com ele preso na mao esquerda.</summary>
        static readonly Vector3 RiflePosT = new Vector3(-0.5629f, 1.3146f, -0.0221f);
        static readonly Vector3 RifleCano = new Vector3(-0.9649f, 0.2135f, -0.1528f);
        static readonly Vector3 RifleCima = new Vector3(-0.2616f, -0.8296f, 0.4933f);

        /// <summary>Camada "Rifle": tronco, cabeca e bracos (as pernas continuam com a locomocao da camada base).
        /// Baixo (coronha embaixo da axila) -> Erguer -> Mirar -> Baixar; Atirar (coice + ferrolho); Recarregar (um cartucho).</summary>
        static void CriarCamadaRifle(AnimatorController ctrl, Dictionary<string, AnimationClip> clips)
        {
            ctrl.AddParameter("AtirarRifle", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("RecarregarRifle", AnimatorControllerParameterType.Trigger);
            // Root junto: no Humanoid a inclinacao/giro do corpo fica na "raiz do corpo" (sem ela o tronco fica em pe)
            var mascara = CriarMascara("Mascara_Rifle", AvatarMaskBodyPart.Root, AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head,
                AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm, AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers,
                AvatarMaskBodyPart.LeftHandIK, AvatarMaskBodyPart.RightHandIK);
            var camada = new AnimatorControllerLayer
            {
                name = "Rifle",
                defaultWeight = 0f,
                blendingMode = AnimatorLayerBlendingMode.Override,
                avatarMask = mascara,
                iKPass = false,                              // as maos vao ate o rifle no RifleNoPeito (IK depois da animacao)
                stateMachine = new AnimatorStateMachine { name = "Rifle", hideFlags = HideFlags.HideInHierarchy },
            };
            AssetDatabase.AddObjectToAsset(camada.stateMachine, ctrl);
            ctrl.AddLayer(camada);
            var sm = ctrl.layers[ctrl.layers.Length - 1].stateMachine;
            AnimatorState Estado(string nome, string clip, Vector3 pos)
            {
                var st = sm.AddState(nome, pos);
                st.motion = clips[clip];
                return st;
            }
            var baixo = Estado("Baixo", "Rifle_Baixo", new Vector3(250, 0));
            var erguer = Estado("Erguer", "Rifle_Erguer", new Vector3(500, -120));
            var mirar = Estado("Mirar", "Rifle_Mirar", new Vector3(750, 0));
            var baixar = Estado("Baixar", "Rifle_Baixar", new Vector3(500, 120));
            var atirar = Estado("Atirar", "Rifle_Atirar", new Vector3(1000, -120));
            var recarregar = Estado("Recarregar", "Rifle_Recarregar", new Vector3(1000, 120));
            sm.defaultState = baixo;
            Transicao(baixo, erguer, 0.06f).AddCondition(AnimatorConditionMode.If, 0, "Mirando");
            Transicao(erguer, mirar, 0.04f, true, 0.95f).AddCondition(AnimatorConditionMode.If, 0, "Mirando");
            Transicao(erguer, baixar, 0.1f).AddCondition(AnimatorConditionMode.IfNot, 0, "Mirando");
            Transicao(mirar, baixar, 0.06f).AddCondition(AnimatorConditionMode.IfNot, 0, "Mirando");
            Transicao(baixar, baixo, 0.04f, true, 0.95f);
            Transicao(baixar, erguer, 0.1f).AddCondition(AnimatorConditionMode.If, 0, "Mirando");
            var tTiro = sm.AddAnyStateTransition(atirar);
            tTiro.AddCondition(AnimatorConditionMode.If, 0, "AtirarRifle");
            tTiro.canTransitionToSelf = true;
            tTiro.hasFixedDuration = true;
            tTiro.duration = 0.03f;
            Transicao(atirar, mirar, 0.08f, true, 0.97f).AddCondition(AnimatorConditionMode.If, 0, "Mirando");
            Transicao(atirar, baixar, 0.08f, true, 0.97f).AddCondition(AnimatorConditionMode.IfNot, 0, "Mirando");
            var tRec = sm.AddAnyStateTransition(recarregar);
            tRec.AddCondition(AnimatorConditionMode.If, 0, "RecarregarRifle");
            tRec.canTransitionToSelf = true;
            tRec.hasFixedDuration = true;
            tRec.duration = 0.12f;
            Transicao(recarregar, mirar, 0.08f, true, 0.97f).AddCondition(AnimatorConditionMode.If, 0, "Mirando");
            Transicao(recarregar, baixar, 0.08f, true, 0.97f).AddCondition(AnimatorConditionMode.IfNot, 0, "Mirando");
        }

        /// <summary>Importa o rifle (esqueleto proprio com ferrolho, gatilho, capsula, cartucho e clarao) e cria o prefab.</summary>
        static GameObject CriarPrefabRifle()
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(RifleModelo);
            if (imp == null) throw new System.Exception("FBX do rifle nao encontrado em " + RifleModelo);
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.bakeAxisConversion = false;
            imp.preserveHierarchy = true;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importBlendShapes = false;
            imp.importNormals = ModelImporterNormals.Import;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            foreach (var (nome, cor, metal, suave) in new[]
            {
                ("M_Rifle_Madeira", new Color(0.48f, 0.25f, 0.11f), 0f, 0.45f),
                ("M_Rifle_Madeira_Escura", new Color(0.30f, 0.15f, 0.07f), 0f, 0.40f),
                ("M_Rifle_Metal", new Color(0.11f, 0.11f, 0.12f), 0.75f, 0.60f),
                ("M_Rifle_Metal_Claro", new Color(0.24f, 0.24f, 0.26f), 0.85f, 0.70f),
                ("M_Rifle_Borracha", new Color(0.05f, 0.05f, 0.05f), 0f, 0.10f),
                ("M_Rifle_Lente", new Color(0.10f, 0.20f, 0.30f), 0.3f, 0.95f),
                ("M_Rifle_Latao", new Color(0.86f, 0.63f, 0.22f), 0.9f, 0.70f),
                ("M_Rifle_Cobre", new Color(0.72f, 0.38f, 0.20f), 0.8f, 0.65f),
            })
            {
                var m = CriarMaterial(nome, cor, suave);
                m.SetFloat("_Metallic", metal);
                EditorUtility.SetDirty(m);
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), nome), m);
            }
            var pathClarao = PastaMateriais + "/M_Rifle_Clarao.mat";
            var clarao = AssetDatabase.LoadAssetAtPath<Material>(pathClarao);
            var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (!clarao) { clarao = new Material(unlit); AssetDatabase.CreateAsset(clarao, pathClarao); }
            clarao.shader = unlit;
            clarao.SetColor("_BaseColor", new Color(1f, 0.82f, 0.25f));
            clarao.SetColor("_Color", new Color(1f, 0.82f, 0.25f));
            EditorUtility.SetDirty(clarao);
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_Rifle_Clarao"), clarao);
            imp.clipAnimations = new ModelImporterClipAnimation[0];
            imp.SaveAndReimport();
            var lista = new List<ModelImporterClipAnimation>();
            foreach (var c in imp.defaultClipAnimations)
            {
                var nome = c.takeName.Split('|').Last();
                if (!nome.StartsWith("Rifle_") || lista.Any(x => x.name == nome)) continue;
                c.name = nome;
                c.loopTime = nome == "Rifle_Pronto";
                lista.Add(c);
            }
            imp.clipAnimations = lista.ToArray();
            imp.SaveAndReimport();
            var clipsR = AssetDatabase.LoadAllAssetsAtPath(RifleModelo).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
            Log("Clips do rifle: " + string.Join(", ", clipsR.Values.Select(c => $"{c.name} ({c.length:F2}s)")));
            foreach (var n in new[] { "Rifle_Pronto", "Rifle_Tiro", "Rifle_Recarga" })
                if (!clipsR.ContainsKey(n)) throw new System.Exception("Clip do rifle ausente: " + n);

            // controller do proprio rifle (o script RifleArma toca os estados)
            AssetDatabase.DeleteAsset(RifleControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(RifleControllerPath);
            var sm = ctrl.layers[0].stateMachine;
            var pronto = sm.AddState("Pronto", new Vector3(250, 0));
            pronto.motion = clipsR["Rifle_Pronto"];
            sm.defaultState = pronto;
            foreach (var (estado, clip, pos) in new[] { ("Tiro", "Rifle_Tiro", new Vector3(550, -60)), ("Recarga", "Rifle_Recarga", new Vector3(550, 60)) })
            {
                var st = sm.AddState(estado, pos);
                st.motion = clipsR[clip];
                Transicao(st, pronto, 0f, true, 1f);
            }

            var raiz = new GameObject("Rifle");
            var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RifleModelo));
            modelo.name = "Modelo";
            modelo.transform.SetParent(raiz.transform, false);
            var anim = modelo.GetComponent<Animator>() ?? modelo.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            raiz.AddComponent<RifleArma>();
            int tris = modelo.GetComponentsInChildren<MeshFilter>().Sum(f => f.sharedMesh.triangles.Length / 3);
            int pecas = modelo.GetComponentsInChildren<MeshFilter>().Length;
            var prefab = PrefabUtility.SaveAsPrefabAsset(raiz, RiflePrefabPath);
            Object.DestroyImmediate(raiz);
            Log($"Prefab do rifle criado: {RiflePrefabPath} ({pecas} pecas, {tris} triangulos)");
            return prefab;
        }

        /// <summary>Prende o rifle no osso da mao esquerda (personagem na pose T, sem animacao aplicada).</summary>
        static GameObject AnexarRifle(GameObject personagem, GameObject riflePrefab)
        {
            var anim = personagem.GetComponent<Animator>();
            var mao = anim ? anim.GetBoneTransform(HumanBodyBones.LeftHand) : null;
            if (!mao) { Log("Osso da mao esquerda nao encontrado: rifle nao anexado"); return null; }
            var r = (GameObject)PrefabUtility.InstantiatePrefab(riflePrefab, mao);
            r.name = "Rifle";
            var t = personagem.transform;
            r.transform.SetPositionAndRotation(t.TransformPoint(RiflePosT), t.rotation * Quaternion.LookRotation(RifleCano, RifleCima));
            r.SetActive(false);
            return r;
        }

        /// <summary>Rifle seguindo o peito (poses do Blender) + IK das duas maos: peito e eixos das maos na pose T.</summary>
        static void ConfigurarRifleNoPeito(GameObject personagem, RifleArma rifle)
        {
            var anim = personagem.GetComponent<Animator>();
            var t = personagem.transform;
            var rn = personagem.AddComponent<RifleNoPeito>();
            rn.rifle = rifle;
            rn.poses = AssetDatabase.LoadAssetAtPath<TextAsset>(RiflePosesJson);
            if (!rn.poses) Log("ATENCAO: " + RiflePosesJson + " nao encontrado (o rifle fica so preso na mao)");
            var peito = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest);
            rn.peitoPosT = t.InverseTransformPoint(peito.position);
            rn.peitoRotT = Quaternion.Inverse(t.rotation) * peito.rotation;
            var me = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            var md = anim.GetBoneTransform(HumanBodyBones.RightHand);
            // na pose T as maos apontam para os lados e as palmas para baixo
            rn.dedosNoOssoE = Quaternion.Inverse(me.rotation) * (t.rotation * Vector3.left);
            rn.palmaNoOssoE = Quaternion.Inverse(me.rotation) * (t.rotation * Vector3.down);
            rn.dedosNoOssoD = Quaternion.Inverse(md.rotation) * (t.rotation * Vector3.right);
            rn.palmaNoOssoD = Quaternion.Inverse(md.rotation) * (t.rotation * Vector3.down);
            Log($"Rifle no peito: poses {(rn.poses ? rn.poses.text.Length / 1024 + " KB" : "ausentes")} | peito na pose T {rn.peitoPosT.ToString("F3")} ({peito.name})");
        }

        /// <summary>Fotos do personagem com o rifle (camada Rifle ligada), direcao do cano na mira e a mao direita no punho.</summary>
        static void VerificarRifle(GameObject personagem, Camera cam)
        {
            var anim = personagem.GetComponent<Animator>();
            var comb = personagem.GetComponent<CombatePersonagem>();
            if (!comb || !comb.rifle) { Log("Rifle: nao encontrado no personagem"); return; }
            int iRf = anim.GetLayerIndex("Rifle"), iP = anim.GetLayerIndex("Pistola"), iR = anim.GetLayerIndex("Pistola_Recarga");
            var culling = anim.cullingMode;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            bool espadaAtiva = comb.espada && comb.espada.activeSelf;
            bool pistolaAtiva = comb.pistola && comb.pistola.activeSelf;
            if (comb.espada) comb.espada.SetActive(false);
            if (comb.pistola) comb.pistola.SetActive(false);
            comb.rifle.SetActive(true);
            var rAnim = comb.rifle.GetComponentInChildren<Animator>();
            var rn = personagem.GetComponent<RifleNoPeito>();
            var origem = personagem.transform.position;
            void Amostra(string estado, float t, bool mirando, string estadoRifle, float tRifle)
            {
                anim.Rebind();
                anim.SetFloat("Velocidade", 0f);
                anim.SetFloat("ArmadoPeso", 0f);
                anim.SetBool("Mirando", mirando);
                if (iP >= 0) anim.SetLayerWeight(iP, 0f);
                if (iR >= 0) anim.SetLayerWeight(iR, 0f);
                anim.SetLayerWeight(iRf, 1f);
                anim.Play("Idle_Padrao", 0, 0f);
                for (int c = 1; c < anim.layerCount; c++)
                {
                    var n = anim.GetLayerName(c);
                    if (n == "Virar") anim.Play("Virar", c, 0f);
                    else if (n.StartsWith("Dano")) anim.Play("Sem_Dano", c, 0f);
                }
                anim.Play(estado, iRf, t);
                anim.Update(0f);
                if (rAnim) { rAnim.Rebind(); rAnim.Play(estadoRifle, 0, tRifle); rAnim.Update(0f); }
                if (rn) rn.Aplicar(0f);
            }
            float DistMao(bool direita = true)
            {
                if (!rn) return -1f;
                var m = anim.GetBoneTransform(direita ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
                var centro = m.position + m.rotation * (direita ? rn.dedosNoOssoD : rn.dedosNoOssoE).normalized * rn.centroDaMao;
                return Vector3.Distance(centro, comb.rifle.transform.TransformPoint(direita ? rn.CentroDireita : rn.CentroEsquerda)) * 100f;
            }
            Amostra("Mirar", 0f, true, "Pronto", 0f);
            var cano = comb.rifle.transform.forward;
            var boca = comb.rifle.GetComponent<RifleArma>().Boca;
            Log($"  Rifle mirando: cano {cano.ToString("F2")} (frente {personagem.transform.forward.ToString("F2")}) | angulo {Vector3.Angle(cano, personagem.transform.forward):F0} graus | boca a {boca.y - origem.y:F2} m | mao direita a {DistMao():F1} cm do punho, esquerda a {DistMao(false):F1} cm da madeira (com IK)");
            string P(Vector3 w) => personagem.transform.InverseTransformPoint(w).ToString("F3");
            foreach (var (est, mir) in new[] { ("Baixo", false), ("Mirar", true), ("Recarregar", false) })
            {
                Amostra(est, est == "Recarregar" ? 0.55f : 0f, mir, "Pronto", 0f);
                Log($"  Rifle {est}: punho {P(comb.rifle.transform.position)} | mao esq {P(anim.GetBoneTransform(HumanBodyBones.LeftHand).position)} | cabeca {P(anim.GetBoneTransform(HumanBodyBones.Head).position)} | quadril {P(anim.GetBoneTransform(HumanBodyBones.Hips).position)} | cano {comb.rifle.transform.forward.ToString("F3")}");
            }
            Amostra("Baixo", 0f, false, "Pronto", 0f);
            Log($"  Rifle baixo: cano {comb.rifle.transform.forward.ToString("F2")} | punho a {comb.rifle.transform.position.y - origem.y:F2} m | mao direita a {DistMao():F1} cm do punho (com IK)");

            bool orto = cam.orthographic;
            cam.orthographic = false;
            var pos = cam.transform.position;
            var rot = cam.transform.rotation;
            float fov = cam.fieldOfView;
            cam.fieldOfView = 40f;
            var renderers = personagem.GetComponentsInChildren<SkinnedMeshRenderer>();
            var fotos = new (string estado, float t, bool mirando, string er, float tr, string arquivo)[]
            {
                ("Baixo", 0f, false, "Pronto", 0f, "unity_rifle_1_baixo.png"),
                ("Erguer", 0.5f, true, "Pronto", 0f, "unity_rifle_2_erguendo.png"),
                ("Mirar", 0f, true, "Pronto", 0f, "unity_rifle_3_mirando.png"),
                ("Atirar", 0.05f, true, "Tiro", 0.05f, "unity_rifle_4_coice.png"),
                ("Atirar", 0.55f, true, "Tiro", 0.55f, "unity_rifle_5_ferrolho.png"),
                ("Recarregar", 0.55f, false, "Recarga", 0.55f, "unity_rifle_6_recarga.png"),
            };
            foreach (var f in fotos)
            {
                Amostra(f.estado, f.t, f.mirando, f.er, f.tr);
                cam.transform.position = origem + new Vector3(-1.6f, 1.6f, 1.9f);
                cam.transform.LookAt(origem + new Vector3(0f, 1.15f, 0.25f));
                var temporarios = new List<GameObject>();
                foreach (var smr in renderers)
                {
                    if (!smr.enabled || !smr.gameObject.activeInHierarchy) continue;
                    if (smr.transform.IsChildOf(comb.rifle.transform)) continue;
                    var m = new Mesh();
                    smr.BakeMesh(m, true);
                    var go = new GameObject("_foto_" + smr.name);
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    temporarios.Add(go);
                    smr.enabled = false;
                }
                Capturar(cam, f.arquivo);
                foreach (var go in temporarios)
                {
                    Object.DestroyImmediate(go.GetComponent<MeshFilter>().sharedMesh);
                    Object.DestroyImmediate(go);
                }
                foreach (var smr in renderers) smr.enabled = true;
            }
            comb.rifle.SetActive(false);
            if (comb.espada) comb.espada.SetActive(espadaAtiva);
            if (comb.pistola) comb.pistola.SetActive(pistolaAtiva);
            anim.SetBool("Mirando", false);
            anim.SetLayerWeight(iRf, 0f);
            anim.cullingMode = culling;
            anim.Rebind();
            cam.orthographic = orto;
            cam.fieldOfView = fov;
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        // ------------------------------------------------------------------ espada

        /// <summary>Direcoes da espada na pose T (espaco da Unity), calculadas no Blender (previa_espada_mao.py):
        /// o cabo atravessa a mao na direcao do socket e os fios ficam no plano do antebraco.</summary>
        static readonly Vector3 EspadaLamina = new Vector3(0.4155f, 0.0095f, 0.9095f);
        static readonly Vector3 EspadaFio = new Vector3(0.909f, -0.0415f, -0.4148f);
        static readonly Vector3 EspadaDesloc = new Vector3(0.004f, 0.0001f, 0.0087f);

        /// <summary>Importa o FBX da espada e cria o prefab (raiz vazia + modelo, para a rotacao de importacao nao se perder).</summary>
        static GameObject CriarPrefabEspada()
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(EspadaModelo);
            if (imp == null) throw new System.Exception("FBX da espada nao encontrado em " + EspadaModelo);
            imp.globalScale = 1f;
            imp.useFileScale = true;
            imp.bakeAxisConversion = false;
            imp.importAnimation = false;
            imp.animationType = ModelImporterAnimationType.None;
            imp.importCameras = false;
            imp.importLights = false;
            imp.importBlendShapes = false;
            imp.importNormals = ModelImporterNormals.Import;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            var cores = new (string nome, Color cor, float metal, float suave)[]
            {
                ("M_Ferro", new Color(0.47f, 0.48f, 0.50f), 0.75f, 0.50f),
                ("M_Ferro_Escuro", new Color(0.28f, 0.28f, 0.30f), 0.75f, 0.40f),
                ("M_Ferrugem", new Color(0.46f, 0.25f, 0.12f), 0.15f, 0.15f),
                ("M_Couro", new Color(0.32f, 0.20f, 0.11f), 0f, 0.25f),
                ("M_Corda", new Color(0.62f, 0.52f, 0.36f), 0f, 0.10f),
            };
            foreach (var c in cores)
            {
                var m = CriarMaterial(c.nome, c.cor, c.suave);
                m.SetFloat("_Metallic", c.metal);
                EditorUtility.SetDirty(m);
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), c.nome), m);
            }
            imp.SaveAndReimport();

            var raiz = new GameObject("Espada_Quebrada");
            var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(EspadaModelo));
            modelo.name = "Modelo";
            modelo.transform.SetParent(raiz.transform, false);
            // confere os eixos: no Blender a lamina vai para +Z e o lado comprido da guarda para -X
            var mf = modelo.GetComponentInChildren<MeshFilter>();
            var b = new Bounds();
            bool primeiro = true;
            foreach (var v in mf.sharedMesh.vertices)
            {
                var p = raiz.transform.InverseTransformPoint(mf.transform.TransformPoint(v));
                if (primeiro) { b = new Bounds(p, Vector3.zero); primeiro = false; }
                else b.Encapsulate(p);
            }
            Log($"Espada: {mf.sharedMesh.triangles.Length / 3} triangulos | limites x {b.min.x:F3}..{b.max.x:F3} y {b.min.y:F3}..{b.max.y:F3} z {b.min.z:F3}..{b.max.z:F3} (esperado x -0.05..0.09, y -0.15..0.51)");
            var prefab = PrefabUtility.SaveAsPrefabAsset(raiz, EspadaPrefabPath);
            Object.DestroyImmediate(raiz);
            Log("Prefab da espada criado: " + EspadaPrefabPath);
            return prefab;
        }

        /// <summary>Prende a espada no Socket_Mao_R (o personagem precisa estar na pose T, sem animacao aplicada).</summary>
        static GameObject AnexarEspada(GameObject personagem, GameObject espadaPrefab)
        {
            var sock = personagem.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Socket_Mao_R");
            if (!sock) { Log("Socket_Mao_R nao encontrado: espada nao anexada"); return null; }
            var esp = (GameObject)PrefabUtility.InstantiatePrefab(espadaPrefab, sock);
            esp.name = "Espada_Quebrada";
            var lamina = EspadaLamina.normalized;
            var fio = (EspadaFio - Vector3.Dot(EspadaFio, lamina) * lamina).normalized;
            // no modelo importado: lamina = +Y local, fio (+X do Blender) = -X local
            var x = -fio;
            var frente = Vector3.Cross(x, lamina);
            esp.transform.SetPositionAndRotation(sock.position + personagem.transform.rotation * EspadaDesloc,
                personagem.transform.rotation * Quaternion.LookRotation(frente, lamina));
            return esp;
        }

        /// <summary>Confere a espada na mao (posicao da ponta comparada com o Blender) e tira fotos com ela.</summary>
        static void VerificarEspada(GameObject personagem, Camera cam)
        {
            var anim = personagem.GetComponent<Animator>();
            var comb = personagem.GetComponent<CombatePersonagem>();
            if (!comb || !comb.espada) { Log("Espada: nao encontrada no personagem"); return; }
            var culling = anim.cullingMode;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var esp = comb.espada.transform;
            var origem = personagem.transform.position;
            void Amostra(string estado, float t)
            {
                anim.Rebind();
                anim.SetFloat("ArmadoPeso", 1f);
                anim.SetFloat("Velocidade", VelocidadeCorrer);
                anim.Play(estado, 0, t);
                for (int c = 1; c < anim.layerCount; c++) anim.Play(anim.GetLayerName(c) == "Virar" ? "Virar" : "Sem_Dano", c, 0f);
                anim.Update(0f);
            }
            // esperado (Blender, mesmo quadro): cabo e ponta no espaco da Unity
            var testes = new (string estado, float t, Vector3 cabo, Vector3 ponta)[]
            {
                ("Idle_Padrao", 0f, new Vector3(0.288f, 0.841f, 0.057f), new Vector3(0.339f, 0.788f, 0.566f)),
                ("Ataque_Espada", (14f / 30f) / 1.05f, new Vector3(0.081f, 1.196f, 0.517f), new Vector3(-0.155f, 1.234f, 0.973f)),
                ("Locomocao", 0f, new Vector3(0.27f, 0.778f, 0.036f), new Vector3(0.387f, 0.349f, -0.223f)),
            };
            foreach (var tt in testes)
            {
                Amostra(tt.estado, tt.t);
                var cabo = esp.position - origem;
                var ponta = esp.TransformPoint(new Vector3(-0.025f, 0.514f, 0f)) - origem;
                Log($"  Espada em {tt.estado}: cabo {cabo.ToString("F3")} (Blender {tt.cabo.ToString("F3")}) | ponta {ponta.ToString("F3")} (Blender {tt.ponta.ToString("F3")}) | diferenca ponta {Vector3.Distance(ponta, tt.ponta) * 100:F1} cm");
            }

            bool orto = cam.orthographic;
            var pos = cam.transform.position;
            var rot = cam.transform.rotation;
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            var renderers = personagem.GetComponentsInChildren<SkinnedMeshRenderer>();
            var fotos = new (string estado, float t, string arquivo)[]
            {
                ("Idle_Padrao", 0f, "unity_espada_1_idle.png"),
                ("Ataque_Espada", 0.34f, "unity_espada_2_antecipacao.png"),
                ("Ataque_Espada", 0.47f, "unity_espada_3_golpe.png"),
                ("Locomocao", 0.3f, "unity_espada_4_correndo.png"),
                ("Pegar_Item", 0.44f, "unity_espada_5_pegando_item.png"),
            };
            foreach (var f in fotos)
            {
                Amostra(f.estado, f.t);
                cam.transform.position = origem + new Vector3(-1.9f, 1.6f, 2.2f);
                cam.transform.LookAt(origem + new Vector3(0f, 0.75f, 0.2f));
                var temporarios = new List<GameObject>();
                foreach (var smr in renderers)
                {
                    if (!smr.enabled) continue;
                    var m = new Mesh();
                    smr.BakeMesh(m, true);
                    var go = new GameObject("_foto_" + smr.name);
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    temporarios.Add(go);
                    smr.enabled = false;
                }
                Capturar(cam, f.arquivo);
                foreach (var go in temporarios)
                {
                    Object.DestroyImmediate(go.GetComponent<MeshFilter>().sharedMesh);
                    Object.DestroyImmediate(go);
                }
                foreach (var smr in renderers) smr.enabled = true;
            }
            personagem.GetComponent<PersonagemModular>()?.Aplicar();
            anim.cullingMode = culling;
            anim.Rebind();
            cam.orthographic = orto;
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        // ------------------------------------------------------------------ zumbi

        /// <summary>Controller do zumbi: Andar (velocidade pelo parametro VelAnim), Ataque, Morte, Nascimento + dano no tronco.</summary>
        static AnimatorController CriarControllerZumbi(Dictionary<string, AnimationClip> clips)
        {
            AssetDatabase.DeleteAsset(ZumbiControllerPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ZumbiControllerPath);
            ctrl.AddParameter(new AnimatorControllerParameter { name = "VelAnim", type = AnimatorControllerParameterType.Float, defaultFloat = 0f });
            ctrl.AddParameter("Atacar", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Morrer", AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("Nascer", AnimatorControllerParameterType.Trigger);
            var sm = ctrl.layers[0].stateMachine;

            // andar: com VelAnim = 0 a animacao congela (zumbi parado), com 1 anda na velocidade certa
            var andar = sm.AddState("Andar", new Vector3(250, 0));
            andar.motion = clips["Zumbi_Andar"];
            andar.speedParameterActive = true;
            andar.speedParameter = "VelAnim";
            sm.defaultState = andar;

            var ataque = sm.AddState("Ataque", new Vector3(550, -80));
            ataque.motion = clips["Zumbi_Ataque"];
            Transicao(andar, ataque, 0.15f).AddCondition(AnimatorConditionMode.If, 0, "Atacar");
            Transicao(ataque, andar, 0.2f, true, 0.92f);

            var morte = sm.AddState("Morte", new Vector3(550, 80));
            morte.motion = clips["Zumbi_Morte"];
            var tMorre = sm.AddAnyStateTransition(morte);
            tMorre.AddCondition(AnimatorConditionMode.If, 0, "Morrer");
            tMorre.canTransitionToSelf = false;
            tMorre.hasFixedDuration = true;
            tMorre.duration = 0.15f;

            // levanta de novo (reaproveita o nascimento do personagem: ajoelhado -> em pe)
            var nascer = sm.AddState("Nascimento", new Vector3(250, 180));
            nascer.motion = clips["Nascimento"];
            var tNasce = sm.AddAnyStateTransition(nascer);
            tNasce.AddCondition(AnimatorConditionMode.If, 0, "Nascer");
            tNasce.canTransitionToSelf = false;
            tNasce.hasFixedDuration = true;
            tNasce.duration = 0f;
            Transicao(nascer, andar, 0.4f, true, 0.9f);

            // reacao de dano so no tronco e na cabeca (aditiva, por cima do andar/ataque)
            var mTronco = AssetDatabase.LoadAssetAtPath<AvatarMask>(Raiz + "/Animacoes/Mascara_Tronco.mask");
            CriarCamadaDano(ctrl, clips, "Dano_Tronco", mTronco, "");
            AssetDatabase.SaveAssets();
            Log("Animator Controller do zumbi criado: " + ZumbiControllerPath);
            return ctrl;
        }

        static void CriarPrefabZumbi(AnimatorController ctrl, GameObject moedas, InimigoZumbi.DropExtra[] extras)
        {
            var verde = CriarMaterial("M_Zumbi", CorZumbi, 0.25f);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Modelo));
            inst.name = "Zumbi";
            foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mats = smr.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] && mats[i].name.StartsWith("M_Pele")) mats[i] = verde;
                smr.sharedMaterials = mats;
            }
            var anim = inst.GetComponent<Animator>();
            anim.applyRootMotion = false;
            anim.runtimeAnimatorController = ctrl;
            var cc = inst.AddComponent<CharacterController>();
            cc.center = new Vector3(0f, 0.82f, 0f);
            cc.height = 1.6f;
            cc.radius = 0.28f;
            cc.stepOffset = 0.3f;
            cc.skinWidth = 0.02f;
            inst.AddComponent<Combatente>().faccao = Faccao.Zumbi;
            var z = inst.AddComponent<InimigoZumbi>();
            z.velocidade = VelocidadeZumbi;
            z.dropMoedas = moedas;
            z.dropsExtras = extras;
            Log($"Zumbi solta: {(moedas ? "moedas" : "nada")}" + string.Concat(extras.Where(e => e.prefab).Select(e => $", {e.prefab.name} {e.chance * 100:F0}%")));
            PrefabUtility.SaveAsPrefabAsset(inst, ZumbiPrefabPath);
            Object.DestroyImmediate(inst);
            Log("Prefab do zumbi criado: " + ZumbiPrefabPath);
        }

        /// <summary>Confere o zumbi: queda de cara no chao, bracos no alto no ataque e fotos.</summary>
        static void VerificarZumbi(GameObject zumbi, Camera cam)
        {
            var anim = zumbi.GetComponent<Animator>();
            var culling = anim.cullingMode;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            var cabeca = anim.GetBoneTransform(HumanBodyBones.Head);
            var maoE = anim.GetBoneTransform(HumanBodyBones.LeftHand);
            var maoD = anim.GetBoneTransform(HumanBodyBones.RightHand);
            void Amostra(string estado, float normalizado)
            {
                anim.Rebind();
                anim.SetFloat("VelAnim", 1f);
                anim.Play(estado, 0, normalizado);
                anim.Play("Sem_Dano", 1, 0f);
                anim.Update(0f);
            }
            var origem = zumbi.transform.position;
            Amostra("Andar", 0f);
            Log($"Zumbi andando: cabeca a {cabeca.position.y - origem.y:F2} m (personagem em pe ~1.6 m)");
            Amostra("Ataque", 0.40f);
            Log($"Zumbi ataque (bracos no alto): maos a {maoE.position.y - origem.y:F2} / {maoD.position.y - origem.y:F2} m");
            Amostra("Ataque", 0.50f);
            Log($"Zumbi ataque (impacto): maos a {maoE.position.y - origem.y:F2} / {maoD.position.y - origem.y:F2} m");
            Amostra("Morte", 0.999f);
            Log($"Zumbi morte (fim): quadril a {hips.position.y - origem.y:F2} m, cabeca a {cabeca.position.y - origem.y:F2} m do chao");

            bool orto = cam.orthographic;
            var pos = cam.transform.position;
            var rot = cam.transform.rotation;
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            var renderers = zumbi.GetComponentsInChildren<SkinnedMeshRenderer>();
            var fotos = new (string estado, float t, string arquivo)[]
            {
                ("Andar", 0.25f, "unity_zumbi_1_andar.png"),
                ("Ataque", 0.40f, "unity_zumbi_2_bracos_no_alto.png"),
                ("Ataque", 0.50f, "unity_zumbi_3_golpe.png"),
                ("Morte", 0.999f, "unity_zumbi_4_caido.png"),
            };
            foreach (var f in fotos)
            {
                Amostra(f.estado, f.t);
                var frente = zumbi.transform.forward;
                var lado = zumbi.transform.right;
                cam.transform.position = origem + frente * 2.2f - lado * 2.0f + Vector3.up * 1.8f;
                cam.transform.LookAt(origem + frente * (f.estado == "Morte" ? 0.6f : 0.2f) + Vector3.up * 0.7f);
                var temporarios = new List<GameObject>();
                foreach (var smr in renderers)
                {
                    if (!smr.enabled) continue;
                    var m = new Mesh();
                    smr.BakeMesh(m, true);
                    var go = new GameObject("_foto_" + smr.name);
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    temporarios.Add(go);
                    smr.enabled = false;
                }
                Capturar(cam, f.arquivo);
                foreach (var go in temporarios)
                {
                    Object.DestroyImmediate(go.GetComponent<MeshFilter>().sharedMesh);
                    Object.DestroyImmediate(go);
                }
                foreach (var smr in renderers) smr.enabled = true;
            }
            anim.cullingMode = culling;
            anim.Rebind();
            cam.orthographic = orto;
            cam.transform.SetPositionAndRotation(pos, rot);
        }


        static AvatarMask CriarMascara(string nome, params AvatarMaskBodyPart[] ativas)
        {
            string path = Raiz + "/Animacoes/" + nome + ".mask";
            AssetDatabase.DeleteAsset(path);
            var m = new AvatarMask();
            for (var p = AvatarMaskBodyPart.Root; p < AvatarMaskBodyPart.LastBodyPart; p++)
                m.SetHumanoidBodyPartActive(p, ativas.Contains(p));
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static void CriarCamadaDano(AnimatorController ctrl, Dictionary<string, AnimationClip> clips, string nome, AvatarMask mascara, string sufixo)
        {
            // cada camada tem seus proprios gatilhos (um gatilho consumido por uma camada nao chegaria na outra)
            ctrl.AddParameter("DanoFraco" + sufixo, AnimatorControllerParameterType.Trigger);
            ctrl.AddParameter("DanoForte" + sufixo, AnimatorControllerParameterType.Trigger);
            var camada = new AnimatorControllerLayer
            {
                name = nome,
                defaultWeight = 1f,
                blendingMode = AnimatorLayerBlendingMode.Additive,
                avatarMask = mascara,
                stateMachine = new AnimatorStateMachine { name = nome, hideFlags = HideFlags.HideInHierarchy },
            };
            AssetDatabase.AddObjectToAsset(camada.stateMachine, ctrl);
            ctrl.AddLayer(camada);
            var smD = ctrl.layers[ctrl.layers.Length - 1].stateMachine;
            var vazio = smD.AddState("Sem_Dano", new Vector3(250, 0));
            smD.defaultState = vazio;
            foreach (var (clip, trigger, pos) in new[] { ("Dano_Fraco", "DanoFraco" + sufixo, new Vector3(550, -60)), ("Dano_Forte", "DanoForte" + sufixo, new Vector3(550, 60)) })
            {
                var st = smD.AddState(clip, pos);
                st.motion = clips[clip];
                var t = smD.AddAnyStateTransition(st);
                t.AddCondition(AnimatorConditionMode.If, 0, trigger);
                t.canTransitionToSelf = true;     // levar outro golpe reinicia a reacao
                t.hasFixedDuration = true;
                t.duration = 0.03f;
                Transicao(st, vazio, 0.05f, true, 1f);
            }
        }

        /// <summary>Confere as animacoes pelos ossos (no modo batch a malha skinned nao e redesenhada).</summary>
        static void VerificarAnimacoes(GameObject personagem, Dictionary<string, AnimationClip> clips)
        {
            var anim = personagem.GetComponent<Animator>();
            var culling = anim.cullingMode;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;   // sem camera renderizando, a Unity pularia a animacao
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            var peEsq = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);

            void Amostrar(string nome, float t)
            {
                anim.Rebind();
                string estado = nome;
                if (nome == "Andar" || nome == "Correr")
                {
                    anim.SetFloat("Velocidade", nome == "Andar" ? VelocidadeAndar : VelocidadeCorrer);
                    estado = "Locomocao";
                }
                anim.Play(estado, 0, t / clips[nome].length);
                anim.Update(0f);
                var info = anim.GetCurrentAnimatorStateInfo(0);
                if (!info.IsName(estado))
                    Log($"  (aviso) estado esperado {estado}, atual hash {info.shortNameHash} | inicializado {anim.isInitialized}");
            }

            foreach (var (nome, t) in new[] { ("Idle_OlharLados", 2.8f), ("Idle_OlharLados", 6.4f) })
            {
                Amostrar(nome, t);
                float yaw = Mathf.Atan2(head.forward.x, head.forward.z) * Mathf.Rad2Deg;
                Log($"  {nome} t={t:F1}s | cabeca yaw {yaw:F1}");
            }
            // pe apoiado deve ir para tras na velocidade da animacao e ficar na mesma altura
            foreach (var (nome, ta, tb, vel) in new[] { ("Andar", 0.10f, 0.34f, VelocidadeAndar), ("Correr", 0.04f, 0.095f, VelocidadeCorrer) })
            {
                Amostrar(nome, ta);
                var a = peEsq.position;
                float hipA = hips.position.y;
                Amostrar(nome, tb);
                var b = peEsq.position;
                float v = (a.z - b.z) / (tb - ta);
                Log($"  {nome}: pe apoiado anda para tras a {v:F2} m/s (esperado {vel:F2}) | variacao de altura {Mathf.Abs(b.y - a.y) * 100:F1} cm | quadril {hipA:F3} m");
            }
            foreach (var nome in new[] { "Andar_Inicio", "Andar_Parar", "Correr_Inicio", "Correr_Parar" })
            {
                Amostrar(nome, 0f);
                var p0 = hips.position;
                Amostrar(nome, clips[nome].length * 0.999f);
                Log($"  {nome}: quadril inicio {p0.y:F3} m -> fim {hips.position.y:F3} m");
            }
            // soco: o punho direito vai a frente; chute: o pe direito sobe
            var punho = anim.GetBoneTransform(HumanBodyBones.RightHand);
            var peDir = anim.GetBoneTransform(HumanBodyBones.RightFoot);
            Amostrar("Ataque_Soco", 0.24f);
            Log($"  Ataque_Soco t=0.24s | punho direito a {punho.position.z:F2} m a frente, altura {punho.position.y:F2} m");
            Amostrar("Ataque_Chute", 0.42f);
            Log($"  Ataque_Chute t=0.42s | pe direito a {peDir.position.z:F2} m a frente, altura {peDir.position.y:F2} m");
            anim.SetFloat("Velocidade", 0f);
            anim.cullingMode = culling;
            anim.Rebind();
        }

        /// <summary>
        /// Fotos do combate tiradas da propria Unity: ataque sozinho e ataque + dano (camada aditiva).
        /// No modo batch a malha skinned nao e redesenhada, entao a pose e "congelada" (BakeMesh) para a foto.
        /// </summary>
        static void CapturarCombate(GameObject personagem, Camera cam)
        {
            var anim = personagem.GetComponent<Animator>();
            var culling = anim.cullingMode;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var peito = anim.GetBoneTransform(HumanBodyBones.UpperChest) ?? anim.GetBoneTransform(HumanBodyBones.Chest);
            var punho = anim.GetBoneTransform(HumanBodyBones.RightHand);
            bool orto = cam.orthographic;
            var pos = cam.transform.position;
            var rot = cam.transform.rotation;
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            cam.transform.position = new Vector3(2.3f, 1.45f, 2.3f);
            cam.transform.LookAt(new Vector3(0f, 0.95f, 0f));
            var cenas = new (string ataque, float ta, string dano, float td, string arquivo)[]
            {
                ("Ataque_Soco", 0.24f, null, 0f, "unity_combate_1_soco.png"),
                ("Ataque_Soco", 0.24f, "Dano_Fraco", 0.07f, "unity_combate_2_soco_dano_fraco.png"),
                ("Ataque_Soco", 0.24f, "Dano_Forte", 0.30f, "unity_combate_3_soco_dano_forte.png"),
                ("Ataque_Chute", 0.42f, null, 0f, "unity_combate_4_chute.png"),
                ("Ataque_Chute", 0.42f, "Dano_Forte", 0.30f, "unity_combate_5_chute_dano_forte.png"),
                ("Idle_Padrao", 0f, "Dano_Forte", 0.30f, "unity_combate_6_parado_dano_forte.png"),
            };
            var renderers = personagem.GetComponentsInChildren<SkinnedMeshRenderer>();
            Capturar(cam, "_aquecimento.png");   // primeira foto "aquece" a cena (evita cor errada); e apagada depois
            File.Delete(Path.GetFullPath(Path.Combine(Application.dataPath, "../../Blender/Previews/_aquecimento.png")));
            foreach (var c in cenas)
            {
                anim.Rebind();
                bool atacando = c.ataque.StartsWith("Ataque");
                anim.SetLayerWeight(2, atacando ? 0f : 1f);          // igual ao CombatePersonagem faz no jogo
                anim.Play(c.ataque, 0, c.ta / Mathf.Max(0.01f, ClipLen(anim, c.ataque)));
                for (int camada = 1; camada <= 2; camada++)
                {
                    if (c.dano != null) anim.Play(c.dano, camada, c.td / ClipLen(anim, c.dano));
                    else anim.Play("Sem_Dano", camada, 0f);
                }
                anim.Update(0f);
                float inclinacao = Vector3.SignedAngle(Vector3.up, peito.up, Vector3.right);
                Log($"  foto {c.arquivo}: peito inclinado {inclinacao:F1} graus | punho direito z={punho.position.z:F2}");

                var temporarios = new List<GameObject>();
                foreach (var smr in renderers)
                {
                    if (!smr.enabled) continue;
                    var m = new Mesh();
                    smr.BakeMesh(m, true);
                    var go = new GameObject("_foto_" + smr.name);
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    temporarios.Add(go);
                    smr.enabled = false;
                }
                Capturar(cam, c.arquivo);
                foreach (var go in temporarios)
                {
                    Object.DestroyImmediate(go.GetComponent<MeshFilter>().sharedMesh);
                    Object.DestroyImmediate(go);
                }
                foreach (var smr in renderers) smr.enabled = true;
            }
            personagem.GetComponent<PersonagemModular>()?.Aplicar();
            anim.cullingMode = culling;
            anim.Rebind();
            cam.orthographic = orto;
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        /// <summary>Confere morte, transicao e nascimento: encaixes, altura do quadril e fotos.</summary>
        static void VerificarMorteNascimento(GameObject personagem, Camera cam)
        {
            var anim = personagem.GetComponent<Animator>();
            var culling = anim.cullingMode;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var hips = anim.GetBoneTransform(HumanBodyBones.Hips);
            var cabeca = anim.GetBoneTransform(HumanBodyBones.Head);
            var ossos = new[] { HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
                                HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg }
                        .Select(anim.GetBoneTransform).ToArray();

            Vector3[] Amostra(string estado, float normalizado)
            {
                anim.Rebind();
                anim.Play(estado, 0, normalizado);
                for (int c = 1; c < anim.layerCount; c++) anim.Play("Sem_Dano", c, 0f);
                anim.Update(0f);
                return ossos.Select(o => o.position).ToArray();
            }
            float Diferenca(Vector3[] a, Vector3[] b) => a.Zip(b, (x, y) => Vector3.Distance(x, y)).Max();

            var fimMorte = Amostra("Morte", 0.999f);
            float quadrilDeitado = hips.position.y, cabecaDeitado = cabeca.position.y;
            var iniTrans = Amostra("Morte_Para_Nascimento", 0f);
            var fimTrans = Amostra("Morte_Para_Nascimento", 0.999f);
            var iniNasc = Amostra("Nascimento", 0f);
            float quadrilAjoelhado = hips.position.y;
            var fimNasc = Amostra("Nascimento", 0.999f);
            float quadrilFim = hips.position.y;
            var idle = Amostra("Idle_Padrao", 0f);
            Log($"  Morte (fim): quadril a {quadrilDeitado:F2} m, cabeca a {cabecaDeitado:F2} m do chao");
            Log($"  Encaixe Morte -> Transicao: maior diferenca {Diferenca(fimMorte, iniTrans) * 100:F1} cm");
            Log($"  Encaixe Transicao -> Nascimento: maior diferenca {Diferenca(fimTrans, iniNasc) * 100:F1} cm");
            Log($"  Nascimento: quadril ajoelhado {quadrilAjoelhado:F2} m -> em pe {quadrilFim:F2} m | diferenca para o idle {Diferenca(fimNasc, idle) * 100:F1} cm");

            // fotos (pose "congelada" com BakeMesh, como nas fotos do combate)
            bool orto = cam.orthographic;
            var pos = cam.transform.position;
            var rot = cam.transform.rotation;
            cam.orthographic = false;
            cam.fieldOfView = 40f;
            cam.transform.position = new Vector3(2.6f, 1.9f, 2.9f);
            cam.transform.LookAt(new Vector3(0f, 0.55f, 0.15f));
            var renderers = personagem.GetComponentsInChildren<SkinnedMeshRenderer>();
            var fotos = new (string estado, float t, string arquivo)[]
            {
                ("Morte", 0.15f, "unity_vida_1_mao_barriga.png"),
                ("Morte", 0.55f, "unity_vida_2_joelhos.png"),
                ("Morte", 0.999f, "unity_vida_3_caido.png"),
                ("Morte_Para_Nascimento", 0.55f, "unity_vida_4_levantando.png"),
                ("Nascimento", 0.0f, "unity_vida_5_ajoelhado.png"),
                ("Nascimento", 0.62f, "unity_vida_6_subindo.png"),
            };
            foreach (var f in fotos)
            {
                Amostra(f.estado, f.t);
                var temporarios = new List<GameObject>();
                foreach (var smr in renderers)
                {
                    if (!smr.enabled) continue;
                    var m = new Mesh();
                    smr.BakeMesh(m, true);
                    var go = new GameObject("_foto_" + smr.name);
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    temporarios.Add(go);
                    smr.enabled = false;
                }
                Capturar(cam, f.arquivo);
                foreach (var go in temporarios)
                {
                    Object.DestroyImmediate(go.GetComponent<MeshFilter>().sharedMesh);
                    Object.DestroyImmediate(go);
                }
                foreach (var smr in renderers) smr.enabled = true;
            }
            personagem.GetComponent<PersonagemModular>()?.Aplicar();
            anim.cullingMode = culling;
            anim.Rebind();
            cam.orthographic = orto;
            cam.transform.SetPositionAndRotation(pos, rot);
        }

        static float ClipLen(Animator anim, string nome)
        {
            foreach (var c in anim.runtimeAnimatorController.animationClips)
                if (c.name == nome) return c.length;
            return 1f;
        }

        // ------------------------------------------------------------------ cena isometrica

        /// <summary>Material do chao com grade (1 quadrado = 1 m) para perceber o movimento.</summary>
        static Material CriarMaterialChao()
        {
            string pastaTex = Raiz + "/Texturas";
            if (!AssetDatabase.IsValidFolder(pastaTex)) AssetDatabase.CreateFolder(Raiz, "Texturas");
            string texPath = pastaTex + "/Chao_Grade.png";
            if (!File.Exists(texPath))
            {
                const int n = 256, q = 32;
                var tex = new Texture2D(n, n, TextureFormat.RGB24, false);
                var a = new Color(0.46f, 0.48f, 0.50f);
                var b = new Color(0.40f, 0.42f, 0.44f);
                var linha = new Color(0.33f, 0.35f, 0.37f);
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        bool borda = x % q == 0 || y % q == 0;
                        tex.SetPixel(x, y, borda ? linha : (((x / q) + (y / q)) % 2 == 0 ? a : b));
                    }
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath);
            }
            // chao de grama e terra (texturas de Scripts/texturas_chao.py); sem elas, a grade antiga
            var shChao = Shader.Find("PersonagemBase/Chao");
            string gPath = pastaTex + "/Grama_Chao.png", tPath = pastaTex + "/Terra_Chao.png", mPath = pastaTex + "/Chao_Mascara.png";
            if (shChao && File.Exists(gPath) && File.Exists(tPath) && File.Exists(mPath))
            {
                foreach (var (caminho, repete) in new[] { (gPath, true), (tPath, true), (mPath, false) })
                {
                    var imp = (TextureImporter)AssetImporter.GetAtPath(caminho);
                    imp.wrapMode = repete ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                    imp.sRGBTexture = repete;
                    imp.mipmapEnabled = true;
                    imp.anisoLevel = repete ? 8 : 1;
                    imp.SaveAndReimport();
                }
                string matPath = PastaMateriais + "/M_Chao_GramaTerra.mat";
                var mc = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (!mc) { mc = new Material(shChao); AssetDatabase.CreateAsset(mc, matPath); }
                mc.shader = shChao;
                mc.SetTexture("_Grama", AssetDatabase.LoadAssetAtPath<Texture2D>(gPath));
                mc.SetTexture("_Terra", AssetDatabase.LoadAssetAtPath<Texture2D>(tPath));
                mc.SetTexture("_Mascara", AssetDatabase.LoadAssetAtPath<Texture2D>(mPath));
                mc.SetFloat("_Repetir", 4f);
                mc.SetFloat("_TamanhoMapa", TamanhoMapa);
                EditorUtility.SetDirty(mc);
                Log("Chao: grama e terra (" + matPath + ")");
                return mc;
            }
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            var mat = CriarMaterial("M_Chao", Color.white, 0.1f);
            mat.SetTexture("_BaseMap", t);
            mat.SetTexture("_MainTex", t);
            var escala = new Vector2(TamanhoMapa / 8f, TamanhoMapa / 8f);   // textura a cada 8 m (quadrados de 1 m)
            mat.SetTextureScale("_BaseMap", escala);
            mat.SetTextureScale("_MainTex", escala);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>Coloca a camera na posicao inicial da CameraIsometrica (no editor o Start nao roda).</summary>
        static void PosicionarCameraIso(Camera cam, CameraIsometrica iso)
        {
            var rot = Quaternion.Euler(iso.inclinacao, iso.rotacao, 0f);
            cam.transform.rotation = rot;
            cam.transform.position = iso.alvo.position + iso.deslocamentoAlvo - rot * Vector3.forward * iso.distancia;
        }

        // ------------------------------------------------------------------ helpers

        static Material CriarMaterial(string nome, Color cor, float suavidade)
        {
            string path = PastaMateriais + "/" + nome + ".mat";
            var urp = GraphicsSettings.currentRenderPipeline != null;
            var shader = Shader.Find(urp ? "Universal Render Pipeline/Lit" : "Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.SetColor("_BaseColor", cor);
            mat.SetColor("_Color", cor);
            mat.SetFloat("_Smoothness", suavidade);
            mat.SetFloat("_Glossiness", suavidade);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static bool VerificarAvatar(ModelImporter imp, out int divergencias)
        {
            divergencias = 0;
            var avatar = AssetDatabase.LoadAllAssetsAtPath(Modelo).OfType<Avatar>().FirstOrDefault();
            bool ok = avatar != null && avatar.isValid && avatar.isHuman;
            Log($"Avatar: {(avatar ? avatar.name : "nenhum")} | valido={avatar?.isValid} | humanoide={avatar?.isHuman}");
            var mapa = imp.humanDescription.human ?? new HumanBone[0];
            foreach (var hb in mapa)
            {
                string esperado = hb.humanName.Replace(" ", "");
                if (hb.boneName != esperado)
                {
                    divergencias++;
                    Log($"  divergencia: {hb.humanName} -> {hb.boneName} (esperado {esperado})");
                }
            }
            Log($"Ossos humanoides mapeados: {mapa.Length} | divergencias: {divergencias}");
            return ok;
        }

        static void AplicarMapeamentoExplicito(ModelImporter imp)
        {
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>(Modelo);
            var ts = modelo.GetComponentsInChildren<Transform>(true);
            var nomes = new HashSet<string>(ts.Select(t => t.name));
            var human = new List<HumanBone>();
            foreach (var hn in HumanTrait.BoneName)
            {
                string bn = hn.Replace(" ", "");
                if (!nomes.Contains(bn)) continue;
                var hb = new HumanBone { humanName = hn, boneName = bn };
                hb.limit.useDefaultValues = true;
                human.Add(hb);
            }
            var skel = ts.Select(t => new SkeletonBone
            {
                name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale
            }).ToArray();
            var hd = imp.humanDescription;
            hd.human = human.ToArray();
            hd.skeleton = skel;
            imp.humanDescription = hd;
        }

        static void Relatorio(GameObject p)
        {
            int tris = 0;
            foreach (var smr in p.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = smr.sharedMesh;
                int t = m.triangles.Length / 3;
                tris += t;
                var shapes = string.Join(", ", Enumerable.Range(0, m.blendShapeCount).Select(i => m.GetBlendShapeName(i)));
                Log($"  {smr.name,-18} verts {m.vertexCount,5}  tris {t,5}  blendshapes [{shapes}]");
            }
            Log($"Total de triangulos: {tris}");
            var t1 = p.GetComponentsInChildren<Transform>(true);
            Transform T(string n) => t1.FirstOrDefault(x => x.name == n);
            var foot = T("LeftFoot");
            var toes = T("LeftToes");
            if (foot && toes)
                Log("Personagem olha para " + (toes.position.z > foot.position.z ? "+Z (frente padrao da Unity)" : "-Z"));
            foreach (var s in new[] { "Socket_Cabeca", "Socket_Costas", "Socket_Peito", "Socket_Mao_L", "Socket_Mao_R", "Socket_Quadril_L", "Socket_Quadril_R" })
                if (!T(s)) Log($"  {s}: AUSENTE");
            var anim = p.GetComponent<Animator>();
            Log($"Animator: {(anim ? "ok" : "ausente")} | avatar humanoide: {anim?.avatar?.isHuman} | controller: {anim?.runtimeAnimatorController?.name}");
        }

        static void Capturar(Camera cam, string arquivo)
        {
            try
            {
                var rt = new RenderTexture(1280, 960, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                tex.Apply();
                cam.targetTexture = null;
                RenderTexture.active = null;
                var path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Blender/Previews/" + arquivo));
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                rt.Release();
            }
            catch (System.Exception e)
            {
                Log("Captura falhou: " + e.Message);
            }
        }
    }
}

