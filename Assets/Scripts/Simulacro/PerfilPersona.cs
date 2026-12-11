// Cómo se comporta cada persona. No todas reaccionan igual ante la alarma.
public enum PerfilPersona
{
    Normal,       // evacúa a paso firme
    Rapida,       // corre hacia la salida
    Lenta,        // camina despacio (por ejemplo, un docente mayor)
    Desorientada, // con la alarma se queda quieta hasta que el jugador la guía
    Atrapada      // herida o atrapada: no se mueve hasta que el jugador la ayuda (tecla E)
}
