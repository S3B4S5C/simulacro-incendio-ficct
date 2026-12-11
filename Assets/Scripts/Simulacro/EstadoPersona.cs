// En qué está cada persona en este momento.
public enum EstadoPersona
{
    Rutina,       // antes de la alarma: camina por el pasillo y entra y sale de aulas
    Evacuando,    // va hacia el punto de encuentro
    Desorientada, // quieta, mirando a los lados
    Atrapada,     // en el suelo, pide ayuda
    Siguiendo,    // sigue al jugador hasta la salida
    ASalvo        // llegó al punto de encuentro
}
