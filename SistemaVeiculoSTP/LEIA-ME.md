# Sistema de veículo: STP + Simple Car Controller (mobile)

O jogador olha para a porta do carro e usa o **Interagir do próprio STP** para entrar.

O carro tem o **seu próprio mapa de controles, `Carro`**, criado dentro do input do STP (`FPS_InputActions`), ao lado dos mapas `Gameplay`, `UI` e `Inventory`.

- **Ao entrar:** o mapa `Gameplay` (o do personagem a pé) desliga e o mapa `Carro` liga. A UI do STP some e aparece o **Canvas do carro**, com os botões dele.
- **Ao sair:** tudo volta como estava. O `MotoristaSTP` confere se o input do STP ficou igual a antes de entrar e avisa no Console se outro script mudou alguma coisa.

O joystick de andar do STP nunca mexe no carro, e os botões do carro nunca mexem no personagem. A vida, a fome e a sede do STP continuam rodando enquanto ele dirige.

## Os arquivos

| Script | Onde vai | O que faz |
|---|---|---|
| `MotoristaSTP` | Raiz do **prefab** `STP_Player` | Entra e sai do carro, desliga o personagem do STP, troca o mapa `Gameplay` pelo mapa `Carro` e guia o carro com as ações do `Carro` |
| `CanvasDoCarro` | Raiz do **Canvas novo do carro** | A pé fica oculto. Ao entrar, se mostra e oculta o canvas do player; ao sair, faz o contrário |
| `VeiculoSCC` | Raiz de cada carro (com `SCC_Drivetrain` e `Rigidbody`) | Quem dirige, freio de mão ao estacionar, desvirar, modo economia |
| `VeiculoInteragivel` | Filho `Porta` do carro, junto do `Interactable` do STP | Quando o jogador interage com a porta, põe ele no carro |
| `AdaptadorSCC` | Não vai em objeto | Único arquivo que mexe no código do SCC |

Coloque os 5 arquivos **juntos na mesma pasta** dentro de `Assets/`, fora das pastas do STP e do SCC e fora de qualquer pasta `Editor`.

> **Se você tinha a versão anterior:**
> - Apague do projeto os arquivos `InputDoVeiculo.cs`, `HUDDoVeiculo.cs`, `ControlesDoVeiculo.cs` e `ControlesDoVeiculo.inputactions`. Eles não existem mais.
> - Se algum componente ficar como *Missing Script* num prefab, remova o componente.
> - Se você já tinha posto ações do `Gameplay` (Move, Jump, Interact) nos campos do `MotoristaSTP`, troque-as pelas do mapa `Carro` (seção 3).
> - A opção `Incluir Inputs Do STP` do `MotoristaSTP` virou **Desligar Scripts De Input Do STP** e agora vem desmarcada (seção 3, item 5).

## 1. O carro (faça uma vez e salve como prefab)

1. Monte o carro pelo SCC: `Tools > BCG > SCC > Add Main Controller To Vehicle`, WheelColliders, COM e um collider na carroceria.
2. Adicione **VeiculoSCC**. Ele cria sozinho os filhos `AssentoMotorista`, `SaidaEsquerda` e `SaidaDireita`. Com o carro selecionado, a esfera azul é o assento e as verdes são as saídas: deixe as verdes do lado de fora das portas, no nível do chão.
3. A porta, que é onde o jogador interage para entrar:
   - Crie um filho do carro chamado `Porta`, com um **BoxCollider** marcado como **Is Trigger**, do lado do motorista, **um pouco para fora da lataria** (10 a 20 cm). O STP não aceita o alvo se algo sólido estiver na frente, e uma caixa escondida dentro da carroceria fica "bloqueada" pelo próprio carro.
   - Adicione o **Interactable** do STP nesse objeto. Ele já põe o objeto na layer `Interactable` e adiciona o contorno.
   - `Interact Title`: "Dirigir". `Hold Duration`: 0 (ou 0,3 para não entrar por engano).
   - Adicione **VeiculoInteragivel** no mesmo objeto.
   - Não coloque o `Interactable` na carroceria: ele trocaria a layer da carroceria inteira.
4. Na Collision Matrix, confira se a layer do carro colide com o chão e com a layer do Player.

