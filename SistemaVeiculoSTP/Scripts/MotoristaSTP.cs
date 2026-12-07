using System.Collections.Generic;
using PolymindGames;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

/// <summary>
/// Vai no objeto RAIZ do prefab STP_Player (o que tem "FPS Player" e "Character Controller").
///
/// ENTRAR: o jogador olha para a porta do carro e usa o Interagir do próprio STP
///         (quem chama é o VeiculoInteragivel, na porta).
/// DIRIGINDO: desliga o movimento, os inputs, a câmera e os colliders do personagem, esconde
///         braços e arma e liga a câmera do carro. Troca de mapa no input do STP: o mapa do
///         personagem a pé (Gameplay) desliga e o mapa "Carro" liga, como o STP faz com o
///         Inventory. O carro é guiado só pelas ações do mapa Carro: o joystick de andar do STP
///         não mexe no carro.
/// SAIR: a ação "Sair" do mapa Carro ou o botão Sair do CanvasDoCarro. Os mapas voltam como estavam.
///
/// A vida, a fome, a sede etc. do STP continuam rodando enquanto dirige.
/// </summary>
[DisallowMultipleComponent]
public class MotoristaSTP : MonoBehaviour
{
    [Header("Controles do carro (ações do mapa \"Carro\" do input do STP)")]
    [Tooltip("Ação \"Carro/Direcao\" (Value / Axis): -1 = esquerda, +1 = direita.")]
    [SerializeField] private InputActionReference direcao;
    [Tooltip("Ação \"Carro/Acelerar\" (Value / Axis): de 0 a 1.")]
    [SerializeField] private InputActionReference acelerar;
    [Tooltip("Ação \"Carro/Frear\" (Value / Axis): de 0 a 1. Segurando com o carro parado, dá ré.")]
    [SerializeField] private InputActionReference frear;
    [Tooltip("Ação \"Carro/FreioDeMao\" (Button).")]
    [SerializeField] private InputActionReference freioDeMao;
    [Tooltip("Ação \"Carro/Sair\" (Button).")]
    [SerializeField] private InputActionReference sair;
    [Tooltip("Ação \"Carro/Desvirar\" (Button). Opcional: desvira o carro capotado.")]
    [SerializeField] private InputActionReference desvirar;

    [Tooltip("Mapas do input do STP que ficam DESLIGADOS enquanto o jogador dirige e voltam ao sair. " +
             "\"Gameplay\" é o do personagem a pé (andar, pular, interagir). " +
             "Não coloque o \"UI\": os botões da tela dependem dele.")]
    [SerializeField] private string[] mapasDesligadosAoDirigir = { "Gameplay" };
    [Tooltip("Tempo (s) depois de entrar ou sair em que entrar e sair ficam bloqueados, para o mesmo toque não fazer as duas coisas.")]
    [SerializeField, Min(0f)] private float atrasoEntreEntrarESair = 0.5f;

    [Header("O que é desligado no personagem enquanto dirige")]
    [Tooltip("Na primeira vez que o jogador entra num carro, procura no Player o motor de movimento, a câmera e o AudioListener, " +
             "e na cena os scripts de input do STP. A lista do que foi achado sai no Console.")]
    [SerializeField] private bool procurarAutomaticamente = true;

    [Tooltip("Nomes exatos de classe procurados no Player e nos filhos.")]
    [SerializeField] private string[] nomesExatos = { "CharacterControllerMotor", "Camera", "AudioListener" };

    [Tooltip("Também procura todo script do STP (namespace PolymindGames) cujo nome termina em \"Input\".")]
    [SerializeField] private bool incluirInputsDoSTP = true;

    [Tooltip("Scripts achados pela busca automática e ações dos mapas desligados que tiverem algum destes " +
             "trechos no nome continuam ligados enquanto dirige.")]
    [SerializeField] private string[] manterLigadosSeONomeTiver = { "Pause" };

