# Personagem Base (RPG isométrico)

Corpo masculino low poly, 1,70 m, sem roupas nem acessórios, modular, com esqueleto Humanoid, pronto para a Unity.

Malha base: **"Proportional Low Poly Man"**, de Robin Butler (CC BY 4.0). Veja [CREDITOS.txt](CREDITOS.txt). O crédito é obrigatório no jogo.

## Números

| Item | Valor |
|---|---|
| Altura | 1,70 m (pés em Y = 0) |
| Triângulos | 530 no total |
| Ossos | 22 de deformação (Humanoid) + 7 sockets |
| Pose de repouso | T-pose, olhando para +Z na Unity |
| Material | 1 (`M_Pele`), com UV para textura |
| Visual | facetado (flat shading), como o modelo original |

## Pastas

- `Blender/PersonagemBase.blend`: arquivo de trabalho (armature + módulos)
- `Blender/Previews/`: renders de conferência (módulos, pose de teste, blend shapes, capturas da Unity)
- `Export/PersonagemBase.fbx`: exportação para a Unity
- `Export/PersonagemBase_UV.png`: guia do layout UV para pintar texturas
- `Scripts/gerar_de_referencia.py`: gera tudo a partir do modelo de referência
- `Referencia/LowPolyMan_original.blend`: cópia do modelo baixado
- `UnityProject/`: projeto Unity 6 (URP)

## Módulos (cada um é um SkinnedMeshRenderer no mesmo esqueleto)

`Corpo_Cabeca`, `Corpo_Torso`, `Corpo_Quadril`, `Corpo_Bracos`, `Corpo_Antebracos`, `Corpo_Maos`, `Corpo_Coxas`, `Corpo_Pernas`, `Corpo_Pes`

As costuras ficam no pescoço, ombro, cotovelo, punho, cintura, virilha, joelho e tornozelo. Uma roupa esconde exatamente os módulos que cobre: uma camisa esconde Torso + Braços, uma bota esconde Pés + Pernas, e assim por diante. Isso evita que a pele atravesse a roupa e economiza triângulos.

## Sockets (ossos para itens)

`Socket_Cabeca` (chapéu/elmo), `Socket_Costas` (mochila, arma nas costas), `Socket_Peito`, `Socket_Mao_L` / `Socket_Mao_R` (armas, escudo), `Socket_Quadril_L` / `Socket_Quadril_R` (coldre, bainha).

## Blend shapes

`Musculoso`, `Pesado` e `Magro` existem em todos os módulos. Roupas skinned que tiverem blend shapes com os mesmos nomes acompanham o corpo automaticamente.

## Unity

- Prefab: `Assets/PersonagemBase/Prefabs/PersonagemBase.prefab`
- Cena de demonstração com câmera isométrica: `Assets/PersonagemBase/Cenas/Demo_PersonagemBase.unity`
- Para reconfigurar a importação: menu **Tools > Personagem Base > Configurar Personagem**
  - **Atenção:** esse menu (e o `ConfigurarBatch`) **recria a cena Demo e os prefabs do zero**. A cena agora tem edições
    feitas à mão (terreno com elevações, ciclo dia/noite etc.), que seriam apagadas. Use os menus menores de
    **Tools > Personagem Base** (cada um muda só uma parte do Animator; veja "Animações novas" abaixo).

Componente `PersonagemModular` (no prefab):

```csharp
var p = GetComponent<PersonagemBase.PersonagemModular>();
p.DefinirFormato(musculoso01: 0.5f, pesado01: 0f, magro01: 0f);
p.DefinirVisivel(ParteDoCorpo.Torso, false);
var espada = p.AnexarNoSocket(prefabEspada, Socket.MaoDireita);
var camisa = p.EquiparRoupa(prefabCamisa, ParteDoCorpo.Torso, ParteDoCorpo.Bracos);
p.Desequipar(camisa);
p.corDaPele = new Color(0.6f, 0.42f, 0.3f); p.Aplicar();
```

Para criar uma roupa: modele sobre este corpo no Blender, use o mesmo esqueleto (mesmos nomes de ossos) e exporte. `EquiparRoupa` religa os ossos da roupa aos do personagem.

Animações: qualquer animação **Humanoid** (Mixamo, Asset Store etc.) funciona por retargeting.

## Animações de idle

| Clip | Duração | O que faz |
|---|---|---|
| `Idle_Padrao` | 6 s | parado, respirando; braços se movem bem devagar e bem pouco |
| `Idle_OlharLados` | 8 s | respira e olha para a esquerda e depois para a direita |
| `Idle_BalancarPe` | 6 s | apoia o peso na perna esquerda e bate a ponta do pé direito no chão |

- Prévias em GIF: pasta `GIFs/`
- Arquivo: `UnityProject/Assets/PersonagemBase/Animacoes/PersonagemBase_Idles.fbx`
- Animator: `PersonagemBase.controller`. Começa no `Idle_Padrao`; os gatilhos `OlharLados` e `BalancarPe` tocam as variações e depois ele volta sozinho ao padrão.
- O componente `IdleVariacoes` (já no prefab) dispara uma variação aleatória a cada 7–14 s.
- Para alterar as animações: edite `Scripts/animar_idles.py` e rode:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup "D:\PersonagemBase\Blender\PersonagemBase.blend" --python "D:\PersonagemBase\Scripts\animar_idles.py"
```

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup "D:\PersonagemBase\Blender\PersonagemBase.blend" --python "D:\PersonagemBase\Scripts\gerar_gifs.py"
```

## Animações de andar e correr

| Clip | Duração | Velocidade | O que faz |
|---|---|---|---|
| `Andar` | 0,9 s (loop) | 1,4 m/s | caminhada |
| `Correr` | 0,67 s (loop) | 2,7 m/s | corrida |
| `Andar_Inicio` | 0,54 s | 0 → andar | sai do idle e dá o primeiro passo (aceleração constante de 2,6 m/s²) |
| `Andar_Parar` | 1,0 s | andar → 0 | termina o passo e volta à pose do idle (desaceleração constante de 2,6 m/s²) |
| `Correr_Inicio` | 0,6 s | 0 → correr | abaixa, inclina e arranca |
| `Correr_Parar` | 1,2 s | correr → 0 | freada de velocista em um pé só, depois se endireita |

