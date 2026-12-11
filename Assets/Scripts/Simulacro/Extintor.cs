using UnityEngine;

// El extintor colgado en la pared. Con E el jugador lo toma y queda en su mano.
public class Extintor : Interactuable
{
    public override string TextoAccion => "Tomar el extintor";

    public override void Interactuar(InteraccionJugador jugador)
    {
        UsoExtintor uso = jugador.GetComponent<UsoExtintor>();
        if (uso == null)
        {
            return;
        }
        uso.Equipar();
        HUDSimulacro.Mensaje("Tomaste el extintor. Mantén el clic izquierdo apuntando a la base de un fuego pequeño.");
        gameObject.SetActive(false);
    }
}
