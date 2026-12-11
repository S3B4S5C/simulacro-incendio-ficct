using System;
using UnityEngine;
using UnityEngine.Events;

// Controla el estado de la emergencia: Normal -> Emergencia -> SalidaBloqueada.
// La alarma suena sola tras unos segundos, o antes si el jugador usa un pulsador.
public class GestorEmergencia : MonoBehaviour
{
    // Hay un solo gestor por escena: los demás scripts lo encuentran por aquí.
    public static GestorEmergencia Instancia { get; private set; }

    [SerializeField] float segundosAntesDeEmpezar = 5f;
    [SerializeField] UnityEvent alIniciarEmergencia = new UnityEvent();

    [Header("Simulacro FICCT (opcional)")]
    [SerializeField] AudioSource sirena;
    [SerializeField] UnityEvent alBloquearRuta = new UnityEvent();

    public EstadoEmergencia Estado { get; private set; } = EstadoEmergencia.Normal;
    public bool HayEmergencia => Estado != EstadoEmergencia.Normal;
    public bool IniciadaPorPulsador { get; private set; }
    public float MomentoAlarma { get; private set; }
    public float SegundosDesdeAlarma => HayEmergencia ? Time.time - MomentoAlarma : 0f;
    public float SegundosParaAlarmaAutomatica => Mathf.Max(0f, segundosAntesDeEmpezar - Time.timeSinceLevelLoad);

    // Eventos de C# para los scripts que se suscriben por código (personas, señales, HUD).
    public event Action EmergenciaIniciada;
    public event Action RutaBloqueada;

    void Awake()
    {
        Instancia = this;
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
        Invoke(nameof(IniciarEmergencia), segundosAntesDeEmpezar);
    }

    // La alarma automática (o un UnityEvent) llama a esta versión.
    public void IniciarEmergencia()
    {
        Disparar(false);
    }

    // La llama el pulsador de alarma cuando el jugador lo activa.
    public void ActivarPorPulsador()
    {
        Disparar(true);
    }

    void Disparar(bool porPulsador)
    {
        if (HayEmergencia)
        {
            return;
        }
        CancelInvoke(nameof(IniciarEmergencia));

        Estado = EstadoEmergencia.Emergencia;
        IniciadaPorPulsador = porPulsador;
        MomentoAlarma = Time.time;
        Debug.Log(porPulsador ? "¡El jugador activó la alarma!" : "¡Empezó la emergencia!");

        if (sirena != null)
        {
            sirena.Play();
        }
        alIniciarEmergencia.Invoke();
        EmergenciaIniciada?.Invoke();
    }

    // Un derrumbe o fuego denso corta una salida: las personas recalculan su ruta.
    public void BloquearRuta()
    {
        if (Estado != EstadoEmergencia.Emergencia)
        {
            return;
        }
        Estado = EstadoEmergencia.SalidaBloqueada;
        Debug.Log("¡Una salida quedó bloqueada!");
        alBloquearRuta?.Invoke();
        RutaBloqueada?.Invoke();
    }
}
