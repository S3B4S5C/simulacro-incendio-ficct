using UnityEngine;

// Base de las misiones extra. El HUD y la pantalla de resultados las listan.
public abstract class Mision : MonoBehaviour
{
    [SerializeField] int orden;

    public int Orden => orden;
    public abstract string Titulo { get; }
    public abstract bool Cumplida { get; }

    // Texto corto con el avance, por ejemplo "2/3".
    public virtual string Progreso => Cumplida ? "listo" : "pendiente";
}
