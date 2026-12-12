using System.Collections;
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

    [Header("Balizas (opcional): brillan al ritmo de las luces rojas")]
    [SerializeField] Renderer[] balizas;
    [SerializeField] Color colorBaliza = new Color(1f, 0.1f, 0.05f);
    [SerializeField] float brilloBaliza = 6f;

    bool activas;
    MaterialPropertyBlock bloque;
    static readonly int idEmision = Shader.PropertyToID("_EmissionColor");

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

        foreach (Light luz in luces)
        {
            luz.enabled = true;
        }
        StartCoroutine(CorteDeEnergia());
    }

    // Antes de apagarse, las luces normales parpadean un momento, como en un corte real.
    IEnumerator CorteDeEnergia()
    {
        for (int i = 0; i < 5; i++)
        {
            CambiarLucesNormales(i % 2 == 1);
            yield return new WaitForSeconds(Random.Range(0.05f, 0.18f));
        }
        CambiarLucesNormales(false);
        if (lamparas != null && materialLamparaApagada != null)
        {
            foreach (Renderer lampara in lamparas)
            {
                lampara.sharedMaterial = materialLamparaApagada;
            }
        }
    }

    void CambiarLucesNormales(bool encendidas)
    {
        if (lucesNormales == null)
        {
            return;
        }
        foreach (Light luz in lucesNormales)
        {
            luz.enabled = encendidas;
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

        // La pieza de la baliza brilla (y con el bloom deja un halo rojo).
        if (balizas != null && balizas.Length > 0)
        {
            bloque ??= new MaterialPropertyBlock();
            bloque.SetColor(idEmision, colorBaliza * (0.15f + latido * brilloBaliza));
            foreach (Renderer baliza in balizas)
            {
                baliza.SetPropertyBlock(bloque);
            }
        }
    }
}
