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
/// DIRIGINDO: desliga o motor de movimento, a câmera e os colliders do personagem, esconde
///         braços e arma e liga a câmera do carro. Troca de mapa no input do STP: o mapa do
///         personagem a pé (Gameplay) desliga e o mapa "Carro" liga, como o STP faz com o
///         Inventory. O carro é guiado só pelas ações do mapa Carro: o joystick de andar do STP
///         não mexe no carro.
/// SAIR: a ação "Sair" do mapa Carro ou o botão Sair do CanvasDoCarro. O input do STP volta
///         como estava antes de entrar, e o cursor do mouse fica livre (o HUD do celular precisa dele no editor).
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
    [Tooltip("Na primeira vez que o jogador entra num carro, procura no Player o motor de movimento, a câmera e o AudioListener. " +
             "A lista do que foi achado sai no Console.")]
    [SerializeField] private bool procurarAutomaticamente = true;

    [Tooltip("Nomes exatos de classe procurados no Player e nos filhos.")]
    [SerializeField] private string[] nomesExatos = { "CharacterControllerMotor", "Camera", "AudioListener" };

    [Tooltip("Deixe DESMARCADO. Também desligaria todo script do STP (namespace PolymindGames) cujo nome termina em \"Input\". " +
             "Não precisa: o mapa Gameplay já fica desligado enquanto dirige, então esses scripts não recebem nada. " +
             "E religar esses scripts ao sair pode atrapalhar o HUD de andar.")]
    [SerializeField] private bool desligarScriptsDeInputDoSTP;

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

    [Header("Cursor do mouse")]
    [Tooltip("Enquanto dirige, destrava e mostra o cursor do mouse, para dar para clicar nos botões do Canvas do carro " +
             "no editor. No celular não muda nada.")]
    [SerializeField] private bool liberarCursorAoDirigir = true;
    [Tooltip("Só para jogo de PC: ao sair do carro, trava o cursor de novo se ele estava travado antes de entrar. " +
             "Em jogo de celular, deixe desmarcado: no editor, o cursor travado fica preso no meio da tela e o mouse " +
             "não consegue mais tocar nos botões do HUD.")]
    [SerializeField] private bool travarCursorDeNovoAoSair;

    [Header("Teste")]
