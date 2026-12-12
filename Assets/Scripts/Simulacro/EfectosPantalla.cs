using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Post-procesado que reacciona a lo que le pasa al jugador (un Volume global propio):
// - humo: la imagen pierde color, se oscurece en los bordes y lo lejano se desenfoca;
// - poca vida o fuego: bordes rojos que laten y aberración cromática;
// - golpes y explosiones: un destello blanco y un tirón de la imagen;
// - emergencia: un tono un poco más cálido y apagado.
public class EfectosPantalla : MonoBehaviour
{
    static EfectosPantalla instancia;

    [SerializeField] Volume volumen;
    [SerializeField] SaludJugador salud;

    Vignette vineta;
    ColorAdjustments color;
    ChromaticAberration aberracion;
    DepthOfField desenfoque;
    FilmGrain grano;
    LensDistortion distorsion;

    float vidaAnterior;
    float golpe;      // se carga al recibir daño y baja sola
    float destello;   // explosión

    // Un destello blanco, por ejemplo con la explosión (1 = muy fuerte).
    public static void Destello(float intensidad)
    {
        if (instancia != null)
        {
            instancia.destello = Mathf.Max(instancia.destello, intensidad);
        }
    }

    void Awake()
    {
        instancia = this;
    }

    void OnDestroy()
    {
        if (instancia == this)
        {
            instancia = null;
        }
    }

    void Start()
    {
        // volumen.profile crea una copia del perfil solo para esta partida: el asset no se modifica.
        VolumeProfile perfil = volumen.profile;
        perfil.TryGet(out vineta);
        perfil.TryGet(out color);
        perfil.TryGet(out aberracion);
        perfil.TryGet(out desenfoque);
        perfil.TryGet(out grano);
        perfil.TryGet(out distorsion);
        vidaAnterior = salud != null ? salud.Vida : 100f;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || salud == null)
        {
            return;
        }

        GestorEmergencia gestor = GestorEmergencia.Instancia;
        bool emergencia = gestor != null && gestor.HayEmergencia;
        float humo = HumoAmbiente.HumoActual;
        float peligro = 1f - Mathf.Clamp01(salud.Vida / salud.VidaMaxima);

        // Cada punto de vida perdido de golpe carga el efecto de impacto.
        float perdida = vidaAnterior - salud.Vida;
        if (perdida > 3f)
        {
            golpe = Mathf.Min(1f, golpe + perdida * 0.03f);
        }
        vidaAnterior = salud.Vida;
        golpe = Mathf.MoveTowards(golpe, 0f, dt * 1.2f);
        destello = Mathf.MoveTowards(destello, 0f, dt * 1.8f);

        float latido = peligro > 0.5f ? (0.5f + 0.5f * Mathf.Sin(Time.time * 7f)) * (peligro - 0.5f) * 2f : 0f;
        float rojo = Mathf.Clamp01(peligro * 1.2f + golpe + (salud.Ardiendo ? 0.6f : 0f));

        if (vineta != null)
        {
            vineta.intensity.value = 0.2f + humo * 0.22f + peligro * 0.2f + latido * 0.12f + golpe * 0.15f;
            vineta.color.value = Color.Lerp(Color.black, new Color(0.6f, 0.02f, 0f), rojo);
        }
        if (color != null)
        {
            color.saturation.value = -humo * 40f - peligro * 35f - (emergencia ? 8f : 0f);
            Color filtro = emergencia ? new Color(1f, 0.93f, 0.86f) : Color.white;
            filtro = Color.Lerp(filtro, new Color(0.82f, 0.8f, 0.78f), humo * 0.6f);
            color.colorFilter.value = filtro;
            color.postExposure.value = destello * 2.5f - humo * 0.25f;
        }
        if (aberracion != null)
        {
            aberracion.intensity.value = Mathf.Clamp01(peligro * 0.45f + golpe * 0.6f + destello * 0.8f);
        }
        if (distorsion != null)
        {
            distorsion.intensity.value = -0.25f * Mathf.Max(golpe, destello);
        }
        if (grano != null)
        {
            grano.intensity.value = 0.12f + humo * 0.35f;
        }
        if (desenfoque != null)
        {
            // Dentro del humo lo lejano se pierde: el desenfoque empieza cada vez más cerca.
            bool activo = humo > 0.05f;
            desenfoque.mode.value = activo ? DepthOfFieldMode.Gaussian : DepthOfFieldMode.Off;
            desenfoque.gaussianStart.value = Mathf.Lerp(25f, 2.5f, humo);
            desenfoque.gaussianEnd.value = Mathf.Lerp(50f, 10f, humo);
        }
    }
}
