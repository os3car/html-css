# Sistema de veículo: STP + Simple Car Controller (mobile)

O jogador chega perto de um carro, aparece o botão **Entrar**, ele entra, dirige com controles na tela e sai com o botão **Sair**. A fome, a sede e a vida do STP continuam rodando enquanto ele dirige.

## Os scripts

| Script | Onde vai | O que faz |
|---|---|---|
| `MotoristaSTP` | Raiz do **prefab** `STP_Player` (onde estão `FPS Player` e `Character Controller`) | Desliga inputs/movimento/câmera do STP ao entrar, esconde braços e arma, liga tudo de volta ao sair, acha lugar livre para sair |
| `InputDoVeiculo` | Raiz do **prefab** `STP_Player`, junto do `MotoristaSTP` | Lê o Input System: Entrar a pé; volante, pedais, freio de mão, desvirar e Sair dentro do carro. Acha o carro livre mais perto |
| `VeiculoSCC` | Raiz do carro (com `SCC_Drivetrain` e `Rigidbody`) | Quem dirige, freio de mão ao estacionar, desvirar, **modo economia** para carros parados |
| `VeiculoInteragivel` | (Opcional) Filho `Porta` do carro, junto do `Interactable` do STP | Entrar também pelo "Interagir" do STP, olhando para a porta |
| `HUDDoVeiculo` | Raiz do Canvas do HUD (pode ser no prefab `STP_UI_Player`) | Troca o HUD a pé pelo HUD do carro e mostra o botão Entrar perto de um carro |
| `AdaptadorSCC` | Não vai em objeto | Único arquivo que mexe no código do SCC |
| `Resources/ControlesDoVeiculo.inputactions` | Arquivo do Input System | As ações e os bindings (dá para abrir e editar no Unity) |

Copie a pasta `SistemaVeiculoSTP` inteira (com `Scripts` e `Resources`) para dentro de `Assets/`, fora de qualquer pasta `Editor`.

> Se você já tinha colocado o antigo **ControlesDoVeiculo** em algum carro, remova o componente (ele vai aparecer como *Missing Script*). A leitura do input agora fica no Player, no `InputDoVeiculo`.

## 1. Projeto

- `Edit > Project Settings > Player > Active Input Handling` em **Input System Package (New)** ou **Both**. Os dois assets pedem isso.
- O código do SCC que você usa já é de Unity 6 (`linearVelocity`); os scripts daqui funcionam nela e em versões anteriores.

## 2. O carro (faça uma vez e salve como prefab)

1. Monte o carro normalmente pelo SCC: `Tools > BCG > SCC > Add Main Controller To Vehicle`, crie os WheelColliders, ajuste o COM e coloque um collider na carroceria.
2. Adicione **VeiculoSCC**. Ele cria sozinho os filhos `AssentoMotorista`, `SaidaEsquerda` e `SaidaDireita`. Com o carro selecionado, a esfera azul é o assento e as verdes são as saídas: posicione as verdes do lado de fora das portas, no nível do chão.
   As saídas também são as **portas para entrar**: o botão Entrar aparece quando o jogador está a até 2,5 m de uma delas.
3. (Opcional) Entrar também pela interação do STP, olhando para a porta:
   - Crie um filho do carro chamado `Porta`, com um **BoxCollider** marcado como **Is Trigger**, do lado do motorista. Deixe a caixa **um pouco para fora da lataria** (10–20 cm). O STP só aceita o alvo se nada sólido estiver na frente, e uma caixa escondida dentro da carroceria fica "bloqueada" pelo próprio carro.
   - Adicione o **Interactable** do STP nesse objeto. Ele já coloca o objeto na layer `Interactable` e adiciona o contorno (`MaterialEffect`).
   - `Interact Title`: "Dirigir". `Hold Duration`: 0 (ou 0.3 para não entrar por engano).
   - Adicione **VeiculoInteragivel** no mesmo objeto.
   - Não coloque o `Interactable` na carroceria: ele trocaria a layer da carroceria inteira.
4. Na Collision Matrix (o STP usa layers próprias), confira se a layer do carro colide com o terreno e com a layer do Player.

Pode espalhar quantos carros quiser pelo mapa. Só o carro em que o jogador está recebe os comandos, então eles não andam todos juntos. A busca pelo carro mais perto não usa física: só compara distâncias, 5 vezes por segundo.

## 3. Cena

