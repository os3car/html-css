# Sistema de veículo: STP + Simple Car Controller (mobile)

O jogador olha para a porta do carro e usa o **Interagir do próprio STP** para entrar. Dentro do carro, a UI do STP some e aparece o **Canvas do carro**. O carro é guiado pelas **ações do input do STP**, sem nenhum input novo. Ao sair, a UI do STP volta. A vida, a fome e a sede do STP continuam rodando enquanto ele dirige.

## Os arquivos

| Script | Onde vai | O que faz |
|---|---|---|
| `MotoristaSTP` | Raiz do **prefab** `STP_Player` | Entra e sai do carro, desliga o personagem do STP enquanto dirige e guia o carro com as ações do input do STP |
| `CanvasDoCarro` | Raiz do **Canvas novo do carro** | A pé fica oculto. Ao entrar, oculta o canvas do player e se mostra; ao sair, faz o contrário |
| `VeiculoSCC` | Raiz de cada carro (com `SCC_Drivetrain` e `Rigidbody`) | Quem dirige, freio de mão ao estacionar, desvirar, modo economia |
| `VeiculoInteragivel` | Filho `Porta` do carro, junto do `Interactable` do STP | Quando o jogador interage com a porta, põe ele no carro |
| `AdaptadorSCC` | Não vai em objeto | Único arquivo que mexe no código do SCC |

Coloque os 5 arquivos **juntos na mesma pasta** dentro de `Assets/`, fora das pastas do STP e do SCC e fora de qualquer pasta `Editor`.

> **Se você tinha a versão anterior**, apague estes arquivos do projeto: `InputDoVeiculo.cs`, `HUDDoVeiculo.cs`, `ControlesDoVeiculo.cs` e `ControlesDoVeiculo.inputactions`. Eles não existem mais. Se algum componente ficar como *Missing Script* num prefab, remova o componente.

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

## 2. O Player (prefab `STP_Player`)

O STP cria o Player quando o jogo começa (`STP_Player(Clone)`). Mexa no **prefab**, pela janela Project, e não no clone: o que muda no clone durante o Play some quando você aperta Stop.

1. Abra o prefab `STP_Player` e adicione **MotoristaSTP** no objeto raiz, o mesmo que tem `FPS Player` e `Character Controller`.
2. Preencha **Controles do carro** com ações do input do STP. Clique no círculo ao lado do campo e escolha a ação na lista, ou abra o arquivo de input do STP na janela Project e arraste a ação. Dois jeitos:

   **Jeito 1: sem mexer no input do STP (um analógico faz tudo)**

   | Campo | Ação do STP | No carro |
   |---|---|---|
   | Direcao | a de andar (ex.: `Move`) | analógico para os lados = virar |
   | Acelerar | a mesma de andar | analógico para frente = acelerar |
   | Frear | a mesma de andar | analógico para trás = frear; segurando parado = ré |
   | Freio De Mao | a de pular (ex.: `Jump`) | |
   | Sair | a de interagir (ex.: `Interact`) | o mesmo botão que entrou |
   | Desvirar | (opcional) qualquer botão que não seja usado no carro | |

   **Jeito 2: pedais separados.** No arquivo de input do STP, crie ações novas (por exemplo, `Acelerar` e `Frear` como *Value / Axis*, com `<Gamepad>/rightTrigger` e `<Gamepad>/leftTrigger`) e arraste-as nos campos. Também dá para usar ações do STP que não servem dentro do carro, como a de atirar ou a de mirar.

   O script aceita nos campos tanto ações de eixo e de botão quanto ações Vector2, como a de andar.

3. O resto vem pronto. Na primeira vez que você entra num carro, ele acha e desliga o `CharacterControllerMotor`, a câmera, o `AudioListener` e os scripts de input do STP. O Console mostra a lista: `[MotoristaSTP] N componente(s) desligados ao dirigir: ...`.

## 3. O Canvas do carro

1. Na cena, crie um Canvas novo: `GameObject > UI > Canvas`. Ele precisa ser um objeto próprio, **não** dentro da UI do STP.
   - `Render Mode`: **Screen Space - Overlay**.
   - `Canvas Scaler`: **Scale With Screen Size** (por exemplo, 1920×1080, *Match* 0,5), como no seu HUD a pé.
   - Se quiser, use o seu `SafeAreaMobile` e o `ControleEditavel` nele também.
