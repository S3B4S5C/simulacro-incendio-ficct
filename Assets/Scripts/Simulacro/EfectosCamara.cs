using UnityEngine;

// Hace que la cámara se sienta viva: se balancea al caminar (y suenan los pasos),
// se sacude con el derrumbe y la explosión, y abre un poco el campo de visión al correr.
// Va en la cámara, que cuelga de un pivote "Cabeza": el controlador mueve el pivote
// (mirar arriba/abajo, agacharse) y este script solo suma pequeños desplazamientos encima.
[RequireComponent(typeof(Camera))]
public class EfectosCamara : MonoBehaviour
{
    static EfectosCamara instancia;

    [SerializeField] ControladorPrimeraPersona controlador;

    [Header("Pasos")]
    [SerializeField] AudioSource fuentePasos;
    [SerializeField] AudioClip[] sonidosPasos;
    [SerializeField] float metrosPorPaso = 0.75f;

    [Header("Balanceo al caminar")]
    [SerializeField] float amplitudVertical = 0.04f;
    [SerializeField] float amplitudLateral = 0.025f;

    [Header("Campo de visión")]
    [SerializeField] float fovNormal = 70f;
    [SerializeField] float fovCorriendo = 77f;

    Camera camara;
    float fase;               // avanza con los metros recorridos: medio ciclo por paso
    int ultimoPaso;
    float intensidadBalanceo;
    float sacudida;           // de 0 a 2; baja sola con el tiempo
    float semilla;

    // Cualquier script puede sacudir la cámara: EfectosCamara.Sacudir(1f).
    public static void Sacudir(float intensidad)
    {
        if (instancia != null)
        {
            instancia.sacudida = Mathf.Max(instancia.sacudida, intensidad);
        }
    }

    // Sacude más cuanto más cerca está el jugador del origen (derrumbe, explosión).
    public static void SacudirDesde(Vector3 origen, float intensidad, float radio)
    {
        if (instancia == null)
        {
            return;
        }
        float cercania = Mathf.Clamp01(1f - Vector3.Distance(instancia.transform.position, origen) / radio);
        Sacudir(intensidad * Mathf.Sqrt(cercania));
    }

    void Awake()
    {
        instancia = this;
        camara = GetComponent<Camera>();
        semilla = Random.value * 100f;
    }

    void OnDestroy()
    {
        if (instancia == this)
        {
            instancia = null;
        }
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f)
        {
            return;   // en pausa no se mueve nada
        }

        float rapidez = controlador != null && controlador.enabled ? controlador.VelocidadHorizontal : 0f;
        bool enSuelo = controlador == null || controlador.EnSuelo;

        // ---------- Balanceo y pasos ----------
        float objetivo = enSuelo ? Mathf.Clamp01(rapidez / 3.2f) : 0f;
        intensidadBalanceo = Mathf.MoveTowards(intensidadBalanceo, objetivo, dt * 4f);
        if (enSuelo)
        {
            fase += rapidez * dt * Mathf.PI / metrosPorPaso;
        }
        int paso = Mathf.FloorToInt(fase / Mathf.PI);
        if (paso != ultimoPaso)
        {
            ultimoPaso = paso;
            if (intensidadBalanceo > 0.2f)
            {
                SonarPaso();
            }
        }
        // En cada pisada la cabeza baja; entre pisadas sube. De lado se mece una vez cada dos pasos.
        Vector3 balanceo = new Vector3(
            Mathf.Cos(fase) * amplitudLateral,
            (Mathf.Abs(Mathf.Sin(fase)) - 1f) * amplitudVertical,
            0f) * intensidadBalanceo;
        float inclinacion = Mathf.Cos(fase) * 0.7f * intensidadBalanceo;

        // ---------- Sacudida ----------
        sacudida = Mathf.MoveTowards(sacudida, 0f, dt * 1.2f);
        float fuerza = sacudida * sacudida;
        float t = Time.time * 22f;
        Vector3 temblor = new Vector3(Ruido(0, t), Ruido(10, t), 0f) * fuerza * 0.12f;
        Vector3 giroTemblor = new Vector3(Ruido(20, t), Ruido(30, t), Ruido(40, t)) * fuerza * 5f;

        transform.localPosition = balanceo + temblor;
        transform.localRotation = Quaternion.Euler(giroTemblor + new Vector3(0f, 0f, inclinacion));

        // ---------- Campo de visión ----------
        float fovObjetivo = controlador != null && controlador.Corriendo ? fovCorriendo : fovNormal;
        camara.fieldOfView = Mathf.Lerp(camara.fieldOfView, fovObjetivo, dt * 6f);
    }

    float Ruido(float desfase, float t)
    {
        return (Mathf.PerlinNoise(semilla + desfase, t) - 0.5f) * 2f;
    }

    void SonarPaso()
    {
        if (fuentePasos == null || sonidosPasos == null || sonidosPasos.Length == 0)
        {
            return;
        }
        bool agachado = controlador != null && controlador.Agachado;
        bool corriendo = controlador != null && controlador.Corriendo;
        fuentePasos.pitch = Random.Range(0.85f, 1.15f);
        float volumen = agachado ? 0.35f : corriendo ? 1f : 0.7f;
        fuentePasos.PlayOneShot(sonidosPasos[Random.Range(0, sonidosPasos.Length)], volumen);
    }
}