- A corrida é de maratonista: mãos vão ao centro do peito, cotovelos a ~90°, costas levemente curvadas.
- As animações são **no lugar**: quem move o personagem é o seu script. Para o pé não escorregar, mova o personagem nessas velocidades (1,4 m/s andando, 2,7 m/s correndo). Ao começar e parar de andar, use aceleração e desaceleração de 2,6 m/s² (já configuradas no `ControleJogador`).
- Arquivo: `UnityProject/Assets/PersonagemBase/Animacoes/PersonagemBase_Locomocao.fbx`
- Prévias em GIF: `GIFs/Andar.gif`, `GIFs/Correr.gif`, `GIFs/Andar_Inicio_e_Parar.gif`, `GIFs/Correr_Inicio_e_Parar.gif`. As listras do chão andam na velocidade do personagem.

**Animator (`PersonagemBase.controller`)** — dois parâmetros em m/s:

- `VelocidadeAlvo`: a velocidade que o jogador **quer** (0, 1,0 ou 2,7). Decide qual animação de começar/parar usar.
- `Velocidade`: a velocidade **atual**. Mistura `Andar` (1,0) e `Correr` (2,7) na `Locomocao`.
- Parado e `VelocidadeAlvo` > 1,8 → `Correr_Inicio`; entre 0,1 e 1,8 → `Andar_Inicio`
- Andando/correndo e `VelocidadeAlvo` < 0,1 → `Correr_Parar` (se estava correndo) ou `Andar_Parar`

```csharp
animator.SetFloat("VelocidadeAlvo", velocidadeDesejada);
animator.SetFloat("Velocidade", velocidadeAtual);
```

## Ataques

| Clip | Duração | O que faz |
|---|---|---|
| `Ataque_Soco` | 0,63 s | soco direto com a mão direita (o quadril gira primeiro) |
| `Ataque_Chute` | 0,9 s | chute frontal com a perna direita (joelho sobe, estica, recolhe) |
| `Ataque_Cruzado` | 0,78 s | cruzado de cima com a mão esquerda (passo à frente, arco por cima) |
| `Ataque_Chute_Lateral` | 1,0 s | chute alto circular com a perna esquerda (o quadril gira, a perna passa em arco, braços abertos) |

- Todos começam e terminam na pose do idle. A cada ataque, o `CombatePersonagem` **sorteia** um dos 4, sem repetir o anterior. Desligue `golpesAleatorios` para usar a ordem fixa.
- Dano e alcance: soco 10 / 0,95 m, chute 20 / 1,15 m, cruzado 15 / 1,0 m, chute lateral 25 / 1,3 m. Dá para ajustar no Inspector.
- Use o componente `CombatePersonagem` (já está no prefab):

```csharp
var combate = GetComponent<PersonagemBase.CombatePersonagem>();
combate.Atacar();          // soco, depois chute, depois soco...
bool ocupado = combate.Atacando;
```

## Dano

| Clip | Duração | O que faz |
|---|---|---|
| `Dano_Fraco` | 0,45 s | só o tronco e a cabeça vão um pouco para trás |
| `Dano_Forte` | 0,9 s | o corpo todo: tranco, tremida, se curva, joelhos cedem e recupera |

- O dano fica em **camadas aditivas** do Animator: soma por cima do que estiver tocando. **O ataque continua funcionando enquanto ele leva dano.**
- `Dano_Tronco` (tronco e cabeça) fica sempre ativa. `Dano_Membros` (braços e pernas) é desligada pelo `CombatePersonagem` durante os ataques, para o soco e o chute manterem a forma.

```csharp
combate.LevarDano(false);  // dano fraco
combate.LevarDano(true);   // dano forte
```

- Depois de levar dano, o personagem fica **1 s sem andar** (`tempoParadoAoLevarDano` no `CombatePersonagem`). Ele ainda pode atacar nesse tempo e depois continua para onde você clicou.

## Morte, transição e nascimento

| Clip | Duração | O que faz |
|---|---|---|
| `Morte` | 2,6 s | mão na barriga, cambaleia, cai de joelhos e tomba de frente no chão |
| `Morte_Para_Nascimento` | 1,9 s | do chão: apoia as mãos, fica de quatro e se ajoelha com a cabeça baixa |
| `Nascimento` | 2,4 s | ajoelhado em um joelho, cabeça baixa, se levanta até o idle |

- O fim de cada uma é exatamente o começo da próxima (diferença de 0,0 cm na Unity).
- Depois de `Morrer()`, ele fica deitado até você chamar `Renascer()`.
- Enquanto está morto, renascendo ou nascendo, ele não anda, não ataca e não leva dano.

```csharp
combate.Morrer();     // morte (fica deitado)
combate.Renascer();   // transicao + nascimento (so se estiver morto)
combate.Nascer();     // so o nascimento (ex.: quando o personagem aparece no jogo)
bool morto = combate.Morto;
```

**Testar**: abra a cena `Demo_PersonagemBase` e aperte Play.

| Comando | Ação |
|---|---|
| WASD (ou setas) | anda na direção da câmera (Shift = corre); cancela o clique |
| Botão esquerdo (clique) | andar até o ponto (marcador: círculos finos que surgem grandes e diminuem) |
| Botão esquerdo num item | vai até o item, ajoelha e pega |
| Botão esquerdo num inimigo | vai até o inimigo e ataca (com a pistola ou o rifle: **um tiro por clique**). Vale clicar perto do corpo do inimigo |
| Botão esquerdo (segurando) | segue o cursor |
| Clique duplo ou Shift | correr |
| Botão direito | vira para o cursor e ataca: com a espada, golpe de espada; sem arma, sorteia soco, chute, cruzado ou chute lateral |
| Botão direito segurado (pistola ou rifle) | mira na direção do cursor; mirando, o **botão esquerdo atira** |
| R | com a pistola ou o rifle: recarrega (morto: renasce) |
| Q | troca a arma: sem arma → espada → pistola → rifle |
| H | usa um kit médico (enfaixa o braço e recupera 50 de vida) |
| E | pega o item mais próximo (até 2,5 m); sem item perto, só faz a animação |
| Scroll do mouse | zoom in / zoom out |
| 1 / 2 | dano fraco / dano forte |
| K | morrer |
| R | renascer (do chão) |
| N | nascer (ajoelhado → em pé) |

