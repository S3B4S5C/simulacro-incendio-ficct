using System.Collections;
using UnityEngine;

// Un cilindro de gas en el laboratorio en llamas. Si nadie cierra la llave de paso a tiempo,
// explota: lanza los objetos con física (AddExplosionForce), hiere al jugador según la distancia
// (menos si hay una pared en medio), sacude la cámara y aviva el fuego del pasillo.
// Si la puerta cortafuego del laboratorio está cerrada, la explosión no sale al pasillo.
public class CilindroGas : MonoBehaviour
{
    [SerializeField] ValvulaGas valvula;
    [SerializeField] PropagacionFuego propagacion;
    [SerializeField] PuertaCortafuego puerta;
    [Tooltip("Segundos de incendio hasta que el cilindro explota (si la llave sigue abierta).")]
    [SerializeField] float segundosDeIncendio = 150f;

    [Header("Explosión")]
    [SerializeField] float radio = 10f;
    [SerializeField] float velocidadMaxima = 14f;   // cambio de velocidad de los objetos más cercanos
    [SerializeField] float danoMaximo = 55f;
    [SerializeField] Fuego[] fuegosQueAviva;

    [Header("Partes")]
    [SerializeField] GameObject modelo;
    [SerializeField] ParticleSystem bolaDeFuego;
    [SerializeField] ParticleSystem humo;
    [SerializeField] Light destello;
    [SerializeField] AudioSource sonido;

    bool aviso60, aviso20;

    public bool Exploto { get; private set; }
    public float SegundosRestantes => propagacion != null && propagacion.IncendioIniciado
        ? Mathf.Max(0f, segundosDeIncendio - propagacion.SegundosDeIncendio) : segundosDeIncendio;

    void Update()
    {
        if (Exploto || (valvula != null && valvula.Cerrada) || propagacion == null || !propagacion.IncendioIniciado)
        {
            return;
        }

        float restante = SegundosRestantes;
        if (!aviso60 && restante <= 60f)
        {
            aviso60 = true;
            HUDSimulacro.Mensaje("¡El cilindro de gas del laboratorio se está calentando! Cierra la llave de paso (pasillo del piso 2).", 6f);
        }
        if (!aviso20 && restante <= 20f)
        {
            aviso20 = true;
            HUDSimulacro.Mensaje("¡El cilindro de gas está por explotar! Aléjate del laboratorio.", 5f);
        }
        if (restante <= 0f)
        {
            Explotar();
        }
    }

    public void Explotar()
    {
        if (Exploto)
        {
            return;
        }
        Exploto = true;
        Vector3 centro = transform.position + Vector3.up * 0.8f;

        if (modelo != null) modelo.SetActive(false);
        if (bolaDeFuego != null) bolaDeFuego.Play();
        if (humo != null) humo.Play();
        if (sonido != null) sonido.Play();
        if (destello != null) StartCoroutine(Destellar());

        // Física: cada Rigidbody cercano sale despedido desde el centro de la explosión.
        // (Se recorren los Rigidbody de la escena: son pocos, y OverlapSphere se llenaría de paredes.)
        foreach (Rigidbody rb in FindObjectsByType<Rigidbody>())
        {
            if (rb.isKinematic || Vector3.Distance(rb.worldCenterOfMass, centro) > radio)
            {
                continue;
            }
            rb.WakeUp();
            rb.AddExplosionForce(velocidadMaxima, centro, radio, 0.8f, ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 5f, ForceMode.VelocityChange);
        }

        // El jugador: daño según la distancia, y menos si una pared lo protege.
        SaludJugador salud = FindAnyObjectByType<SaludJugador>();
        if (salud != null)
        {
            Vector3 cabeza = salud.transform.position + Vector3.up * 1.5f;
            float distancia = Vector3.Distance(centro, cabeza);
            float cercania = Mathf.Clamp01(1f - distancia / radio);
            bool protegido = Physics.Linecast(centro, cabeza, out RaycastHit golpe, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && golpe.collider.attachedRigidbody == null && !golpe.transform.IsChildOf(salud.transform);
            salud.RecibirDano(danoMaximo * cercania * (protegido ? 0.4f : 1f));
            EfectosPantalla.Destello(Mathf.Clamp01(1.3f - distancia / 25f));
        }
        EfectosCamara.SacudirDesde(centro, 2f, 45f);

        // Con la puerta cortafuego cerrada, el fuego no sale al pasillo.
        bool contenida = puerta != null && puerta.Cerrada;
        if (!contenida && fuegosQueAviva != null)
        {
            foreach (Fuego fuego in fuegosQueAviva)
            {
                if (fuego == null) continue;
                fuego.Encender();
                fuego.HacerGrande();
            }
        }
        HUDSimulacro.Mensaje(contenida
            ? "¡EXPLOTÓ el cilindro de gas! La puerta cortafuego contuvo el fuego dentro del laboratorio."
            : "¡EXPLOTÓ el cilindro de gas del laboratorio! El fuego se extendió al pasillo del piso 2.", 6f);
        Debug.Log("[FICCT] Explotó el cilindro de gas" + (contenida ? " (contenida por la puerta)" : ""));
    }

    IEnumerator Destellar()
    {
        destello.enabled = true;
        float intensidad = destello.intensity;
        for (float t = 0f; t < 1f; t += Time.deltaTime * 1.5f)
        {
            destello.intensity = intensidad * (1f - t) * (1f - t);
            yield return null;
        }
        destello.enabled = false;
    }
}
