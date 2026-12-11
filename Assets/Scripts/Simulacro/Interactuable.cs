using UnityEngine;

// Todo lo que el jugador puede usar con la tecla E: personas, pulsadores, puertas, el extintor.
public abstract class Interactuable : MonoBehaviour
{
    // Texto que aparece en pantalla: "E - " + TextoAccion.
    public abstract string TextoAccion { get; }

    // Por ejemplo, un pulsador ya activado no se puede volver a usar.
    public virtual bool PuedeInteractuar => true;

    public abstract void Interactuar(InteraccionJugador jugador);
}
