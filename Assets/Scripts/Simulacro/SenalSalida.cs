using UnityEngine;

// Señal de salida con el material de Shader Graph "SenalSalida".
// Le pasa al shader el estado: 0 = normal (verde fijo), 1 = emergencia (verde que late),
// 2 = salida bloqueada (rojo que parpadea).
public class SenalSalida : MonoBehaviour
{
    static readonly int idEstado = Shader.PropertyToID("_Estado");

    [SerializeField] Renderer pantalla;
    [Tooltip("Marca las señales que apuntan a la salida que se puede bloquear.")]
    [SerializeField] bool indicaSalidaBloqueable;

    Material material;
    float estadoActual = -1f;

    void Awake()
    {
        // .material crea una copia para esta señal: cada una puede tener su propio estado.
        material = pantalla.material;
    }

    void Update()
    {
        GestorEmergencia gestor = GestorEmergencia.Instancia;
        EstadoEmergencia estado = gestor != null ? gestor.Estado : EstadoEmergencia.Normal;

        float valor = 0f;
        if (estado == EstadoEmergencia.Emergencia)
        {
            valor = 1f;
        }
        else if (estado == EstadoEmergencia.SalidaBloqueada)
        {
            valor = indicaSalidaBloqueable ? 2f : 1f;
        }

        if (valor != estadoActual)
        {
            estadoActual = valor;
            material.SetFloat(idEstado, valor);
        }
    }
}
