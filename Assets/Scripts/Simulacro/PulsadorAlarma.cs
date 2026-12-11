using UnityEngine;

// Pulsador de alarma en la pared. Si el jugador lo activa, la alarma suena antes
// y todos empiezan a evacuar: es una de las misiones.
public class PulsadorAlarma : Interactuable
{
    [SerializeField] Transform boton;
    [SerializeField] Light luzAviso;

    public override string TextoAccion => "Activar el pulsador de alarma";

    public override bool PuedeInteractuar => GestorEmergencia.Instancia != null && !GestorEmergencia.Instancia.HayEmergencia;

    void Start()
    {
        if (luzAviso != null)
        {
            luzAviso.enabled = false;
        }
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.EmergenciaIniciada += Encender;
        }
    }

    void OnDestroy()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.EmergenciaIniciada -= Encender;
        }
    }

    public override void Interactuar(InteraccionJugador jugador)
    {
        if (!PuedeInteractuar)
        {
            return;
        }
        if (boton != null)
        {
            boton.localPosition += new Vector3(0f, 0f, 0.03f);   // el botón se hunde
        }
        GestorEmergencia.Instancia.ActivarPorPulsador();
        HUDSimulacro.Mensaje("¡Activaste la alarma! Todos empiezan a evacuar.");
    }

    void Encender()
    {
        if (luzAviso != null)
        {
            luzAviso.enabled = true;
        }
    }
}
