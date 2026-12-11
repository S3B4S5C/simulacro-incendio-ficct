using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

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

    float vida;
    float tiempoEnLlamas;   // segundos que le quedan ardiendo
    float humoEsteCuadro;   // daño por segundo del humo que respira en este cuadro
    bool derrotado;

    public float Vida => vida;
    public float VidaMaxima => vidaMaxima;
    public bool EstaVivo => !derrotado;
    public bool EnHumo { get; private set; }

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
    }

    void MostrarQuemadura(bool ardiendo)
    {
        if (pantallaRoja != null)
        {
            // Cuanta menos vida, más roja la pantalla. Mientras arde, además titila.
            float alfa = (1f - vida / vidaMaxima) * 0.5f;
            if (ardiendo)
            {
                alfa += 0.15f + Mathf.PingPong(Time.time * 2f, 0.15f);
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
        if (mensajeFinal != null) mensajeFinal.SetActive(true);
        Debug.Log("El jugador no sobrevivió.");
        Murio?.Invoke();
    }
}
