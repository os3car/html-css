using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;

/// <summary>
/// Vai no Canvas NOVO do carro: um Canvas próprio na cena, fora da UI do STP.
///
/// A pé: este canvas fica oculto.
/// Ao entrar no carro: oculta o canvas do player (a UI que o STP cria ao dar Play) e mostra este.
/// Ao sair: volta tudo como estava.
///
/// "Ocultar" aqui é desligar os componentes Canvas, os raycasters (o toque) e os
/// OnScreenStick/OnScreenButton. Os objetos continuam ativos: os scripts do STP seguem rodando
/// e o EventSystem, que pode estar dentro da UI do STP, continua funcionando para este canvas.
/// Desligar os OnScreenStick/OnScreenButton também solta o analógico de andar, caso o
/// jogador ainda esteja com o dedo nele na hora de entrar.
///
/// A troca sempre MOSTRA o canvas novo antes de OCULTAR o antigo. Os botões da tela dos dois
/// canvas apertam o mesmo controle virtual (o "Gamepad" da tela). O Input System apaga esse
/// controle quando o último botão que usa ele é desligado e cria outro quando um botão liga.
/// Trocando nessa ordem, ele nunca fica sem botões: o mesmo controle virtual serve o jogo
/// inteiro, e o que estava ligado nele (as ações do STP, scripts do HUD) continua ligado.
/// </summary>
[DisallowMultipleComponent]
public class CanvasDoCarro : MonoBehaviour
{
    [Header("Canvas do player")]
    [Tooltip("Nome do objeto da UI que o STP cria ao dar Play (aparece como 'STP_UI_Player(Clone)'). " +
             "Tudo que estiver dentro dele some enquanto o jogador dirige.")]
    [SerializeField] private string[] nomesDaUIDoPlayer = { "STP_UI_Player" };

    [Tooltip("Outros canvas da cena que também devem sumir enquanto o jogador dirige (opcional).")]
    [SerializeField] private GameObject[] outrosCanvasParaOcultar;

    [Header("Eventos")]
    [Tooltip("Recebe o motivo de não poder sair (ex.: \"Diminua a velocidade para sair.\"). Ligue num texto de aviso.")]
    public UnityEvent<string> aoRecusarSaida;

    private readonly List<Behaviour> desligadosNoCarro = new List<Behaviour>();
    private readonly List<Behaviour> desligadosNoPlayer = new List<Behaviour>();
    private MotoristaSTP motoristaAtual;

    private void Awake() => Ocultar(gameObject, desligadosNoCarro, pularEsteCanvas: false);

    private void OnEnable()
    {
        MotoristaSTP.AoEntrarEmVeiculo += Entrou;
        MotoristaSTP.AoSairDeVeiculo += Saiu;
        MotoristaSTP.AoRecusarSaidaDeVeiculo += SaidaRecusada;
    }

    private void OnDisable()
    {
        MotoristaSTP.AoEntrarEmVeiculo -= Entrou;
        MotoristaSTP.AoSairDeVeiculo -= Saiu;
        MotoristaSTP.AoRecusarSaidaDeVeiculo -= SaidaRecusada;
    }

    /// <summary>Ligue no On Click do UI Button "Sair" deste canvas.</summary>
    public void BotaoSair()
    {
        if (motoristaAtual != null) motoristaAtual.SairDoVeiculo();
    }

    private void Entrou(MotoristaSTP motorista)
    {
        motoristaAtual = motorista;

        // Primeiro mostra este canvas, depois oculta o do player (veja o resumo no topo).
        int mostrados = desligadosNoCarro.Count;
        Mostrar(desligadosNoCarro);

        // Sem Clear: o que já está oculto fica guardado, e só o que ainda está ligado entra na lista.
        foreach (GameObject ui in AcharUIsDoPlayer())
            Ocultar(ui, desligadosNoPlayer, pularEsteCanvas: true);

        Debug.Log($"[CanvasDoCarro] Canvas do carro na tela ({mostrados} componente(s) ligados). " +
                  $"Componentes da UI do player ocultos: {desligadosNoPlayer.Count}.", this);
    }

    private void Saiu(MotoristaSTP motorista)
    {
        motoristaAtual = null;

        // Primeiro volta a UI do player, depois oculta este canvas (veja o resumo no topo).
        int devolvidos = desligadosNoPlayer.Count;
        Mostrar(desligadosNoPlayer);
        Ocultar(gameObject, desligadosNoCarro, pularEsteCanvas: false);

        Debug.Log($"[CanvasDoCarro] UI do player de volta ({devolvidos} componente(s) religados). " +
                  $"Canvas do carro oculto ({desligadosNoCarro.Count} componente(s) desligados).", this);
    }

    private void SaidaRecusada(MotoristaSTP motorista, string motivo) => aoRecusarSaida?.Invoke(motivo);

    // ---------------------------------------------------------------- ocultar / mostrar

    private void Ocultar(GameObject raiz, List<Behaviour> guardados, bool pularEsteCanvas)
    {
        if (raiz == null) return;
        DesligarTodos<Canvas>(raiz, guardados, pularEsteCanvas);
        DesligarTodos<BaseRaycaster>(raiz, guardados, pularEsteCanvas);
        DesligarTodos<OnScreenControl>(raiz, guardados, pularEsteCanvas);
    }

    private void DesligarTodos<T>(GameObject raiz, List<Behaviour> guardados, bool pularEsteCanvas) where T : Behaviour
    {
        foreach (T componente in raiz.GetComponentsInChildren<T>(true))
        {
            if (!componente.enabled) continue;
            // Se este canvas estiver dentro da UI do STP, ele não pode sumir junto.
            if (pularEsteCanvas && componente.transform.IsChildOf(transform)) continue;
            componente.enabled = false;
            guardados.Add(componente);
        }
    }

    private static void Mostrar(List<Behaviour> guardados)
    {
        foreach (Behaviour componente in guardados) if (componente != null) componente.enabled = true;
        guardados.Clear();
    }

    // ---------------------------------------------------------------- achar a UI do player

    private List<GameObject> AcharUIsDoPlayer()
    {
        var uis = new List<GameObject>();

        // A UI do STP é criada ao dar Play, então é procurada na hora de entrar no carro.
        foreach (Canvas canvas in AcharTodosOsCanvas())
        {
            Transform ui = AncestralComNome(canvas.transform);
            if (ui != null && !uis.Contains(ui.gameObject)) uis.Add(ui.gameObject);
        }

        if (outrosCanvasParaOcultar != null)
            foreach (GameObject outro in outrosCanvasParaOcultar)
                if (outro != null && !uis.Contains(outro)) uis.Add(outro);

        if (uis.Count == 0)
            Debug.LogWarning("[CanvasDoCarro] Não achei o canvas do player. Confira o nome em 'Nomes Da UI Do Player' " +
                             "(é o nome do objeto da UI do STP na Hierarchy durante o Play) ou use 'Outros Canvas Para Ocultar'.", this);
        return uis;
    }

    private Transform AncestralComNome(Transform atual)
    {
        for (; atual != null; atual = atual.parent)
        {
            foreach (string nome in nomesDaUIDoPlayer)
                if (!string.IsNullOrEmpty(nome) && atual.name.StartsWith(nome, System.StringComparison.Ordinal))
                    return atual;
        }
        return null;
    }

    private static Canvas[] AcharTodosOsCanvas()
    {
#if UNITY_6000_6_OR_NEWER
        return FindObjectsByType<Canvas>(FindObjectsInactive.Include);
#elif UNITY_2022_2_OR_NEWER
        return FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
#else
        return FindObjectsOfType<Canvas>(true);
#endif
    }
}