    [Tooltip("Componentes a mais para desligar (opcional). Somados aos achados pela busca automática. " +
             "O InteractionHandler não precisa estar aqui: ele é tratado à parte.")]
    [SerializeField] private List<Behaviour> componentesDesligadosAoDirigir = new List<Behaviour>();

    [Tooltip("Esconde os Renderers do Player (braços, arma na mão) enquanto dirige, para não aparecerem dentro do carro.")]
    [SerializeField] private bool esconderModeloDoJogador = true;

    [Header("SCC (se ficarem vazios, são achados na cena)")]
    [SerializeField] private SCC_Camera cameraDoCarro;
    [SerializeField] private SCC_Dashboard painelDoCarro;

    [Header("Saída")]
    [SerializeField, Min(0f)] private float velocidadeMaximaParaSairKmh = 15f;
    [Tooltip("O que conta como obstáculo/chão ao procurar onde sair. Inclua o chão, os carros e as construções.")]
    [SerializeField] private LayerMask obstaculosNaSaida = Physics.DefaultRaycastLayers;

    [Header("Teste")]
    [Tooltip("Enquanto dirige, destrava e mostra o cursor do mouse, para dar para clicar nos botões do Canvas do carro " +
             "no editor. Ao sair, o cursor volta como estava. No celular não muda nada.")]
    [SerializeField] private bool liberarCursorAoDirigir = true;
#pragma warning disable 0414 // lidos só no diagnóstico, que não existe no build final
    [Tooltip("Enquanto dirige, mostra no canto da tela o que cada ação do mapa Carro está recebendo. " +
             "Só aparece no editor e em Development Build.")]
    [SerializeField] private bool mostrarDiagnostico = true;
#pragma warning restore 0414

    [Header("Eventos")]
    public UnityEvent aoEntrarNoVeiculo;
    public UnityEvent aoSairDoVeiculo;
    [Tooltip("Recebe o motivo (ex.: \"Diminua a velocidade para sair.\").")]
    public UnityEvent<string> aoRecusarSaida;

    // Eventos estáticos: o CanvasDoCarro usa estes, porque o STP cria o Player em tempo de
    // execução e o canvas não consegue referenciá-lo no Inspector.
    public static event System.Action<MotoristaSTP> AoEntrarEmVeiculo;
    public static event System.Action<MotoristaSTP> AoSairDeVeiculo;
    public static event System.Action<MotoristaSTP, string> AoRecusarSaidaDeVeiculo;

    public VeiculoSCC VeiculoAtual { get; private set; }
    public bool EstaDirigindo => VeiculoAtual != null;
    public bool PodeEntrar => !EstaDirigindo && PassouOAtraso;

    private bool PassouOAtraso => Time.unscaledTime - horaDaUltimaTroca >= atrasoEntreEntrarESair;

    private enum Eixo { Lados, Frente, Tras }

    private CharacterController controlador;
    private InteractionHandler manipuladorDeInteracao;
    private bool interacaoEstavaLigada;
    private bool listaMontada;
    private float horaDaUltimaTroca = float.NegativeInfinity;

    private readonly SCC_Inputs comandos = new SCC_Inputs();
    private readonly List<InputAction> acoesLigadasPorMim = new List<InputAction>();
    private readonly List<InputAction> acoesDoPersonagemDesligadas = new List<InputAction>();
    private bool avisouAcaoDesligada;
#pragma warning disable 0414 // lidos só no diagnóstico, que não existe no build final
    private InputActionAsset inputAtual;
    private string ultimaRecusa;
#pragma warning restore 0414
    private bool cursorGuardado;
    private CursorLockMode cursorTravaAntes;
    private bool cursorVisivelAntes;
    private readonly List<Behaviour> componentesParaDesligar = new List<Behaviour>();
    private readonly List<Behaviour> componentesQueEstavamLigados = new List<Behaviour>();
    private readonly List<Collider> collidersDesligados = new List<Collider>();
    private readonly List<Renderer> renderersEscondidos = new List<Renderer>();
    private readonly List<Collider> bufferColliders = new List<Collider>();
    private readonly List<Renderer> bufferRenderers = new List<Renderer>();

