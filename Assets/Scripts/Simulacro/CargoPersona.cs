// Quién es cada persona dentro de la facultad. Rescatar a alguien suma puntos según su cargo.
public enum CargoPersona
{
    Alumno,
    Administrativo,
    AuxiliarLaboratorio,
    Docente,
    Decano
}

public static class CargoPersonaExtensiones
{
    // Puntos que da llevar a esta persona al punto de encuentro.
    public static int Puntos(this CargoPersona cargo)
    {
        switch (cargo)
        {
            case CargoPersona.Decano: return 100;
            case CargoPersona.Docente: return 50;
            case CargoPersona.AuxiliarLaboratorio: return 30;
            case CargoPersona.Administrativo: return 20;
            default: return 10;
        }
    }

    public static string Titulo(this CargoPersona cargo)
    {
        switch (cargo)
        {
            case CargoPersona.Decano: return "Decano";
            case CargoPersona.Docente: return "Docente";
            case CargoPersona.AuxiliarLaboratorio: return "Aux. de laboratorio";
            case CargoPersona.Administrativo: return "Administrativo";
            default: return "Alumno";
        }
    }
}
