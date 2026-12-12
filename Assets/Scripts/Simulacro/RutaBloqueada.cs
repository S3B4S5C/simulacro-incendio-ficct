using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Un tiempo después de la alarma se derrumba el techo frente a la salida principal.
// Los escombros caen con física (Rigidbody): rebotan, ruedan y se apilan; los grandes se
// congelan cuando ya cayeron para que la puerta quede tapada. El NavMeshObstacle con carve
// recorta el NavMesh y las personas recalculan su ruta hacia la salida de emergencia.
public class RutaBloqueada : MonoBehaviour
{
    [SerializeField] float segundosTrasLaAlarma = 50f;
    [SerializeField] Transform[] escombros;
    [SerializeField] NavMeshObstacle obstaculo;
    [SerializeField] AudioSource sonido;
    [SerializeField] ParticleSystem polvo;
    [SerializeField] float alturaCaida = 3f;
    [Tooltip("Los escombros más pesados que esto quedan fijos al terminar de caer.")]
    [SerializeField] float masaParaCongelar = 50f;
    [SerializeField] float segundosHastaCongelar = 4f;
    [SerializeField] float radioDano = 2.5f;
    [SerializeField] float dano = 30f;

    Vector3[] posicionesFinales;
    Quaternion[] rotacionesFinales;
    Rigidbody[] cuerpos;

    void Awake()
    {
        posicionesFinales = new Vector3[escombros.Length];
        rotacionesFinales = new Quaternion[escombros.Length];
        cuerpos = new Rigidbody[escombros.Length];
        for (int i = 0; i < escombros.Length; i++)
        {
            posicionesFinales[i] = escombros[i].position;
            rotacionesFinales[i] = escombros[i].rotation;
            cuerpos[i] = escombros[i].GetComponent<Rigidbody>();
            if (cuerpos[i] != null)
            {
                cuerpos[i].isKinematic = true;
            }
            escombros[i].gameObject.SetActive(false);
        }
        obstaculo.enabled = false;
    }

    void Start()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.EmergenciaIniciada += EmpezarCuentaRegresiva;
        }
    }

    void OnDestroy()
    {
        if (GestorEmergencia.Instancia != null)
        {
            GestorEmergencia.Instancia.EmergenciaIniciada -= EmpezarCuentaRegresiva;
        }
    }

    void EmpezarCuentaRegresiva()
    {
        StartCoroutine(Derrumbe());
    }

    IEnumerator Derrumbe()
    {
        yield return new WaitForSeconds(segundosTrasLaAlarma);

        // Los escombros aparecen arriba y caen con la gravedad de Unity: primero los de abajo,
        // después los de encima (cada uno un poco más alto), sin chocar con el dintel de la puerta.
        for (int i = 0; i < escombros.Length; i++)
        {
            Renderer forma = escombros[i].GetComponent<Renderer>();
            float mitad = forma != null ? forma.bounds.extents.y : 0.3f;
            float techo = transform.position.y + 2.45f - (posicionesFinales[i].y + mitad);
            float altura = Mathf.Clamp(alturaCaida * Random.Range(0.6f, 1f) + i * 0.04f, 0.15f, Mathf.Max(0.15f, techo));
            escombros[i].SetPositionAndRotation(posicionesFinales[i] + Vector3.up * altura,
                rotacionesFinales[i] * Quaternion.Euler(Random.Range(-25f, 25f), Random.Range(-40f, 40f), Random.Range(-25f, 25f)));
            escombros[i].gameObject.SetActive(true);
            if (cuerpos[i] != null)
            {
                cuerpos[i].isKinematic = false;
                cuerpos[i].linearVelocity = Vector3.down * Random.Range(1f, 3f);
                cuerpos[i].angularVelocity = Random.insideUnitSphere * 2f;
            }
        }
        if (sonido != null) sonido.Play();
        if (polvo != null) polvo.Play();
        EfectosCamara.SacudirDesde(transform.position, 1.6f, 35f);

        // Si el jugador estaba justo debajo, le cae algo encima.
        SaludJugador salud = FindAnyObjectByType<SaludJugador>();
        if (salud != null)
        {
            Vector3 diferencia = salud.transform.position - transform.position;
            diferencia.y = 0f;
            if (diferencia.magnitude < radioDano && salud.transform.position.y < transform.position.y + 2f)
            {
                salud.RecibirDano(dano);
                HUDSimulacro.Mensaje("¡Te cayeron escombros encima!", 3f);
            }
        }

        // Los escombros sin Rigidbody (si los hubiera) bajan con una animación simple.
        for (float t = 0f; t < 1f; t += Time.deltaTime * 2.5f)
        {
            float caida = t * t;
            for (int i = 0; i < escombros.Length; i++)
            {
                if (cuerpos[i] == null)
                {
                    escombros[i].position = posicionesFinales[i] + Vector3.up * alturaCaida * (1f - caida);
                }
            }
            yield return null;
        }

        // Desde ahora nadie pasa por aquí: el NavMesh se recorta y se avisa a todos.
        obstaculo.enabled = true;
        GestorEmergencia.Instancia.BloquearRuta();
        HUDSimulacro.Mensaje("¡Derrumbe en la salida principal! Usa la SALIDA DE EMERGENCIA (lado este).", 6f);

        // Cuando ya cayeron, los escombros grandes quedan fijos (el jugador no puede apartarlos).
        yield return new WaitForSeconds(segundosHastaCongelar);
        foreach (Rigidbody cuerpo in cuerpos)
        {
            if (cuerpo != null && cuerpo.mass >= masaParaCongelar)
            {
                cuerpo.isKinematic = true;
            }
        }
    }
}