    private void Awake()
    {
        controlador = GetComponentInChildren<CharacterController>(true);
        manipuladorDeInteracao = GetComponentInChildren<InteractionHandler>(true);

        if (cameraDoCarro == null) cameraDoCarro = AcharNaCena<SCC_Camera>();
        if (painelDoCarro == null) painelDoCarro = AcharNaCena<SCC_Dashboard>();

        // O AudioListener do Player é desligado ao dirigir: a câmera do carro precisa de um.
        if (cameraDoCarro != null && cameraDoCarro.GetComponent<AudioListener>() == null)
            cameraDoCarro.gameObject.AddComponent<AudioListener>();

        DefinirObjetosDoSCC(false); // a pé
    }

    private void OnEnable()
    {
        if (!EstaDirigindo) return;
        LiberarCursor();
        LigarControlesDoCarro();
    }

    private void OnDisable()
    {
        // O input do STP é um asset do projeto: o estado dos mapas continua depois que este
        // Player some. Se ele for desligado ou destruído dirigindo (troca de cena, Stop), o
        // mapa Gameplay volta a ficar ligado para o próximo Player.
        DesligarControlesDoCarro();
        DevolverCursor();
    }

    private void Update()
    {
        if (EstaDirigindo) LerControlesDoCarro();
    }

    private void LateUpdate()
    {
        if (!EstaDirigindo) return;
        SeguirAssento();
        if (liberarCursorAoDirigir) ManterCursorLivre(); // no LateUpdate para valer depois dos scripts do STP
    }

    // ---------------------------------------------------------------- entrar

    /// <summary>Chamado pelo VeiculoInteragivel quando o jogador interage com a porta.</summary>
    public bool EntrarNoVeiculo(VeiculoSCC veiculo)
    {
        if (veiculo == null || !PodeEntrar || veiculo.EstaSendoDirigido) return false;

        // Na primeira vez (a UI do STP já existe), monta a lista do que desligar.
        if (!listaMontada) MontarLista(true);

        VeiculoAtual = veiculo;
        horaDaUltimaTroca = Time.unscaledTime;
        avisouAcaoDesligada = false;
        ultimaRecusa = null;

        LiberarCursor();            // guarda o cursor como estava a pé, antes de mexer no STP
        DesligarModoAPe();          // primeiro desliga os scripts do personagem...
        LigarControlesDoCarro();    // ...depois troca o mapa Gameplay pelo mapa Carro

        AdaptadorSCC.DefinirAlvoDaCamera(cameraDoCarro, veiculo.transform);
        AdaptadorSCC.DefinirCarroDoPainel(painelDoCarro, veiculo.Drivetrain);
        DefinirObjetosDoSCC(true);

        veiculo.AssumirControle(this);
        SeguirAssento();
        aoEntrarNoVeiculo?.Invoke();
        AoEntrarEmVeiculo?.Invoke(this);
        return true;
    }

    // ---------------------------------------------------------------- dirigir

    private void LerControlesDoCarro()
    {
        VeiculoSCC veiculo = VeiculoAtual;
        ManterAcoesDoCarroLigadas();

        // Freio segurado com o carro quase parado (até 5 km/h) vira ré: isso já é do SCC_Drivetrain.
        comandos.steerInput = Mathf.Clamp(LerEixo(direcao, Eixo.Lados), -1f, 1f);
        comandos.throttleInput = Mathf.Clamp01(LerEixo(acelerar, Eixo.Frente));
        comandos.brakeInput = Mathf.Clamp01(LerEixo(frear, Eixo.Tras));
        comandos.handbrakeInput = EstaApertado(freioDeMao) ? 1f : 0f;
        veiculo.ReceberComandos(comandos);

        if (FoiApertado(desvirar)) veiculo.Desvirar();
        if (FoiApertado(sair)) SairDoVeiculo();
    }

    // ---------------------------------------------------------------- sair

