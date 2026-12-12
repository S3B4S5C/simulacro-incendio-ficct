using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Random = UnityEngine.Random;

// La vida del jugador. Si toca el fuego se prende: pierde vida poco a poco,
// la pantalla se pone roja y ve llamas. En el humo también pierde vida,
// más rápido de pie que agachado. Si la vida llega a 0, pierde.
public class SaludJugador : MonoBehaviour
{
    [Header("Vida")]
    [SerializeField] float vidaMaxima = 100f;
    [SerializeField] float danoPorSegundo = 20f;
    [SerializeField] float segundosEnLlamas = 2f;   // sigue ardiendo un rato después de salir del fuego

    [Header("Humo")]
    [Tooltip("Parte del daño del humo que recibe agachado (0.25 = la cuarta parte).")]
    [SerializeField] float factorHumoAgachado = 0.25f;

    [Header("Referencias")]
    [SerializeField] ControladorPrimeraPersona controlador;
    [SerializeField] Slider barraVida;
    [SerializeField] Image pantallaRoja;
    [SerializeField] ParticleSystem llamasEnVista;
    [SerializeField] AudioSource sonidoQuemadura;
    [SerializeField] GameObject mensajeFinal;   // opcional: en la FICCT la pantalla de resultados lo reemplaza

    [Header("Sonidos del cuerpo (opcionales)")]
    [SerializeField] AudioSource fuenteVoz;     // tos
    [SerializeField] AudioClip sonidoTos;
    [SerializeField] AudioSource latido;        // en bucle; suena con poca vida
    [SerializeField] AudioSource respiracion;   // en bucle; suena sin aliento o en el humo

    float vida;
    float tiempoEnLlamas;   // segundos que le quedan ardiendo
    float humoEsteCuadro;   // daño por segundo del humo que respira en este cuadro
    bool derrotado;
    float proximaTos;

    public float Vida => vida;
    public float VidaMaxima => vidaMaxima;
    public bool EstaVivo => !derrotado;
    public bool EnHumo { get; private set; }
    public bool Ardiendo => tiempoEnLlamas > 0f;

    // El gestor del simulacro escucha este evento para mostrar los resultados.
    public event Action Murio;

    void Start()
    {
        vida = vidaMaxima;
        if (barraVida != null)
        {
            barraVida.maxValue = vidaMaxima;
            barraVida.value = vida;
        }
        if (mensajeFinal != null)
        {
            mensajeFinal.SetActive(false);
        }
    }

    // La llama el fuego en cada cuadro mientras el jugador lo toca.
    public void Prender()
    {
        tiempoEnLlamas = segundosEnLlamas;
    }

    // Daño de un golpe (escombros, explosión): se descuenta de una vez.
    public void RecibirDano(float cantidad)
    {
        if (derrotado || cantidad <= 0f)
        {
            return;
        }
        vida -= cantidad;
        if (barraVida != null)
        {
            barraVida.value = vida;
        }
        if (vida <= 0f)
        {
            Perder();
        }
    }

    // La llama una zona de humo en cada cuadro mientras el jugador está dentro.
    public void RespirarHumo(float danoHumoPorSegundo)
    {
        humoEsteCuadro = Mathf.Max(humoEsteCuadro, danoHumoPorSegundo);
    }

