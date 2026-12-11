using UnityEngine;

// Misión: con la alarma sonando, entrar a un aula y confirmar que quedó vacía.
public class MisionRevisarAula : Mision
{
    [SerializeField] string nombreAula = "Aula 4-3";
    [SerializeField] Vector3 tamano = new Vector3(6f, 3f, 8f);

    Transform jugador;
    PersonaNPC[] personas;
    bool cumplida;
    float proximoAviso;

    public override string Titulo => $"Revisar que el {nombreAula} quede vacía";
    public override bool Cumplida => cumplida;

    void Start()
    {
        ControladorPrimeraPersona controlador = FindAnyObjectByType<ControladorPrimeraPersona>();
        if (controlador != null)
        {
            jugador = controlador.transform;
        }
        personas = FindObjectsByType<PersonaNPC>();
    }

    void Update()
    {
        GestorEmergencia gestor = GestorEmergencia.Instancia;
        if (cumplida || jugador == null || gestor == null || !gestor.HayEmergencia || !Contiene(jugador.position))
        {
            return;
        }

        int dentro = 0;
        foreach (PersonaNPC persona in personas)
        {
            if (Contiene(persona.transform.position) && persona.Estado != EstadoPersona.Siguiendo)
            {
                dentro++;
            }
        }

        if (dentro == 0)
        {
            cumplida = true;
            HUDSimulacro.Mensaje($"Revisaste el {nombreAula}: está vacía.");
        }
        else if (Time.time > proximoAviso)
        {
            HUDSimulacro.Mensaje($"Todavía hay {dentro} persona(s) en el {nombreAula}.");
            proximoAviso = Time.time + 4f;
        }
    }

    bool Contiene(Vector3 posicion)
    {
        Vector3 local = posicion - transform.position;
        return Mathf.Abs(local.x) <= tamano.x / 2f
            && Mathf.Abs(local.z) <= tamano.z / 2f
            && local.y > -0.5f && local.y < tamano.y;
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.2f, 0.6f, 1f, 0.5f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * tamano.y / 2f, tamano);
    }
}
