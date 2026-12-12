using System.Collections;
using UnityEngine;

// La llave de paso del gas del laboratorio, en el pasillo del piso 2.
// Con E se cierra (el volante gira): el cilindro de gas ya no puede explotar.
public class ValvulaGas : Interactuable
{
    [SerializeField] Transform volante;
    [SerializeField] AudioSource sonido;

    public bool Cerrada { get; private set; }

    public override string TextoAccion => "Cerrar la llave de paso del gas";
    public override bool PuedeInteractuar => !Cerrada;

    public override void Interactuar(InteraccionJugador jugador)
    {
        if (Cerrada)
        {
            return;
        }
        Cerrada = true;
        if (sonido != null) sonido.Play();
        StartCoroutine(Girar());
        HUDSimulacro.Mensaje("Cerraste la llave de gas: el cilindro del laboratorio ya no explotará.", 5f);
    }

    IEnumerator Girar()
    {
        // Tres vueltas del volante en un segundo y medio.
        for (float t = 0f; t < 1.5f; t += Time.deltaTime)
        {
            if (volante != null)
            {
                volante.Rotate(0f, 720f * Time.deltaTime, 0f, Space.Self);
            }
            yield return null;
        }
    }
}
