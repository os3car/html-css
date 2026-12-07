using System.Collections.Generic;
using PolymindGames;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Vai no objeto RAIZ do Player do STP (o mesmo que tem o componente "Character").
///
/// Ao entrar no carro: desliga os inputs/movimento do STP, os colliders do jogador,
/// a câmera e o HUD a pé; liga a câmera e o HUD do carro; e faz o jogador (invisível)
/// acompanhar o assento. Ao sair: acha um lugar livre ao lado do carro e desfaz tudo.
///
/// O jogador NÃO é desativado inteiro: fome, sede, vida etc. do STP continuam rodando.
/// </summary>
[DisallowMultipleComponent]
public class MotoristaSTP : MonoBehaviour
{
    [Header("Componentes desligados enquanto dirige")]
    [Tooltip("Inputs do STP, o script que move o personagem, Camera e AudioListener do jogador. " +
             "Se a lista ficar vazia, é preenchida sozinha pelos nomes abaixo (veja o Console). " +
             "O InteractionHandler NÃO precisa estar aqui: ele é tratado à parte.")]
    [SerializeField] private List<Behaviour> componentesDesligadosAoDirigir = new List<Behaviour>();

    [Tooltip("Nomes de classe procurados no preenchimento automático (no Player e nos filhos).")]
    [SerializeField] private string[] nomesParaPreencherAutomaticamente =
    {
        "PlayerMovementInput", "PlayerLookInput", "PlayerInteractionInput", "PlayerWieldablesInput",
        "PlayerBuildingInput", "PlayerObjectCarryInput", "CharacterMotor", "CharacterMover",
        "Camera", "AudioListener",
    };

    [Header("Objetos")]
    [Tooltip("HUD a pé (analógico de andar, pular, atirar, inventário...), UI de interação do STP, braços/arma se aparecerem dentro do carro.")]
    [SerializeField] private GameObject[] objetosDesligadosAoDirigir;
    [Tooltip("HUD do carro (volante/setas, pedais, freio de mão, sair, desvirar).")]
    [SerializeField] private GameObject[] objetosLigadosAoDirigir;

    [Header("SCC (opcional: são ligados/desligados sozinhos)")]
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

    // Eventos estáticos: para objetos da CENA (ex.: HUDDoVeiculo) que não conseguem
    // referenciar o Player quando ele é criado em tempo de execução pelo STP.
    public static event System.Action<MotoristaSTP> AoEntrarEmVeiculo;
    public static event System.Action<MotoristaSTP> AoSairDeVeiculo;
    public static event System.Action<MotoristaSTP, string> AoRecusarSaidaDeVeiculo;

    public VeiculoSCC VeiculoAtual { get; private set; }
    public bool EstaDirigindo => VeiculoAtual != null;

    private CharacterController controlador;
    private InteractionHandler manipuladorDeInteracao;
    private bool interacaoEstavaLigada;
    private readonly List<Behaviour> componentesQueEstavamLigados = new List<Behaviour>();
    private readonly List<Collider> collidersDesligados = new List<Collider>();
    private readonly List<Collider> bufferColliders = new List<Collider>();

    private void Awake()
    {
        controlador = GetComponentInChildren<CharacterController>(true);
        manipuladorDeInteracao = GetComponentInChildren<InteractionHandler>(true);
        if (componentesDesligadosAoDirigir.Count == 0) PreencherAutomaticamente();
        AvisarSeFaltarScriptDeMovimento();

        // Se o Player for um prefab (sem acesso à cena), acha a câmera e o painel do SCC sozinho.
        if (cameraDoCarro == null) cameraDoCarro = AcharNaCena<SCC_Camera>();
        if (painelDoCarro == null) painelDoCarro = AcharNaCena<SCC_Dashboard>();

        // Estado inicial: a pé.
        DefinirAtivos(objetosLigadosAoDirigir, false);
        DefinirObjetosDoSCC(false);
    }

    private static T AcharNaCena<T>() where T : Object
    {
#if UNITY_2022_2_OR_NEWER
        return FindFirstObjectByType<T>(FindObjectsInactive.Include);
#else
        return FindObjectOfType<T>(true);
#endif
    }

    private void LateUpdate()
    {
        if (EstaDirigindo) SeguirAssento();
    }

    // ---------------------------------------------------------------- entrar

    public bool EntrarNoVeiculo(VeiculoSCC veiculo)
    {
        if (veiculo == null || EstaDirigindo || veiculo.EstaSendoDirigido) return false;

        VeiculoAtual = veiculo;
        DesligarModoAPe();

        AdaptadorSCC.DefinirAlvoDaCamera(cameraDoCarro, veiculo.transform);
        AdaptadorSCC.DefinirCarroDoPainel(painelDoCarro, veiculo.Drivetrain);
        DefinirAtivos(objetosDesligadosAoDirigir, false);
        DefinirAtivos(objetosLigadosAoDirigir, true);
        DefinirObjetosDoSCC(true);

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

        DefinirObjetosDoSCC(false);
        DefinirAtivos(objetosLigadosAoDirigir, false);
        DefinirAtivos(objetosDesligadosAoDirigir, true);
        LigarModoAPe(); // por último: o CharacterController volta já na posição nova

        aoSairDoVeiculo?.Invoke();
        AoSairDeVeiculo?.Invoke(this);
        return true;
    }

    // ---------------------------------------------------------------- interno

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
        foreach (Behaviour componente in componentesDesligadosAoDirigir)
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
    }

    private void LigarModoAPe()
    {
        foreach (Collider colisor in collidersDesligados) if (colisor != null) colisor.enabled = true;
        collidersDesligados.Clear();

        foreach (Behaviour componente in componentesQueEstavamLigados) if (componente != null) componente.enabled = true;
        componentesQueEstavamLigados.Clear();

        if (manipuladorDeInteracao != null && interacaoEstavaLigada)
            manipuladorDeInteracao.InteractionEnabled = true;
    }

    private void AvisarSeFaltarScriptDeMovimento()
    {
        if (controlador == null) return;
        foreach (Behaviour componente in componentesDesligadosAoDirigir)
        {
            if (componente == null) continue;
            string nome = componente.GetType().Name;
            if (nome.Contains("Motor") || nome.Contains("Mover")) return;
        }

        // Se o script que move o personagem continuar ligado com o CharacterController
        // desligado, ele acumula gravidade e o jogador pode cair "com tudo" ao sair do carro.
        Debug.LogWarning("[MotoristaSTP] Não achei o script que move o personagem (o que tem velocidade, " +
                         "pulo e gravidade). Arraste-o para 'Componentes Desligados Ao Dirigir'.", this);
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

    [ContextMenu("Preencher componentes do STP automaticamente")]
    private void PreencherAutomaticamente()
    {
        componentesDesligadosAoDirigir.Clear();
        var encontrados = new List<string>();
        foreach (Behaviour componente in GetComponentsInChildren<Behaviour>(true))
        {
            if (componente == null || componente == this) continue;
            string nome = componente.GetType().Name;
            if (System.Array.IndexOf(nomesParaPreencherAutomaticamente, nome) < 0) continue;
            componentesDesligadosAoDirigir.Add(componente);
            encontrados.Add($"{nome} ({componente.gameObject.name})");
        }

        Debug.Log($"[MotoristaSTP] {encontrados.Count} componente(s) serão desligados ao dirigir: {string.Join(", ", encontrados)}", this);
#if UNITY_EDITOR
        if (!Application.isPlaying) UnityEditor.EditorUtility.SetDirty(this);
#endif
    }
}
