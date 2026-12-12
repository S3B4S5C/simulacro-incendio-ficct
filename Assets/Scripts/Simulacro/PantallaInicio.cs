using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Portada del simulacro: título, la situación y los controles. El juego está en pausa
// hasta pulsar "Comenzar" (o Enter). Al reiniciar desde los resultados ya no se muestra.
public class PantallaInicio : MonoBehaviour
{
    static bool yaComenzo;

    [SerializeField] GameObject panel;
    [SerializeField] Button botonComenzar;
    [SerializeField] GameObject hud;

    public static bool Visible { get; private set; }

    // Al entrar a Play Mode en el editor, la portada vuelve a mostrarse.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reiniciar()
    {
        yaComenzo = false;
        Visible = false;
    }

    void Start()
    {
        botonComenzar.onClick.AddListener(Comenzar);
        if (yaComenzo)
        {
            panel.SetActive(false);
            return;
        }
        Visible = true;
        panel.SetActive(true);
        if (hud != null) hud.SetActive(false);
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Update()
    {
        Keyboard teclado = Keyboard.current;
        if (Visible && teclado != null && (teclado.enterKey.wasPressedThisFrame || teclado.spaceKey.wasPressedThisFrame))
        {
            Comenzar();
        }
    }

    public void Comenzar()
    {
        if (!Visible)
        {
            return;
        }
        Visible = false;
        yaComenzo = true;
        panel.SetActive(false);
        if (hud != null) hud.SetActive(true);
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
}
