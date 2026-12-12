using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Pantalla final: tiempo de evacuación, personas salvadas, misiones cumplidas y
// si el simulacro fue un éxito o un fracaso. Desde aquí se reinicia (botón o tecla R).
public class PantallaResultados : MonoBehaviour
{
    [SerializeField] GameObject panel;
    [SerializeField] Image fondo;
    [SerializeField] TMP_Text titulo;
    [SerializeField] TMP_Text detalle;
    [SerializeField] Button botonReiniciar;
    [SerializeField] Button botonSalir;   // opcional
    [SerializeField] GameObject hud;

    void Awake()
    {
        panel.SetActive(false);
        botonReiniciar.onClick.AddListener(Reiniciar);
        if (botonSalir != null)
        {
            botonSalir.onClick.AddListener(MenuPausa.Salir);
        }
    }

    public void Mostrar(bool exito, string motivo, float segundos, PersonaNPC[] personas, Mision[] misiones)
    {
        PersonaNPC[] necesitaban = personas.Where(p => p.NecesitaAyuda).OrderByDescending(p => p.Puntos).ToArray();
        PersonaNPC[] rescatadas = necesitaban.Where(p => p.FueRescatada).ToArray();
        int puntaje = rescatadas.Sum(p => p.Puntos);
        int maximo = necesitaban.Sum(p => p.Puntos);
        int aSalvo = personas.Count(p => p.EstaASalvo);

        if (hud != null)
        {
            hud.SetActive(false);
        }
        panel.SetActive(true);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        titulo.text = exito ? "SIMULACRO EXITOSO" : "SIMULACRO FALLIDO";
        titulo.color = exito ? new Color(0.35f, 1f, 0.5f) : new Color(1f, 0.35f, 0.3f);
        fondo.color = exito ? new Color(0.02f, 0.12f, 0.05f, 0.92f) : new Color(0.15f, 0.02f, 0.02f, 0.92f);

        int minutos = Mathf.FloorToInt(segundos / 60f);
        int resto = Mathf.FloorToInt(segundos % 60f);

        int cumplidas = 0;
        StringBuilder lista = new StringBuilder();
        foreach (Mision mision in misiones)
        {
            if (mision.Cumplida) cumplidas++;
            string marca = mision.Cumplida ? "<color=#5f5>[OK]</color>" : "<color=#f66>[--]</color>";
            lista.AppendLine($"   {marca} {mision.Titulo}  <color=#aaa>({mision.Progreso})</color>");
        }

        StringBuilder texto = new StringBuilder();
        texto.AppendLine(motivo);
        texto.AppendLine();
        texto.AppendLine($"Tiempo de evacuación: <b>{minutos:00}:{resto:00}</b>");
        texto.AppendLine($"Puntaje: <b><color=#fc6>{puntaje}</color> / {maximo}</b>");
        texto.AppendLine($"Personas salvadas por ti: <b>{rescatadas.Length}/{necesitaban.Length}</b>" +
                         (rescatadas.Length > 0
                             ? "  <size=75%><color=#ccc>(" + string.Join(", ", rescatadas.Select(p => $"{p.Nombre} +{p.Puntos}")) + ")</color></size>"
                             : ""));
        texto.AppendLine($"Personas en el punto de encuentro: <b>{aSalvo}/{personas.Length}</b>");
        texto.AppendLine($"Misiones cumplidas: <b>{cumplidas}/{misiones.Length}</b>");
        texto.Append(lista);
        texto.AppendLine();
        texto.Append("<color=#ccc>Pulsa R o el botón para reiniciar</color>");
        detalle.text = texto.ToString();
    }

    void Update()
    {
        if (panel.activeSelf && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
        {
            Reiniciar();
        }
    }

    public void Reiniciar()
    {
        MenuPausa.Reiniciar();
    }
}
