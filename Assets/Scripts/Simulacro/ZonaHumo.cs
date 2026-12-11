using UnityEngine;

// Un volumen que se llena de humo con el tiempo (aulas, pasillos).
// Dentro, el jugador pierde vida: de pie respira el humo de arriba, agachado mucho menos.
public class ZonaHumo : MonoBehaviour
{
    [SerializeField] Vector3 tamano = new Vector3(6f, 3.5f, 3f);
    [SerializeField] float segundosHastaLlenarse = 45f;
    [Tooltip("Vida por segundo que quita de pie con el humo al máximo.")]
    [SerializeField] float danoMaximo = 6f;
    [SerializeField] ParticleSystem particulas;
    [SerializeField] float particulasMaximas = 14f;

    SaludJugador salud;
    float factorVelocidad = 1f;

    public bool Activa { get; private set; }
    public float Densidad { get; private set; }   // de 0 (limpio) a 1 (lleno de humo)

    void Start()
    {
        salud = FindAnyObjectByType<SaludJugador>();
        if (particulas != null)
        {
            ParticleSystem.EmissionModule emision = particulas.emission;
            emision.rateOverTime = 0f;
        }
    }

    // La propagación del fuego activa la zona; desde ahí el humo crece.
    public void Activar()
    {
        if (Activa)
        {
            return;
        }
        Activa = true;
        if (particulas != null)
        {
            particulas.Play();
        }
    }

    // La puerta cortafuego cerrada hace que se llene más lento.
    public void Frenar(float factor)
    {
        factorVelocidad = Mathf.Min(factorVelocidad, factor);
    }

    public bool Contiene(Vector3 posicion)
    {
        Vector3 local = posicion - transform.position;
        return Mathf.Abs(local.x) <= tamano.x / 2f
            && Mathf.Abs(local.y) <= tamano.y / 2f
            && Mathf.Abs(local.z) <= tamano.z / 2f;
    }

    void Update()
    {
        if (!Activa)
        {
            return;
        }

        Densidad = Mathf.Min(1f, Densidad + factorVelocidad * Time.deltaTime / segundosHastaLlenarse);

        if (particulas != null)
        {
            ParticleSystem.EmissionModule emision = particulas.emission;
            emision.rateOverTime = Densidad * particulasMaximas;
        }

        // Se mide en la posición de la cámara: si va agachado, SaludJugador reduce el daño.
        if (salud != null && salud.EstaVivo && Contiene(salud.transform.position + Vector3.up))
        {
            salud.RespirarHumo(danoMaximo * Densidad);
            HumoAmbiente.ReportarHumo(Densidad);
        }
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.4f, 0.4f, 0.4f, 0.5f);
        Gizmos.DrawWireCube(transform.position, tamano);
    }
}