Todos os carros usam o mesmo mapa `Carro` e o mesmo Canvas do carro: em cada carro novo, basta repetir esta seção.

## 2. O mapa `Carro` no input do STP

1. Na janela Project, dê dois cliques no `FPS_InputActions`, o input do STP. Abre a janela com os mapas `UI`, `Gameplay` e `Inventory`. **Não mexa neles.**
2. Na coluna **Action Maps**, clique no **+** e dê o nome `Carro`.
3. Na coluna **Actions**, crie as 6 ações da tabela. O **+** da coluna cria uma ação nova, e dois cliques no nome renomeiam. Com a ação selecionada, a coluna da direita mostra o **Action Type** e o **Control Type**.
4. Cada ação já vem com um binding vazio (`<No Binding>`) embaixo dela. Clique nele e escolha em **Path** o caminho da coluna "Botões da tela". O botão **T** ao lado do Path deixa digitar ou colar o caminho.
5. O teclado é para testar no PC (opcional). Clique no **+** da ação e escolha **Add Binding**. Na `Direcao`, escolha **Add Positive/Negative Binding** e coloque `A` em *Negative* e `D` em *Positive*.
6. Clique em **Save Asset**, ou deixe o **Auto-Save** marcado.

| Ação | Action Type | Control Type | Botões da tela | Teclado (testar no PC) |
|---|---|---|---|---|
| `Direcao` | Value | Axis | `<Gamepad>/leftStick/x` | A e D (Positive/Negative) |
| `Acelerar` | Value | Axis | `<Gamepad>/rightTrigger` | W |
| `Frear` | Value | Axis | `<Gamepad>/leftTrigger` | S |
| `FreioDeMao` | Button | (não tem) | `<Gamepad>/buttonSouth` | Espaço |
| `Sair` | Button | (não tem) | `<Gamepad>/buttonNorth` | F |
| `Desvirar` | Button | (não tem) | `<Gamepad>/buttonWest` | R |

- **Frear:** segurando com o carro quase parado, o SCC engata a ré.
- **Os caminhos:** os botões na tela do Input System funcionam como um controle (gamepad) virtual. Cada botão do Canvas do carro "aperta" um desses caminhos, e a ação do `Carro` com esse caminho responde.
- **Caminhos iguais aos do `Gameplay`:** não tem problema se o `Gameplay` do STP usa os mesmos caminhos. Enquanto o jogador dirige, o `Gameplay` fica desligado; a pé, o `MotoristaSTP` não lê o mapa `Carro`.

## 3. O Player (prefab `STP_Player`)

O STP cria o Player quando o jogo começa (`STP_Player(Clone)`). Mexa no **prefab**, pela janela Project, e não no clone: o que muda no clone durante o Play some quando você aperta Stop.

1. Abra o prefab `STP_Player` e adicione **MotoristaSTP** no objeto raiz, o mesmo que tem `FPS Player` e `Character Controller`.
2. Em **Controles do carro**, cada campo recebe a ação de mesmo nome do mapa `Carro`. Dois jeitos:
   - clique no **⊙** ao lado do campo e digite `Carro/` na busca (as ações aparecem como `Carro/Direcao`, `Carro/Acelerar`...);
   - ou, na janela Project, clique na setinha do `FPS_InputActions` e arraste a ação para o campo.
3. **Mapas Desligados Ao Dirigir** já vem com `Gameplay`. **Não coloque o `UI`** aí: os botões da tela dependem dele.
4. O resto vem pronto. Na primeira vez que você entra num carro, ele acha e desliga o `CharacterControllerMotor`, a câmera e o `AudioListener` do Player. O Console mostra a lista: `[MotoristaSTP] N componente(s) desligados ao dirigir: ...`.
5. **Desligar Scripts De Input Do STP:** deixe **desmarcado**. Os scripts de input do STP (`FPSMovementInput`, `FPSInteractionInput`...) não precisam ser desligados: com o mapa `Gameplay` desligado, eles não recebem nada. Desligar e religar esses scripts ao sair pode atrapalhar o HUD de andar.
6. **Travar Cursor De Novo Ao Sair:** deixe **desmarcado** (jogo de celular). Marcado, o cursor do mouse volta a ficar travado ao sair do carro, se estava travado antes. Isso é só para jogo de PC: no editor, o cursor travado não deixa o mouse tocar nos botões do HUD.

