using UnityEngine;

/// <summary>
/// ÚNICO arquivo que mexe direto no código do Simple Car Controller (SCC).
///
/// Os nomes usados aqui vêm dos campos que o manual do SCC mostra no Inspector:
///   SCC_InputProcessor > Inputs > Throttle / Steer / Brake / Handbrake Input
///   SCC_InputProcessor > Receive Inputs From Input Manager
///   SCC_Camera         > Player Car
///   SCC_Dashboard      > Car
///
/// Se a sua versão do SCC usar outro nome, o erro de compilação aponta para cá:
/// abra o script do SCC, veja o nome certo e corrija só este arquivo.
/// </summary>
public static class AdaptadorSCC
{
    /// <summary>
    /// true  = o carro obedece só aos comandos enviados por <see cref="EnviarComandos"/>.
    /// false = o carro volta a ler o SCC_InputManager (teclado/gamepad globais do SCC).
    /// </summary>
    public static void DefinirControleExterno(SCC_InputProcessor processador, bool controleExterno)
    {
        if (processador == null) return;
        processador.receiveInputsFromInputManager = !controleExterno;
    }

    /// <summary>Valores: acelerador, freio e freio de mão de 0 a 1; direção de -1 a 1.</summary>
    public static void EnviarComandos(SCC_InputProcessor processador, float acelerador, float direcao, float freio, float freioDeMao)
    {
        if (processador == null) return;
        processador.inputs.throttleInput = acelerador;
        processador.inputs.steerInput = direcao;
        processador.inputs.brakeInput = freio;
        processador.inputs.handbrakeInput = freioDeMao;
    }

    public static void DefinirAlvoDaCamera(SCC_Camera camera, Transform alvo)
    {
        if (camera == null) return;
        camera.playerCar = alvo;
    }

    public static void DefinirCarroDoPainel(SCC_Dashboard painel, SCC_Drivetrain carro)
    {
        if (painel == null) return;
        painel.car = carro;
    }
}