    /// <summary>Para botões de UI e UnityEvents (precisa ser void).</summary>
    public void SairDoVeiculo() => TentarSairDoVeiculo(false);

    /// <summary>Sai mesmo em alta velocidade ou sem espaço (vai para cima do carro). Use na morte do jogador, por exemplo.</summary>
    public void SairDoVeiculoForcado() => TentarSairDoVeiculo(true);

    public bool TentarSairDoVeiculo(bool forcar)
    {
        if (!EstaDirigindo) return false;
        if (!forcar && !PassouOAtraso) return false;
        VeiculoSCC veiculo = VeiculoAtual;

        if (!forcar && veiculo.VelocidadeKmh > velocidadeMaximaParaSairKmh)
        {
            RecusarSaida("Diminua a velocidade para sair.");
            return false;
        }

        float raio = controlador != null ? controlador.radius : 0.35f;
        float altura = controlador != null ? controlador.height : 1.8f;

        if (!veiculo.TentarEncontrarPontoDeSaida(raio, altura, obstaculosNaSaida, out Vector3 pe, out Quaternion rotacao))
        {
            if (!forcar)
            {
                RecusarSaida("Não há espaço para sair aqui.");
                return false;
            }
            pe = veiculo.transform.position + Vector3.up * 2.5f; // em cima do carro
        }

        VeiculoAtual = null;
        horaDaUltimaTroca = Time.unscaledTime;
        veiculo.Estacionar();

        // Põe a base da cápsula do CharacterController um pouco acima do chão,
        // funcione o pivô do Player nos pés ou no meio do corpo.
        float baseDoCorpo = controlador != null
            ? controlador.center.y - altura * 0.5f - controlador.skinWidth
            : 0f;
        transform.SetPositionAndRotation(pe + Vector3.up * (0.05f - baseDoCorpo), rotacao);
        Physics.SyncTransforms();

        DefinirObjetosDoSCC(false);
        DesligarControlesDoCarro(); // primeiro desliga o mapa Carro e devolve o Gameplay...
        LigarModoAPe();             // ...depois religa os scripts do personagem (e o CharacterController, já na posição nova)
        DevolverCursor();

        aoSairDoVeiculo?.Invoke();
        AoSairDeVeiculo?.Invoke(this);
        return true;
    }

    // ---------------------------------------------------------------- troca de mapa no input do STP

    /// <summary>
    /// Ao entrar: desliga os mapas do personagem a pé (Gameplay) e liga o mapa do carro inteiro.
    /// Guarda só o que ele mesmo mudou, para devolver tudo igual ao sair.
    /// </summary>
    private void LigarControlesDoCarro()
    {
        DesligarControlesDoCarro(); // nunca troca duas vezes por cima

        InputActionReference[] campos = CamposDoCarro();
        InputActionAsset input = InputDosCampos(campos);
        if (input == null)
        {
            Debug.LogWarning("[MotoristaSTP] Os campos de 'Controles do carro' estão vazios. " +
                             "Arraste neles as ações do mapa Carro do input do STP.", this);
            return;
        }

        // 1) Desliga o mapa do personagem a pé.
        foreach (string nome in mapasDesligadosAoDirigir)
        {
            if (string.IsNullOrEmpty(nome)) continue;
            InputActionMap mapa = input.FindActionMap(nome);
            if (mapa == null)
            {
                Debug.LogWarning($"[MotoristaSTP] Não achei o mapa \"{nome}\" em {input.name}. " +
                                 "Confira os nomes em 'Mapas Desligados Ao Dirigir'.", this);
                continue;
            }
            if (CarroUsaOMapa(campos, mapa)) continue; // o aviso sai no passo 2

            foreach (InputAction acao in mapa.actions)
            {
                if (!acao.enabled || Manter(acao.name)) continue;
                acao.Disable();
                acoesDoPersonagemDesligadas.Add(acao);
            }
        }

        // 2) Liga o mapa do carro inteiro: uma ação nova que você criar nele (buzina, farol...)
        //    também fica ligada só enquanto o jogador dirige.
        foreach (InputActionReference campo in campos)
        {
            InputAction acao = Acao(campo);
            if (acao == null) continue;

            InputActionMap mapa = acao.actionMap;
            if (mapa != null && EhMapaDoPersonagem(mapa))
            {
                Debug.LogWarning($"[MotoristaSTP] \"{campo.name}\" é do mapa {mapa.name}, o do personagem a pé. " +
                                 "Use as ações do mapa Carro.", this);
                LigarSePrecisar(acao);
                continue;
            }

            if (mapa == null) LigarSePrecisar(acao);
            else foreach (InputAction doMapa in mapa.actions) LigarSePrecisar(doMapa);
        }

        inputAtual = input;
        int ligadas = 0, total = 0;
        foreach (InputActionReference campo in campos)
        {
            InputAction acao = Acao(campo);
            if (acao == null) continue;
            total++;
            if (acao.enabled) ligadas++;
        }
        Debug.Log($"[MotoristaSTP] Dirigindo. Ações do carro ligadas: {ligadas} de {total}. " +
                  $"Ações do personagem desligadas: {acoesDoPersonagemDesligadas.Count}.", this);
    }