- `Tools > BCG > SCC > Add SCC Camera To Scene`. Se ela não tiver **AudioListener**, o `MotoristaSTP` coloca um sozinho (o do Player é desligado enquanto você dirige).
- (Opcional) `Tools > BCG > SCC > Add SCC Canvas To Scene` para o velocímetro.
- Não precisa de `SCC_Demo`.
- A câmera e o painel do SCC são achados sozinhos e só ficam ligados enquanto você dirige.
- **Só um EventSystem.** O aviso "There are 2 event systems in the scene" quer dizer que há dois: provavelmente um na cena e outro que vem com o `STP_UI_Player`. Apague o da cena e deixe o do STP. O que ficar precisa usar o **Input System UI Input Module** (os `OnScreenStick`/`OnScreenButton` dependem dele).

## 4. Player do STP

O STP cria o Player e a UI quando o jogo começa (`STP_Player(Clone)` e `STP_UI_Player(Clone)`). Por isso, mexa nos **prefabs**, não nos clones: o que você muda num `(Clone)` durante o Play some quando aperta Stop.

1. Na janela **Project**, abra o prefab `STP_Player` (duplo clique) e adicione no objeto raiz (o mesmo que tem `FPS Player`, `Character Controller` e `Character Controller Motor`):
   - **MotoristaSTP**;
   - **InputDoVeiculo**. No campo `Acoes`, arraste `Resources/ControlesDoVeiculo.inputactions` (se ficar vazio, ele carrega esse arquivo da pasta `Resources` sozinho).

   Salve o prefab.
2. No `MotoristaSTP` não precisa preencher nada. Na primeira vez que você entra num carro, ele procura sozinho:
   - no Player: `CharacterControllerMotor` (o script que move o personagem), `Camera` e `AudioListener`;
   - na cena inteira: os scripts de input do STP (classes do STP cujo nome termina em `Input`), inclusive os que ficam no `STP_UI_Player`.

   O Console mostra o que foi achado: `[MotoristaSTP] N componente(s) desligados ao dirigir: ...`. Confira se ali aparecem o motor, a câmera e os inputs de andar, olhar e armas. Se o motor não for achado, aparece um aviso amarelo.
3. Se faltar algo, arraste para **Componentes Desligados Ao Dirigir** (é somado ao que a busca acha). Se a busca desligar algo que você quer usar dentro do carro (ex.: abrir o inventário), escreva um trecho do nome dele em **Manter Ligados Se O Nome Tiver** (ex.: `Inventory`).
4. **Esconder Modelo Do Jogador** (ligado): braços e arma somem enquanto você dirige, para não aparecerem dentro do carro.
5. O `Player Movement Controller`, o `Interaction Handler` e o resto do Player (vida, fome, sede, inventário) ficam como estão. O `MotoristaSTP` cuida do `Interaction Handler` sozinho.
6. `Objetos Desligados Ao Dirigir` / `Objetos Ligados Ao Dirigir`: só para coisas **dentro do Player**. O HUD da tela é a seção 6, porque fica em outro prefab.

## 5. Input System: as ações

Abra `Resources/ControlesDoVeiculo.inputactions` (duplo clique) para ver ou trocar os bindings. Ele tem dois action maps, e só um fica ligado por vez:

| Action map | Quando fica ligado | Ações |
|---|---|---|
| `APe` | Andando | `EntrarNoVeiculo` |
| `Veiculo` | Dirigindo | `Direcao`, `Acelerar`, `Frear`, `FreioDeMao`, `Sair`, `Desvirar` |

Como os dois mapas nunca ficam ligados juntos, o mesmo botão (`<Gamepad>/buttonNorth` ou **F**) serve para entrar e para sair. O `InputDoVeiculo` ignora o botão por 0,5 s depois de entrar ou sair, para um toque não fazer as duas coisas.

Esse arquivo é separado do input do STP. Enquanto você dirige, os inputs do STP ficam desligados pelo `MotoristaSTP`, então os controles do carro não disparam nada do STP.

## 6. HUD (mobile)

Tudo vai no Canvas do seu HUD mobile (pode ser dentro do prefab `STP_UI_Player`). O ideal é o Canvas em **Screen Space - Overlay**. Se ele estiver em **Screen Space - Camera** usando a câmera do Player, o `MotoristaSTP` passa o Canvas para a câmera do carro enquanto você dirige, para ele não sumir.

### Botões Entrar e Sair: use UI Button

Crie dois **UI Buttons** (`GameObject > UI > Button`), `Entrar` e `Sair`, e no **On Click ()** de cada um:
- arraste o objeto que tem o `HUDDoVeiculo`;
- escolha `HUDDoVeiculo > BotaoEntrar` (no Entrar) ou `HUDDoVeiculo > BotaoSair` (no Sair).

Por que UI Button e não OnScreenButton: o OnScreenButton finge ser um botão de gamepad. A pé, os inputs do STP estão ligados, e se o STP usar o mesmo botão de gamepad para outra coisa, o toque em Entrar dispararia as duas. O UI Button chama o script direto, sem passar pelo gamepad.

