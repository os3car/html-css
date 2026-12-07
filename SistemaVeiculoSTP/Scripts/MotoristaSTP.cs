using System.Collections.Generic;
using PolymindGames;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Vai no objeto RAIZ do PREFAB do Player do STP (o que tem "FPS Player" e "Character Controller").
///
/// Ao entrar no carro: encerra a interação, desliga o motor de movimento, os inputs, a câmera
/// e os colliders do jogador, esconde braços/arma, e liga a câmera do carro. O jogador
/// (invisível) acompanha o assento. Ao sair: acha um lugar livre ao lado do carro e desfaz tudo.
///
/// O jogador NÃO é desativado inteiro: fome, sede, vida etc. do STP continuam rodando.
/// </summary>
[DisallowMultipleComponent]
public class MotoristaSTP : MonoBehaviour
{
    [Header("Componentes desligados enquanto dirige")]
    [Tooltip("Na primeira vez que o jogador entra num carro, procura no Player o motor de movimento, a câmera e o AudioListener, " +
             "e na cena os inputs do STP (inclusive os da UI do Player). A lista do que foi achado sai no Console.")]
    [SerializeField] private bool procurarAutomaticamente = true;

    [Tooltip("Nomes exatos de classe procurados no Player e nos filhos.")]
    [SerializeField] private string[] nomesExatos = { "CharacterControllerMotor", "Camera", "AudioListener" };

    [Tooltip("Também procura todo script do STP (namespace PolymindGames) cujo nome termina em \"Input\".")]
    [SerializeField] private bool incluirInputsDoSTP = true;

    [Tooltip("O que a busca automática achar com algum destes trechos no nome continua ligado enquanto dirige " +
             "(ex.: \"Inventory\" para poder abrir o inventário dentro do carro).")]
    [SerializeField] private string[] manterLigadosSeONomeTiver = { "Pause" };

    [Tooltip("Componentes a mais para desligar (opcional). Somados aos achados pela busca automática. " +
             "O InteractionHandler não precisa estar aqui: ele é tratado à parte.")]
    [SerializeField] private List<Behaviour> componentesDesligadosAoDirigir = new List<Behaviour>();

    [Header("Modelo")]
    [Tooltip("Esconde os Renderers do Player (braços, arma na mão) enquanto dirige, para não aparecerem dentro do carro.")]
    [SerializeField] private bool esconderModeloDoJogador = true;

    [Header("Objetos (dentro do Player)")]
    [Tooltip("Coisas do próprio Player que devem sumir ao dirigir. O HUD da tela vai no HUDDoVeiculo.")]
    [SerializeField] private GameObject[] objetosDesligadosAoDirigir;
    [SerializeField] private GameObject[] objetosLigadosAoDirigir;

    [Header("SCC (se ficarem vazios, são achados na cena)")]
    [SerializeField] private SCC_Camera cameraDoCarro;
    [SerializeField] private SCC_Dashboard painelDoCarro;

    [Header("Saída")]
    [SerializeField, Min(0f)] private float velocidadeMaximaParaSairKmh = 15f;
    [Tooltip("O que conta como obstáculo/chão ao procurar onde sair. Inclua o chão, os carros e as construções.")]
    [SerializeField] private LayerMask obstaculosNaSaida = Physics.DefaultRaycastLayers;

    [Header("Eventos")]
    public UnityEvent aoEntrarNoVeiculo;
    public UnityEvent aoSairDoVeiculo;
    [Tooltip("Recebe o motivo (ex.: \"Diminua a velocidade para sair\"). Use para mostrar um aviso na tela.")]
    public UnityEvent<string> aoRecusarSaida;

    // Eventos estáticos: para objetos que não conseguem referenciar o Player, porque o STP
    // cria o Player e a UI em tempo de execução (STP_Player(Clone), STP_UI_Player(Clone)).
    public static event System.Action<MotoristaSTP> AoEntrarEmVeiculo;
    public static event System.Action<MotoristaSTP> AoSairDeVeiculo;
    public static event System.Action<MotoristaSTP, string> AoRecusarSaidaDeVeiculo;

    public VeiculoSCC VeiculoAtual { get; private set; }
    public bool EstaDirigindo => VeiculoAtual != null;

    private CharacterController controlador;
    private InteractionHandler manipuladorDeInteracao;
    private bool interacaoEstavaLigada;
    private bool listaMontada;

    private readonly List<Behaviour> componentesParaDesligar = new List<Behaviour>();
    private readonly List<Behaviour> componentesQueEstavamLigados = new List<Behaviour>();
    private readonly List<Collider> collidersDesligados = new List<Collider>();
    private readonly List<Renderer> renderersEscondidos = new List<Renderer>();
    private readonly List<Canvas> canvasesTrocados = new List<Canvas>();
    private readonly List<Camera> camerasOriginaisDosCanvases = new List<Camera>();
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

