# Sistema de veículo: STP + Simple Car Controller (mobile)

O jogador olha para o carro, toca em **Interagir** (o próprio sistema de interação do STP), entra, dirige com controles na tela e sai com um botão. A fome, a sede e a vida do STP continuam rodando enquanto ele dirige.

## Os scripts

| Script | Onde vai | O que faz |
|---|---|---|
| `MotoristaSTP` | Raiz do Player do STP (onde está o `Character`) | Desliga inputs/movimento/câmera do STP ao entrar, liga de volta ao sair, acha lugar livre para sair |
| `VeiculoSCC` | Raiz do carro (com `SCC_Drivetrain` e `Rigidbody`) | Quem dirige, freio de mão ao estacionar, desvirar, **modo economia** para carros parados |
| `ControlesDoVeiculo` | Raiz do carro | Lê o Input System (toque, teclado, gamepad) e manda para o SCC |
| `VeiculoInteragivel` | Collider do carro que o raio de interação do STP acerta | O "Dirigir" que aparece na UI de interação do STP |
| `HUDDoVeiculo` | Objeto da cena sempre ativo (ex.: raiz do Canvas) | Troca o HUD a pé pelo HUD do carro |
| `AdaptadorSCC` | Não vai em objeto | Único arquivo que mexe no código do SCC |

Copie a pasta `Scripts` para dentro de `Assets/` (fora de qualquer pasta `Editor`).

## 1. Projeto

- `Edit > Project Settings > Player > Active Input Handling` em **Input System Package (New)** ou **Both**. Os dois assets pedem isso.
- Se aparecer erro de compilação no `AdaptadorSCC.cs`, é porque algum nome do SCC é diferente na sua versão (veja "O que conferir" lá embaixo).

## 2. O carro (faça uma vez e salve como prefab)

1. Monte o carro normalmente pelo SCC: `Tools > BCG > SCC > Add Main Controller To Vehicle`, crie os WheelColliders, ajuste o COM e coloque um collider na carroceria.
2. Adicione **VeiculoSCC**. Ele cria sozinho os filhos `AssentoMotorista`, `SaidaEsquerda` e `SaidaDireita`. Com o carro selecionado, a esfera azul é o assento e as verdes são as saídas: posicione as verdes do lado de fora das portas, no nível do chão.
3. Adicione **ControlesDoVeiculo**. Os bindings já vêm prontos.
4. No objeto do collider da carroceria (ou num filho `Porta` com BoxCollider), adicione **VeiculoInteragivel**:
   - `Interaction Text`: "Dirigir"
   - `Hold Duration`: 0 (ou 0.3 para não entrar por engano)
   - A **layer** desse objeto precisa estar no `Layer Mask` do **Interaction Handler** do Player.
5. Na Collision Matrix (o STP usa layers próprias), confira se a layer do carro colide com o terreno e com a layer do Player.

Pode espalhar quantos carros quiser pelo mapa. Os carros ignoram o teclado e o gamepad até o jogador entrar, então eles não andam todos juntos.

## 3. Cena

- `Tools > BCG > SCC > Add SCC Camera To Scene`. A **SCC_Camera precisa ter um AudioListener**: o do Player é desligado enquanto você dirige.
- (Opcional) `Tools > BCG > SCC > Add SCC Canvas To Scene` para o velocímetro.
- Não precisa de `SCC_Demo`.
- A câmera e o painel do SCC são achados sozinhos e só ficam ligados enquanto você dirige.

## 4. Player do STP

1. Adicione **MotoristaSTP** na raiz do Player.
2. No menu ⋮ do componente, clique em **Preencher componentes do STP automaticamente** e veja o Console. O esperado é algo como:
   `PlayerMovementInput, PlayerLookInput, PlayerInteractionInput, PlayerWieldablesInput, PlayerBuildingInput, PlayerObjectCarryInput, CharacterMover, InteractionHandler, Camera, AudioListener`.
   Se faltar algum (o nome da classe pode ser outro na sua versão), arraste o componente para a lista na mão.
3. `Objetos Desligados Ao Dirigir`: coisas **dentro do Player** que devem sumir, como a UI de interação do STP e o braço/arma, se aparecerem dentro do carro.

## 5. HUD do carro (mobile)

No seu Canvas (de preferência **Screen Space - Overlay**, para não depender da câmera do STP, que é desligada ao dirigir), crie um grupo `HUD_Carro` com controles do Input System:

| Controle | Componente | Control Path |
|---|---|---|
| Volante analógico | OnScreenStick | `<Gamepad>/leftStick` |
| ou seta esquerda | OnScreenButton | `<Gamepad>/dpad/left` |
| e seta direita | OnScreenButton | `<Gamepad>/dpad/right` |
| Acelerar | OnScreenButton | `<Gamepad>/rightTrigger` |
| Freio / ré | OnScreenButton | `<Gamepad>/leftTrigger` |
| Freio de mão | OnScreenButton | `<Gamepad>/buttonEast` |
| Sair | OnScreenButton | `<Gamepad>/buttonNorth` |
| Desvirar | OnScreenButton | `<Gamepad>/leftStickPress` |

Os botões podem usar o seu `ControleEditavel` para o jogador mover e redimensionar, igual ao HUD a pé.

Depois adicione **HUDDoVeiculo** na raiz do Canvas: `HUD A Pe` = o grupo dos controles de andar, `HUD Do Carro` = `HUD_Carro`. Para mostrar "Diminua a velocidade para sair", ligue o evento `Ao Recusar Saida` no seu aviso.

No editor, dá para testar com teclado: **WASD/setas**, **Espaço** (freio de mão), **F** (sair), **R** (desvirar).

## O que conferir (não tive acesso ao código-fonte dos assets)

Usei só os dois manuais. Estes pontos dependem de nomes que não consegui ver:

1. **Nomes do SCC** no `AdaptadorSCC.cs`: `inputs.throttleInput/steerInput/brakeInput/handbrakeInput`, `receiveInputsFromInputManager`, `SCC_Camera.playerCar` e `SCC_Dashboard.car`. Tirei esses nomes dos campos que aparecem no Inspector, no manual. Se a compilação reclamar, corrija só esse arquivo.
2. **Ré**: o `SCC_Drivetrain` tem um campo `Direction`, o que sugere que ele dá ré sozinho quando você segura o freio com o carro parado. Teste. Se não der ré, me avise.
3. **Nomes das classes do STP** no preenchimento automático (veja o Console).
4. **Botão que dispara algo do STP junto** (ex.: "Sair" abrindo o inventário): adicione o componente de input do STP que reagiu à lista `Componentes Desligados Ao Dirigir`.
5. **Morte dentro do carro**: chame `MotoristaSTP.SairDoVeiculoForcado()` no evento de morte do STP, para o respawn não acontecer com o jogador "preso" no carro.
6. Ao sair, a câmera do STP pode voltar olhando para onde você olhava antes de entrar, porque o look handler guarda o ângulo dele.

## Desempenho no celular

- **Modo economia** (ligado por padrão no `VeiculoSCC`): 3 s depois de parar sem motorista, o carro vira kinematic e os scripts `SCC_` e as WheelColliders desligam. Com 20 carros no mapa, só o que você dirige custa física. Se algo estranho acontecer ao entrar num carro que estava parado, desmarque essa opção e me conte.
- O som do carro é mutado enquanto ninguém dirige.
- Mantenha poucas partículas no `SCC_Particles` (fumaça de pneu) e use LOD nos modelos dos carros.
