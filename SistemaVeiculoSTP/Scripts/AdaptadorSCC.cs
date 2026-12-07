using UnityEngine;

/// <summary>
/// ÚNICO arquivo que mexe direto no código do Simple Car Controller (SCC).
///
/// Conferido com o código do SCC (versão 2023): SCC_InputProcessor, SCC_Inputs,
/// SCC_InputManager, SCC_Drivetrain e SCC_Camera.
/// Ainda não conferido: o campo "car" do SCC_Dashboard (veio do Inspector no manual).
/// </summary>
public static class AdaptadorSCC
{
    /// <summary>
    /// Tira o carro do SCC_InputManager (teclado/gamepad globais do SCC) e zera os comandos.
    /// </summary>
    public static void AssumirComandos(SCC_InputProcessor processador)
    {
        if (processador == null) return;
        processador.receiveInputsFromInputManager = false;

        // Objeto novo de propósito: com "Smooth Inputs" desligado, o SCC faz
        // "inputs = SCC_InputManager.Instance.inputs", e o carro passa a COMPARTILHAR o objeto
        // de outro. Com um objeto só dele, nenhum carro estacionado anda junto com o seu.
        processador.inputs = new SCC_Inputs();
    }

    /// <summary>
    /// Comandos de quem está dirigindo, uma vez por frame. Usa o OverrideInputs do SCC,
    /// que respeita "Smooth Inputs" e "Smoothing Factor" do SCC_InputProcessor.
    /// </summary>
    public static void EnviarComandos(SCC_InputProcessor processador, SCC_Inputs comandos)
    {
        if (processador == null) return;
        processador.OverrideInputs(comandos);
    }

    /// <summary>
    /// Carro sem motorista: zera tudo na hora (sem suavização), com ou sem freio de mão.
    /// </summary>
    public static void Estacionar(SCC_InputProcessor processador, float freioDeMao)
    {
        if (processador == null) return;
        processador.receiveInputsFromInputManager = false;
        processador.inputs = new SCC_Inputs { handbrakeInput = freioDeMao };
    }

    public static void DefinirAlvoDaCamera(SCC_Camera camera, Transform alvo)
    {
        if (camera == null) return;
        camera.playerCar = alvo;
        if (alvo == null) return;

        // Já começa atrás do carro (mesma conta do LateUpdate do SCC_Camera), em vez de
        // girar a partir de onde a câmera parou da última vez.
        Quaternion giro = Quaternion.Euler(0f, alvo.eulerAngles.y, 0f);
        camera.transform.position = alvo.position + Vector3.up * camera.height + giro * new Vector3(0f, 0f, -camera.distance);
        camera.transform.LookAt(alvo.position + camera.lookAtOffset);
    }

    public static void DefinirCarroDoPainel(SCC_Dashboard painel, SCC_Drivetrain carro)
    {
        if (painel == null) return;
        painel.car = carro;
    }
}
