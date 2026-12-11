using UnityEngine;
using UnityEngine.InputSystem;

// Busca con un SphereCast desde la cámara algo con lo que interactuar y lo usa con la tecla E.
public class InteraccionJugador : MonoBehaviour
{
    [SerializeField] Transform camara;
    [SerializeField] float alcance = 2.8f;
    [SerializeField] float radio = 0.35f;

    readonly RaycastHit[] impactos = new RaycastHit[16];

    // El HUD lee esto para mostrar "E - ...".
    public Interactuable Actual { get; private set; }

    void Update()
    {
        Actual = BuscarInteractuable();
        if (Actual != null && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            Actual.Interactuar(this);
        }
    }

    Interactuable BuscarInteractuable()
    {
        // SphereCastAll devuelve todo lo que toca la esfera; nos quedamos con lo más cercano
        // que sea interactuable. Así las zonas de humo (triggers grandes) no tapan nada.
        int cantidad = Physics.SphereCastNonAlloc(camara.position, radio, camara.forward, impactos, alcance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);

        Interactuable mejor = null;
        float mejorDistancia = float.MaxValue;
        for (int i = 0; i < cantidad; i++)
        {
            Interactuable candidato = impactos[i].collider.GetComponentInParent<Interactuable>();
            if (candidato == null || !candidato.PuedeInteractuar)
            {
                continue;
            }
            if (impactos[i].distance < mejorDistancia)
            {
                mejor = candidato;
                mejorDistancia = impactos[i].distance;
            }
        }
        return mejor;
    }
}