Deixe o `Entrar` **fora** do `HUD_Carro` e ligue-o no campo `Botao Entrar` do `HUDDoVeiculo`: ele só aparece a pé e perto de um carro livre. O `Sair` vai **dentro** do `HUD_Carro`.

### Controles de dirigir: OnScreenStick / OnScreenButton

Crie um grupo `HUD_Carro` com estes controles. Aqui é OnScreen mesmo: pedal e freio precisam de "segurar", e o UI Button só avisa o clique. Dentro do carro os inputs do STP estão desligados, então não há conflito.

| Controle | Componente | Control Path |
|---|---|---|
| Volante analógico | OnScreenStick | `<Gamepad>/leftStick` |
| ou seta esquerda | OnScreenButton | `<Gamepad>/dpad/left` |
| e seta direita | OnScreenButton | `<Gamepad>/dpad/right` |
| Acelerar | OnScreenButton | `<Gamepad>/rightTrigger` |
| Freio / ré | OnScreenButton | `<Gamepad>/leftTrigger` |
| Freio de mão | OnScreenButton | `<Gamepad>/buttonEast` |
| Desvirar | OnScreenButton | `<Gamepad>/leftStickPress` |

Os botões (UI Button ou OnScreen) podem usar o seu `ControleEditavel` para o jogador mover e redimensionar, igual ao HUD a pé.

### HUDDoVeiculo

Adicione **HUDDoVeiculo** na raiz do Canvas (no prefab, se o Canvas for do `STP_UI_Player`):
- `HUD A Pe`: o grupo dos controles de andar;
- `HUD Do Carro`: `HUD_Carro`;
- `Botao Entrar`: o botão `Entrar`.

Ele acha o jogador sozinho, então funciona mesmo com o Player criado em tempo de execução. Para mostrar "Diminua a velocidade para sair", ligue o evento `Ao Recusar Saida` no seu aviso.

No editor, dá para testar com teclado: **F** (entrar perto de um carro e sair), **WASD/setas**, **Espaço** (freio de mão), **R** (desvirar).

## O que conferir

**Lado do carro: conferido com o código do SCC** (`SCC_InputProcessor`, `SCC_Inputs`, `SCC_InputManager`, `SCC_Drivetrain`, `SCC_Camera`).
- **Ré**: segure o freio com o carro a até 5 km/h e ele engata a ré sozinho (é do `SCC_Drivetrain`). Em ré, o acelerar vira freio.
- **Suavização** do volante e dos pedais: é a do `SCC_InputProcessor` (`Smooth Inputs` / `Smoothing Factor`, padrão 5 = 0,2 s até o fim). Para botões de toque, deixe `Smooth Inputs` ligado.
- Falta conferir só o campo `car` do `SCC_Dashboard` (velocímetro). Se der erro de compilação, ele vai estar no `AdaptadorSCC.cs`.

**Lado do personagem: interação conferida com o código do STP** (`Interactable`, `IInteractable`, `InteractionHandler`), e o script de movimento (`CharacterControllerMotor`) conferido pelo print do Inspector. Ainda falta conferir:
1. **Inputs**: os scripts de input não apareciam nos prints, então eles são achados pela regra "classe do STP terminada em `Input`". Veja a lista no Console na primeira vez que entrar num carro. Se um botão do HUD do carro disparar algo do STP junto (ex.: "Acelerar" fazendo o personagem atirar), arraste o input do STP que reagiu para `Componentes Desligados Ao Dirigir`.
2. **Tecla F no teclado**: se o STP também usa **F** (por exemplo, para interagir), perto de um carro as duas coisas acontecem. É só para testar no editor; se incomodar, troque o binding de `EntrarNoVeiculo` e `Sair` no `.inputactions`.
3. **Morte dentro do carro**: chame `MotoristaSTP.SairDoVeiculoForcado()` no evento de morte do STP, para o respawn não acontecer com o jogador "preso" no carro.
4. Ao sair, a câmera do STP pode voltar olhando para onde você olhava antes de entrar, porque o look handler guarda o ângulo dele.
5. Se a arma ou os braços reaparecerem dentro do carro (o STP às vezes religa o modelo sozinho), me mande o nome do componente que fez isso.

## Desempenho no celular

- **Modo economia** (ligado por padrão no `VeiculoSCC`): 3 s depois de parar sem motorista, o carro vira kinematic e os scripts `SCC_` e as WheelColliders desligam. Com 20 carros no mapa, só o que você dirige custa física. Se algo estranho acontecer ao entrar num carro que estava parado, desmarque essa opção e me conte.
- O som do carro é mutado enquanto ninguém dirige.
- Mantenha poucas partículas no `SCC_Particles` (fumaça de pneu) e use LOD nos modelos dos carros.
