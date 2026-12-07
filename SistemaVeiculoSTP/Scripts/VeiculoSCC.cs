using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Vai no objeto raiz do carro (o mesmo do SCC_Drivetrain e do Rigidbody).
/// Guarda quem está dirigindo, recebe os comandos do InputDoVeiculo (que fica no Player),
/// acha um lugar livre para o jogador sair e, para economizar CPU no celular, "congela" carros parados.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public class VeiculoSCC : MonoBehaviour
{
    [Header("Referências (se ficarem vazias, são achadas sozinhas)")]
    [SerializeField] private SCC_Drivetrain drivetrain;
    [SerializeField] private SCC_InputProcessor processadorDeEntrada;

    [Header("Motorista")]
    [Tooltip("Ponto onde o jogador fica enquanto dirige. Ele fica invisível, mas a posição acompanha o carro (inimigos, salvamento etc.).")]
    [SerializeField] private Transform assentoMotorista;
    [Tooltip("Pontos ao lado das portas. Servem para sair (testados em ordem; se todos estiverem bloqueados, testa esquerda, direita, trás e frente) " +
             "e para entrar (o botão Entrar aparece perto de qualquer um deles).")]
    [SerializeField] private Transform[] pontosDeSaida;

    [Header("Ao estacionar (quando o jogador sai)")]
    [SerializeField] private bool puxarFreioDeMaoAoSair = true;
    [Tooltip("Muta os AudioSources do carro enquanto ninguém dirige (motor 'desligado').")]
    [SerializeField] private bool desligarSomAoSair = true;

    [Header("Otimização mobile")]
    [Tooltip("Quando ninguém dirige e o carro fica parado, congela a física (kinematic) e desliga os scripts SCC_ e as WheelColliders. Volta sozinho quando alguém entra.")]
    [SerializeField] private bool modoEconomiaQuandoParado = true;
    [SerializeField, Min(0.5f)] private float segundosParadoParaEconomizar = 3f;

    [Header("Desvirar")]
    [SerializeField] private float velocidadeMaximaParaDesvirarKmh = 10f;
    [SerializeField] private float alturaAoDesvirar = 1.5f;

    /// <summary>Todos os carros ativos na cena (o InputDoVeiculo procura o mais perto aqui, sem física).</summary>
    public static IReadOnlyList<VeiculoSCC> Todos => todos;
    private static readonly List<VeiculoSCC> todos = new List<VeiculoSCC>();

    public MotoristaSTP Motorista { get; private set; }
    public bool EstaSendoDirigido => Motorista != null;
    public bool EmModoEconomia { get; private set; }
    public SCC_Drivetrain Drivetrain => drivetrain;
    public Transform AssentoMotorista => assentoMotorista != null ? assentoMotorista : transform;
    public float VelocidadeKmh => VelocidadeLinear.magnitude * 3.6f;

    private Rigidbody corpo;
    private float tempoParado;
    private CollisionDetectionMode modoDeColisaoOriginal;
    private VeiculoInteragivel[] interagiveis;
    private readonly List<Behaviour> scriptsSCC = new List<Behaviour>();
    private readonly List<WheelCollider> rodas = new List<WheelCollider>();
    private readonly List<AudioSource> sons = new List<AudioSource>();
    private static bool aplicacaoFechando;

    private Vector3 VelocidadeLinear
    {
        get
        {
#if UNITY_6000_0_OR_NEWER
            return corpo.linearVelocity;
#else
            return corpo.velocity;
#endif
        }
        set
        {
#if UNITY_6000_0_OR_NEWER
            corpo.linearVelocity = value;
#else
            corpo.velocity = value;
#endif
        }
    }

    private void Awake()
    {
        corpo = GetComponent<Rigidbody>();
        if (drivetrain == null) drivetrain = GetComponentInChildren<SCC_Drivetrain>(true);
        if (processadorDeEntrada == null) processadorDeEntrada = GetComponentInChildren<SCC_InputProcessor>(true);
        interagiveis = GetComponentsInChildren<VeiculoInteragivel>(true);

        foreach (Behaviour script in GetComponentsInChildren<Behaviour>(true))
        {
            if (script != null && script.GetType().Name.StartsWith("SCC_", System.StringComparison.Ordinal))
                scriptsSCC.Add(script);
        }
        GetComponentsInChildren(true, rodas);

        // Nenhum carro escuta o teclado/gamepad do SCC sozinho: só o carro em que o jogador entrar.
        // Sem isso, TODOS os carros do mapa andariam juntos quando você apertasse acelerar.
        AdaptadorSCC.Estacionar(processadorDeEntrada, puxarFreioDeMaoAoSair ? 1f : 0f);
    }

    private void OnEnable()
    {
        if (!todos.Contains(this)) todos.Add(this);
    }

    private IEnumerator Start()
    {
        // Espera 1 frame para o SCC_Audio criar os AudioSources dele antes de mutar.
        yield return null;
        if (!EstaSendoDirigido && desligarSomAoSair) DefinirSom(false);
    }

    private void Update()
    {
        if (!modoEconomiaQuandoParado || EstaSendoDirigido || EmModoEconomia) return;

        bool parado = VelocidadeKmh < 0.5f && corpo.angularVelocity.sqrMagnitude < 0.01f;
        tempoParado = parado ? tempoParado + Time.deltaTime : 0f;
        if (tempoParado >= segundosParadoParaEconomizar) EntrarModoEconomia();
    }

    private void OnApplicationQuit() => aplicacaoFechando = true;

    // Zera o estático mesmo com "Enter Play Mode Options" (sem recarregar o domínio).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ReiniciarEstaticos()
    {
        aplicacaoFechando = false;
        todos.Clear();
    }

    private void OnDisable()
    {
        todos.Remove(this);

        // Se o carro for desligado/destruído com alguém dentro, tira o jogador.
        if (Motorista != null && !aplicacaoFechando && gameObject.scene.isLoaded)
            Motorista.SairDoVeiculoForcado();
    }

    // ---------------------------------------------------------------- chamado pelo MotoristaSTP

    public void AssumirControle(MotoristaSTP novoMotorista)
    {
        Motorista = novoMotorista;
        SairModoEconomia();
        AdaptadorSCC.AssumirComandos(processadorDeEntrada);
        if (desligarSomAoSair) DefinirSom(true);
        DefinirInteracaoHabilitada(false);
    }

    /// <summary>Chamado pelo InputDoVeiculo a cada frame enquanto alguém dirige este carro.</summary>
    public void ReceberComandos(SCC_Inputs comandos)
    {
        if (EstaSendoDirigido) AdaptadorSCC.EnviarComandos(processadorDeEntrada, comandos);
    }

    public void Estacionar()
    {
        Motorista = null;
        AdaptadorSCC.Estacionar(processadorDeEntrada, puxarFreioDeMaoAoSair ? 1f : 0f);
        if (desligarSomAoSair) DefinirSom(false);
        DefinirInteracaoHabilitada(true);
        tempoParado = 0f;
    }

    /// <summary>
    /// Procura um lugar com chão e sem obstáculos para uma cápsula do tamanho do jogador.
    /// <paramref name="pe"/> é o ponto no chão onde ficam os pés.
    /// </summary>
    public bool TentarEncontrarPontoDeSaida(float raio, float altura, LayerMask obstaculos, out Vector3 pe, out Quaternion rotacao)
    {
        Quaternion giroDoCarro = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        rotacao = giroDoCarro;

        if (pontosDeSaida != null)
        {
            foreach (Transform ponto in pontosDeSaida)
            {
                if (ponto != null && PontoLivre(ponto.position, raio, altura, obstaculos, out pe)) return true;
            }
        }

        // Plano B: esquerda, direita, trás e frente do carro.
        Vector3[] direcoes = { Vector3.left * 2f, Vector3.right * 2f, Vector3.back * 3.5f, Vector3.forward * 3.5f };
        foreach (Vector3 direcao in direcoes)
        {
            if (PontoLivre(transform.position + giroDoCarro * direcao, raio, altura, obstaculos, out pe)) return true;
        }

        pe = transform.position;
        return false;
    }

    /// <summary>Distância (m) até a porta mais perto (os pontos de saída). Sem pontos, usa o centro do carro.</summary>
    public float DistanciaAteAPorta(Vector3 posicao)
    {
        float menor = float.MaxValue;
        if (pontosDeSaida != null)
        {
            foreach (Transform ponto in pontosDeSaida)
                if (ponto != null) menor = Mathf.Min(menor, (ponto.position - posicao).sqrMagnitude);
        }
        if (menor == float.MaxValue) menor = (transform.position - posicao).sqrMagnitude;
        return Mathf.Sqrt(menor);
    }

    /// <summary>Coloca o carro de pé se ele estiver capotado e quase parado.</summary>
    public bool Desvirar()
    {
        if (VelocidadeKmh > velocidadeMaximaParaDesvirarKmh) return false;
        if (Vector3.Dot(transform.up, Vector3.up) > 0.5f) return false; // já está de pé

        SairModoEconomia();
        VelocidadeLinear = Vector3.zero;
        corpo.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(
            transform.position + Vector3.up * alturaAoDesvirar,
            Quaternion.Euler(0f, transform.eulerAngles.y, 0f));
        return true;
    }

    // ---------------------------------------------------------------- interno

    private bool PontoLivre(Vector3 ponto, float raio, float altura, LayerMask obstaculos, out Vector3 pe)
    {
        pe = ponto;

        // Precisa ter chão logo abaixo (evita soltar o jogador num barranco).
        Vector3 origem = ponto + Vector3.up;
        if (!Physics.Raycast(origem, Vector3.down, out RaycastHit chao, 3f, obstaculos, QueryTriggerInteraction.Ignore))
            return false;
        if (chao.rigidbody == corpo) return false; // acertou o próprio carro (ex.: retrovisor)

        pe = chao.point;
        Vector3 baixo = pe + Vector3.up * (raio + 0.05f);
        Vector3 cima = pe + Vector3.up * Mathf.Max(raio + 0.05f, altura - raio);
        return !Physics.CheckCapsule(baixo, cima, raio, obstaculos, QueryTriggerInteraction.Ignore);
    }

    private void EntrarModoEconomia()
    {
        EmModoEconomia = true;
        foreach (Behaviour script in scriptsSCC) if (script != null) script.enabled = false;
        foreach (WheelCollider roda in rodas) if (roda != null) roda.enabled = false;

        // Corpo kinematic não aceita CCD contínuo: troca para o especulativo enquanto congelado.
        modoDeColisaoOriginal = corpo.collisionDetectionMode;
        if (modoDeColisaoOriginal == CollisionDetectionMode.Continuous ||
            modoDeColisaoOriginal == CollisionDetectionMode.ContinuousDynamic)
            corpo.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        corpo.isKinematic = true;
    }

    private void SairModoEconomia()
    {
        tempoParado = 0f;
        if (!EmModoEconomia) return;
        EmModoEconomia = false;

        corpo.isKinematic = false;
        corpo.collisionDetectionMode = modoDeColisaoOriginal;
        foreach (WheelCollider roda in rodas) if (roda != null) roda.enabled = true;
        foreach (Behaviour script in scriptsSCC) if (script != null) script.enabled = true;
        corpo.WakeUp();
    }

    private void DefinirSom(bool ligado)
    {
        GetComponentsInChildren(true, sons);
        foreach (AudioSource som in sons) som.mute = !ligado;
    }

    private void DefinirInteracaoHabilitada(bool habilitada)
    {
        foreach (VeiculoInteragivel interagivel in interagiveis)
            if (interagivel != null) interagivel.DefinirOcupado(!habilitada);
    }

#if UNITY_EDITOR
    private void Reset()
    {
        // Cria os pontos padrão quando o componente é adicionado. Ajuste-os na cena.
        assentoMotorista = CriarFilho("AssentoMotorista", new Vector3(-0.4f, 0.6f, 0f));
        pontosDeSaida = new[]
        {
            CriarFilho("SaidaEsquerda", new Vector3(-1.6f, 0f, 0f)),
            CriarFilho("SaidaDireita", new Vector3(1.6f, 0f, 0f)),
        };
    }

    private Transform CriarFilho(string nome, Vector3 posicaoLocal)
    {
        Transform existente = transform.Find(nome);
        if (existente != null) return existente;
        Transform filho = new GameObject(nome).transform;
        filho.SetParent(transform, false);
        filho.localPosition = posicaoLocal;
        return filho;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        if (assentoMotorista != null) Gizmos.DrawWireSphere(assentoMotorista.position, 0.25f);
        Gizmos.color = Color.green;
        if (pontosDeSaida == null) return;
        foreach (Transform ponto in pontosDeSaida)
            if (ponto != null) Gizmos.DrawWireSphere(ponto.position + Vector3.up * 0.9f, 0.35f);
    }
#endif
}
