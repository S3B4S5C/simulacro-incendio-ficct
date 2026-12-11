using UnityEngine;

// Un paso de la propagación: a cierto segundo se enciende un fuego y/o se llena una zona de humo.
[System.Serializable]
public class EtapaPropagacion
{
    [Tooltip("Segundos desde que empieza el incendio.")]
    public float segundo;
    public Fuego fuego;
    public ZonaHumo humo;
    [Tooltip("Si la puerta del laboratorio está cerrada, este fuego no aparece.")]
    public bool frenadaPorPuerta;
}
