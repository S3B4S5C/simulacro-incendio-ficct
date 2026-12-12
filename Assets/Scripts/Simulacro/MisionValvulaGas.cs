// Misión: cerrar la llave de paso del gas antes de que explote el cilindro del laboratorio.
public class MisionValvulaGas : Mision
{
    [UnityEngine.SerializeField] ValvulaGas valvula;
    [UnityEngine.SerializeField] CilindroGas cilindro;

    public override string Titulo => "Cerrar la llave de gas del laboratorio";
    public override bool Cumplida => valvula != null && valvula.Cerrada && (cilindro == null || !cilindro.Exploto);

    public override string Progreso
    {
        get
        {
            if (Cumplida) return "listo";
            if (cilindro != null && cilindro.Exploto) return "fallida: explotó el cilindro";
            return "pendiente";
        }
    }
}
