using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Vai na raiz do Canvas do HUD (pode ser dentro do prefab STP_UI_Player).
///
/// - Troca o HUD a pé pelo HUD do carro quando o jogador entra ou sai.
/// - Mostra o botão Entrar só quando há um carro livre perto.
/// - Tem <see cref="BotaoEntrar"/> e <see cref="BotaoSair"/> para o OnClick de UI Buttons.
///
/// Não precisa referenciar o Player (que o STP cria em tempo de execução): usa os eventos
/// estáticos do MotoristaSTP e do InputDoVeiculo.
/// </summary>
public class HUDDoVeiculo : MonoBehaviour
{
    [Tooltip("Controles de andar, pular, mirar, atirar, inventário...")]
    [SerializeField] private GameObject[] hudAPe;
    [Tooltip("Volante/setas, acelerar, frear, freio de mão, sair, desvirar.")]
    [SerializeField] private GameObject[] hudDoCarro;
    [Tooltip("Botão Entrar. Só aparece a pé e com um carro livre perto.")]
    [SerializeField] private GameObject botaoEntrar;

    [Header("Eventos")]
    public UnityEvent aoEntrar;
    public UnityEvent aoSair;
    [Tooltip("Recebe o motivo de não poder sair. Ligue no seu aviso/toast.")]
    public UnityEvent<string> aoRecusarSaida;

    private MotoristaSTP motoristaAtual;
    private bool temVeiculoPerto;

    private void Awake() => Mostrar(dirigindo: false);

    private void OnEnable()
    {
        MotoristaSTP.AoEntrarEmVeiculo += Entrou;
        MotoristaSTP.AoSairDeVeiculo += Saiu;
        MotoristaSTP.AoRecusarSaidaDeVeiculo += SaidaRecusada;
        InputDoVeiculo.AoMudarVeiculoProximo += VeiculoProximoMudou;

        // Se o HUD foi ligado depois, pega o estado atual.
        InputDoVeiculo jogador = InputDoVeiculo.Atual;
        temVeiculoPerto = jogador != null && jogador.VeiculoProximo != null;
        if (jogador != null && jogador.Motorista.EstaDirigindo) motoristaAtual = jogador.Motorista;
        Mostrar(dirigindo: motoristaAtual != null);
    }

    private void OnDisable()
    {
        MotoristaSTP.AoEntrarEmVeiculo -= Entrou;
        MotoristaSTP.AoSairDeVeiculo -= Saiu;
        MotoristaSTP.AoRecusarSaidaDeVeiculo -= SaidaRecusada;
        InputDoVeiculo.AoMudarVeiculoProximo -= VeiculoProximoMudou;
    }

    /// <summary>Ligue no OnClick do UI Button "Entrar".</summary>
    public void BotaoEntrar()
    {
        if (InputDoVeiculo.Atual != null) InputDoVeiculo.Atual.EntrarNoVeiculoProximo();
    }

    /// <summary>Ligue no OnClick do UI Button "Sair".</summary>
    public void BotaoSair()
    {
        if (InputDoVeiculo.Atual != null) InputDoVeiculo.Atual.SairDoVeiculo();
        else if (motoristaAtual != null) motoristaAtual.SairDoVeiculo();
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

    private void VeiculoProximoMudou(InputDoVeiculo jogador, VeiculoSCC veiculo)
    {
        temVeiculoPerto = veiculo != null;
        if (botaoEntrar != null) botaoEntrar.SetActive(temVeiculoPerto && motoristaAtual == null);
    }

    private void SaidaRecusada(MotoristaSTP motorista, string motivo) => aoRecusarSaida?.Invoke(motivo);

    private void Mostrar(bool dirigindo)
    {
        DefinirAtivos(hudAPe, !dirigindo);
        DefinirAtivos(hudDoCarro, dirigindo);
        if (botaoEntrar != null) botaoEntrar.SetActive(!dirigindo && temVeiculoPerto);
    }

    private static void DefinirAtivos(GameObject[] objetos, bool ativo)
    {
        if (objetos == null) return;
        foreach (GameObject objeto in objetos) if (objeto != null) objeto.SetActive(ativo);
    }
}