## 4. O Canvas do carro

1. Na cena, crie um Canvas novo: `GameObject > UI > Canvas`. Ele precisa ser um objeto próprio, **não** dentro da UI do STP.
   - `Render Mode`: **Screen Space - Overlay**.
   - `Canvas Scaler`: **Scale With Screen Size** (por exemplo, 1920×1080, *Match* 0,5), como no seu HUD a pé.
   - Se quiser, use o seu `SafeAreaMobile` e o `ControleEditavel` nele também.
2. Adicione **CanvasDoCarro** na raiz desse Canvas. **Deixe o Canvas ativo** no editor: ele se oculta sozinho quando o jogo começa.
3. Os botões: **cada botão é a sua própria Image**, do tamanho do botão e no lugar dele na tela. A Image é o desenho do botão e a área de toque dele. Para cada um:
   - crie uma Image dentro do Canvas (`GameObject > UI > Image`) e ponha o desenho em `Source Image`;
   - deixe o **Raycast Target** marcado (é ele que recebe o toque);
   - em **Anchor Presets**, prenda o botão no canto mais perto dele, para ele ficar no lugar em qualquer celular;
   - adicione o componente da tabela e preencha o **Control Path**. A regra é uma só: o Control Path do botão é o mesmo caminho da ação no mapa `Carro`.

   **Não cubra o Canvas com uma Image transparente.** Mesmo com alpha 0, uma Image com Raycast Target recebe o toque. Se ela ficar por cima dos botões, eles param de funcionar. Para um objeto do tamanho da tela (por exemplo, para o `SafeAreaMobile`), use um objeto vazio, sem Image.

   | Botão | Componente | Control Path |
   |---|---|---|
   | Volante (analógico) | On-Screen Stick | `<Gamepad>/leftStick` |
   | Acelerador | On-Screen Button | `<Gamepad>/rightTrigger` |
   | Freio / ré | On-Screen Button | `<Gamepad>/leftTrigger` |
   | Freio de mão | On-Screen Button | `<Gamepad>/buttonSouth` |
   | Sair | On-Screen Button | `<Gamepad>/buttonNorth` |
   | Desvirar (opcional) | On-Screen Button | `<Gamepad>/buttonWest` |

   **O volante** são duas Images: a base (o círculo, parada, sem componente) e, dentro dela, a bolinha com o **On-Screen Stick**. A bolinha é o que se mexe ao arrastar; `Movement Range` é até onde ela vai, em pixels. Dá para copiar o analógico do seu HUD a pé para o Canvas do carro e só conferir o Control Path. O carro usa só o lado do analógico (esquerda/direita), porque o binding da `Direcao` é o `x` dele.
4. **Setas ← → em vez do volante (opcional):**
   - No Canvas, use dois On-Screen Button, um com `<Gamepad>/dpad/left` e outro com `<Gamepad>/dpad/right`.
   - No input, na ação `Direcao`, adicione um **Add Positive/Negative Binding** com *Negative* `<Gamepad>/dpad/left` e *Positive* `<Gamepad>/dpad/right`.
5. **Sair** também pode ser um UI Button comum, sem binding. No `On Click ()`, arraste o Canvas do carro e escolha `CanvasDoCarro > BotaoSair`.
6. (Opcional) Um texto para o aviso "Diminua a velocidade para sair": ligue o evento `Ao Recusar Saida` do `CanvasDoCarro` nele.

**Qual canvas some.** Por padrão, o `CanvasDoCarro` oculta tudo que estiver dentro do objeto `STP_UI_Player` (a UI que o STP cria ao dar Play). Se o seu HUD a pé estiver num canvas separado, arraste-o em `Outros Canvas Para Ocultar`. Se o nome da UI do STP for outro, troque em `Nomes Da UI Do Player`.

**Como ele oculta.** Ele desliga só os componentes `Canvas`, os raycasters de toque e os OnScreenStick/OnScreenButton. Os objetos continuam ativos, então:
- os scripts da UI do STP continuam rodando;
- o EventSystem, se estiver dentro da UI do STP, continua funcionando para o canvas do carro;
- o analógico de andar é solto, caso o jogador ainda esteja com o dedo nele na hora de entrar.

