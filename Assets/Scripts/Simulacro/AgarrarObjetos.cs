using UnityEngine;
using UnityEngine.InputSystem;

// Levantar, soltar y lanzar objetos con física.
// El objeto no se "pega" a la mano: en cada paso de física se le da la velocidad justa para
// llegar al punto frente a la cámara, así sigue chocando con paredes y muebles.
public class AgarrarObjetos : MonoBehaviour
{
    [SerializeField] Transform camara;
    [SerializeField] float distancia = 1.5f;
    [SerializeField] float rigidez = 14f;          // qué tan rápido sigue al punto de agarre
    [SerializeField] float distanciaMaxima = 2.5f; // si se traba lejos (detrás de una pared), se suelta
    [SerializeField] float velocidadLanzamiento = 10f;

    ObjetoFisico sostenido;
    Collider[] collidersSostenido;
    CharacterController cuerpoJugador;
    bool usabaGravedad;

    public bool Sosteniendo => sostenido != null;
    public ObjetoFisico Sostenido => sostenido;

    // Cuadro en que se agarró o soltó algo: así la misma tecla E no hace dos cosas a la vez.
    public int CuadroUltimoCambio { get; private set; } = -1;

    void Awake()
    {
        cuerpoJugador = GetComponent<CharacterController>();
    }

    public void Agarrar(ObjetoFisico objeto)
    {
        if (Sosteniendo || objeto == null)
        {
            return;
        }
        sostenido = objeto;
        sostenido.Sostenido = true;
        Rigidbody rb = sostenido.Cuerpo;
        usabaGravedad = rb.useGravity;
        rb.useGravity = false;
        rb.WakeUp();

        // Que no choque con el propio jugador mientras lo lleva.
        collidersSostenido = sostenido.GetComponentsInChildren<Collider>();
        foreach (Collider c in collidersSostenido)
        {
            Physics.IgnoreCollision(cuerpoJugador, c, true);
        }
        CuadroUltimoCambio = Time.frameCount;
    }

    public void Soltar(bool lanzar)
    {
        if (!Sosteniendo)
        {
            return;
        }
        Rigidbody rb = sostenido.Cuerpo;
        rb.useGravity = usabaGravedad;
        if (lanzar)
        {
            rb.linearVelocity = camara.forward * velocidadLanzamiento + Vector3.up * 1.5f;
            rb.angularVelocity = Random.insideUnitSphere * 4f;
        }
        foreach (Collider c in collidersSostenido)
        {
            if (c != null)
            {
                Physics.IgnoreCollision(cuerpoJugador, c, false);
            }
        }
        sostenido.Sostenido = false;
        sostenido = null;
        CuadroUltimoCambio = Time.frameCount;
    }

    void Update()
    {
        if (!Sosteniendo || Time.timeScale == 0f || CuadroUltimoCambio == Time.frameCount)
        {
            return;
        }
        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
        {
            Soltar(true);
        }
        else if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            Soltar(false);
        }
    }

    void FixedUpdate()
    {
        if (!Sosteniendo)
        {
            return;
        }
        Rigidbody rb = sostenido.Cuerpo;
        Vector3 objetivo = camara.position + camara.forward * distancia;
        Vector3 diferencia = objetivo - rb.worldCenterOfMass;
        if (diferencia.magnitude > distanciaMaxima)
        {
            Soltar(false);
            return;
        }
        rb.linearVelocity = diferencia * rigidez;
        rb.angularVelocity *= 0.85f;
    }

    void OnDisable()
    {
        Soltar(false);
    }
}
