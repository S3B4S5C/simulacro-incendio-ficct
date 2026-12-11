using UnityEngine;
using UnityEngine.InputSystem;

// Mueve al jugador en primera persona con CharacterController e Input Actions.
// Con C (o Ctrl izquierdo) se agacha: el humo hace menos daño cerca del suelo.
[RequireComponent(typeof(CharacterController))]
public class ControladorPrimeraPersona : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] Transform camara;
    [SerializeField] InputActionReference accionMover;
    [SerializeField] InputActionReference accionMirar;
    [SerializeField] InputActionReference accionCorrer;

    [Header("Velocidades (m/s)")]
    [SerializeField] float velocidadCaminar = 3.2f;
    [SerializeField] float velocidadCorrer = 5.4f;
    [SerializeField] float velocidadAgachado = 1.6f;
    [SerializeField] float gravedad = -20f;

    [Header("Mirada")]
    [SerializeField] float sensibilidad = 0.12f;
    [SerializeField] float limiteVertical = 85f;

    [Header("Agacharse")]
    [SerializeField] float alturaAgachado = 1.0f;
    [SerializeField] float alturaCamaraAgachado = 0.8f;
    [SerializeField] float velocidadTransicion = 8f;

    CharacterController controlador;
    float velocidadVertical;
    float giroVertical;

    float alturaDePie;
    float alturaCamaraDePie;
    float alturaActual;

    // Otros scripts (la salud en el humo) preguntan si el jugador va agachado.
    public bool Agachado { get; private set; }

    void Awake()
    {
        controlador = GetComponent<CharacterController>();
        alturaDePie = controlador.height;
        alturaActual = alturaDePie;
        alturaCamaraDePie = camara.localPosition.y;
    }

    void OnEnable()
    {
        accionMover.action.Enable();
        accionMirar.action.Enable();
        accionCorrer.action.Enable();
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void OnDisable()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Update()
    {
        Mirar();
        Agacharse();
        Mover();
    }

    void Mirar()
    {
        Vector2 raton = accionMirar.action.ReadValue<Vector2>() * sensibilidad;

        // El cuerpo gira a los lados y solo la cámara mira arriba y abajo.
        transform.Rotate(0f, raton.x, 0f);
        giroVertical = Mathf.Clamp(giroVertical - raton.y, -limiteVertical, limiteVertical);
        camara.localRotation = Quaternion.Euler(giroVertical, 0f, 0f);
    }

    void Agacharse()
    {
        Keyboard teclado = Keyboard.current;
        bool quiereAgacharse = teclado != null && (teclado.cKey.isPressed || teclado.leftCtrlKey.isPressed);

        // Si suelta la tecla bajo un techo bajo, sigue agachado para no atravesarlo.
        if (!quiereAgacharse && Agachado && HayTechoEncima())
        {
            quiereAgacharse = true;
        }
        Agachado = quiereAgacharse;

        // La cápsula y la cámara bajan suave, no de golpe.
        float alturaObjetivo = Agachado ? alturaAgachado : alturaDePie;
        alturaActual = Mathf.MoveTowards(alturaActual, alturaObjetivo, velocidadTransicion * Time.deltaTime);
        controlador.height = alturaActual;
        controlador.center = new Vector3(0f, alturaActual / 2f, 0f);

        float t = Mathf.InverseLerp(alturaDePie, alturaAgachado, alturaActual);
        Vector3 posicionCamara = camara.localPosition;
        posicionCamara.y = Mathf.Lerp(alturaCamaraDePie, alturaCamaraAgachado, t);
        camara.localPosition = posicionCamara;
    }

    bool HayTechoEncima()
    {
        Vector3 origen = transform.position + Vector3.up * alturaAgachado;
        float distancia = alturaDePie - alturaAgachado;
        return Physics.SphereCast(origen, controlador.radius * 0.9f, Vector3.up, out _, distancia,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
    }

    void Mover()
    {
        Vector2 entrada = accionMover.action.ReadValue<Vector2>();
        float velocidad = accionCorrer.action.IsPressed() ? velocidadCorrer : velocidadCaminar;
        if (Agachado)
        {
            velocidad = velocidadAgachado;
        }

        // Convierte la tecla pulsada en una dirección según hacia dónde mira el jugador.
        Vector3 direccion = transform.right * entrada.x + transform.forward * entrada.y;
        Vector3 movimiento = direccion * velocidad;

        // La gravedad acumula velocidad hacia abajo mientras el jugador no toca el suelo.
        if (controlador.isGrounded && velocidadVertical < 0f)
        {
            velocidadVertical = -2f;
        }
        velocidadVertical += gravedad * Time.deltaTime;
        movimiento.y = velocidadVertical;

        controlador.Move(movimiento * Time.deltaTime);
    }

    // CharacterController impide mover al jugador directamente: se apaga, se mueve y se enciende.
    public void Teletransportar(Vector3 posicion)
    {
        controlador.enabled = false;
        transform.position = posicion;
        controlador.enabled = true;
        velocidadVertical = 0f;
    }
}