- **Câmera** (`CameraIsometrica`): isométrica 3/4 em perspectiva (50° de cima, diagonal de 45°), segue o personagem. O zoom vai de 4 a 18 m e pode ser ajustado no Inspector.
- **Virar o tronco**: ao mudar de direção, a camada aditiva `Virar` do Animator faz a cabeça e o tronco apontarem primeiro para o novo lado, e o corpo gira mais suave atrás (parâmetro `Giro`: −1 direita, +1 esquerda). Ajuste `giro` e `anguloTroncoMaximo` no `ControleJogador`.
- **Controle** (`ControleJogador`): move com `CharacterController`, então ele não atravessa obstáculos. Ao chegar perto do ponto clicado ele começa a frear, para a animação de parar terminar no lugar certo.
- **Inimigo de teste** (`InimigoTeste`): cilindro parado com barra de vida. O soco tira 10 e o chute tira 20. Ao levar golpe ele pisca, treme e inclina para trás. Com vida zero ele tomba e volta em 3 s.
- **Golpes**: no momento do impacto, o `CombatePersonagem` procura alvos na frente do personagem. Qualquer objeto com a interface `IRecebeGolpe` pode receber dano.
- O chão tem uma grade de 1 m para dar para ver o movimento.

Para alterar as animações: edite `Scripts/animar_locomocao.py` e rode:

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup "D:\PersonagemBase\Blender\PersonagemBase.blend" --python "D:\PersonagemBase\Scripts\animar_locomocao.py"
```

## Espada e pegar item

- **Espada de ferro quebrada/improvisada** (`Modelos/Espada_Quebrada.fbx`, prefab `Prefabs/Espada_Quebrada.prefab`):
  - 508 triângulos e 0,67 m, sem textura (materiais `M_Ferro`, `M_Ferro_Escuro`, `M_Ferrugem`, `M_Couro`, `M_Corda`).
  - Lâmina lascada e quebrada na ponta, guarda torta, lâmina amarrada com corda e cabo enrolado em couro.
  - Fica presa no `Socket_Mao_R` do personagem. Modelo: `Scripts/modelar_espada.py`.
- **Animações** (`Animacoes/PersonagemBase_Espada.fbx`, script `Scripts/animar_espada.py`):

| Clip | Duração | O que faz |
|---|---|---|
| `Ataque_Espada` | 1,05 s | guarda, espada sobe por cima do ombro, golpe diagonal de cima para baixo com passo à frente (acerta aos 0,48 s) |
| `Correr_Espada` (loop) | 0,67 s · 2,7 m/s | corrida de guerreiro com o braço da espada baixo e a lâmina apontada para baixo e para trás |
| `Pegar_Item` | 2,4 s | passo à frente, ajoelha no joelho direito e pega o item com a mão esquerda (a mão fecha aos 1,05 s) |

- **No `CombatePersonagem`**:
  - `Armado` (tecla Q): mostra ou esconde a espada. Armado, o botão direito faz o golpe de espada (30 de dano, 1,4 m de alcance) e a corrida usa `Correr_Espada` (parâmetro `ArmadoPeso` do Animator).
  - `Pegar()` (tecla E): toca `Pegar_Item`. O personagem não anda durante a animação. O evento `AoPegarItem` é chamado quando a mão fecha, para o jogo tirar o item do chão.

## Pistola

- **Modelo** (`Modelos/Pistola.fbx`, prefab `Prefabs/Pistola.prefab`, script `Scripts/modelar_pistola.py`):
  - 457 triângulos, com esqueleto próprio e peças que se encaixam: armação com cabo oco, ferrolho, cano, gatilho, cão, carregador (com uma bala) e clarão do tiro.
  - Animações da pistola (controller `Animacoes/Pistola.controller`), em estilo desenho:
    - `Pistola_Disparo`: o gatilho puxa, o cão cai, o clarão estoura, o ferrolho recua 5 cm, o cano inclina e a pistola estica e encolhe.
    - `Pistola_Recarga`: o carregador sai e volta e o ferrolho fecha.
    - `Pistola_Pronta`: pistola parada.
- **Animações do personagem** (`Animacoes/PersonagemBase_Pistola.fbx`, script `Scripts/animar_pistola.py`):

| Clip | Duração | O que faz |
|---|---|---|
| `Pistola_Pronta` (loop) | 2 s | parado, pistola nas duas mãos perto do rosto, cano para cima |
| `Pistola_Andar` (loop) | 0,9 s · 1,4 m/s | anda meio curvado com a pistola perto do rosto |
| `Pistola_Correr` (loop) | 0,67 s · 2,7 m/s | passadas da corrida de guerreiro, com a pistola perto do rosto |
| `Pistola_Mirar` (loop) | 2 s | braços esticados para frente, duas mãos, pé esquerdo à frente |
| `Pistola_Atirar` | 0,45 s | coice exagerado: braços e cano sobem ~40°, tronco e cabeça vão para trás e voltam |
| `Pistola_Recarregar` | 1,5 s | pistola perto do peito; a mão esquerda tira o carregador, leva à cintura, volta, enfia com um tapa e o ferrolho fecha |

- **Animator:** camada `Pistola` (corpo todo: pronta/andar/correr, mirar, atirar) e camada `Pistola_Recarga` (só tronco e braços, para recarregar andando). O `CombatePersonagem` liga e desliga o peso delas. Elas saem na morte e ao pegar item.
- **`AtiradorPistola`** (no personagem):
  - Tiro instantâneo em linha reta: 10 de dano (o zumbi tem 60), 25 m de alcance, 1 tiro a cada 0,28 s.
  - 12 balas por carregador, com contador "Balas: N/12" na tela. Sem balas, recarrega sozinho.
  - O tiro faz barulho: os zumbis a até 16 m vêm até você.
- **`PistolaArma`** (na pistola): toca as animações das peças e mostra o risco do tiro. Na recarga, uma cópia do carregador fica presa na mão esquerda enquanto ela vai à cintura e volta.
- **Clicar num inimigo com a pistola:** o personagem chega a ~7 m, mira e dá **um tiro por clique**. Ele continua mirando por 0,6 s (`manterMiraDepoisDoTiro`).
- **Mão esquerda presa na pistola (`MaoApoioPistola`):** IK da própria Unity (camada `Pistola` com IK Pass). A cada quadro leva o braço esquerdo até o lado esquerdo do cabo, com a palma para a pistola e os dedos para frente. Solta na recarga e ao pegar item. Posição (`centroPalma`), direções e pesos ficam no Inspector.
- **Mãos:** o braço da pistola usa um IK anatômico (o cotovelo dobra como dobradiça e o punho não torce), para caber nos limites dos músculos do Humanoid da Unity. `Scripts/medir_bracos.py` mede as articulações das animações.
- **Clique e marcador** (`ControleJogador`):
  - `toleranciaCliqueInimigo` (45 px) aceita cliques perto do corpo do inimigo na tela.
  - O marcador do clique (`MarcadorClique`) tem círculos, raio inicial e final, duração, espessura e opacidade ajustáveis no Inspector.

## Rifle de caça

- **Modelo** (`Modelos/Rifle.fbx`, prefab `Prefabs/Rifle.prefab`, script `Scripts/modelar_rifle.py`):
  - Corpo de madeira, cano e luneta preto/chumbo, ferrolho que puxa, cápsula que sai e cartucho que entra pela janela.
  - Animações das peças (controller `Animacoes/Rifle.controller`): `Rifle_Tiro` (coice, clarão e ferrolho com a cápsula saindo), `Rifle_Recarga` (um cartucho entra pela janela) e `Rifle_Pronto`.
  - `Export/Cartucho_Rifle.fbx`: o cartucho sozinho (para munição no chão, ainda não usado).
- **Animações do personagem** (`Animacoes/PersonagemBase_Rifle.fbx`, script `Scripts/animar_rifle.py`):

| Clip | Duração | O que faz |
|---|---|---|
| `Rifle_Baixo` (loop) | 2 s | fora da mira: coronha embaixo da axila direita, cano para frente e para baixo |
| `Rifle_Erguer` | 0,35 s | o rifle sobe até o ombro num arco para frente; a cabeça desce e inclina para a luneta |
| `Rifle_Mirar` (loop) | 2 s | mirando: coronha no ombro, cabeça na luneta |
| `Rifle_Baixar` | 0,35 s | volta da mira para baixo da axila |
| `Rifle_Atirar` | 1,3 s | coice e depois a mão direita manobra o ferrolho |
| `Rifle_Recarregar` | 1,6 s | abre o ferrolho, busca um cartucho na cintura, coloca pela janela e fecha |

- **Animator:** camada `Rifle` (tronco, cabeça e braços; as pernas continuam andando pela camada base). O `CombatePersonagem` liga o peso dela com o rifle na mão.
- **Posição do rifle igual ao Blender (`RifleNoPeito`):** o rifle segue o **peito** com a pose exata de cada quadro das animações do Blender (`Animacoes/Rifle_Poses.json`, gerado por `Scripts/rifle_poses_unity.py`). Depois as **duas mãos vão até o rifle por IK** (feito depois da animação): a esquerda na madeira e a direita no punho (solta quando vai ao ferrolho, à cintura ou ao cartucho). Assim não depende de como o Humanoid converte os braços. A camada `Rifle` inclui a raiz do corpo (a inclinação do tronco vem da animação do rifle). `Scripts/comparar_rifle_unity.py` tira no Blender as mesmas fotos que o setup tira na Unity, para comparar.
- **`AtiradorRifle`** (no personagem):
  - 50 de dano (o zumbi tem 60), 50 m de alcance, acerto forte (o zumbi é empurrado).
  - Depois de cada tiro o personagem manobra o ferrolho (1,3 s até o próximo tiro).
  - 5 balas. A recarga coloca **um cartucho por vez** e repete até encher; atirar no meio para depois do cartucho atual.
  - Se mandar atirar enquanto o rifle ainda está subindo, o tiro sai assim que ele chega na mira.
  - O tiro faz barulho: os zumbis a até 28 m vêm até você.
- **Clicar num inimigo com o rifle:** o personagem chega a ~14 m, mira e dá um tiro por clique.
- `Scripts/rifle_dados_unity.py` calcula no Blender onde o rifle fica na mão esquerda e onde a mão direita segura (valores usados no setup e no `MaoDireitaRifle`).

## Pegar armas do chão e armas presas no corpo

- O personagem começa só com a espada. A **pistola e o rifle precisam ser pegos do chão** (prefabs `Prefabs/Pistola_Chao.prefab` e `Prefabs/Rifle_Chao.prefab`; na cena de demonstração há uma de cada perto do início). **Q** só passa pelas armas que ele tem (`CombatePersonagem.temEspada/temPistola/temRifle`).
- **Arma no chão:** sem a linha de luz. Um **reflexo de luz percorre o corpo da arma** de uma ponta à outra (`BrilhoArmaChao` + shader `Shaders/BrilhoItem.shader`; cor, força, largura e de quanto em quanto tempo passa ficam no Inspector).
- **Depois de pegar**, a arma fica visível presa no corpo quando não está na mão:
  - **Rifle nas costas**, na vertical atrás do ombro direito (preso no peito), luneta para trás.
  - **Pistola na coxa direita**, cano para o chão, cabo para trás.
  - **Espada no quadril esquerdo**, cabo na frente da cintura (para a mão direita puxar) e lâmina para baixo e para trás.
  - Ao colocar na mão (Q) a cópia do corpo some; ao se curar a arma volta para o corpo.
  - Posições no setup (`PistolaCoxaPos/Cano/Cima`, `RifleCostasPos/Cano/Cima`); prévia no Blender com `Scripts/previa_armas_corpo.py`.

## Tiros: mira exata e partes do corpo

- O tiro do jogador sai do cano e vai **no ponto exato embaixo da mira** (cabeça, pernas, caixa, chão...). Dá para quebrar as caixas atirando nelas.
- **O corpo é medido pelos ossos da animação** (`Tiros.RaioNoCorpo` em `ZonaTiro.cs`): esfera na cabeça, cápsulas no tronco,
  nas pernas e nos braços. Assim a cabeça é onde aparece na tela, mesmo com o zumbi curvado (antes era pela cápsula reta).
- **Cabeça**: dano ×2 (`ArmaDeFogo.multiplicadorCabeca`). Rifle na cabeça mata zumbi com um tiro.
- **Pernas**: dano ×0,7, o inimigo fica **lento** por 3 s e pode **cair** (rifle 60%, pistola 20%); caído, levanta sozinho depois de ~3 s.
- **Mira vermelha**: fica vermelha quando o centro está na cabeça de um inimigo **e** a linha do cano chega nela.
- **Tamanho da mira = chance de errar**: cada tiro vai para um ponto sorteado dentro do círculo. Tiros em sequência abrem
  a mira, parado ela fecha até 40% menor, andando abre (`MiraTela`: `fatorParado`, `acumuloRajada`, `aberturaMaxima`).
- **Recarga**: um anel em volta da mira se completa (no rifle, um pedaço por bala).
- **Cápsulas**: a pistola e o rifle soltam cápsulas de latão com física (`CapsulaEjetada.cs`, máx. 40, somem em 10 s).
- Zumbis e bandidos reagem pela interface `IRecebeTiro` (`Scripts/ZonaTiro.cs`).

## Vida, cura, munição e drops dos zumbis

- **Vida do jogador (`VidaJogador`):** 100 de vida, barra no canto da tela. Cada ataque de zumbi tira 15. Sem vida o personagem morre; **R** renasce com a vida cheia.
- **Caixa médica** (`Modelos/Caixa_Medica.fbx`, prefab `Prefabs/Caixa_Medica.prefab`, script `Scripts/modelar_caixa_medica.py`):
  - Caixa branca com cruz vermelha, tampa com dobradiça, travas, alça e conteúdo (ataduras, gaze, frasco, esparadrapo).
  - Animações: `Caixa_Abrir` (0,7 s), `Caixa_Fechar` (0,55 s), `Caixa_Fechada`, `Caixa_Aberta`. No chão ela **abre quando o jogador chega perto** e fecha quando ele se afasta (`CaixaMedicaItem`).
  - Pegar a caixa guarda **1 kit médico**. **H** usa um kit.
- **Animação `Curar`** (`Animacoes/PersonagemBase_Curar.fbx`, script `Scripts/animar_curar.py`, 3,2 s):
  - O personagem ergue o antebraço esquerdo, olha para ele e enrola uma atadura com a mão direita (3 voltas), alisa e volta.
  - A vida sobe 50 quando termina de enrolar (2,45 s). Um golpe no meio interrompe (o kit não é gasto).
  - Durante a cura a arma some da mão e ele não anda, não ataca e não atira.
  - `AtaduraCura` mostra um rolo na mão direita e a atadura crescendo no braço (fica 20 s depois da cura).
- **Caixas de munição** (`Modelos/Caixa_Municao_Pistola.fbx` e `Caixa_Municao_Rifle.fbx`, texturas em `Texturas/`, script `Scripts/modelar_caixas_municao.py`):
  - **CORVO 9mm** (vermelha e preta): +30 balas na reserva da pistola. **TROVÃO .308** (amarela e laranja): +20 cartuchos na reserva do rifle.
  - As armas agora têm **munição de reserva** (pistola começa com 24, rifle com 10). A recarga tira da reserva; sem reserva não recarrega. O contador mostra `Balas: 8/12 (reserva 24)`.
- **Drops dos zumbis** (`InimigoZumbi.dropsExtras`, cada item com sua chance, ajustável no Inspector do prefab do zumbi):

| Item | Chance |
|---|---|
| Moedas | sempre |
| Caixa de munição da pistola | 12% |
| Caixa de munição do rifle | 8% |
| Caixa médica | 6% |

- Na cena de demonstração há uma caixa de cada perto do início, para testar.

## Bandidos

- Mesmo corpo, animações, armas e IK do jogador, em outras cores (`InimigoBandido`, prefabs em `Prefabs/Bandido_*.prefab`):

| Bandido | Cor | Arma | Como luta |
|---|---|---|---|
| `Bandido_Pistola` | roxo | pistola | para a ~8 m, mira e atira |
| `Bandido_Rifle` | vermelho | rifle | para a ~15 m, mira e atira (ferrolho entre os tiros) |
| `Bandido_Espada` | laranja | espada | chega perto e golpeia |
| `Bandido_SemArma` | amarelo | nenhuma | soco e chute |

- **Facções (`Combatente`)**: jogador, zumbis e bandidos. **Bandidos atacam o jogador e os zumbis; zumbis atacam o jogador e os bandidos.** Ninguém ataca o próprio grupo (golpes e tiros não machucam quem é do mesmo grupo).
- **IA parecida com a do zumbi**: vaga perto de onde nasceu; percebe pela visão (cone, sem obstáculo), audição (correndo/atacando perto) ou muito perto; persegue o inimigo mais perto e chama os bandidos em volta; perdeu de vista → vai ao último lugar visto e procura. Tiros fazem zumbis e bandidos por perto irem ver o lugar. A mira dos bandidos tem um pouco de erro. **Bandidos com pistola/rifle mantêm distância**: se o inimigo chega perto demais (pistola < 3,5 m, rifle < 6 m), abaixam a arma, correm para longe até uma distância segura (6 m / 10 m) e voltam a atirar; se não conseguem se afastar em 2,5 s, lutam ali mesmo e só tentam de novo 3 s depois.
- 80 de vida. Soltam moedas e, às vezes, munição da arma deles, a própria arma (15%) ou caixa médica (10%).
- **Mapa**: 200 x 200 m. Zumbis (até 16, 10 no início) e bandidos (até 8, 6 no início, às vezes em grupinhos) aparecem espalhados pelo mapa, longe do jogador (`ZumbiSpawner`, `BandidoSpawner`).

## Caixas de madeira (quebráveis)

- Modelo `Modelos/Caixa_Madeira.fbx` (script `Scripts/modelar_caixa_madeira.py`): 26 tábuas separadas (laterais, tampa, fundo, colunas e travessas), cada uma num osso.
- Animações: `Caixa_Golpe` (treme e dá um pulinho quando apanha) e `Caixa_Quebrar` (as tábuas voam girando, quicam no chão e somem).
- **`CaixaMadeira`**: tem colisão (ninguém atravessa), 30 de vida, quebra com golpes, chutes e tiros. Clicar nela faz o jogador ir bater.
- **Drop ao quebrar**: moedas (70%), munição da pistola (25%), munição do rifle (15%), caixa médica (12%), pistola (4%), rifle (3%).
- ~90 caixas espalhadas pelo mapa em grupinhos, e 3 perto do início.
- **Zumbis não soltam mais nada**: o drop vem das caixas e dos bandidos.

## Grama / capim

- Três tufos low poly (`Modelos/Grama_Baixa.fbx`, `Grama_Media.fbx`, `Grama_Alta.fbx`, script `Scripts/modelar_grama.py`): folhas finas que afinam até a ponta, curvadas e inclinadas. Até 0,24 m, 0,5 m e 1,1 m de altura.
- **Shader `PersonagemBase/Grama`** (`Shaders/Grama.shader`, material `M_Grama`): as folhas **balançam com o vento** (ondas que passam pelo campo + rajadas, mais forte na ponta) e **são empurradas e achatadas pelos personagens** (jogador, zumbis e bandidos) que passam por dentro. Cores, força/velocidade/direção do vento e quanto empurra/achata ficam no material.
- **`CampoGrama`** (objeto "Grama" na cena): espalha ~9000 tufos em manchas pelo mapa (alta no meio das manchas, baixa nas bordas) e desenha tudo por instancing, só perto da câmera. Passa ao shader os 16 personagens mais perto (raio 0,5 m).

## Itens no chão, moedas e spawn de zumbis

- **Moedas** (`Modelos/Moedas.fbx`, prefab `Prefabs/Moedas.prefab`):
  - Um monte de 11 moedas de ouro (484 triângulos, 18 × 16 cm). Modelo: `Scripts/modelar_moedas.py`.
  - Os zumbis soltam de 3 a 12 moedas ao lado do corpo depois de cair.
  - A cena demo também tem 2 montes de moedas perto do personagem para testar.
- **`ItemChao`** (em qualquer item caído):
  - Mostra uma linha vertical fina saindo do meio do item, com 30 cm. Ela é mais fraca embaixo, fica mais forte um pouco acima, afina e some na ponta de cima, e pulsa de leve.
  - A aparência da linha fica num arquivo só, usado por **todos** os itens, inclusive as moedas que caem depois: `Assets/PersonagemBase/Resources/ConfigLinhaItem.asset`. Selecione esse arquivo e ajuste no Inspector: comprimento, largura, onde começa a afinar, largura da ponta, cor, brilho, clarão, opacidade das pontas, ponto mais forte, deslocamento e pulsar.
  - Vale também com o jogo rodando, e o ajuste continua salvo depois que o Play para. O menu Configurar Personagem não apaga esse arquivo.
  - Para um item ter uma linha diferente, desmarque `usarConfigCompartilhada` nele e ajuste `linhaPropria`.
  - `larguraMinimaTela` evita que a linha suma quando a câmera está longe.
  - Tem uma área clicável (`raioClique`). Clicar perto do item ou na linha também vale.
- **`Carteira`** (no personagem): soma as moedas pegas e mostra "Moedas: N" no canto da tela. O evento `AoPegar` avisa o jogo.
- **Clique em alvo** (`ControleJogador`):
  - Clicar num item faz o personagem ir até ele, parar com o item do lado da mão esquerda e pegar.
  - Clicar num inimigo faz o personagem ir até ele e atacar sozinho até o inimigo morrer. Funciona armado e desarmado.
  - Um clique no chão cancela o alvo.
- **`ZumbiSpawner`** (objeto `SpawnZumbis` na cena):
  - Cria zumbis em pontos aleatórios de uma área de 40 × 40 m, entre 8 e 20 m do jogador, até 6 vivos (1 a cada 6 s, 2 logo no início).
  - Eles saem do chão levantando e, quando morrem, afundam e somem depois de 6 s.
  - Tudo isso fica ajustável no Inspector.
- **`InimigoZumbi`** ganhou:
  - drop: `dropMoedas`, `chanceDrop`, `moedasMin` / `moedasMax`;
  - `sumirDepoisDe`;
  - `nascerAoSurgir`.

## Inimigo zumbi

O zumbi usa o mesmo corpo e esqueleto do personagem, com a pele verde (material `M_Zumbi`). Ele tem um Animator só dele (`Animacoes/Zumbi.controller`) e um prefab próprio (`Prefabs/Zumbi.prefab`). As animações estão em `Animacoes/PersonagemBase_Zumbi.fbx`:

| Animação | Duração | Como é |
|---|---|---|
| `Zumbi_Andar` (loop) | 1,8 s · 0,35 m/s | Costas curvadas, braços caídos e soltos, cabeça tombada. Manca: a perna direita quase não sobe e arrasta a ponta do pé. |
| `Zumbi_Ataque` | 1,4 s | Levanta os dois braços acima da cabeça e golpeia de cima para baixo. O impacto é aos 0,70 s. |
| `Zumbi_Morte` | 2,2 s | Cambaleia para frente e cai de cara no chão. |

- **Script `InimigoZumbi`**:
  - Quando o jogador chega a menos de 9 m, o zumbi anda até ele.
  - A 1,05 m de distância ele para de andar e ataca, tirando 15 de vida. O jogador faz a animação de dano forte.
  - Ele só volta a andar quando o jogador se afasta mais 0,4 m além do alcance (`margemAlcance`).
  - Tem 60 de vida. Ao levar golpe, pisca vermelho e o tronco reage (camada aditiva `Dano_Tronco`).
  - Com vida zero, cai de cara no chão. Depois de 6 s ele levanta de novo no ponto inicial, usando a animação `Nascimento` do personagem.
  - Os valores podem ser ajustados no Inspector.
- **Parâmetros do Animator**:
  - `VelAnim`: 0 = parado (a animação congela), 1 = andando na velocidade certa.
  - Gatilhos: `Atacar`, `Morrer`, `Nascer`, `DanoFraco` e `DanoForte`.
- **Na cena demo**, o zumbi começa em (−2,5; 0; 4,5), olhando para o personagem.

### IA do zumbi (`InimigoZumbi`)

- **Vagando:** anda devagar entre pontos perto de onde nasceu (`raioVagar`), com pausas em que fica arrastando o pé quase no lugar.
- **Percepção:**
  - visão em cone à frente (120°, 10 m), sem enxergar através de obstáculos;
  - audição: ouve você correndo (8 m) ou atacando (6 m), mesmo pelas costas;
  - percebe sempre quem chega a menos de 2 m.
- **Grupo:** quando um zumbi te vê, os zumbis a até 6 m dele também vêm.
- **Perseguindo:**
  - perto de você, cada zumbi procura um lado livre e eles te cercam (`espacoCerco`);
  - se afastam uns dos outros (`raioSeparacao`) e contornam obstáculos, lembrando para que lado estavam contornando;
  - se ficarem presos, dão passos para o lado.
- **Memória:** se você some de vista, vão ao último lugar onde te viram, procuram um pouco e voltam a vagar. Com você a mais de 15 m, perdem o interesse.
- **Golpe forte** (chute, chute lateral, cruzado ou espada): empurra o zumbi ~35 cm, deixa atordoado por 0,5 s e cancela o ataque dele se ainda estava armando.
- **Variação:** cada zumbi tem velocidade (±20%), visão e ritmo de ataque um pouco diferentes. A animação acompanha a velocidade, então o pé não escorrega.
- Selecione um zumbi na cena para ver o cone de visão, o raio de audição e a área onde ele vaga.
- O menu **Configurar Personagem** roda um teste da IA (visão, grupo, cercar, golpe forte e obstáculo) e escreve o resultado em `Logs/unity_relatorio.txt`.

Para alterar as animações do zumbi, edite `Scripts/animar_zumbi.py` e rode o comando abaixo. Depois copie o FBX de `Export/` para `UnityProject/Assets/PersonagemBase/Animacoes/` e rode o menu **Tools > Personagem Base > Configurar Personagem**.

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup "D:\PersonagemBase\Blender\PersonagemBase.blend" --python "D:\PersonagemBase\Scripts\animar_zumbi.py"
```