        // Estado inicial: a pé.
        DefinirAtivos(objetosLigadosAoDirigir, false);
        DefinirObjetosDoSCC(false);
    }

    private void LateUpdate()
    {
        if (EstaDirigindo) SeguirAssento();
    }

    // ---------------------------------------------------------------- entrar

    public bool EntrarNoVeiculo(VeiculoSCC veiculo)
    {
        if (veiculo == null || EstaDirigindo || veiculo.EstaSendoDirigido) return false;

        // Na primeira vez (a UI do Player já existe), monta a lista do que desligar.
        if (!listaMontada) MontarLista(true);

        VeiculoAtual = veiculo;
        DesligarModoAPe();

        AdaptadorSCC.DefinirAlvoDaCamera(cameraDoCarro, veiculo.transform);
        AdaptadorSCC.DefinirCarroDoPainel(painelDoCarro, veiculo.Drivetrain);
        DefinirAtivos(objetosDesligadosAoDirigir, false);
        DefinirAtivos(objetosLigadosAoDirigir, true);
        DefinirObjetosDoSCC(true);
        TrocarCameraDosCanvases();

        veiculo.AssumirControle(this);
        SeguirAssento();
        aoEntrarNoVeiculo?.Invoke();
        AoEntrarEmVeiculo?.Invoke(this);
        return true;
    }

    // ---------------------------------------------------------------- sair

    /// <summary>Para botões de UI e UnityEvents (precisa ser void).</summary>
    public void SairDoVeiculo() => TentarSairDoVeiculo(false);

    /// <summary>Sai mesmo em alta velocidade ou sem espaço (vai para cima do carro). Use na morte do jogador, por exemplo.</summary>
    public void SairDoVeiculoForcado() => TentarSairDoVeiculo(true);

    public bool TentarSairDoVeiculo(bool forcar)
    {
        if (!EstaDirigindo) return false;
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
        veiculo.Estacionar();

        // Põe a base da cápsula do CharacterController um pouco acima do chão,
        // funcione o pivô do Player nos pés ou no meio do corpo.
        float baseDoCorpo = controlador != null
            ? controlador.center.y - altura * 0.5f - controlador.skinWidth
            : 0f;
        transform.SetPositionAndRotation(pe + Vector3.up * (0.05f - baseDoCorpo), rotacao);
        Physics.SyncTransforms();

        RestaurarCameraDosCanvases();
        DefinirObjetosDoSCC(false);
        DefinirAtivos(objetosLigadosAoDirigir, false);
        DefinirAtivos(objetosDesligadosAoDirigir, true);
        LigarModoAPe(); // por último: o CharacterController volta já na posição nova

        aoSairDoVeiculo?.Invoke();
        AoSairDeVeiculo?.Invoke(this);
        return true;
    }

    // ---------------------------------------------------------------- liga/desliga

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

    /// <summary>
    /// Canvas em "Screen Space - Camera" usando a câmera do Player some quando ela é desligada.
    /// Enquanto dirige, eles passam a usar a câmera do carro.
    /// </summary>
    private void TrocarCameraDosCanvases()
    {
        canvasesTrocados.Clear();
        camerasOriginaisDosCanvases.Clear();
        Camera cameraNova = cameraDoCarro != null ? cameraDoCarro.GetComponent<Camera>() : null;
        if (cameraNova == null) return;

        foreach (Canvas canvas in AcharTodosNaCena<Canvas>())
        {
            if (canvas.renderMode != RenderMode.ScreenSpaceCamera || canvas.worldCamera == null) continue;
            if (!componentesQueEstavamLigados.Contains(canvas.worldCamera)) continue;
            canvasesTrocados.Add(canvas);
            camerasOriginaisDosCanvases.Add(canvas.worldCamera);
            canvas.worldCamera = cameraNova;
        }
    }

    private void RestaurarCameraDosCanvases()
    {
        for (int i = 0; i < canvasesTrocados.Count; i++)
            if (canvasesTrocados[i] != null) canvasesTrocados[i].worldCamera = camerasOriginaisDosCanvases[i];
        canvasesTrocados.Clear();
        camerasOriginaisDosCanvases.Clear();
    }

    // ---------------------------------------------------------------- lista automática

    /// <summary>
    /// Mostra no Console o que vai ser desligado. Funciona melhor no Play, com o Player e a
    /// UI do Player já criados (fora do Play, os inputs da UI não aparecem).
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

    private bool Manter(Behaviour componente)
    {
        string nome = componente.GetType().Name;
        foreach (string trecho in manterLigadosSeONomeTiver)
            if (!string.IsNullOrEmpty(trecho) && nome.Contains(trecho)) return true;
        return false;
    }

    // ---------------------------------------------------------------- utilidades

    private void RecusarSaida(string motivo)
    {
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

    private static void DefinirAtivos(GameObject[] objetos, bool ativo)
    {
        if (objetos == null) return;
        foreach (GameObject objeto in objetos) if (objeto != null) objeto.SetActive(ativo);
    }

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
