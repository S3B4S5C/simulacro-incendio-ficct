// Misión: dar la alarma con un pulsador antes de que salte la alarma automática.
public class MisionPulsador : Mision
{
    public override string Titulo => "Activar un pulsador de alarma";

    public override bool Cumplida => GestorEmergencia.Instancia != null && GestorEmergencia.Instancia.IniciadaPorPulsador;

    public override string Progreso
    {
        get
        {
            GestorEmergencia gestor = GestorEmergencia.Instancia;
            if (Cumplida) return "listo";
            if (gestor != null && gestor.HayEmergencia) return "fallida: sonó la alarma automática";
            return "pendiente";
        }
    }
}