#pragma warning disable 0414 // lido só no diagnóstico, que não existe no build final
    [Tooltip("Mostra no canto da tela o que o input está recebendo: enquanto dirige e por 20 s depois de sair. " +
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
    private readonly List<InputAction> acoesDoPersonagemVigiadas = new List<InputAction>();
    private readonly List<InputAction> acoesLigadasAntesDeEntrar = new List<InputAction>();
    private bool avisouAcaoDesligada;
    private bool avisouMapaDoPersonagemReligado;
    private float conferirDepoisDeSairEm = -1f;
#pragma warning disable 0414 // lidos só no diagnóstico, que não existe no build final
    private InputActionAsset inputAtual;
    private string ultimaRecusa;
    private Behaviour motorDoPersonagem;
#pragma warning restore 0414
    private bool cursorGuardado;
    private CursorLockMode cursorTravaAntes;
    private bool cursorVisivelAntes;
    private bool cursorFoiDevolvido;
    private CursorLockMode cursorDepoisDeSair;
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
        if (EstaDirigindo)
        {
            LerControlesDoCarro();
            return;
        }

        if (conferirDepoisDeSairEm >= 0f && Time.unscaledTime >= conferirDepoisDeSairEm)
        {
            conferirDepoisDeSairEm = -1f;
            ConferirDepoisDeSair();
        }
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
        avisouMapaDoPersonagemReligado = false;
        ultimaRecusa = null;
        conferirDepoisDeSairEm = -1f;
        cursorFoiDevolvido = false;

        GuardarEstadoDoInput();     // para conferir, depois de sair, se o input do STP voltou igual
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
        ManterMapasDoPersonagemDesligados();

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
        DevolverInputComoEstava();  // o que estava ligado antes de entrar e ainda está desligado volta a ligar
        DevolverCursor();
        conferirDepoisDeSairEm = Time.unscaledTime + 1f;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        ComecarDiagnosticoAPe();
#endif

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
                if (Manter(acao.name)) continue;
                acoesDoPersonagemVigiadas.Add(acao); // ficam desligadas até sair (ManterMapasDoPersonagemDesligados)
                if (!acao.enabled) continue;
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

    /// <summary>
    /// Se outro script (por exemplo, o STP ao fechar o menu de pausa) religar o mapa do personagem a
    /// pé enquanto o jogador dirige, as ações são desligadas de novo, e voltam a ligar ao sair.
    /// </summary>
    private void ManterMapasDoPersonagemDesligados()
    {
        for (int i = 0; i < acoesDoPersonagemVigiadas.Count; i++)
        {
            InputAction acao = acoesDoPersonagemVigiadas[i];
            if (acao == null || !acao.enabled) continue;

            acao.Disable();
            if (!acoesDoPersonagemDesligadas.Contains(acao)) acoesDoPersonagemDesligadas.Add(acao);
            if (avisouMapaDoPersonagemReligado) continue;
            avisouMapaDoPersonagemReligado = true;
            Debug.LogWarning($"[MotoristaSTP] Outro script religou a ação \"{NomeDaAcao(acao)}\" do personagem a pé " +
                             "enquanto você dirigia. Ela foi desligada de novo e volta a ligar quando você sair.", this);
        }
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
        acoesDoPersonagemVigiadas.Clear();
    }

    // ---------------------------------------------------------------- o input volta como estava

    /// <summary>Ao entrar: anota todas as ações do input do STP que estão ligadas a pé.</summary>
    private void GuardarEstadoDoInput()
    {
        acoesLigadasAntesDeEntrar.Clear();
        InputActionAsset input = InputDosCampos(CamposDoCarro());
        if (input == null) return;

        foreach (InputActionMap mapa in input.actionMaps)
            foreach (InputAction acao in mapa.actions)
                if (acao.enabled) acoesLigadasAntesDeEntrar.Add(acao);
    }

    /// <summary>
    /// Ao sair: tudo que estava ligado a pé antes de entrar e ainda está desligado volta a ligar.
    /// Se isso acontecer, o Console mostra quais ações foram (outro script tinha desligado).
    /// </summary>
    private void DevolverInputComoEstava()
    {
        List<string> religadas = null;
        foreach (InputAction acao in acoesLigadasAntesDeEntrar)
        {
            if (acao == null || acao.enabled) continue;
            acao.Enable();
            if (religadas == null) religadas = new List<string>();
            religadas.Add(NomeDaAcao(acao));
        }

        if (religadas != null)
            Debug.LogWarning($"[MotoristaSTP] Ao sair, {religadas.Count} ação(ões) que estavam ligadas antes de entrar " +
                             $"ainda estavam desligadas e foram religadas: {string.Join(", ", religadas)}.", this);
    }

    /// <summary>
    /// 1 s depois de sair: confere se algum outro script desligou de novo o input do personagem
    /// ou travou o cursor. Só avisa no Console, não muda nada.
    /// </summary>
    private void ConferirDepoisDeSair()
    {
        var desligadas = new List<string>();
        foreach (InputAction acao in acoesLigadasAntesDeEntrar)
            if (acao != null && !acao.enabled) desligadas.Add(NomeDaAcao(acao));

        bool cursorMudou = cursorFoiDevolvido && Cursor.lockState != cursorDepoisDeSair;

        if (desligadas.Count > 0)
            Debug.LogWarning($"[MotoristaSTP] 1 s depois de sair, outro script desligou {desligadas.Count} ação(ões) " +
                             $"que estavam ligadas antes de entrar: {string.Join(", ", desligadas)}.", this);
        if (cursorMudou)
            Debug.LogWarning($"[MotoristaSTP] Depois de sair, outro script mudou o cursor de {cursorDepoisDeSair} para " +
                             $"{Cursor.lockState}. No editor, com o cursor travado, o mouse não toca nos botões do HUD " +
                             "(aperte Esc para soltar).", this);
        if (desligadas.Count == 0 && !cursorMudou)
            Debug.Log($"[MotoristaSTP] 1 s depois de sair: o input do STP está como antes de entrar " +
                      $"({acoesLigadasAntesDeEntrar.Count} ações ligadas). Cursor: {Cursor.lockState}.", this);
    }

    private static string NomeDaAcao(InputAction acao) =>
        acao.actionMap != null ? $"{acao.actionMap.name}/{acao.name}" : acao.name;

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
            if (desligarScriptsDeInputDoSTP && Application.isPlaying)
            {
                foreach (MonoBehaviour componente in AcharTodosNaCena<MonoBehaviour>())
                    if (EhInputDoSTP(componente) && !Manter(componente) && !lista.Contains(componente)) lista.Add(componente);
            }
        }

        var nomes = new List<string>();
        foreach (Behaviour componente in lista)
            nomes.Add($"{componente.GetType().Name} ({componente.gameObject.name})");
        Debug.Log($"[MotoristaSTP] {nomes.Count} componente(s) desligados ao dirigir: {string.Join(", ", nomes)}", this);

        Behaviour motor = null;
        foreach (Behaviour componente in lista)
            if (motor == null && componente.GetType().Name.Contains("Motor")) motor = componente;
        if (motor == null && controlador != null)
        {
            // Se o motor continuar ligado com o CharacterController desligado, ele acumula
            // gravidade e o jogador pode cair "com tudo" ao sair do carro.
            Debug.LogWarning("[MotoristaSTP] O 'Character Controller Motor' não foi achado. " +
                             "Arraste-o para a lista 'Componentes Desligados Ao Dirigir'.", this);
        }

        if (!guardar) return;
        componentesParaDesligar.Clear();
        componentesParaDesligar.AddRange(lista);
        motorDoPersonagem = motor;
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
        if (!desligarScriptsDeInputDoSTP || componente == null) return false;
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

        // Sem a opção, o cursor continua livre: no celular ele não existe, e no editor um cursor
        // travado deixa o mouse preso no meio da tela, sem tocar nos botões do HUD.
        if (travarCursorDeNovoAoSair)
        {
            Cursor.lockState = cursorTravaAntes;
            Cursor.visible = cursorVisivelAntes;
        }
        cursorDepoisDeSair = Cursor.lockState;
        cursorFoiDevolvido = true;
    }

    // ---------------------------------------------------------------- diagnóstico na tela

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    // Painel no canto da tela:
    // - enquanto dirige: as ações do mapa Carro;
    // - a pé, nos primeiros 20 s do jogo e nos 20 s depois de sair do carro: o caminho do toque
    //   até o personagem andar (toque > botão da tela > controle virtual > ação do Gameplay).
    //   Arraste o analógico de andar nesses 20 s para ver em que parte o caminho para.
    private const float SegundosDoDiagnosticoAPe = 20f;
    private const int AcoesMexendoNoMaximo = 4;

    private GUIStyle estiloDoDiagnostico;
    private string textoDoDiagnostico;
    private int quadroDoTexto = -1;
    private float diagnosticoAPeAte = float.NegativeInfinity;
    private float procurouControlesEm = float.NegativeInfinity;
    private UnityEngine.InputSystem.OnScreen.OnScreenControl[] controlesNaTela;
    private readonly List<UnityEngine.EventSystems.RaycastResult> resultadosDoToque =
        new List<UnityEngine.EventSystems.RaycastResult>();

    private void Start() => ComecarDiagnosticoAPe(); // para comparar: antes de entrar o HUD funciona

    private void ComecarDiagnosticoAPe()
    {
        if (!mostrarDiagnostico) return;
        diagnosticoAPeAte = Time.unscaledTime + SegundosDoDiagnosticoAPe;
        procurouControlesEm = float.NegativeInfinity; // procura de novo os botões da tela
    }

    private void OnGUI()
    {
        if (!mostrarDiagnostico) return;
        bool aPe = !EstaDirigindo && Time.unscaledTime < diagnosticoAPeAte;
        if (!EstaDirigindo && !aPe) return;

        // O OnGUI roda várias vezes por quadro: o texto é montado uma vez só por quadro.
        if (quadroDoTexto != Time.frameCount)
        {
            quadroDoTexto = Time.frameCount;
            var texto = new System.Text.StringBuilder();
            if (EstaDirigindo) EscreverDiagnosticoDoCarro(texto);
            else EscreverDiagnosticoAPe(texto);
            textoDoDiagnostico = texto.ToString();
        }

        if (estiloDoDiagnostico == null)
        {
            estiloDoDiagnostico = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = Mathf.Max(12, Screen.height / 45),
                wordWrap = true
            };
        }

        // Só um texto: não segura o toque, os botões embaixo continuam funcionando.
        GUILayout.BeginArea(new Rect(10f, 10f, Screen.width * 0.5f, Screen.height - 20f));
        GUILayout.Label(textoDoDiagnostico, estiloDoDiagnostico);
        GUILayout.EndArea();
    }

    private void EscreverDiagnosticoDoCarro(System.Text.StringBuilder texto)
    {
        texto.AppendLine("Diagnóstico do carro (MotoristaSTP)");
        texto.AppendLine($"{VeiculoAtual.name}: {VeiculoAtual.VelocidadeKmh:0} km/h   timeScale: {Time.timeScale:0.##}");
        LinhaDaAcao(texto, "Direcao", direcao, comandos.steerInput.ToString("0.00"));
        LinhaDaAcao(texto, "Acelerar", acelerar, comandos.throttleInput.ToString("0.00"));
        LinhaDaAcao(texto, "Frear", frear, comandos.brakeInput.ToString("0.00"));
        LinhaDaAcao(texto, "FreioDeMao", freioDeMao, EstaApertado(freioDeMao) ? "apertado" : "solto");
        LinhaDaAcao(texto, "Sair", sair, EstaApertado(sair) ? "apertado" : "solto");
        LinhaDaAcao(texto, "Desvirar", desvirar, EstaApertado(desvirar) ? "apertado" : "solto");
        EscreverMapas(texto);
        texto.AppendLine($"Cursor: {Cursor.lockState}");
        if (!string.IsNullOrEmpty(ultimaRecusa)) texto.AppendLine($"Saída recusada: {ultimaRecusa}");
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

    private void EscreverDiagnosticoAPe(System.Text.StringBuilder texto)
    {
        int segundos = Mathf.CeilToInt(diagnosticoAPeAte - Time.unscaledTime);
        texto.AppendLine($"Diagnóstico a pé (MotoristaSTP), some em {segundos} s");
        texto.AppendLine($"Cursor: {Cursor.lockState}{(Cursor.visible ? "" : ", escondido")}   timeScale: {Time.timeScale:0.##}");
        if (motorDoPersonagem != null)
            texto.AppendLine($"Motor do personagem: {(motorDoPersonagem.enabled ? "ligado" : "DESLIGADO")}");

        var eventos = UnityEngine.EventSystems.EventSystem.current;
        texto.AppendLine(eventos != null ? $"EventSystem: {eventos.name}" : "EventSystem: NENHUM");
        EscreverToque(texto, eventos);
        EscreverMapas(texto);
        EscreverBotoesDaTela(texto);
        EscreverAcoesDoPersonagemMexendo(texto);
    }

    /// <summary>Onde o dedo (ou o mouse) está tocando agora, e qual objeto da UI recebe o toque.</summary>
    private void EscreverToque(System.Text.StringBuilder texto, UnityEngine.EventSystems.EventSystem eventos)
    {
        Pointer ponteiro = Pointer.current;
        if (ponteiro == null)
        {
            texto.AppendLine("Toque: nenhum");
            return;
        }
        if (!ponteiro.press.isPressed)
        {
            texto.AppendLine($"Toque: solto ({ponteiro.name})");
            return;
        }

        Vector2 posicao = ponteiro.position.ReadValue();
        string alvo = "nenhum objeto da UI";
        if (eventos != null)
        {
            var dados = new UnityEngine.EventSystems.PointerEventData(eventos) { position = posicao };
            resultadosDoToque.Clear();
            eventos.RaycastAll(dados, resultadosDoToque);
            if (resultadosDoToque.Count > 0) alvo = resultadosDoToque[0].gameObject.name;
        }
        texto.AppendLine($"Toque em ({posicao.x:0}, {posicao.y:0}): {alvo}");
    }

    private InputActionAsset InputDoDiagnostico() => inputAtual != null ? inputAtual : InputDosCampos(CamposDoCarro());

    private void EscreverMapas(System.Text.StringBuilder texto)
    {
        InputActionAsset input = InputDoDiagnostico();
        if (input == null) return;

        texto.Append("Mapas (ações ligadas):");
        foreach (InputActionMap mapa in input.actionMaps)
        {
            int ligadas = 0, total = 0;
            foreach (InputAction acao in mapa.actions)
            {
                total++;
                if (acao.enabled) ligadas++;
            }
            texto.Append($" {mapa.name} {ligadas}/{total}");
        }
        texto.AppendLine();

        // Se algum script limitou o input a certos dispositivos, o controle virtual dos botões
        // da tela pode ficar de fora, e só o teclado funciona.
        var limitados = input.devices;
        if (limitados.HasValue) EscreverDispositivos(texto, input.name, limitados.Value);
        foreach (InputActionMap mapa in input.actionMaps)
        {
            var doMapa = mapa.devices;
            if (doMapa.HasValue) EscreverDispositivos(texto, mapa.name, doMapa.Value);
        }
        if (input.bindingMask.HasValue) texto.AppendLine($"{input.name} usa só os bindings: {input.bindingMask.Value}");
    }

    private static void EscreverDispositivos(System.Text.StringBuilder texto, string dono, IEnumerable<InputDevice> dispositivos)
    {
        var nomes = new List<string>();
        foreach (InputDevice dispositivo in dispositivos) nomes.Add(dispositivo.name);
        texto.AppendLine($"{dono} só aceita: {(nomes.Count > 0 ? string.Join(", ", nomes) : "nenhum dispositivo")}");
    }

    /// <summary>
    /// Os On-Screen Stick/Button da UI a pé: quantos estão ligados, quais estão desligados e,
    /// dos que estão sendo apertados agora, o valor e as ações ligadas que recebem esse valor.
    /// </summary>
    private void EscreverBotoesDaTela(System.Text.StringBuilder texto)
    {
        if (Time.unscaledTime - procurouControlesEm > 1f)
        {
            procurouControlesEm = Time.unscaledTime;
            controlesNaTela = AcharTodosNaCena<UnityEngine.InputSystem.OnScreen.OnScreenControl>();
        }

        int ligados = 0;
        List<string> desligados = null;
        foreach (var botao in controlesNaTela)
        {
            if (botao == null || !botao.gameObject.activeInHierarchy) continue;
            if (botao.GetComponentInParent<CanvasDoCarro>() != null) continue; // os do carro ficam desligados a pé
            if (botao.enabled)
            {
                ligados++;
                continue;
            }
            if (desligados == null) desligados = new List<string>();
            desligados.Add(botao.name);
        }
        texto.AppendLine($"Botões da tela a pé: {ligados} ligados" +
                         (desligados != null ? $", DESLIGADOS: {string.Join(", ", desligados)}" : ""));

        foreach (var botao in controlesNaTela)
        {
            if (botao == null || !botao.isActiveAndEnabled) continue;
            if (botao.GetComponentInParent<CanvasDoCarro>() != null) continue;

            var controle = botao.control;
            if (controle == null)
            {
                texto.AppendLine($"  {botao.name}: sem controle virtual ({botao.controlPath})");
                continue;
            }
            if (!controle.IsActuated()) continue;

            string removido = controle.device.added ? "" : " (controle virtual REMOVIDO)";
            texto.AppendLine($"  {botao.name} mexendo: {controle.path} = {controle.ReadValueAsObject()}{removido} > {AcoesQueRecebem(controle)}");
        }
    }

    /// <summary>Quais ações ligadas recebem o valor deste controle (o mesmo caminho, ou parte dele).</summary>
    private string AcoesQueRecebem(InputControl controle)
    {
        InputActionAsset input = InputDoDiagnostico();
        if (input == null) return "?";

        string caminho = controle.path;
        var nomes = new List<string>();
        foreach (InputActionMap mapa in input.actionMaps)
        {
            foreach (InputAction acao in mapa.actions)
            {
                if (!acao.enabled) continue;
                foreach (InputControl usado in acao.controls)
                {
                    string outro = usado.path;
                    if (outro == caminho
                        || outro.StartsWith(caminho + "/", System.StringComparison.Ordinal)
                        || caminho.StartsWith(outro + "/", System.StringComparison.Ordinal))
                    {
                        nomes.Add($"{mapa.name}/{acao.name}");
                        break;
                    }
                }
            }
        }
        return nomes.Count > 0 ? string.Join(", ", nomes) : "NENHUMA ação ligada recebe";
    }

    /// <summary>As ações do personagem a pé (Gameplay) que estão recebendo algo agora.</summary>
    private void EscreverAcoesDoPersonagemMexendo(System.Text.StringBuilder texto)
    {
        InputActionAsset input = InputDoDiagnostico();
        if (input == null) return;

        int linhas = 0;
        foreach (string nome in mapasDesligadosAoDirigir)
        {
            InputActionMap mapa = string.IsNullOrEmpty(nome) ? null : input.FindActionMap(nome);
            if (mapa == null) continue;
            foreach (InputAction acao in mapa.actions)
            {
                if (!acao.enabled) continue;
                var ativo = acao.activeControl;
                if (ativo == null) continue;
                if (linhas++ >= AcoesMexendoNoMaximo) return;
                texto.AppendLine($"  Ação {mapa.name}/{acao.name} = {acao.ReadValueAsObject()} (de {ativo.path})");
            }
        }
        if (linhas == 0) texto.AppendLine("  Nenhuma ação do personagem a pé recebendo nada agora");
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
