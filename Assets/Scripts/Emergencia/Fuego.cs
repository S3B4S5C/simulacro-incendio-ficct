using System;
using UnityEngine;
using UnityEngine.AI;

// Un foco de fuego. Está apagado hasta que empieza la emergencia (o lo enciende la propagación).
// Encendido, quema al jugador que entra en su zona.
// Un fuego pequeño se apaga con el extintor; si nadie lo apaga, crece y se vuelve grande.
// Un fuego grande no se puede apagar y bloquea el paso de las personas (NavMeshObstacle con carve).
public class Fuego : MonoBehaviour
{
    [Header("Partes del fuego")]
    [SerializeField] ParticleSystem llamas;
    [SerializeField] ParticleSystem humo;
    [SerializeField] Light luz;
    [SerializeField] AudioSource sonido;
    [SerializeField] ParticleSystem chispas;        // opcional: brasas que suben
    [SerializeField] ParticleSystem vapor;          // opcional: nube blanca al echarle el extintor
    [SerializeField] GameObject marcaQuemadura;     // opcional: el suelo quemado que queda

    [Header("Luz")]
    [SerializeField] float intensidadLuz = 3f;
    [SerializeField] float velocidadParpadeo = 8f;

    [Header("Tamaño y crecimiento")]
    [SerializeField] bool empiezaGrande;
    [Tooltip("Segundos encendido hasta que un fuego pequeño se vuelve grande. 0 = nunca crece.")]
    [SerializeField] float segundosParaCrecer = 0f;
    [SerializeField] float escalaPequeno = 1f;
    [SerializeField] float escalaGrande = 1.6f;

    [Header("Extintor")]
    [SerializeField] float resistencia = 100f;   // cuánta "espuma" necesita para apagarse
    [SerializeField] NavMeshObstacle obstaculo;  // opcional: bloquea el paso cuando es grande

    bool encendido;
    bool apagado;
    float vidaFuego;
    float segundosEncendido;
    float escalaActual;
    Vector3 escalaOriginal;
    SaludJugador jugadorDentro;   // el jugador, mientras esté dentro de la zona del fuego

    public bool EstaEncendido => encendido;
    public bool EsGrande { get; private set; }
    public bool PuedeApagarse => encendido && !EsGrande;
    public bool FueApagado => apagado;
    public float VidaNormalizada => resistencia > 0f ? vidaFuego / resistencia : 0f;

    // Avisa al HUD cuando el jugador apaga un fuego.
    public static event Action<Fuego> FuegoApagado;

    void Awake()
    {
        luz.enabled = false;
        if (marcaQuemadura != null)
        {
            marcaQuemadura.SetActive(false);
        }
        escalaOriginal = transform.localScale;
        vidaFuego = resistencia;
        if (obstaculo != null)
        {
            obstaculo.enabled = false;
        }
    }

    // La llama el evento "Al Iniciar Emergencia" del GestorEmergencia, o la propagación del fuego.
    public void Encender()
    {
        if (encendido || apagado)
        {
            return;
        }
        encendido = true;
        segundosEncendido = 0f;
        llamas.Play();
        humo.Play();
        luz.enabled = true;
        sonido.Play();
        if (chispas != null) chispas.Play();
        if (marcaQuemadura != null) marcaQuemadura.SetActive(true);

        EsGrande = empiezaGrande;
        // Empieza chico y crece hasta su tamaño: se ve aparecer.
        escalaActual = 0.2f;
        if (EsGrande)
        {
            ActivarObstaculo();
        }
    }

    void Update()
    {
        if (!encendido)
        {
            return;
        }

        segundosEncendido += Time.deltaTime;

        // Un fuego pequeño que nadie apagó termina siendo grande.
        if (!EsGrande && segundosParaCrecer > 0f && segundosEncendido >= segundosParaCrecer)
        {
            EsGrande = true;
            ActivarObstaculo();
        }

        // La escala se acerca poco a poco a la del tamaño actual.
        float escalaObjetivo = EsGrande ? escalaGrande : escalaPequeno;
        escalaActual = Mathf.MoveTowards(escalaActual, escalaObjetivo, 0.4f * Time.deltaTime);
        transform.localScale = escalaOriginal * escalaActual;

        // PerlinNoise da números entre 0 y 1 que cambian suave: la luz titila como una llama.
        float ruido = Mathf.PerlinNoise(Time.time * velocidadParpadeo, 0f);
        luz.intensity = intensidadLuz * escalaActual * (0.6f + 0.4f * ruido);

        // Mientras el jugador siga dentro, lo mantiene en llamas.
        if (jugadorDentro != null)
        {
            jugadorDentro.Prender();
        }
    }

    // La explosión de gas (o algo así de violento) lo vuelve grande al instante.
    public void HacerGrande()
    {
        if (!encendido)
        {
            return;
        }
        EsGrande = true;
        ActivarObstaculo();
    }

    // La llama el extintor mientras el chorro toca este fuego.
    public void Extinguir(float cantidad)
    {
        if (!PuedeApagarse)
        {
            return;
        }
        if (vapor != null)
        {
            vapor.Emit(1);
        }
        vidaFuego -= cantidad;
        // Mientras lo apagan se encoge un poco.
        escalaActual = Mathf.Max(0.2f, escalaActual - cantidad * 0.004f);
        if (vidaFuego <= 0f)
        {
            Apagar();
        }
    }

    void Apagar()
    {
        encendido = false;
        apagado = true;
        llamas.Stop();
        humo.Stop();
        luz.enabled = false;
        sonido.Stop();
        if (chispas != null) chispas.Stop();
        if (vapor != null) vapor.Emit(25);
        jugadorDentro = null;
        if (obstaculo != null)
        {
            obstaculo.enabled = false;
        }
        Debug.Log($"Fuego apagado: {name}");
        FuegoApagado?.Invoke(this);
    }

    void ActivarObstaculo()
    {
        // Con carve, el NavMesh se recorta y las personas recalculan su camino alrededor.
        if (obstaculo != null)
        {
            obstaculo.enabled = true;
        }
    }

    // Unity llama a estas dos funciones cuando algo entra o sale del Box Collider con Is Trigger.
    void OnTriggerEnter(Collider otro)
    {
        SaludJugador salud = otro.GetComponent<SaludJugador>();
        if (salud != null)
        {
            jugadorDentro = salud;
        }
    }

    void OnTriggerExit(Collider otro)
    {
        if (otro.GetComponent<SaludJugador>() != null)
        {
            jugadorDentro = null;
        }
    }
}
