using PolymindGames;
using UnityEngine;

/// <summary>
/// Vai no MESMO objeto do componente Interactable do STP: um filho do carro chamado
/// "Porta", com um BoxCollider marcado como Is Trigger e um pouco para fora da lataria.
///
/// O Interactable do STP não deixa sobrescrever o OnInteract, mas avisa pelo evento
/// "Interacted". Este script escuta esse evento e coloca o jogador no carro.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Interactable))]
public class VeiculoInteragivel : MonoBehaviour
{
    [Tooltip("Se ficar vazio, procura o VeiculoSCC nos pais.")]
    [SerializeField] private VeiculoSCC veiculo;

    private Interactable interagivel;

    private Interactable Interagivel
    {
        get
        {
            if (interagivel == null) interagivel = GetComponent<Interactable>();
            return interagivel;
        }
    }

    private void Awake()
    {
        if (veiculo == null) veiculo = GetComponentInParent<VeiculoSCC>();
        if (string.IsNullOrEmpty(Interagivel.Title)) Interagivel.Title = "Dirigir";
    }

    private void OnEnable() => Interagivel.Interacted += AoInteragir;

    private void OnDisable() => Interagivel.Interacted -= AoInteragir;

    /// <summary>Chamado pelo VeiculoSCC: carro ocupado não aparece para interação.</summary>
    public void DefinirOcupado(bool ocupado)
    {
        // O InteractionEnabled do Interactable é o próprio "enabled" do componente.
        Interagivel.enabled = !ocupado;
    }

    private void AoInteragir(IInteractable origem, ICharacter personagem)
    {
        if (veiculo == null)
        {
            Debug.LogWarning("[VeiculoInteragivel] Nenhum VeiculoSCC nos pais deste objeto.", this);
            return;
        }
        if (personagem == null) return;

        MotoristaSTP motorista = personagem.transform.GetComponentInParent<MotoristaSTP>();
        if (motorista == null) motorista = personagem.transform.GetComponentInChildren<MotoristaSTP>();
        if (motorista == null)
        {
            Debug.LogWarning("[VeiculoInteragivel] Adicione o MotoristaSTP no objeto raiz do Player do STP.", this);
            return;
        }

        // Logo depois de sair (o mesmo toque em Interagir), não entra de novo.
        if (!motorista.PodeEntrar) return;

        // Tira o contorno (MaterialEffect) e o texto "Dirigir" da tela antes de entrar,
        // porque o InteractionHandler vai ser desligado e não vai fazer isso sozinho.
        Interagivel.OnHoverEnd(personagem);
        motorista.EntrarNoVeiculo(veiculo);
    }
}
