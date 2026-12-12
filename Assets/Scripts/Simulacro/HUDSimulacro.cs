using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Lo que el jugador ve en pantalla: tiempo, objetivo, misiones, mensajes,
// el texto "E - ..." para interactuar y la carga del extintor.
public class HUDSimulacro : MonoBehaviour
{
    static HUDSimulacro instancia;

    [Header("Textos")]
    [SerializeField] TMP_Text textoTiempo;
    [SerializeField] TMP_Text textoObjetivo;
    [SerializeField] TMP_Text textoMisiones;
    [SerializeField] TMP_Text textoMensaje;
    [SerializeField] TMP_Text textoInteraccion;
    [SerializeField] TMP_Text textoExtintor;
    [SerializeField] TMP_Text textoAviso;

    [Header("Referencias")]
    [SerializeField] InteraccionJugador interaccion;
    [SerializeField] UsoExtintor extintor;
    [SerializeField] SaludJugador salud;
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] PropagacionFuego propagacion;
    [SerializeField] AgarrarObjetos manos;

    [Header("Barras (opcionales)")]
    [SerializeField] Slider barraAliento;
    [SerializeField] Slider barraExtintor;
    [SerializeField] Image mira;

    float mensajeHasta;
    readonly StringBuilder constructor = new StringBuilder();

    // Cualquier script puede mostrar un aviso: HUDSimulacro.Mensaje("...").
    public static void Mensaje(string texto, float segundos = 4f)
    {
        if (instancia == null)
        {
            Debug.Log(texto);
            return;
        }
        instancia.textoMensaje.text = texto;
        instancia.mensajeHasta = Time.time + segundos;
    }

    void Awake()
    {
        instancia = this;
        textoMensaje.text = "";
    }

    void OnEnable()
    {
        Fuego.FuegoApagado += AlApagarFuego;
        PersonaNPC.LlegoASalvo += AlLlegarPersona;
    }

    void OnDisable()
    {
        Fuego.FuegoApagado -= AlApagarFuego;
        PersonaNPC.LlegoASalvo -= AlLlegarPersona;
    }

    void OnDestroy()
    {
        if (instancia == this)
        {
            instancia = null;
        }
    }

    void Start()
    {
        Mensaje("Bienvenido a la FICCT. Es un día normal de clases: recorre el piso 3.", 5f);
    }

    void AlApagarFuego(Fuego fuego)
    {
        Mensaje("¡Apagaste el fuego!");
    }

    void AlLlegarPersona(PersonaNPC persona)
    {
        if (persona.FueRescatada)
        {
            Mensaje($"{persona.Nombre} ({persona.Cargo.Titulo()}) llegó a salvo al punto de encuentro. <color=#fc6>+{persona.Puntos} pts</color>");
        }
    }

    void Update()
    {
        GestorEmergencia gestor = GestorEmergencia.Instancia;
        bool emergencia = gestor != null && gestor.HayEmergencia;
        bool incendio = propagacion != null && propagacion.IncendioIniciado;

        ActualizarTiempo(gestor, emergencia, incendio);
        ActualizarObjetivo(gestor, emergencia, incendio);
        ActualizarMisiones();

        if (manos != null && manos.Sosteniendo)
        {
            textoInteraccion.text = "<b>[E]</b> Soltar      <b>[Clic der.]</b> Lanzar";
        }
        else
        {
            textoInteraccion.text = interaccion.Actual != null ? $"<b>[E]</b> {interaccion.Actual.TextoAccion}" : "";
        }
        if (mira != null)
        {
            // La mira crece y se pone amarilla cuando hay algo para usar.
            bool hayAlgo = interaccion.Actual != null;
            mira.color = hayAlgo ? new Color(1f, 0.85f, 0.2f, 0.95f) : new Color(1f, 1f, 1f, 0.7f);
            mira.rectTransform.sizeDelta = Vector2.one * (hayAlgo ? 12f : 6f);
        }

        textoExtintor.text = extintor.Equipado
            ? $"Extintor: {Mathf.RoundToInt(extintor.CargaNormalizada * 100f)}%   <size=70%>(clic izquierdo)</size>"
            : "";
        if (barraExtintor != null)
        {
            if (barraExtintor.gameObject.activeSelf != extintor.Equipado)
            {
                barraExtintor.gameObject.SetActive(extintor.Equipado);
            }
            barraExtintor.value = extintor.CargaNormalizada;
        }
        if (barraAliento != null)
        {
            barraAliento.value = controlador.AlientoNormalizado;
            // Agotado, la barra se pone naranja.
            barraAliento.fillRect.GetComponent<Image>().color = controlador.Agotado
                ? new Color(1f, 0.55f, 0.15f) : new Color(0.35f, 0.75f, 1f);
        }

        // Si respira humo de pie, se lo recuerda parpadeando.
        bool avisar = salud.EnHumo && !controlador.Agachado;
        textoAviso.text = avisar && Mathf.Repeat(Time.time, 0.8f) < 0.55f ? "¡HUMO! Agáchate con C para respirar mejor" : "";

        if (Time.time > mensajeHasta)
        {
            textoMensaje.text = "";
        }
    }

    void ActualizarTiempo(GestorEmergencia gestor, bool emergencia, bool incendio)
    {
        if (emergencia)
        {
            float transcurrido = gestor.SegundosDesdeAlarma;
            float restante = GestorSimulacro.Instancia != null ? GestorSimulacro.Instancia.SegundosRestantes : 0f;
            textoTiempo.text = $"Evacuación  {Formato(transcurrido)}\n<size=75%><color=#f88>El edificio aguanta {Formato(restante)}</color></size>";
        }
        else if (incendio && gestor != null)
        {
            textoTiempo.text = $"<color=#fc6>Alarma automática en {Mathf.CeilToInt(gestor.SegundosParaAlarmaAutomatica)} s</color>";
        }
        else
        {
            textoTiempo.text = "Horario de clases";
        }
    }

    void ActualizarObjetivo(GestorEmergencia gestor, bool emergencia, bool incendio)
    {
        if (!emergencia && !incendio)
        {
            textoObjetivo.text = "Recorre la facultad. Ubica las salidas y los extintores.";
        }
        else if (!emergencia)
        {
            textoObjetivo.text = "<color=#fc6>¡Fuego en el laboratorio! Activa un pulsador de alarma (E).</color>";
        }
        else if (gestor.Estado == EstadoEmergencia.SalidaBloqueada)
        {
            textoObjetivo.text = "<color=#f88>Salida principal bloqueada.</color> Usa la salida de emergencia (este) y ve al patio.";
        }
        else
        {
            textoObjetivo.text = "Evacúa al punto de encuentro del patio. Ayuda a quien lo necesite.";
        }
    }

    void ActualizarMisiones()
    {
        GestorSimulacro simulacro = GestorSimulacro.Instancia;
        if (simulacro == null || simulacro.Misiones == null)
        {
            return;
        }
        constructor.Clear();
        constructor.AppendLine($"<b>Misiones</b>      <color=#fc6>Puntaje: {simulacro.Puntaje} / {simulacro.PuntajeMaximo}</color>");
        foreach (Mision mision in simulacro.Misiones)
        {
            string marca = mision.Cumplida ? "<color=#5f5>[OK]</color>" : "[  ]";
            constructor.AppendLine($"{marca} {mision.Titulo} <color=#bbb>({mision.Progreso})</color>");
        }
        textoMisiones.text = constructor.ToString();
    }

    static string Formato(float segundos)
    {
        int total = Mathf.FloorToInt(segundos);
        return $"{total / 60:00}:{total % 60:00}";
    }
}
