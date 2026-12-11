using UnityEngine;

// Al empezar la emergencia se cortan las luces normales y quedan solo las de emergencia,
// que laten en rojo. También baja el sol y la luz del cielo.
public class LucesAlarma : MonoBehaviour
{
    [SerializeField] Light[] luces;
    [SerializeField] Light sol;
    [SerializeField] float intensidadMaxima = 4f;
    [SerializeField] float velocidad = 2f;
    [SerializeField] float intendidadSolEmergencia = 0.4f;
    [SerializeField] float intensidadCieloEmergencia = 0.3f;

    [Header("Luces normales (se cortan)")]
    [SerializeField] Light[] lucesNormales;
    [SerializeField] Renderer[] lamparas;
    [SerializeField] Material materialLamparaApagada;

    bool activas;

    void Awake()
    {
        foreach (Light luz in luces)
        {
            luz.enabled = false;
        }
    }

    public void Activar()
    {
        activas = true;
        if (sol != null)
        {
            sol.intensity = intendidadSolEmergencia;
        }

        RenderSettings.ambientIntensity = intensidadCieloEmergencia;
        DynamicGI.UpdateEnvironment();

        // Corte de energía: se apagan las luces de aulas y pasillos.
        if (lucesNormales != null)
        {
            foreach (Light luz in lucesNormales)
            {
                luz.enabled = false;
            }
        }
        if (lamparas != null && materialLamparaApagada != null)
        {
            foreach (Renderer lampara in lamparas)
            {
                lampara.sharedMaterial = materialLamparaApagada;
            }
        }

        foreach (Light luz in luces)
        {
            luz.enabled = true;
        }
    }

    void Update()
    {
        if (!activas)
        {
            return;
        }

        float latido = Mathf.PingPong(Time.time * velocidad, 1f);
        foreach (Light luz in luces)
        {
            luz.intensity = latido * intensidadMaxima;
        }
    }
}
