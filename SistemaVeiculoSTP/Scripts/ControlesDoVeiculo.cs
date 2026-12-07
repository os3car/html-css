using UnityEngine;
using UnityEngine.InputSystem;

// Vai no objeto raiz do carro, junto do VeiculoSCC. Fica DESLIGADO enquanto ninguém dirige
// (o VeiculoSCC liga e desliga sozinho).
//
// Lê ações do Input System e manda para o SCC. As ações já vêm com teclado (para testar no
// editor) e com caminhos de Gamepad, que são os que os seus OnScreenStick / OnScreenButton
// do HUD do carro devem usar no celular:
//
//   Volante (analógico) ...... OnScreenStick  -> <Gamepad>/leftStick
//   Virar à esquerda (botão) . OnScreenButton -> <Gamepad>/dpad/left
//   Virar à direita (botão) .. OnScreenButton -> <Gamepad>/dpad/right
//   Acelerar ................. OnScreenButton -> <Gamepad>/rightTrigger
//   Freio / ré ............... OnScreenButton -> <Gamepad>/leftTrigger
//   Freio de mão ............. OnScreenButton -> <Gamepad>/buttonEast
//   Sair do carro ............ OnScreenButton -> <Gamepad>/buttonNorth
//   Desvirar ................. OnScreenButton -> <Gamepad>/leftStickPress
//
// Dá para trocar qualquer binding no Inspector.
[DisallowMultipleComponent]
public class ControlesDoVeiculo : MonoBehaviour
{
    [Header("Ações")]
    [SerializeField] private InputAction direcao = new InputAction("Direcao", InputActionType.Value, expectedControlType: "Axis");
    [SerializeField] private InputAction acelerar = new InputAction("Acelerar", InputActionType.Value, expectedControlType: "Axis");
    [SerializeField] private InputAction frear = new InputAction("Frear", InputActionType.Value, expectedControlType: "Axis");
    [SerializeField] private InputAction freioDeMao = new InputAction("FreioDeMao", InputActionType.Button);
    [SerializeField] private InputAction sair = new InputAction("Sair", InputActionType.Button);
    [SerializeField] private InputAction desvirar = new InputAction("Desvirar", InputActionType.Button);

    [Header("Volante")]
    [Tooltip("Quão rápido o volante gira até o fim (por segundo). Deixa os botões de toque suaves.")]
    [SerializeField, Min(0.1f)] private float velocidadeVirar = 3f;
    [Tooltip("Quão rápido o volante volta ao centro quando você solta (por segundo).")]
    [SerializeField, Min(0.1f)] private float velocidadeRetorno = 5f;

    [Header("Proteção")]
    [Tooltip("Ignora 'Sair' logo depois de entrar, para o mesmo toque não te tirar do carro.")]
    [SerializeField, Min(0f)] private float atrasoParaPermitirSaida = 0.5f;

    private VeiculoSCC veiculo;
    private SCC_InputProcessor processador;
    private float direcaoAtual;
    private float horaQueLigou;
    private InputAction[] todasAsAcoes;

    private void Awake()
    {
        veiculo = GetComponent<VeiculoSCC>();
        processador = GetComponentInChildren<SCC_InputProcessor>(true);
        GarantirBindingsPadrao();
        todasAsAcoes = new[] { direcao, acelerar, frear, freioDeMao, sair, desvirar };
    }

    private void OnEnable()
    {
        horaQueLigou = Time.time;
        direcaoAtual = 0f;
        foreach (InputAction acao in todasAsAcoes) acao.Enable();
    }

    private void OnDisable()
    {
        foreach (InputAction acao in todasAsAcoes) acao.Disable();
    }

    private void Update()
    {
        if (veiculo == null) return;

        float alvo = Mathf.Clamp(direcao.ReadValue<float>(), -1f, 1f);
        float velocidade = Mathf.Approximately(alvo, 0f) ? velocidadeRetorno : velocidadeVirar;
        direcaoAtual = Mathf.MoveTowards(direcaoAtual, alvo, velocidade * Time.deltaTime);

        AdaptadorSCC.EnviarComandos(
            processador,
            Mathf.Clamp01(acelerar.ReadValue<float>()),
            direcaoAtual,
            Mathf.Clamp01(frear.ReadValue<float>()),
            freioDeMao.ReadValue<float>() > 0.5f ? 1f : 0f);

        if (desvirar.WasPressedThisFrame()) veiculo.Desvirar();

        if (Time.time - horaQueLigou >= atrasoParaPermitirSaida &&
            sair.WasPressedThisFrame() && veiculo.Motorista != null)
        {
            veiculo.Motorista.SairDoVeiculo();
        }
    }

    private void Reset() => GarantirBindingsPadrao();

    /// <summary>Só adiciona os bindings padrão em ações que estão sem nenhum.</summary>
    private void GarantirBindingsPadrao()
    {
        if (direcao.bindings.Count == 0)
        {
            direcao.AddBinding("<Gamepad>/leftStick/x");
            direcao.AddCompositeBinding("1DAxis").With("Negative", "<Gamepad>/dpad/left").With("Positive", "<Gamepad>/dpad/right");
            direcao.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/a").With("Positive", "<Keyboard>/d");
            direcao.AddCompositeBinding("1DAxis").With("Negative", "<Keyboard>/leftArrow").With("Positive", "<Keyboard>/rightArrow");
        }
        AdicionarSeVazia(acelerar, "<Gamepad>/rightTrigger", "<Keyboard>/w", "<Keyboard>/upArrow");
        AdicionarSeVazia(frear, "<Gamepad>/leftTrigger", "<Keyboard>/s", "<Keyboard>/downArrow");
        AdicionarSeVazia(freioDeMao, "<Gamepad>/buttonEast", "<Keyboard>/space");
        AdicionarSeVazia(sair, "<Gamepad>/buttonNorth", "<Keyboard>/f");
        AdicionarSeVazia(desvirar, "<Gamepad>/leftStickPress", "<Keyboard>/r");
    }

    private static void AdicionarSeVazia(InputAction acao, params string[] caminhos)
    {
        if (acao.bindings.Count > 0) return;
        foreach (string caminho in caminhos) acao.AddBinding(caminho);
    }
}
