using UnityEngine;

// Fica no mesmo namespace dos exemplos do manual do STP (Interaction > Extension),
// para enxergar Interactable / ICharacter / IInteractable do mesmo jeito que eles.
namespace SurvivalTemplatePro
{
    /// <summary>
    /// Coloque no objeto do carro que tem o Collider que o raio de interação do STP acerta
    /// (ex.: a carroceria, ou um filho "Porta" com BoxCollider), numa layer que esteja no
    /// "Layer Mask" do Interaction Handler do Player.
    ///
    /// No Inspector, preencha "Interaction Text" (ex.: "Dirigir") e, se quiser,
    /// "Hold Duration" (segurar o botão por X segundos para entrar).
    /// </summary>
    public class VeiculoInteragivel : Interactable
    {
        [Tooltip("Se ficar vazio, procura o VeiculoSCC no objeto ou nos pais.")]
        [SerializeField] private VeiculoSCC veiculo;

        public override void OnInteract(ICharacter character)
        {
            base.OnInteract(character);

            if (veiculo == null) veiculo = GetComponentInParent<VeiculoSCC>();
            if (veiculo == null)
            {
                Debug.LogWarning("[VeiculoInteragivel] Nenhum VeiculoSCC no carro.", this);
                return;
            }

            // O Character do STP é um componente: a partir dele achamos o MotoristaSTP.
            Component personagem = character as Component;
            MotoristaSTP motorista = null;
            if (personagem != null)
            {
                motorista = personagem.GetComponentInParent<MotoristaSTP>();
                if (motorista == null) motorista = personagem.GetComponentInChildren<MotoristaSTP>();
            }

            if (motorista == null)
            {
                Debug.LogWarning("[VeiculoInteragivel] Adicione o MotoristaSTP no objeto raiz do Player do STP.", this);
                return;
            }

            motorista.EntrarNoVeiculo(veiculo);
        }

        /// <summary>Chamado pelo VeiculoSCC: carro ocupado não mostra "Dirigir".</summary>
        public void DefinirOcupado(bool ocupado)
        {
            ((IInteractable)this).InteractionEnabled = !ocupado;
        }
    }
}
