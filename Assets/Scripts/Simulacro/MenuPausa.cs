using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Con Esc se pausa el simulacro: el tiempo se detiene y aparecen Continuar, Reiniciar y Salir.
public class MenuPausa : MonoBehaviour
{
    [SerializeField] GameObject panel;
    [SerializeField] Button botonContinuar;
    [SerializeField] Button botonReiniciar;
    [SerializeField] Button botonSalir;

    public static bool Pausado { get; private set; }

    void Awake()
    {
        Pausado = false;
        panel.SetActive(false);
        botonContinuar.onClick.AddListener(Continuar);
        botonReiniciar.onClick.AddListener(Reiniciar);
        botonSalir.onClick.AddListener(Salir);
    }

    void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            return;
        }
        bool terminado = GestorSimulacro.Instancia != null && GestorSimulacro.Instancia.Terminado;
        if (PantallaInicio.Visible || terminado)
        {
            return;
        }
        if (Pausado) Continuar();
        else Pausar();
    }

    public void Pausar()
    {
        Pausado = true;
        panel.SetActive(true);
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void Continuar()
    {
        Pausado = false;
        panel.SetActive(false);
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    public static void Reiniciar()
    {
        Pausado = false;
        AudioListener.pause = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public static void Salir()
    {
        AudioListener.pause = false;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
