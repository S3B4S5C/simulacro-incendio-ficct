using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Una persona de la FICCT que se mueve con NavMesh.
// Antes de la alarma hace su rutina (pasillo, aulas). Con la alarma evacúa al punto de encuentro,
// salvo las desorientadas y las atrapadas, que esperan a que el jugador las ayude con la tecla E.
[RequireComponent(typeof(NavMeshAgent))]
public class PersonaNPC : Interactuable
{
    [Header("Identidad")]
    [SerializeField] string nombre = "Estudiante";
    [SerializeField] PerfilPersona perfil = PerfilPersona.Normal;
    [Tooltip("Decano, docente, auxiliar, alumno... Rescatarla da más o menos puntos.")]
    [SerializeField] CargoPersona cargo = CargoPersona.Alumno;

    [Header("Cuerpo")]
    [SerializeField] Transform cuerpo;
    [SerializeField] GameObject marcadorAyuda;   // el "!" o "?" que flota sobre la cabeza
    [SerializeField] Transform etiqueta;         // nombre, cargo y puntos; siempre mira a la cámara
    [SerializeField] float alturaRebote = 0.1f;
    [SerializeField] float pasosPorSegundo = 3f;
    [Tooltip("Pivotes de brazos y piernas (izquierda, derecha): se balancean al caminar.")]
    [SerializeField] Transform[] brazos;
    [SerializeField] Transform[] piernas;
    [SerializeField] float anguloPaso = 38f;

    [Header("Rutina antes de la alarma")]
    [SerializeField] Transform[] puntosRutina;
    [SerializeField] float velocidadRutina = 1.3f;
    [SerializeField] Vector2 esperaEnCadaPunto = new Vector2(2f, 7f);

    [Header("Evacuación")]
    [Tooltip("Puntos por los que pasa antes de ir al punto de encuentro (su ruta preferida).")]
    [SerializeField] Transform[] rutaEvacuacion;
    [SerializeField] float velocidadEvacuacion = 3f;
    [SerializeField] float segundosDeReaccion = 1f;
    [SerializeField] float distanciaAlSeguir = 1.8f;

    NavMeshAgent agente;
    Transform jugador;
    Vector3 posicionCuerpo;
    Quaternion rotacionCuerpo;
    Vector3 destinoActual;
    bool tieneDestino;
    Coroutine comportamiento;
    float proximoSeguimiento;
    float faseCaminar;

    public string Nombre => nombre;
    public PerfilPersona Perfil => perfil;
    public CargoPersona Cargo => cargo;
    public int Puntos => cargo.Puntos();
    public EstadoPersona Estado { get; private set; } = EstadoPersona.Rutina;
    public bool NecesitaAyuda => perfil == PerfilPersona.Desorientada || perfil == PerfilPersona.Atrapada;
    public bool FueRescatada { get; private set; }
    public bool EstaASalvo => Estado == EstadoPersona.ASalvo;

    // El HUD escucha este evento para avisar "X llegó al punto de encuentro".
    public static event Action<PersonaNPC> LlegoASalvo;

    public override string TextoAccion => Estado == EstadoPersona.Atrapada
        ? $"Ayudar a {nombre}  <color=#fc6>({cargo.Titulo()} · {Puntos} pts)</color>"
        : $"Guiar a {nombre} hasta la salida  <color=#fc6>({cargo.Titulo()} · {Puntos} pts)</color>";

