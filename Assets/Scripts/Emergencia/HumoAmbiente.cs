using UnityEngine;

// La niebla de la escena hace de humo. Con la emergencia aparece una neblina leve,
// y se vuelve muy densa cuando el jugador está dentro de una zona de humo.
public class HumoAmbiente : MonoBehaviour
{
    [SerializeField] Color colorHumo = new Color(0.35f, 0.35f, 0.35f);
    [SerializeField] float densidadMaxima = 0.06f;
    [SerializeField] float segundosHastaMaximo = 30;

    [Header("Zonas de humo (simulacro FICCT)")]
    [Tooltip("Densidad extra de la niebla con una zona de humo al máximo.")]
    [SerializeField] float densidadEnZona = 0.12f;
    [SerializeField] float velocidadCambio = 0.08f;

    bool activo;
    static float humoReportado;   // la zona de humo más densa en la que está el jugador este cuadro

    // Densidad del humo alrededor del jugador (0 a 1), para los efectos de pantalla.
    public static float HumoActual { get; private set; }

    // Las zonas de humo llaman a esto cada cuadro con su densidad (0 a 1).
    public static void ReportarHumo(float densidad)
    {
        humoReportado = Mathf.Max(humoReportado, densidad);
    }

    public void Activar()
    {
        activo = true;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = colorHumo;
        RenderSettings.fogDensity = 0f;
    }

    // LateUpdate corre después de todos los Update: las zonas de humo ya reportaron este cuadro.
    void LateUpdate()
    {
        float humo = humoReportado;
        humoReportado = 0f;
        HumoActual = Mathf.MoveTowards(HumoActual, humo, Time.deltaTime * 0.8f);

        if (!activo)
        {
            // Aunque no haya alarma, si el jugador entra al humo la niebla se enciende.
            if (humo <= 0f)
            {
                return;
            }
            Activar();
        }

        // La neblina general sube despacio; el humo de una zona suma encima.
        float objetivo = densidadMaxima + humo * densidadEnZona;
        float paso = humo > 0f || RenderSettings.fogDensity > densidadMaxima ? velocidadCambio : densidadMaxima / segundosHastaMaximo;
        RenderSettings.fogDensity = Mathf.MoveTowards(RenderSettings.fogDensity, objetivo, paso * Time.deltaTime);
    }
}
