using UnityEngine;
using UnityEngine.InputSystem;

// Usa el extintor: con el clic izquierdo lanza un chorro de partículas y un raycast (SphereCast)
// hacia adelante. Si el rayo toca un fuego pequeño, le quita resistencia hasta apagarlo.
// Los fuegos grandes no se apagan: hay que evacuar.
public class UsoExtintor : MonoBehaviour
{
    [SerializeField] Transform camara;
    [SerializeField] GameObject modeloEnMano;
    [SerializeField] ParticleSystem chorro;
    [SerializeField] AudioSource sonido;

    [Header("Extintor")]
    [SerializeField] float cargaMaxima = 20f;   // segundos de chorro
    [SerializeField] float alcance = 5f;
    [SerializeField] float radioChorro = 0.45f;
    [SerializeField] float poderPorSegundo = 45f;

    readonly RaycastHit[] impactos = new RaycastHit[16];
    float carga;
    float proximoAvisoGrande;

    public bool Equipado { get; private set; }
    public float CargaNormalizada => cargaMaxima > 0f ? carga / cargaMaxima : 0f;
    public bool Disparando { get; private set; }

    void Awake()
    {
        if (modeloEnMano != null)
        {
            modeloEnMano.SetActive(false);
        }
    }

    public void Equipar()
    {
        Equipado = true;
        carga = cargaMaxima;
        if (modeloEnMano != null)
        {
            modeloEnMano.SetActive(true);
        }
    }

    void Update()
    {
        if (!Equipado)
        {
            return;
        }

        bool quiereDisparar = Mouse.current != null && Mouse.current.leftButton.isPressed;
        bool disparando = quiereDisparar && carga > 0f;
        if (disparando != Disparando)
        {
            Disparando = disparando;
            if (disparando)
            {
                chorro.Play();
                if (sonido != null) sonido.Play();
            }
            else
            {
                chorro.Stop();
                if (sonido != null) sonido.Stop();
            }
        }

        if (!disparando)
        {
            if (quiereDisparar && carga <= 0f && Time.time > proximoAvisoGrande)
            {
                HUDSimulacro.Mensaje("El extintor está vacío.");
                proximoAvisoGrande = Time.time + 3f;
            }
            return;
        }

        carga -= Time.deltaTime;
        Fuego fuego = BuscarFuego();
        if (fuego == null)
        {
            return;
        }
        if (fuego.PuedeApagarse)
        {
            fuego.Extinguir(poderPorSegundo * Time.deltaTime);
        }
        else if (fuego.EsGrande && Time.time > proximoAvisoGrande)
        {
            HUDSimulacro.Mensaje("¡Este fuego es demasiado grande para el extintor! Evacúa.");
            proximoAvisoGrande = Time.time + 3f;
        }
    }

    // El raycast del extintor: el fuego más cercano que toca el chorro.
    Fuego BuscarFuego()
    {
        int cantidad = Physics.SphereCastNonAlloc(camara.position, radioChorro, camara.forward, impactos, alcance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);

        Fuego mejor = null;
        float mejorDistancia = float.MaxValue;
        float distanciaPared = float.MaxValue;
        for (int i = 0; i < cantidad; i++)
        {
            Collider tocado = impactos[i].collider;
            Fuego fuego = tocado.GetComponentInParent<Fuego>();
            if (fuego != null)
            {
                if (fuego.EstaEncendido && impactos[i].distance < mejorDistancia)
                {
                    mejor = fuego;
                    mejorDistancia = impactos[i].distance;
                }
            }
            else if (!tocado.isTrigger && impactos[i].distance > 0f && !tocado.transform.IsChildOf(transform))
            {
                // Una pared (o cualquier sólido) frena el chorro: no apaga lo que está detrás.
                distanciaPared = Mathf.Min(distanciaPared, impactos[i].distance);
            }
        }
        return mejorDistancia <= distanciaPared ? mejor : null;
    }
}