    public override bool PuedeInteractuar => Estado == EstadoPersona.Atrapada || Estado == EstadoPersona.Desorientada;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        posicionCuerpo = cuerpo.localPosition;
        rotacionCuerpo = cuerpo.localRotation;
        if (marcadorAyuda != null)
        {
            marcadorAyuda.SetActive(false);
        }
        if (etiqueta != null)
        {
            etiqueta.gameObject.SetActive(false);
        }
    }

    void Start()
    {
        ControladorPrimeraPersona controlador = FindAnyObjectByType<ControladorPrimeraPersona>();
        if (controlador != null)
        {
            jugador = controlador.transform;
        }

        GestorEmergencia gestor = GestorEmergencia.Instancia;
        if (gestor != null)
        {
            gestor.EmergenciaIniciada += AlSonarLaAlarma;
            gestor.RutaBloqueada += RecalcularRuta;
        }

        // Las personas atrapadas esperan quietas en su aula; el resto hace su rutina.
        if (perfil != PerfilPersona.Atrapada)
        {
            comportamiento = StartCoroutine(Rutina());
        }
    }

    void OnDestroy()
    {
        GestorEmergencia gestor = GestorEmergencia.Instancia;
        if (gestor != null)
        {
            gestor.EmergenciaIniciada -= AlSonarLaAlarma;
            gestor.RutaBloqueada -= RecalcularRuta;
        }
    }

    // ---------- Antes de la alarma ----------

    IEnumerator Rutina()
    {
        // Cada persona arranca en un momento distinto para que no se muevan todas a la vez.
        yield return new WaitForSeconds(UnityEngine.Random.Range(0f, 2.5f));
        while (true)
        {
            if (puntosRutina == null || puntosRutina.Length == 0)
            {
                yield break;
            }
            Transform punto = puntosRutina[UnityEngine.Random.Range(0, puntosRutina.Length)];
            Vector2 desvio = UnityEngine.Random.insideUnitCircle * 0.6f;
            agente.speed = velocidadRutina;
            yield return IrA(punto.position + new Vector3(desvio.x, 0f, desvio.y), 0.5f, 30f);
            yield return new WaitForSeconds(UnityEngine.Random.Range(esperaEnCadaPunto.x, esperaEnCadaPunto.y));
        }
    }

    // ---------- Con la alarma ----------

    void AlSonarLaAlarma()
    {
        if (comportamiento != null)
        {
            StopCoroutine(comportamiento);
        }

        switch (perfil)
        {
            case PerfilPersona.Atrapada:
                QuedarAtrapada();
                break;
            case PerfilPersona.Desorientada:
                comportamiento = StartCoroutine(Desorientarse());
                break;
            default:
                comportamiento = StartCoroutine(Evacuar());
                break;
        }
    }

    void QuedarAtrapada()
    {
        Estado = EstadoPersona.Atrapada;
        Detenerse();
        // Queda tendida en el suelo.
        cuerpo.localRotation = Quaternion.Euler(90f, 0f, 0f) * rotacionCuerpo;
        cuerpo.localPosition = new Vector3(posicionCuerpo.x, 0.3f, posicionCuerpo.z);
        MostrarMarcador(true);
    }

    IEnumerator Desorientarse()
    {
        yield return new WaitForSeconds(segundosDeReaccion);
        Estado = EstadoPersona.Desorientada;
        Detenerse();
        MostrarMarcador(true);
    }

    IEnumerator Evacuar()
    {
        yield return new WaitForSeconds(segundosDeReaccion);
        Estado = EstadoPersona.Evacuando;
        agente.speed = velocidadEvacuacion;

        // Primero pasa por su ruta preferida (una escalera u otra, la salida de emergencia...).
        if (rutaEvacuacion != null)
        {
            foreach (Transform punto in rutaEvacuacion)
            {
                if (punto != null && Estado == EstadoPersona.Evacuando)
                {
                    yield return IrA(punto.position, 1.5f, 60f);
                }
            }
        }

        // Después, al lugar que le toca en el punto de encuentro. El NavMesh elige el camino.
        if (Estado == EstadoPersona.Evacuando && PuntoEncuentro.Instancia != null)
        {
            IrHacia(PuntoEncuentro.Instancia.ReservarLugar());
        }
    }

    // La llama el jugador con la tecla E.
    public override void Interactuar(InteraccionJugador quien)
    {
        if (!PuedeInteractuar)
        {
            return;
        }
        bool estabaHerida = Estado == EstadoPersona.Atrapada;

        // Se levanta y sigue al jugador.
        cuerpo.localPosition = posicionCuerpo;
        cuerpo.localRotation = rotacionCuerpo;
        MostrarMarcador(false);
        Estado = EstadoPersona.Siguiendo;
        agente.isStopped = false;
        agente.speed = Mathf.Max(velocidadEvacuacion, 4.6f); // casi como el jugador corriendo, para no quedarse atrás
        agente.stoppingDistance = distanciaAlSeguir;
        proximoSeguimiento = 0f;

        HUDSimulacro.Mensaje(estabaHerida
            ? $"Ayudaste a {nombre} ({cargo.Titulo()}). Te sigue: ve al punto de encuentro para sumar {Puntos} pts."
            : $"Guías a {nombre} ({cargo.Titulo()}). Te sigue: ve al punto de encuentro para sumar {Puntos} pts.");
    }

    // Si el jugador llega al punto de encuentro, quien lo seguía llega con él.
    public void LlegarConElJugador()
    {
        if (Estado == EstadoPersona.Siguiendo)
        {
            LlegarASalvo();
        }
    }

    void LlegarASalvo()
    {
        if (Estado == EstadoPersona.Siguiendo)
        {
            FueRescatada = true;
        }
        Estado = EstadoPersona.ASalvo;
        MostrarMarcador(false);
        agente.stoppingDistance = 0.1f;
        agente.speed = 1.5f;
        if (PuntoEncuentro.Instancia != null)
        {
            IrHacia(PuntoEncuentro.Instancia.ReservarLugar());
        }
        LlegoASalvo?.Invoke(this);
    }

    // Cuando un derrumbe corta una salida, se recalcula el camino con el NavMesh nuevo.
    void RecalcularRuta()
    {
        if (isActiveAndEnabled && tieneDestino && Estado != EstadoPersona.Atrapada && Estado != EstadoPersona.Desorientada)
        {
            StartCoroutine(RecalcularDespues());
        }
    }

    IEnumerator RecalcularDespues()
    {
        // El carve del NavMeshObstacle se aplica en el cuadro siguiente: esperamos un poco.
        yield return new WaitForSeconds(0.3f);
        if (agente.isOnNavMesh)
        {
            agente.ResetPath();
            agente.SetDestination(destinoActual);
        }
    }

    // ---------- Cada cuadro ----------

    void Update()
    {
        if (Estado == EstadoPersona.Siguiendo && jugador != null && Time.time >= proximoSeguimiento)
        {
            proximoSeguimiento = Time.time + 0.25f;
            IrHacia(jugador.position);
        }

        bool puedeLlegar = Estado == EstadoPersona.Evacuando || Estado == EstadoPersona.Siguiendo;
        if (puedeLlegar && PuntoEncuentro.Instancia != null && PuntoEncuentro.Instancia.Contiene(transform.position))
        {
            LlegarASalvo();
        }

        Animar();
    }

    void Animar()
    {
        if (etiqueta != null && etiqueta.gameObject.activeSelf && Camera.main != null)
        {
            // La etiqueta mira siempre a la cámara para que se lea desde cualquier lado.
            etiqueta.rotation = Quaternion.LookRotation(etiqueta.position - Camera.main.transform.position);
        }
        if (Estado == EstadoPersona.Atrapada)
        {
            return;
        }
        if (Estado == EstadoPersona.Desorientada)
        {
            // Mira a un lado y al otro, sin saber a dónde ir.
            transform.Rotate(0f, Mathf.Sin(Time.time * 1.5f) * 60f * Time.deltaTime, 0f);
        }

        // Rebota un poco al caminar, igual que en la clase (PersonaEvacuando),
        // y balancea brazos y piernas: la fase avanza con la distancia recorrida.
        float velocidad = agente.velocity.magnitude;
        float rapidez = Mathf.Clamp01(velocidad / 1.2f);
        faseCaminar += velocidad * Time.deltaTime * pasosPorSegundo * 0.9f;
        float rebote = Mathf.Abs(Mathf.Sin(faseCaminar)) * alturaRebote * rapidez;
        cuerpo.localPosition = posicionCuerpo + Vector3.up * rebote;
        float giro = Mathf.Sin(faseCaminar) * anguloPaso * rapidez;
        Balancear(piernas, giro);
        Balancear(brazos, -giro * 0.8f);

        if (marcadorAyuda != null && marcadorAyuda.activeSelf)
        {
            marcadorAyuda.transform.localPosition = new Vector3(0f, 2.3f + Mathf.Sin(Time.time * 3f) * 0.1f, 0f);
            marcadorAyuda.transform.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
        }
    }

    // ---------- Ayudantes ----------

    static void Balancear(Transform[] extremidades, float angulo)
    {
        if (extremidades == null || extremidades.Length < 2)
        {
            return;
        }
        extremidades[0].localRotation = Quaternion.Euler(angulo, 0f, 0f);
        extremidades[1].localRotation = Quaternion.Euler(-angulo, 0f, 0f);
    }

    IEnumerator IrA(Vector3 destino, float tolerancia, float maxSegundos)
    {
        IrHacia(destino);
        float tiempo = 0f;
        while (tiempo < maxSegundos)
        {
            if (!agente.pathPending && (!agente.hasPath || agente.remainingDistance <= tolerancia))
            {
                yield break;
            }
            tiempo += Time.deltaTime;
            yield return null;
        }
    }

    void IrHacia(Vector3 destino)
    {
        destinoActual = destino;
        tieneDestino = true;
        if (agente.isOnNavMesh)
        {
            agente.isStopped = false;
            agente.SetDestination(destino);
        }
    }

    void Detenerse()
    {
        tieneDestino = false;
        if (agente.isOnNavMesh)
        {
            agente.ResetPath();
        }
    }

    void MostrarMarcador(bool mostrar)
    {
        if (marcadorAyuda != null)
        {
            marcadorAyuda.SetActive(mostrar);
        }
        if (etiqueta != null)
        {
            etiqueta.gameObject.SetActive(mostrar);
        }
    }
}