**A ordem da troca.** Ele sempre mostra o canvas novo **antes** de ocultar o antigo. Os botões da tela do HUD a pé e os do carro apertam o mesmo **Gamepad virtual**. O Input System apaga esse Gamepad quando o último botão que usa ele é desligado e cria outro quando um botão liga. Nessa ordem, ele nunca fica sem botões, então o mesmo Gamepad virtual serve o jogo inteiro. Um Gamepad recriado pode deixar o HUD de andar sem resposta, por exemplo se algum script limitou o input do STP ao Gamepad antigo.

## 5. Cena

- `Tools > BCG > SCC > Add SCC Camera To Scene`. Se ela não tiver AudioListener, o `MotoristaSTP` coloca um.
- (Opcional) `Tools > BCG > SCC > Add SCC Canvas To Scene` para o velocímetro do SCC. Ele só aparece enquanto você dirige.
- **Só um EventSystem.** Se aparecer o aviso "There are 2 event systems", apague o da cena e deixe o que vem com a UI do STP. Ele precisa usar o **Input System UI Input Module**.
- Dá para usar a cena de teste do STP.

## Testar no editor

Olhe para a porta e use a tecla de interagir do STP para entrar.

- **Dirigir:** W, A, S e D.
- **Freio de mão:** Espaço.
- **Sair:** F.
- **Desvirar:** R.

Essas teclas só funcionam se você criou os bindings de teclado no mapa `Carro` (passo 5 da seção 2).

Os botões do Canvas do carro também funcionam clicando com o mouse: enquanto você dirige, o `MotoristaSTP` destrava o cursor (opção **Liberar Cursor Ao Dirigir**). Ao sair, o cursor continua livre, para o mouse tocar no HUD a pé. No celular, isso não muda nada.

**Painel de diagnóstico.** Aparece um quadro no canto da tela, em dois momentos:
- **enquanto você dirige:** cada ação do mapa `Carro` (primeira tabela);
- **a pé:** nos primeiros 20 s do jogo e nos 20 s depois de sair do carro, ele mostra o caminho do toque até o personagem andar (segunda tabela). Arraste o analógico de andar nesses 20 s. Nos primeiros 20 s do jogo dá para ver como fica quando o HUD funciona e comparar com o que aparece depois de sair do carro.

Ele só aparece no editor e em Development Build. Para tirar, desmarque **Mostrar Diagnostico** no `MotoristaSTP`.

| O painel do carro mostra | O que quer dizer |
|---|---|
| `ligada` e o valor muda quando você aperta | A ação funciona. Se o carro não anda, o problema é no carro (SCC) |
| `ligada`, mas o valor fica em `0.00` | O toque ou a tecla não chega na ação: confira o Control Path do botão e os bindings |
| `0 controle(s)` | Nenhum binding da ação está ligado a um dispositivo que existe. Faltam os bindings, ou o caminho está errado |
| `DESLIGADA` | Outro script desligou a ação. O `MotoristaSTP` liga de novo e avisa no Console |
| `timeScale: 0` | O jogo está pausado: o carro não anda |
| `Saída recusada: ...` | O motivo de não ter saído (velocidade alta ou sem espaço do lado do carro) |

| O painel a pé mostra | O que quer dizer |
|---|---|
| `Cursor: Locked` | O cursor está travado: no editor, o mouse não toca nos botões do HUD. Aperte **Esc** para soltar |
| `EventSystem: NENHUM` | Nenhum EventSystem ligado: nenhum botão da tela recebe o toque |
| `Toque em (x, y): <nome>` | O objeto da UI que recebe o toque agora. Arrastando o analógico, deve aparecer o nome dele (ou `DynamicOriginClickable`, que é do próprio On-Screen Stick). Se aparecer outro nome, esse objeto está por cima do analógico. Se aparecer `nenhum objeto da UI`, o toque não chega no HUD |
| `Mapas (ações ligadas): ... Gameplay 25/25 ...` | Quantas ações de cada mapa estão ligadas. A pé, o `Gameplay` tem que estar ligado |
| `... só aceita: ...` | Algum script limitou o input do STP a alguns dispositivos. Se o Gamepad dos botões da tela não estiver na lista, só o teclado funciona |
| `Botões da tela a pé: N ligados, DESLIGADOS: ...` | Esses botões da tela ficaram desligados e não respondem |
| `<botão> mexendo: /Gamepad/leftStick = (x, y) > Gameplay/Move` | Este trecho funciona: o botão mexe no Gamepad virtual e a ação do STP recebe |
| `... > NENHUMA ação ligada recebe` | O botão mexe no Gamepad virtual, mas nenhuma ação ligada usa esse caminho |
| `(controle virtual REMOVIDO)` | O botão está preso a um Gamepad virtual que não existe mais |
| `Ação Gameplay/Move = (x, y)` | A ação do STP está recebendo. Se mesmo assim o personagem não anda, o problema está depois do input (motor do STP ou CharacterController) |

