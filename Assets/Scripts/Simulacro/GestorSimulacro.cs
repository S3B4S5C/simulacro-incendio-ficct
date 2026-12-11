using System.Linq;
using UnityEngine;

// Decide cuándo termina el simulacro y con qué resultado:
// - éxito: el jugador llega vivo al punto de encuentro y rescató a todas las personas atrapadas;
// - fracaso: el jugador muere, se acaba el tiempo o deja a alguien atrapado.
public class GestorSimulacro : MonoBehaviour
{
    public static GestorSimulacro Instancia { get; private set; }

    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] SaludJugador salud;
    [SerializeField] PantallaResultados resultados;
    [Tooltip("Segundos desde la alarma hasta que el edificio se vuelve inhabitable.")]
    [SerializeField] float segundosLimite = 300f;

    PersonaNPC[] personas;

    public bool Terminado { get; private set; }
    public Mision[] Misiones { get; private set; }
    public float SegundosLimite => segundosLimite;

    public float SegundosRestantes
    {
        get
        {
            GestorEmergencia gestor = GestorEmergencia.Instancia;
            return gestor != null && gestor.HayEmergencia ? Mathf.Max(0f, segundosLimite - gestor.SegundosDesdeAlarma) : segundosLimite;
        }
    }

    void Awake()
    {
        Instancia = this;
        Time.timeScale = 1f;
    }

    void OnDestroy()
    {
        if (Instancia == this)
        {
            Instancia = null;
        }
    }

    void Start()
    {
        Misiones = FindObjectsByType<Mision>().OrderBy(m => m.Orden).ToArray();
        personas = FindObjectsByType<PersonaNPC>();
        salud.Murio += AlMorir;
    }

    void Update()
    {
        GestorEmergencia gestor = GestorEmergencia.Instancia;
        if (Terminado || gestor == null || !gestor.HayEmergencia)
        {
            return;
        }

        if (PuntoEncuentro.Instancia != null && PuntoEncuentro.Instancia.Contiene(controlador.transform.position))
        {
            LlegoElJugador();
        }
        else if (gestor.SegundosDesdeAlarma >= segundosLimite)
        {
            Terminar(false, "Se acabó el tiempo: el fuego tomó el edificio antes de que salieras.");
        }
    }

    void AlMorir()
    {
        Terminar(false, "El humo y el fuego te vencieron antes de llegar al punto de encuentro.");
    }

    void LlegoElJugador()
    {
        // Las personas que te seguían llegan contigo.
        foreach (PersonaNPC persona in personas)
        {
            persona.LlegarConElJugador();
        }

        MisionRescate rescate = Misiones.OfType<MisionRescate>().FirstOrDefault();
        bool exito = rescate == null || rescate.Cumplida;
        string motivo = exito
            ? "Llegaste vivo al punto de encuentro y nadie quedó atrapado en el edificio."
            : $"Llegaste al punto de encuentro, pero quedaron personas atrapadas ({rescate.Rescatadas}/{rescate.Total} rescatadas).";
        Terminar(exito, motivo);
    }

    void Terminar(bool exito, string motivo)
    {
        if (Terminado)
        {
            return;
        }
        Terminado = true;

        // El jugador deja de moverse y de usar cosas; el ratón queda libre para el botón.
        controlador.enabled = false;
        foreach (Behaviour componente in new Behaviour[]
                 { controlador.GetComponent<InteraccionJugador>(), controlador.GetComponent<UsoExtintor>() })
        {
            if (componente != null) componente.enabled = false;
        }

        GestorEmergencia gestor = GestorEmergencia.Instancia;
        float tiempo = gestor != null && gestor.HayEmergencia ? gestor.SegundosDesdeAlarma : 0f;

        int necesitabanAyuda = personas.Count(p => p.NecesitaAyuda);
        int salvadas = personas.Count(p => p.NecesitaAyuda && p.FueRescatada);
        int aSalvo = personas.Count(p => p.EstaASalvo);

        resultados.Mostrar(exito, motivo, tiempo, salvadas, necesitabanAyuda, aSalvo, personas.Length, Misiones);
        Time.timeScale = 0f;
    }
}
