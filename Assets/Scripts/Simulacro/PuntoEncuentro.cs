using UnityEngine;

// El punto de encuentro en el patio. Reparte lugares para que las personas no se amontonen
// y dice si una posición está dentro de la zona.
public class PuntoEncuentro : MonoBehaviour
{
    public static PuntoEncuentro Instancia { get; private set; }

    [SerializeField] Vector3 tamano = new Vector3(12f, 4f, 8f);
    [SerializeField] float separacion = 1.3f;

    int siguienteLugar;

    void Awake()
    {
        Instancia = this;
    }

    void OnDestroy()
    {
        if (Instancia == this)
        {
            Instancia = null;
        }
    }

    public bool Contiene(Vector3 posicion)
    {
        Vector3 local = posicion - transform.position;
        return Mathf.Abs(local.x) <= tamano.x / 2f
            && Mathf.Abs(local.z) <= tamano.z / 2f
            && local.y > -1f && local.y < tamano.y;
    }

    // Devuelve el siguiente lugar libre de una cuadrícula dentro de la zona.
    public Vector3 ReservarLugar()
    {
        int columnas = Mathf.Max(1, Mathf.FloorToInt((tamano.x - 2f) / separacion));
        int filas = Mathf.Max(1, Mathf.FloorToInt((tamano.z - 2f) / separacion));
        int indice = siguienteLugar % (columnas * filas);
        siguienteLugar++;

        float x = -((columnas - 1) * separacion) / 2f + (indice % columnas) * separacion;
        float z = -((filas - 1) * separacion) / 2f + (indice / columnas) * separacion;
        return transform.position + new Vector3(x, 0f, z);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(0.1f, 0.9f, 0.3f, 0.4f);
        Gizmos.DrawWireCube(transform.position + Vector3.up * tamano.y / 2f, tamano);
    }
}
