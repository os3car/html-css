using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Vai no objeto RAIZ do prefab STP_Player, junto do MotoristaSTP.
///
/// Lê o arquivo ControlesDoVeiculo.inputactions (Input System), que tem dois action maps:
///   "APe"     -> ligado enquanto anda: EntrarNoVeiculo
///   "Veiculo" -> ligado enquanto dirige: Direcao, Acelerar, Frear, FreioDeMao, Sair, Desvirar
/// Só um dos dois fica ligado por vez, então o mesmo botão pode servir para entrar e para sair.
///
/// A pé, procura o carro livre mais perto. Quando há um a menos de "Distancia Para Entrar" de
/// uma porta, avisa o HUD (o botão Entrar aparece) e aceita a ação EntrarNoVeiculo.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MotoristaSTP))]
public class InputDoVeiculo : MonoBehaviour
{
    private const string ArquivoPadraoEmResources = "ControlesDoVeiculo";
    private const string MapaAPe = "APe";
    private const string MapaVeiculo = "Veiculo";

    [Header("Input System")]
    [Tooltip("O arquivo ControlesDoVeiculo.inputactions. Se ficar vazio, é carregado da pasta Resources.")]
    [SerializeField] private InputActionAsset acoes;

    [Header("Entrar")]
    [Tooltip("Distância (m) entre o jogador e uma porta (ponto de saída) do carro para poder entrar.")]
    [SerializeField, Min(0.5f)] private float distanciaParaEntrar = 2.5f;
    [Tooltip("De quanto em quanto tempo (s) procura carro perto. Maior = mais leve no celular.")]
    [SerializeField, Range(0.05f, 1f)] private float intervaloDeBusca = 0.2f;

    [Header("Proteção")]
    [Tooltip("Tempo (s) depois de entrar ou sair em que o botão é ignorado, para o mesmo toque não entrar e sair de uma vez.")]
    [SerializeField, Min(0f)] private float atrasoEntreEntrarESair = 0.5f;

    /// <summary>O jogador local (para os botões do HUD, que ficam em outro prefab).</summary>
    public static InputDoVeiculo Atual { get; private set; }

    /// <summary>Muda quando um carro livre fica perto (ou deixa de ficar). Nulo = nenhum.</summary>
    public static event Action<InputDoVeiculo, VeiculoSCC> AoMudarVeiculoProximo;

    public VeiculoSCC VeiculoProximo { get; private set; }
    public MotoristaSTP Motorista => motorista;

    private MotoristaSTP motorista;
    private InputActionMap mapaAPe, mapaVeiculo;
    private InputAction entrar, direcao, acelerar, frear, freioDeMao, sair, desvirar;
    private readonly SCC_Inputs comandos = new SCC_Inputs();
    private bool pronto;
    private float horaDaUltimaTroca = float.NegativeInfinity;
    private float proximaBusca;

    // Os botões só marcam o pedido; quem age é o Update. Assim nenhum action map é
    // desligado no meio do próprio callback, seja qual for o "Update Mode" do Input System.
    private bool pediuEntrar, pediuSair, pediuDesvirar;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEstaticos()
    {
        Atual = null;
        AoMudarVeiculoProximo = null;
    }

    private void Awake()
    {
        motorista = GetComponent<MotoristaSTP>();
        if (acoes == null) acoes = Resources.Load<InputActionAsset>(ArquivoPadraoEmResources);
        if (acoes == null)
        {
            Debug.LogError("[InputDoVeiculo] Arraste o arquivo ControlesDoVeiculo.inputactions para o campo 'Acoes' " +
                           "(ou deixe-o numa pasta Resources).", this);
            return;
        }

        mapaAPe = Mapa(MapaAPe);
        mapaVeiculo = Mapa(MapaVeiculo);
        if (mapaAPe == null || mapaVeiculo == null) return;

        entrar = Acao(mapaAPe, "EntrarNoVeiculo");
        direcao = Acao(mapaVeiculo, "Direcao");
        acelerar = Acao(mapaVeiculo, "Acelerar");
        frear = Acao(mapaVeiculo, "Frear");
        freioDeMao = Acao(mapaVeiculo, "FreioDeMao");
        sair = Acao(mapaVeiculo, "Sair");
        desvirar = Acao(mapaVeiculo, "Desvirar");

        pronto = entrar != null && direcao != null && acelerar != null && frear != null &&
                 freioDeMao != null && sair != null && desvirar != null;
    }

    private void OnEnable()
    {
        if (!pronto) return;
        Atual = this;

        MotoristaSTP.AoEntrarEmVeiculo += Entrou;
        MotoristaSTP.AoSairDeVeiculo += Saiu;
        entrar.performed += AoApertarEntrar;
        sair.performed += AoApertarSair;
        desvirar.performed += AoApertarDesvirar;

        LigarMapa(motorista.EstaDirigindo);
    }

    private void OnDisable()
    {
        if (!pronto) return;

        MotoristaSTP.AoEntrarEmVeiculo -= Entrou;
        MotoristaSTP.AoSairDeVeiculo -= Saiu;
        entrar.performed -= AoApertarEntrar;
        sair.performed -= AoApertarSair;
        desvirar.performed -= AoApertarDesvirar;

        mapaAPe.Disable();
        mapaVeiculo.Disable();
        DefinirVeiculoProximo(null);
        if (Atual == this) Atual = null;
    }