    void Update()
    {
        if (derrotado)
        {
            // Sin pantalla de resultados, con R se vuelve a cargar la escena desde el principio.
            if (mensajeFinal != null && Keyboard.current.rKey.wasPressedThisFrame)
            {
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
            return;
        }

        bool ardiendo = tiempoEnLlamas > 0f;
        float dano = 0f;
        if (ardiendo)
        {
            tiempoEnLlamas -= Time.deltaTime;
            dano += danoPorSegundo;
        }

        // Cerca del suelo hay menos humo: agachado se respira mejor.
        EnHumo = humoEsteCuadro > 0f;
        if (EnHumo)
        {
            bool agachado = controlador != null && controlador.Agachado;
            dano += humoEsteCuadro * (agachado ? factorHumoAgachado : 1f);
        }
        humoEsteCuadro = 0f;

        if (dano > 0f)
        {
            // Time.deltaTime son los segundos desde el cuadro anterior:
            // multiplicar por él hace que se pierda "dano" en cada segundo.
            vida -= dano * Time.deltaTime;
            if (barraVida != null)
            {
                barraVida.value = vida;
            }
            if (vida <= 0f)
            {
                Perder();
                return;
            }
        }

        MostrarQuemadura(ardiendo);
        SonidosDelCuerpo();
    }

    void SonidosDelCuerpo()
    {
        bool agachado = controlador != null && controlador.Agachado;

        // De pie en el humo, tose cada tanto (y la cámara se sacude un poco).
        if (EnHumo && !agachado && Time.time >= proximaTos)
        {
            proximaTos = Time.time + Random.Range(2.5f, 5f);
            if (fuenteVoz != null && sonidoTos != null)
            {
                fuenteVoz.pitch = Random.Range(0.9f, 1.1f);
                fuenteVoz.PlayOneShot(sonidoTos);
            }
            EfectosCamara.Sacudir(0.35f);
        }

        // Con poca vida se oye el corazón; cuanto menos vida, más fuerte.
        if (latido != null)
        {
            float peligro = Mathf.Clamp01(1f - vida / (vidaMaxima * 0.4f));
            Volumen(latido, peligro * 0.8f);
        }

        // Sin aliento (o respirando humo) jadea.
        if (respiracion != null)
        {
            float cansancio = controlador != null ? 1f - controlador.AlientoNormalizado : 0f;
            float jadeo = Mathf.Max(Mathf.Clamp01((cansancio - 0.4f) / 0.6f), EnHumo ? 0.35f : 0f);
            Volumen(respiracion, jadeo * 0.6f);
        }
    }

    static void Volumen(AudioSource fuente, float volumen)
    {
        fuente.volume = Mathf.MoveTowards(fuente.volume, volumen, Time.deltaTime);
        if (fuente.volume > 0.01f && !fuente.isPlaying)
        {
            fuente.Play();
        }
        else if (fuente.volume <= 0.01f && fuente.isPlaying)
        {
            fuente.Stop();
        }
    }

    void MostrarQuemadura(bool ardiendo)
    {
        if (pantallaRoja != null)
        {
            // Con menos del 60 % de vida la pantalla se va tiñendo de rojo. Mientras arde, además titila.
            float alfa = Mathf.Clamp01((0.6f - vida / vidaMaxima) / 0.6f) * 0.28f;
            if (ardiendo)
            {
                alfa += 0.06f + Mathf.PingPong(Time.time * 2f, 0.08f);
            }
            Color color = pantallaRoja.color;
            color.a = alfa;
            pantallaRoja.color = color;
        }

        if (llamasEnVista == null)
        {
            return;
        }
        // Enciende o apaga las llamas y el sonido solo cuando cambia el estado.
        if (ardiendo && !llamasEnVista.isPlaying)
        {
            llamasEnVista.Play();
            if (sonidoQuemadura != null) sonidoQuemadura.Play();
        }
        else if (!ardiendo && llamasEnVista.isPlaying)
        {
            llamasEnVista.Stop();
            if (sonidoQuemadura != null) sonidoQuemadura.Stop();
        }
    }

    void Perder()
    {
        derrotado = true;
        vida = 0f;
        if (barraVida != null) barraVida.value = 0f;
        if (controlador != null) controlador.enabled = false;   // ya no se mueve, y su OnDisable libera el ratón
        if (llamasEnVista != null) llamasEnVista.Stop();
        if (sonidoQuemadura != null) sonidoQuemadura.Stop();
        if (latido != null) latido.Stop();
        if (respiracion != null) respiracion.Stop();
        if (mensajeFinal != null) mensajeFinal.SetActive(true);
        Debug.Log("El jugador no sobrevivió.");
        Murio?.Invoke();
    }
}