    /// <summary>
    /// Se outro script (por exemplo, o gerenciador de input do STP) desligar uma ação do carro
    /// enquanto o jogador dirige, ela é ligada de novo, com um aviso no Console.
    /// </summary>
    private void ManterAcoesDoCarroLigadas()
    {
        ManterLigada(direcao);
        ManterLigada(acelerar);
        ManterLigada(frear);
        ManterLigada(freioDeMao);
        ManterLigada(sair);
        ManterLigada(desvirar);
    }

    private void ManterLigada(InputActionReference campo)
    {
        InputAction acao = Acao(campo);
        if (acao == null || acao.enabled) return;

        acao.Enable();
        if (!acoesLigadasPorMim.Contains(acao)) acoesLigadasPorMim.Add(acao);
        if (avisouAcaoDesligada) return;
        avisouAcaoDesligada = true;
        Debug.LogWarning($"[MotoristaSTP] Outro script desligou a ação \"{campo.name}\" enquanto você dirigia. " +
                         "Ela foi ligada de novo.", this);
    }

    private void LigarSePrecisar(InputAction acao)
    {
        if (acao == null || acao.enabled) return;
        acao.Enable();
        acoesLigadasPorMim.Add(acao);
    }

    /// <summary>Ao sair: desliga o mapa Carro e religa o que estava ligado no Gameplay.</summary>
    private void DesligarControlesDoCarro()
    {
        foreach (InputAction acao in acoesLigadasPorMim) if (acao != null) acao.Disable();
        acoesLigadasPorMim.Clear();

        foreach (InputAction acao in acoesDoPersonagemDesligadas) if (acao != null) acao.Enable();
        acoesDoPersonagemDesligadas.Clear();
    }

    private InputActionReference[] CamposDoCarro() =>
        new[] { direcao, acelerar, frear, freioDeMao, sair, desvirar };

    private static InputActionAsset InputDosCampos(InputActionReference[] campos)
    {
        foreach (InputActionReference campo in campos)
        {
            InputAction acao = Acao(campo);
            if (acao != null && acao.actionMap != null && acao.actionMap.asset != null)
                return acao.actionMap.asset;
        }
        return null;
    }

    private static bool CarroUsaOMapa(InputActionReference[] campos, InputActionMap mapa)
    {
        foreach (InputActionReference campo in campos)
        {
            InputAction acao = Acao(campo);
            if (acao != null && acao.actionMap == mapa) return true;
        }
        return false;
    }