    private void Update()
    {
        if (!pronto) return;

        if (motorista.EstaDirigindo)
        {
            pediuEntrar = false;
            EnviarComandos();
            if (pediuDesvirar) { pediuDesvirar = false; motorista.VeiculoAtual.Desvirar(); }
            if (pediuSair) { pediuSair = false; SairDoVeiculo(); }
            return;
        }

        pediuSair = pediuDesvirar = false;
        if (Time.time >= proximaBusca)
        {
            proximaBusca = Time.time + intervaloDeBusca;
            DefinirVeiculoProximo(BuscarVeiculoProximo());
        }
        if (pediuEntrar) { pediuEntrar = false; EntrarNoVeiculoProximo(); }
    }

    // ---------------------------------------------------------------- para botões de UI (via HUDDoVeiculo)

    /// <summary>Entra no carro livre mais perto, se houver um dentro da distância.</summary>
    public bool EntrarNoVeiculoProximo()
    {
        if (!pronto || motorista.EstaDirigindo || DentroDoAtraso()) return false;
        VeiculoSCC alvo = BuscarVeiculoProximo();
        return alvo != null && motorista.EntrarNoVeiculo(alvo);
    }

    /// <summary>Sai do carro (recusa se estiver rápido demais ou sem espaço; o MotoristaSTP avisa o motivo).</summary>
    public bool SairDoVeiculo()
    {
        if (!motorista.EstaDirigindo || DentroDoAtraso()) return false;
        return motorista.TentarSairDoVeiculo(false);
    }

    // ---------------------------------------------------------------- interno

    private void EnviarComandos()
    {
        // Freio segurado com o carro quase parado (até 5 km/h) vira ré: isso já é do SCC_Drivetrain.
        comandos.throttleInput = Mathf.Clamp01(acelerar.ReadValue<float>());
        comandos.steerInput = Mathf.Clamp(direcao.ReadValue<float>(), -1f, 1f);
        comandos.brakeInput = Mathf.Clamp01(frear.ReadValue<float>());
        comandos.handbrakeInput = freioDeMao.IsPressed() ? 1f : 0f;
        motorista.VeiculoAtual.ReceberComandos(comandos);
    }

    private VeiculoSCC BuscarVeiculoProximo()
    {
        Vector3 posicao = transform.position;
        VeiculoSCC maisPerto = null;
        float menorDistancia = distanciaParaEntrar;

        foreach (VeiculoSCC veiculo in VeiculoSCC.Todos)
        {
            if (veiculo == null || veiculo.EstaSendoDirigido) continue;
            float distancia = veiculo.DistanciaAteAPorta(posicao);
            if (distancia > menorDistancia) continue;
            menorDistancia = distancia;
            maisPerto = veiculo;
        }
        return maisPerto;
    }

    private void DefinirVeiculoProximo(VeiculoSCC veiculo)
    {
        if (veiculo == VeiculoProximo) return;
        VeiculoProximo = veiculo;
        AoMudarVeiculoProximo?.Invoke(this, veiculo);
    }

    private void Entrou(MotoristaSTP quem)
    {
        if (quem != motorista) return;
        horaDaUltimaTroca = Time.time;
        pediuEntrar = pediuSair = pediuDesvirar = false;
        DefinirVeiculoProximo(null);
        LigarMapa(dirigindo: true);
    }

    private void Saiu(MotoristaSTP quem)
    {
        if (quem != motorista) return;
        horaDaUltimaTroca = Time.time;
        pediuEntrar = pediuSair = pediuDesvirar = false;
        proximaBusca = 0f; // mostra o botão Entrar de novo já no próximo frame
        LigarMapa(dirigindo: false);
    }

    private void LigarMapa(bool dirigindo)
    {
        if (dirigindo) { mapaAPe.Disable(); mapaVeiculo.Enable(); }
        else { mapaVeiculo.Disable(); mapaAPe.Enable(); }
    }

    private bool DentroDoAtraso() => Time.time - horaDaUltimaTroca < atrasoEntreEntrarESair;

    private void AoApertarEntrar(InputAction.CallbackContext _) => pediuEntrar = true;
    private void AoApertarSair(InputAction.CallbackContext _) => pediuSair = true;
    private void AoApertarDesvirar(InputAction.CallbackContext _) => pediuDesvirar = true;

    private InputActionMap Mapa(string nome)
    {
        InputActionMap mapa = acoes.FindActionMap(nome, false);
        if (mapa == null)
            Debug.LogError($"[InputDoVeiculo] O arquivo '{acoes.name}' não tem o action map '{nome}'.", this);
        return mapa;
    }

    private InputAction Acao(InputActionMap mapa, string nome)
    {
        InputAction acao = mapa.FindAction(nome, false);
        if (acao == null)
            Debug.LogError($"[InputDoVeiculo] O action map '{mapa.name}' não tem a ação '{nome}'.", this);
        return acao;
    }
}
