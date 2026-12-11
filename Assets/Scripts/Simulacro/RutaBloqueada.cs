using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Un tiempo después de la alarma se derrumba el techo frente a la salida principal.
// El NavMeshObstacle con carve recorta el NavMesh y las personas recalculan su ruta
// hacia la salida de emergencia.
public class RutaBloqueada : MonoBehaviour
{
    [SerializeField] float segundosTrasLaAlarma = 50f;
    [SerializeField] Transform[] escombros;
    [SerializeField] NavMeshObstacle obstaculo;
    [SerializeField] AudioSource sonido;
    [SerializeField] ParticleSystem polvo;
    [SerializeField] float alturaCaida = 3f;

    Vector3[] posicionesFinales;

    void Awake()
    {
        posicionesFinales = new Vector3[escombros.Length];
        for (int i = 0; i < escombros.Length; i++)
        {
            posicionesFinales[i] = escombros[i].position;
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

        // Los escombros caen desde el techo.
        for (int i = 0; i < escombros.Length; i++)
        {
            escombros[i].position = posicionesFinales[i] + Vector3.up * alturaCaida;
            escombros[i].gameObject.SetActive(true);
        }
        if (sonido != null) sonido.Play();
        if (polvo != null) polvo.Play();

        for (float t = 0f; t < 1f; t += Time.deltaTime * 2.5f)
        {
            float caida = t * t;   // acelera como una caída real
            for (int i = 0; i < escombros.Length; i++)
            {
                escombros[i].position = posicionesFinales[i] + Vector3.up * alturaCaida * (1f - caida);
            }
            yield return null;
        }
        for (int i = 0; i < escombros.Length; i++)
        {
            escombros[i].position = posicionesFinales[i];
        }

        // Desde ahora nadie pasa por aquí: el NavMesh se recorta y se avisa a todos.
        obstaculo.enabled = true;
        GestorEmergencia.Instancia.BloquearRuta();
        HUDSimulacro.Mensaje("¡Derrumbe en la salida principal! Usa la SALIDA DE EMERGENCIA (lado este).", 6f);
    }
}