    private bool EhMapaDoPersonagem(InputActionMap mapa)
    {
        foreach (string nome in mapasDesligadosAoDirigir)
            if (string.Equals(nome, mapa.name, System.StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }

    private static InputAction Acao(InputActionReference referencia) => referencia != null ? referencia.action : null;

    private static float LerEixo(InputActionReference referencia, Eixo eixo)
    {
        InputAction acao = Acao(referencia);
        if (acao == null || !acao.enabled) return 0f;

        if (EhVetor2(acao))
        {
            Vector2 valor = acao.ReadValue<Vector2>();
            switch (eixo)
            {
                case Eixo.Lados: return valor.x;
                case Eixo.Frente: return Mathf.Max(0f, valor.y);
                default: return Mathf.Max(0f, -valor.y);
            }
        }
        return acao.ReadValue<float>();
    }

    private static bool EhVetor2(InputAction acao)
    {
        switch (acao.expectedControlType)
        {
            case "Vector2":
            case "Stick":
            case "Dpad":
            case "Delta":
                return true;
            default:
                return false;
        }
    }

    private static bool EstaApertado(InputActionReference referencia)
    {
        InputAction acao = Acao(referencia);
        return acao != null && acao.enabled && acao.IsPressed();
    }

    private static bool FoiApertado(InputActionReference referencia)
    {
        InputAction acao = Acao(referencia);
        return acao != null && acao.enabled && acao.WasPressedThisFrame();
    }

    // ---------------------------------------------------------------- liga/desliga o personagem

    private void DesligarModoAPe()
    {
        if (manipuladorDeInteracao != null)
        {
            // Encerra a interação em andamento (o toque em "Dirigir"). Sem isso, o
            // InteractionHandler continuaria achando que ela não terminou e, depois de sair
            // do carro, recusaria qualquer outra interação.
            manipuladorDeInteracao.StopInteraction();
            interacaoEstavaLigada = manipuladorDeInteracao.InteractionEnabled;
            manipuladorDeInteracao.InteractionEnabled = false; // avisa a UI do STP
        }

        componentesQueEstavamLigados.Clear();
        foreach (Behaviour componente in componentesParaDesligar)
        {
            if (componente == null || !componente.enabled) continue;
            componentesQueEstavamLigados.Add(componente);
            componente.enabled = false;
        }

        // Inclui o CharacterController. Sem isso, o jogador "sentado" empurraria o carro.
        collidersDesligados.Clear();
        GetComponentsInChildren(false, bufferColliders);
        foreach (Collider colisor in bufferColliders)
        {
            if (!colisor.enabled) continue;
            collidersDesligados.Add(colisor);
            colisor.enabled = false;
        }

        renderersEscondidos.Clear();
        if (esconderModeloDoJogador)
        {
            GetComponentsInChildren(false, bufferRenderers);
            foreach (Renderer modelo in bufferRenderers)
            {
                if (!modelo.enabled) continue;
                renderersEscondidos.Add(modelo);
                modelo.enabled = false;
            }
        }
    }

    private void LigarModoAPe()
    {
        foreach (Renderer modelo in renderersEscondidos) if (modelo != null) modelo.enabled = true;
        renderersEscondidos.Clear();

        foreach (Collider colisor in collidersDesligados) if (colisor != null) colisor.enabled = true;
        collidersDesligados.Clear();

        foreach (Behaviour componente in componentesQueEstavamLigados) if (componente != null) componente.enabled = true;
        componentesQueEstavamLigados.Clear();

        if (manipuladorDeInteracao != null && interacaoEstavaLigada)
            manipuladorDeInteracao.InteractionEnabled = true;
    }

    // ---------------------------------------------------------------- lista automática

    /// <summary>
    /// Mostra no Console o que vai ser desligado. Funciona melhor no Play, com o Player e a
    /// UI do STP já criados (fora do Play, os inputs da UI não aparecem).
    /// </summary>
    [ContextMenu("Mostrar no Console o que será desligado")]
    private void MostrarLista() => MontarLista(false);

    private void MontarLista(bool guardar)
    {
        var lista = new List<Behaviour>();
        foreach (Behaviour componente in componentesDesligadosAoDirigir)
            if (componente != null && componente != this && !lista.Contains(componente)) lista.Add(componente);

        if (procurarAutomaticamente)
        {
            foreach (Behaviour componente in GetComponentsInChildren<Behaviour>(true))
                if (DeveDesligar(componente) && !lista.Contains(componente)) lista.Add(componente);

            // Os inputs do STP podem estar na UI do Player, que é outro objeto criado pelo STP.
            if (incluirInputsDoSTP && Application.isPlaying)
            {
                foreach (MonoBehaviour componente in AcharTodosNaCena<MonoBehaviour>())
                    if (EhInputDoSTP(componente) && !Manter(componente) && !lista.Contains(componente)) lista.Add(componente);
            }
        }

        var nomes = new List<string>();
        foreach (Behaviour componente in lista)
            nomes.Add($"{componente.GetType().Name} ({componente.gameObject.name})");
        Debug.Log($"[MotoristaSTP] {nomes.Count} componente(s) desligados ao dirigir: {string.Join(", ", nomes)}", this);

        bool temMotor = false;
        foreach (Behaviour componente in lista)
            if (componente.GetType().Name.Contains("Motor")) temMotor = true;
        if (!temMotor && controlador != null)
        {
            // Se o motor continuar ligado com o CharacterController desligado, ele acumula
            // gravidade e o jogador pode cair "com tudo" ao sair do carro.
            Debug.LogWarning("[MotoristaSTP] O 'Character Controller Motor' não foi achado. " +
                             "Arraste-o para a lista 'Componentes Desligados Ao Dirigir'.", this);
        }

        if (!guardar) return;
        componentesParaDesligar.Clear();
        componentesParaDesligar.AddRange(lista);
        listaMontada = true;
    }

    private bool DeveDesligar(Behaviour componente)
    {
        if (componente == null || componente == this || Manter(componente)) return false;
        return System.Array.IndexOf(nomesExatos, componente.GetType().Name) >= 0
               || EhInputDoSTP(componente);
    }

    private bool EhInputDoSTP(Behaviour componente)
    {
        if (!incluirInputsDoSTP || componente == null) return false;
        System.Type tipo = componente.GetType();
        return tipo.Namespace != null
               && tipo.Namespace.StartsWith("PolymindGames", System.StringComparison.Ordinal)
               && tipo.Name.EndsWith("Input", System.StringComparison.Ordinal);
    }

    private bool Manter(Behaviour componente) => Manter(componente.GetType().Name);

    private bool Manter(string nome)
    {
        foreach (string trecho in manterLigadosSeONomeTiver)
            if (!string.IsNullOrEmpty(trecho) && nome.Contains(trecho)) return true;
        return false;
    }

    // ---------------------------------------------------------------- utilidades

    private void RecusarSaida(string motivo)
    {
        ultimaRecusa = motivo;
        Debug.Log($"[MotoristaSTP] Não saiu do carro: {motivo}", this);
        aoRecusarSaida?.Invoke(motivo);
        AoRecusarSaidaDeVeiculo?.Invoke(this, motivo);
    }

    private void SeguirAssento()
    {
        Transform assento = VeiculoAtual.AssentoMotorista;
        transform.SetPositionAndRotation(assento.position, Quaternion.Euler(0f, assento.eulerAngles.y, 0f));
    }

    private void DefinirObjetosDoSCC(bool ativo)
    {
        // Câmera e painel do SCC ficam desligados a pé (sem carro-alvo eles não têm o que mostrar).
        if (cameraDoCarro != null) cameraDoCarro.gameObject.SetActive(ativo);
        if (painelDoCarro != null) painelDoCarro.gameObject.SetActive(ativo);
    }

    // ---------------------------------------------------------------- cursor (teste no editor)

    private void LiberarCursor()
    {
        if (!liberarCursorAoDirigir || cursorGuardado) return;
        cursorTravaAntes = Cursor.lockState;
        cursorVisivelAntes = Cursor.visible;
        cursorGuardado = true;
        ManterCursorLivre();
    }

    private static void ManterCursorLivre()
    {
        if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
        if (!Cursor.visible) Cursor.visible = true;
    }

    private void DevolverCursor()
    {
        if (!cursorGuardado) return;
        cursorGuardado = false;
        Cursor.lockState = cursorTravaAntes;
        Cursor.visible = cursorVisivelAntes;
    }

    // ---------------------------------------------------------------- diagnóstico na tela

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private GUIStyle estiloDoDiagnostico;

    private void OnGUI()
    {
        if (!mostrarDiagnostico || !EstaDirigindo) return;

        if (estiloDoDiagnostico == null)
        {
            estiloDoDiagnostico = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = Mathf.Max(12, Screen.height / 40),
                wordWrap = true
            };
        }

        var texto = new System.Text.StringBuilder();
        texto.AppendLine("Diagnóstico do carro (MotoristaSTP)");
        texto.AppendLine($"{VeiculoAtual.name}: {VeiculoAtual.VelocidadeKmh:0} km/h   timeScale: {Time.timeScale:0.##}");
        LinhaDaAcao(texto, "Direcao", direcao, comandos.steerInput.ToString("0.00"));
        LinhaDaAcao(texto, "Acelerar", acelerar, comandos.throttleInput.ToString("0.00"));
        LinhaDaAcao(texto, "Frear", frear, comandos.brakeInput.ToString("0.00"));
        LinhaDaAcao(texto, "FreioDeMao", freioDeMao, EstaApertado(freioDeMao) ? "apertado" : "solto");
        LinhaDaAcao(texto, "Sair", sair, EstaApertado(sair) ? "apertado" : "solto");
        LinhaDaAcao(texto, "Desvirar", desvirar, EstaApertado(desvirar) ? "apertado" : "solto");

        foreach (string nome in mapasDesligadosAoDirigir)
        {
            if (string.IsNullOrEmpty(nome) || inputAtual == null) continue;
            InputActionMap mapa = inputAtual.FindActionMap(nome);
            if (mapa == null) continue;
            int ligadas = 0, total = 0;
            foreach (InputAction acao in mapa.actions)
            {
                total++;
                if (acao.enabled) ligadas++;
            }
            texto.AppendLine($"Mapa {mapa.name} (personagem a pé): {ligadas} de {total} ações ligadas");
        }
        texto.AppendLine($"Cursor: {Cursor.lockState}");
        if (!string.IsNullOrEmpty(ultimaRecusa)) texto.AppendLine($"Saída recusada: {ultimaRecusa}");

        GUILayout.BeginArea(new Rect(10f, 10f, Screen.width * 0.5f, Screen.height - 20f));
        GUILayout.Label(texto.ToString(), estiloDoDiagnostico);
        GUILayout.EndArea();
    }

    private static void LinhaDaAcao(System.Text.StringBuilder texto, string rotulo, InputActionReference campo, string valor)
    {
        InputAction acao = Acao(campo);
        if (acao == null)
        {
            texto.AppendLine($"{rotulo}: campo vazio");
            return;
        }
        texto.AppendLine($"{rotulo}: {(acao.enabled ? "ligada" : "DESLIGADA")} | {valor} | {acao.controls.Count} controle(s)");
    }
#endif

    // O Unity 6.6 marcou FindFirstObjectByType e os FindObjectsByType com FindObjectsSortMode
    // como obsoletos. Aqui fica a versão certa para cada Unity.
    private static T AcharNaCena<T>() where T : Object
    {
#if UNITY_2022_2_OR_NEWER
        return FindAnyObjectByType<T>(FindObjectsInactive.Include);
#else
        return FindObjectOfType<T>(true);
#endif
    }

    private static T[] AcharTodosNaCena<T>() where T : Object
    {
#if UNITY_6000_6_OR_NEWER
        return FindObjectsByType<T>(FindObjectsInactive.Include);
#elif UNITY_2022_2_OR_NEWER
        return FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        return FindObjectsOfType<T>(true);
#endif
    }
}
