using System.Collections;
using UnityEngine;

// La puerta del laboratorio. Cerrarla frena el humo: las zonas de humo protegidas
// se llenan más lento y el fuego no se propaga por ese lado.
public class PuertaCortafuego : Interactuable
{
    [SerializeField] Transform bisagra;
    [SerializeField] float anguloAbierta = -100f;
    [SerializeField] float segundosParaCerrar = 0.8f;
    [SerializeField] ZonaHumo[] zonasProtegidas;
    [SerializeField] float factorHumoConPuertaCerrada = 0.3f;

    public bool Cerrada { get; private set; }

    public override string TextoAccion => "Cerrar la puerta para frenar el humo";
    public override bool PuedeInteractuar => !Cerrada;

    void Start()
    {
        bisagra.localRotation = Quaternion.Euler(0f, anguloAbierta, 0f);
    }

    public override void Interactuar(InteraccionJugador jugador)
    {
        if (Cerrada)
        {
            return;
        }
        Cerrada = true;
        StartCoroutine(Cerrar());
        foreach (ZonaHumo zona in zonasProtegidas)
        {
            if (zona != null)
            {
                zona.Frenar(factorHumoConPuertaCerrada);
            }
        }
        HUDSimulacro.Mensaje("Cerraste la puerta del laboratorio: el humo avanzará más lento.");
    }

    IEnumerator Cerrar()
    {
        Quaternion inicio = bisagra.localRotation;
        Quaternion fin = Quaternion.identity;
        for (float t = 0f; t < 1f; t += Time.deltaTime / segundosParaCerrar)
        {
            bisagra.localRotation = Quaternion.Slerp(inicio, fin, t);
            yield return null;
        }
        bisagra.localRotation = fin;
    }
}
