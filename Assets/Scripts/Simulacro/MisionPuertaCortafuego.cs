using UnityEngine;

// Misión: cerrar la puerta del laboratorio para frenar el humo.
public class MisionPuertaCortafuego : Mision
{
    [SerializeField] PuertaCortafuego puerta;

    public override string Titulo => "Cerrar la puerta del laboratorio (piso 2)";
    public override bool Cumplida => puerta != null && puerta.Cerrada;
}