2. Adicione **CanvasDoCarro** na raiz desse Canvas. **Deixe o Canvas ativo** no editor: ele se oculta sozinho quando o jogo começa.
3. Monte os controles com **OnScreenStick** e **OnScreenButton**. O **Control Path** de cada um precisa ser **o mesmo caminho que a ação do STP tem no arquivo de input**. Abra o arquivo de input do STP, clique na ação e veja o binding dela. É o mesmo caminho que você já usa no seu HUD a pé.
   - Jeito 1: um OnScreenStick com o caminho da ação de andar (ex.: `<Gamepad>/leftStick`) e um OnScreenButton com o caminho da ação de pular.
   - Jeito 2: um OnScreenButton para cada pedal, com o caminho que você deu às ações novas.
4. **Sair:** um **UI Button** comum. No `On Click ()`, arraste o Canvas do carro e escolha `CanvasDoCarro > BotaoSair`. Não precisa de binding.
5. (Opcional) Um texto para o aviso "Diminua a velocidade para sair": ligue o evento `Ao Recusar Saida` do `CanvasDoCarro` nele.

**Qual canvas some.** Por padrão, o `CanvasDoCarro` oculta tudo que estiver dentro do objeto `STP_UI_Player` (a UI que o STP cria ao dar Play). Se o seu HUD a pé estiver num canvas separado, arraste-o em `Outros Canvas Para Ocultar`. Se o nome da UI do STP for outro, troque em `Nomes Da UI Do Player`.

**Como ele oculta.** Ele desliga só os componentes `Canvas`, os raycasters de toque e os OnScreenStick/OnScreenButton. Os objetos continuam ativos, então:
- os scripts da UI do STP continuam rodando;
- o EventSystem, se estiver dentro da UI do STP, continua funcionando para o canvas do carro;
- o analógico de andar é solto, caso o jogador ainda esteja com o dedo nele na hora de entrar.

## 4. Cena

- `Tools > BCG > SCC > Add SCC Camera To Scene`. Se ela não tiver AudioListener, o `MotoristaSTP` coloca um.
- (Opcional) `Tools > BCG > SCC > Add SCC Canvas To Scene` para o velocímetro do SCC. Ele só aparece enquanto você dirige.
- **Só um EventSystem.** Se aparecer o aviso "There are 2 event systems", apague o da cena e deixe o que vem com a UI do STP. Ele precisa usar o **Input System UI Input Module**.
- Dá para usar a cena de teste do STP.

## Testar no editor

Olhe para a porta e use a tecla de interagir do STP para entrar. Dirija com as teclas que as ações escolhidas já têm (no Jeito 1, as mesmas de andar) e saia com a tecla de interagir. Os botões do Canvas do carro também funcionam com o mouse.

## O que conferir

- **O carro não anda:** confira se o Control Path do botão na tela é o mesmo do binding da ação escolhida no `MotoristaSTP`.
- **Algo da UI do STP continua aparecendo no carro:** esse canvas está fora do `STP_UI_Player`. Arraste-o em `Outros Canvas Para Ocultar`.
- **Um botão do carro faz o personagem fazer algo do STP:** arraste o script de input do STP que reagiu para `Componentes Desligados Ao Dirigir`, no `MotoristaSTP`.
- **Morte dentro do carro:** chame `MotoristaSTP.SairDoVeiculoForcado()` no evento de morte do STP, para o respawn não acontecer com o jogador preso no carro.
- **Ao sair**, a câmera do STP pode voltar olhando para onde você olhava antes de entrar.
- **Lado do carro:** conferido com o código do SCC que você mandou (`SCC_InputProcessor`, `SCC_Inputs`, `SCC_InputManager`, `SCC_Drivetrain`, `SCC_Camera`). Só o campo `car` do `SCC_Dashboard` não foi conferido. Se der erro de compilação nele, o erro aparece no `AdaptadorSCC.cs`.

## Desempenho no celular

- **Modo economia** (ligado por padrão no `VeiculoSCC`): 3 s depois de parar sem motorista, o carro vira kinematic e os scripts `SCC_` e as WheelColliders desligam. Só o carro que você dirige custa física.
- O som do carro é mutado enquanto ninguém dirige.
- Use poucas partículas no `SCC_Particles` e LOD nos modelos dos carros.