## Regenerar pelo Blender

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.3\blender.exe" -b --factory-startup --disable-autoexec "D:\PersonagemBase\Referencia\LowPolyMan_original.blend" --python "D:\PersonagemBase\Scripts\gerar_de_referencia.py"
```

Depois copie `Export/PersonagemBase.fbx` para `UnityProject/Assets/PersonagemBase/Modelos/` e rode **Tools > Personagem Base > Configurar Personagem**.

## Garrafa, barra de cereal e inventário

Na cena `Demo_PersonagemBase`, a garrafa e a barra de cereal ficam no chão perto da posição inicial. Clique no item ou pressione **E** por perto para coletar. Pressione **B** para beber ou **Z** para comer. **C** alterna a postura agachada. Segure **Ctrl** para agachar temporariamente. Uma unidade é gasta ao terminar a animação.

O inventário aparece à direita, de **1** no topo a **8** embaixo. Os slots 1–4 correspondem a rifle, pistola, espada e kit médico. Os slots 5–8 aceitam qualquer arma ou consumível disponível. Inicialmente, 5 usa água, 6 usa a barra e 7–8 estão livres. **Ctrl + 5, 6, 7 ou 8** alterna o item associado àquele slot, incluindo a opção de deixá-lo vazio. Pressione apenas o número para equipar a arma ou consumir o item.


## HUD

- **Canto inferior esquerdo** (de baixo para cima): vida numa linha fina que muda de cor (branca → amarela → laranja →
  vermelha), munição `pente / reserva` e moedas. Levar dano pisca a borda da tela em vermelho.
- **Inventário** (direita): slots numerados com a prévia do item (ícones em `Resources/Icones`, gerados por
  `Scripts/icones_inventario.py`). 1 rifle, 2 pistola, 3 espada, 4 kit médico.

## Chão de grama e terra

- Shader `PersonagemBase/Chao` mistura grama e terra (texturas repetidas a cada 4 m) por uma máscara do mapa (manchas e
  trilhas), com variação grande de cor. Texturas geradas por `Scripts/texturas_chao.py`; material `M_Chao_GramaTerra`.

## Câmera, mira e corpo (terceira pessoa)

- **Câmera só acima do ombro** (`CameraIsometrica.somenteOmbro`). Mirando (botão direito) ela chega perto do ombro e
  fecha o campo de visão. Agachar baixa a câmera suavemente. Ela nunca entra no corpo nem no chão
  (`distanciaMinimaOmbro`, `folgaChao`).
- **Com arma de fogo na mão** (sem correr) o corpo olha para onde a câmera olha e as pernas andam para qualquer lado.
- **Mirar sem arma** também anda devagar olhando para a mira (passos em 8 direções).
- **Tronco segue a mira** (`MiraColuna.cs`): a coluna inclina para cima/baixo até o cano apontar para o ponto mirado
  (jogador e bandidos).
- **Reação ao impacto por código** (`ReacaoImpacto.cs`): o osso atingido é jogado na direção do golpe/tiro e volta
  sozinho (os pais acompanham menos). Zumbis e bandidos não usam mais a animação pronta de dano.
- **Ragdoll pelo ponto atingido** (`RagdollHumano.RegistrarImpacto`): o corpo cai empurrado a partir do osso atingido.
- **Corpos** ficam pelo menos 5 min no chão, no máximo 60 ao mesmo tempo (`Corpos.cs`).
- **Pés no terreno** (`PesNoChao.cs`): IK de duas juntas leva cada pé para a altura do chão embaixo dele, o quadril desce
  o necessário e o pé apoiado inclina com a rampa. O pé nunca fica abaixo do chão.

## Animações novas (passos, agachado, capturas, armas)

Todas entram na Unity **sem recriar a cena**: cada parte tem um script de editor que roda sozinho ao recompilar (uma vez)
e também um menu em **Tools > Personagem Base**:

| Menu | Script de editor | O que faz |
|---|---|---|
| Configurar Passos Direcionais | `PassosDirecionais.cs` | camadas das pernas: 8 direções (MoveX/MoveZ) e girar no lugar (GiroPe) |
| Configurar Passos Andando 8 Direcoes | `AndarDirecional.cs` | segundo anel do blend a 1,4 m/s |
| Configurar Ritmo dos Passos | `RitmoPassos.cs` | os ciclos tocam no ritmo da velocidade real (pé não escorrega); pegar item 1,7× mais rápido |
| Configurar Mira Agachado | `AgachadoMira.cs` | agachado mirando com rifle/pistola (AgachadoMira) |
| Configurar Agachado 8 Direcoes | `AgachadoPassos.cs` | passos agachados em 8 direções (AgachadoPeso) |
| Configurar Capturas (Mocap) | `MocapSetup.cs` | corrida (Mixamo), agachado parado/andando/lados, entrar/sair do agachado |
| Configurar Zumbis (Mocap) | `ZumbiMocap.cs` | zumbi: parado/andando, surgir do chão, arranhar/morder, espelho e fase |
| Configurar Armas em Camadas | `ArmasCamadas.cs` | braços das armas + tronco aditivo `Arma_Tronco` |
| Configurar Rifle (corpo so mirando) | `RifleCorpo.cs` | (antigo, substituído pelas camadas; a camada Rifle_Corpo é removida) |

### Capturas de movimento (mocap)

- `Scripts/retarget_mocap.py` passa as capturas (KinemIQ `.glb`, esqueleto padrão Unreal; Mixamo `.fbx`) para o nosso
  esqueleto: braços e pernas pela direção dos ossos (corrige A-pose × T-pose); quadril, coluna, pescoço, cabeça e
  clavículas só pelo **movimento em relação ao repouso** (senão o peito estufa e os ombros sobem). Os ciclos ficam no
  lugar e o log mostra a velocidade de cada captura. Correções de postura por animação em `CORRECOES`.
- Saída: `Export/PersonagemBase_Mocap.fbx` (actions `Mocap_*`) e GIFs `GIFs/Mocap_*.gif`. Para só ver prévias:
  `... --python Scripts/retarget_mocap.py -- Mocap_Andar_A Mocap_Zumbi_Andar` (não mexe no FBX).
- Em uso: corrida (Mixamo "Slow Run", 2,67 m/s), agachado (parado, frente, trás, esquerda, direita, entrar, sair),
  zumbi (parado, andando, surgir do chão, arranhar, morder). Importados mas ainda não ligados: sprint, pistola mirando,
  correr para trás, caminhadas A/B/C.
- Arquivos originais e licenças: `Referencia/kinemiq/` (`LICENCAS.txt`). Os arquivos do Mixamo e o boneco de prévia
  do site não vão para o git (só ficam na máquina).

### Passos em 8 direções e girar no lugar

- `Scripts/animar_passos_dir.py` (0,65 m/s mirando), `-- andar` (1,4 m/s), `-- agachado` (0,72 m/s). Girar no lugar:
  passos enquanto o corpo vira parado.

### Armas em camadas (como nos jogos AAA)

- **Pernas e quadril**: sempre da locomoção. **Braços**: camadas `Rifle`/`Pistola` com máscara só dos braços.
  **Tronco**: camada **aditiva** `Arma_Tronco` (Direct blend: `PesoRifleBaixo`, `PesoRifleMira`, `PesoPistolaPronta`,
  `PesoPistolaMira`, controlados pelo `CombatePersonagem`). Agachado mirando, o tronco vem da camada do agachado.
- Posturas geradas por `Scripts/animar_tronco_armas.py` (quadro 0 neutro, 1–10 a pose da arma), que também faz GIFs
  `GIFs/Arma_*.gif` juntando locomoção + tronco + braços.
- Braços das armas (`animar_pistola.py`, `animar_rifle.py`): o cotovelo evita o tronco (elipse `Pistola.corpo`).
- Recarregar não deixa lento e funciona correndo.

### Zumbis

- Parado/andando por blend (`Mov`), ritmo `RitmoZumbi`. Cada zumbi sorteia espelho, ponto do ciclo, tamanho do passo e
  uma postura própria (`ZumbiVariacao.cs`: curvatura, cabeça tombada, ombro caído).
- Com as capturas o zumbi anda pelo menos 0,6 m/s (`velocidadeMinimaCaptura`).
- Zumbis do spawner **surgem do chão** com a captura (`tempoSurgir`); o "Nascimento" continua para levantar depois de cair.
- Ataque sorteia **arranhar** ou **morder**, cada um com o momento do golpe (`impactoCapturas`).