## O que conferir

- **O carro não anda:** olhe o painel de diagnóstico (seção "Testar no editor"). Depois:
  - confira se os campos de **Controles do carro** do `MotoristaSTP` têm as ações do mapa `Carro`;
  - confira se o Control Path de cada botão da tela é igual ao caminho da ação no `Carro`;
  - confira se o Console mostra `[CanvasDoCarro] Canvas do carro na tela` ao entrar. Se não mostrar, falta o `CanvasDoCarro` na raiz do Canvas do carro.
- **O HUD de andar trava depois de sair do carro:**
  - No Console, ao sair, devem aparecer `[CanvasDoCarro] UI do player de volta (...)` e, 1 s depois, `[MotoristaSTP] 1 s depois de sair: o input do STP está como antes de entrar`. No lugar desta última, um aviso amarelo diz o que outro script mudou (ações desligadas ou cursor travado).
  - Logo depois de sair, arraste o analógico e olhe o painel a pé. Compare com a tabela do painel a pé: a primeira linha que aparecer igual no seu painel diz em que trecho o toque para.
  - Se o painel mostrar `Cursor: Locked`, aperte **Esc** e teste de novo.
  - Confira se **Desligar Scripts De Input Do STP** e **Travar Cursor De Novo Ao Sair** estão desmarcados no `MotoristaSTP` do prefab.
- **Aviso `Não achei o mapa "Gameplay"`:** o mapa do personagem a pé tem outro nome no seu input. Troque o nome em `Mapas Desligados Ao Dirigir`.
- **Aviso `"Gameplay/..." é do mapa Gameplay`:** um campo do `MotoristaSTP` está com uma ação do personagem. Troque pela ação do `Carro`.
- **Um binding sumiu da lista na janela do input:** no topo da janela, escolha **All Control Schemes**.
- **Algo da UI do STP continua aparecendo no carro:** esse canvas está fora do `STP_UI_Player`. Arraste-o em `Outros Canvas Para Ocultar`.
- **Um botão do carro faz o personagem fazer algo do STP:** a ação do STP que reagiu está num mapa que não é desligado. Coloque o nome desse mapa em `Mapas Desligados Ao Dirigir` (nunca o `UI`), ou arraste o script do STP que reagiu para `Componentes Desligados Ao Dirigir`.
- **Morte dentro do carro:** chame `MotoristaSTP.SairDoVeiculoForcado()` no evento de morte do STP, para o respawn não acontecer com o jogador preso no carro.
- **Ao sair**, a câmera do STP pode voltar olhando para onde você olhava antes de entrar.
- **Lado do carro:** conferido com o código do SCC que você mandou (`SCC_InputProcessor`, `SCC_Inputs`, `SCC_InputManager`, `SCC_Drivetrain`, `SCC_Camera`). Só o campo `car` do `SCC_Dashboard` não foi conferido. Se der erro de compilação nele, o erro aparece no `AdaptadorSCC.cs`.

## Desempenho no celular

- **Modo economia** (ligado por padrão no `VeiculoSCC`): 3 s depois de parar sem motorista, o carro vira kinematic e os scripts `SCC_` e as WheelColliders desligam. Só o carro que você dirige custa física.
- O som do carro é mutado enquanto ninguém dirige.
- Use poucas partículas no `SCC_Particles` e LOD nos modelos dos carros.
