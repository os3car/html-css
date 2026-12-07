using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Vai num objeto da CENA que fica sempre ativo (ex.: a raiz do seu Canvas de HUD).
/// Troca o HUD a pé pelo HUD do carro quando qualquer MotoristaSTP entra ou sai,
/// sem precisar referenciar o Player (que o STP pode criar em tempo de execução).
///
/// Para um botão "Sair" feito com UI Button (em vez de OnScreenButton),
/// ligue o OnClick dele em <see cref="BotaoSair"/>.
/// </summary>
public class HUDDoVeiculo : MonoBehaviour
{
    [Tooltip("Controles de andar, pular, mirar, atirar, inventário...")]
    [SerializeField] private GameObject[] hudAPe;
    [Tooltip("Volante/setas, acelerar, frear, freio de mão, sair, desvirar.")]
    [SerializeField] private GameObject[] hudDoCarro;

    [Header("Eventos")]
    public UnityEvent aoEntrar;
    public UnityEvent aoSair;
    [Tooltip("Recebe o motivo de não poder sair. Ligue no seu aviso/toast.")]
    public UnityEvent<string> aoRecusarSaida;

    private MotoristaSTP motoristaAtual;

    private void Awake() => Mostrar(dirigindo: false);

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

    public void BotaoSair()
    {
        if (motoristaAtual != null) motoristaAtual.SairDoVeiculo();
    }

    private void Entrou(MotoristaSTP motorista)
    {
        motoristaAtual = motorista;
        Mostrar(dirigindo: true);
        aoEntrar?.Invoke();
    }

    private void Saiu(MotoristaSTP motorista)
    {
        motoristaAtual = null;
        Mostrar(dirigindo: false);
        aoSair?.Invoke();
    }

    private void SaidaRecusada(MotoristaSTP motorista, string motivo) => aoRecusarSaida?.Invoke(motivo);

    private void Mostrar(bool dirigindo)
    {
        DefinirAtivos(hudAPe, !dirigindo);
        DefinirAtivos(hudDoCarro, dirigindo);
    }

    private static void DefinirAtivos(GameObject[] objetos, bool ativo)
    {
        if (objetos == null) return;
        foreach (GameObject objeto in objetos) if (objeto != null) objeto.SetActive(ativo);
    }
}
