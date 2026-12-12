using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Decide cuándo termina el simulacro y con qué resultado:
// - éxito: el jugador llega vivo al punto de encuentro y rescató al menos a 3 personas;
// - fracaso: el jugador muere, se acaba el tiempo o llega con menos rescates.
// Además lleva el puntaje: cada persona rescatada suma puntos según su cargo (el decano, 100).
public class GestorSimulacro : MonoBehaviour
{
    public static GestorSimulacro Instancia { get; private set; }

    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] SaludJugador salud;
    [SerializeField] PantallaResultados resultados;
    [Tooltip("Segundos desde la alarma hasta que el edificio se vuelve inhabitable.")]
    [SerializeField] float segundosLimite = 300f;
    [Tooltip("Personas que hay que rescatar como mínimo para que el simulacro sea un éxito.")]
    [SerializeField] int rescatesParaExito = 3;

    PersonaNPC[] personas;

    public bool Terminado { get; private set; }
    public Mision[] Misiones { get; private set; }
    public float SegundosLimite => segundosLimite;
    public int RescatesParaExito => rescatesParaExito;

    // Personas que necesitaban ayuda y el jugador llevó al punto de encuentro.
    public IEnumerable<PersonaNPC> Rescatadas => personas == null
        ? Enumerable.Empty<PersonaNPC>()
        : personas.Where(p => p.NecesitaAyuda && p.FueRescatada);

    public int Puntaje => Rescatadas.Sum(p => p.Puntos);
    public int PuntajeMaximo => personas == null ? 0 : personas.Where(p => p.NecesitaAyuda).Sum(p => p.Puntos);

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

        int rescatadas = Rescatadas.Count();
        int necesitaban = personas.Count(p => p.NecesitaAyuda);
        bool exito = rescatadas >= Mathf.Min(rescatesParaExito, necesitaban);
        string motivo;
        if (!exito)
        {
            motivo = $"Llegaste al punto de encuentro, pero solo rescataste a {rescatadas} " +
                     $"(hacían falta al menos {rescatesParaExito}).";
        }
        else if (rescatadas == necesitaban)
        {
            motivo = "Llegaste vivo al punto de encuentro y nadie quedó atrapado en el edificio.";
        }
        else
        {
            motivo = $"Llegaste vivo al punto de encuentro con {rescatadas} personas rescatadas, " +
                     $"pero {necesitaban - rescatadas} quedaron en el edificio.";
        }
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

        resultados.Mostrar(exito, motivo, tiempo, personas, Misiones);
        Time.timeScale = 0f;
    }
}
