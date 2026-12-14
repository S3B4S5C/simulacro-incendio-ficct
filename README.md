# Simulacro de incendio en la FICCT (Unity 6)

Segundo parcial: el simulacro de evacuación hecho en clase, ampliado a un simulacro de incendio jugable en
primera persona dentro de la FICCT. El jugador recorre la facultad en horario de clases; a los 15 segundos
empieza un incendio en el laboratorio del piso 2. Hay que dar la alarma, ayudar a las personas que no pueden
salir solas y llegar al punto de encuentro del patio antes de que el fuego y el humo tomen el edificio.

- **Motor:** Unity 6000.4.9f1 (URP, AI Navigation, Input System, Shader Graph)
- **Escena del parcial:** `Assets/Scenes/FICCT.unity` (primera en Build Settings)
- **Escena de la clase:** `Assets/Scenes/Escenario.unity` (se conserva sin cambios)
- **Descarga directa (Release `v1.0`):**
  - [Ejecutable Windows (`SimulacroFICCT-Windows.zip`)](https://github.com/S3B4S5C/simulacro-incendio-ficct/releases/download/v1.0/SimulacroFICCT-Windows.zip) — descomprimir y ejecutar `SimulacroFICCT.exe`
  - [Ejecutable Linux (`SimulacroFICCT-Linux.zip`)](https://github.com/S3B4S5C/simulacro-incendio-ficct/releases/download/v1.0/SimulacroFICCT-Linux.zip) — descomprimir y ejecutar `./SimulacroFICCT.x86_64`
  - [Video demostrativo de partida completa (`SimulacroFICCT-Demo.mp4`)](https://github.com/S3B4S5C/simulacro-incendio-ficct/releases/download/v1.0/SimulacroFICCT-Demo.mp4) (720p, 30 fps, con audio del juego)
  - [Ver página de la Release `v1.0`](https://github.com/S3B4S5C/simulacro-incendio-ficct/releases/tag/v1.0)

## Controles

| Tecla | Acción |
|---|---|
| W A S D | Moverse |
| Ratón | Mirar |
| Shift izquierdo | Correr |
| C o Ctrl izquierdo (mantener) | Agacharse: en el humo se pierde mucha menos vida |
| E | Interactuar: ayudar a una persona, activar un pulsador, cerrar una puerta o la llave de gas, tomar el extintor, **levantar / soltar** sillas, cajas y basureros |
| Clic izquierdo (mantener) | Usar el extintor (después de tomarlo) |
| Clic derecho | Lanzar el objeto que llevas en las manos |
| Esc | Pausa (Continuar, Reiniciar, Salir) |
| Enter | Comenzar desde la portada |
| R | Reiniciar desde la pantalla de resultados |

Correr gasta **aliento** (barra azul debajo de la vida); en el humo se gasta más rápido y se recupera más
lento. Sin aliento solo se puede caminar hasta recuperarlo.

## Cómo se juega

0. **Portada.** El juego empieza en pausa con el título, la situación, las misiones y los controles.
   Se comienza con el botón o con Enter.
1. **Horario de clases (0 a 15 s).** Unas 20 personas caminan por los pasillos y entran y salen de las aulas en
   los 4 pisos. El jugador empieza en el pasillo del piso 3, junto a un extintor.
2. **Empieza el incendio (15 s).** Aparece fuego en el laboratorio del piso 2 y el HUD avisa. Si el jugador activa
   un **pulsador de alarma** (hay uno en cada piso), la alarma suena enseguida; si no, salta sola a los 45 s.
3. **Emergencia.** Suena la sirena, se cortan las luces normales y quedan solo las rojas de emergencia, las
   señales de salida empiezan a latir y todos evacúan hacia el punto de encuentro. El fuego y el humo se
   propagan a pasillos y aulas con el tiempo.
4. **Ruta bloqueada (50 s después de la alarma).** Se derrumba el techo de la salida principal. Las señales de
   esa salida se ponen rojas y parpadean, y todas las personas recalculan su ruta hacia la **salida de
   emergencia** del lado este.
5. **Fin.** El simulacro termina cuando el jugador llega al punto de encuentro, cuando muere o cuando pasan
   5 minutos desde la alarma. La pantalla de resultados muestra el tiempo de evacuación, las personas salvadas,
   las misiones cumplidas, el **puntaje** y si fue un **éxito** (llegar vivo y rescatar al menos a 3 personas; quienes te siguen cuentan como rescatados al llegar contigo) o un
   **fracaso**. Desde ahí se reinicia.

## Misiones

| Misión | Cómo se cumple |
|---|---|
| Rescatar a las personas atrapadas (7) | Están en el suelo con un **!** rojo y una etiqueta con su nombre, cargo y puntos. Con **E** se levantan y te siguen hasta el punto de encuentro. Ver la tabla de puntaje. |
| Activar un pulsador de alarma | Usar un pulsador (E) antes de que salte la alarma automática. |
| Cerrar la puerta del laboratorio | Cerrar la puerta cortafuego del laboratorio (piso 2): el humo del pasillo se llena más lento y el fuego no se propaga por ese lado. |
| Revisar que el Aula 4-3 quede vacía | Entrar al Aula 4-3 con la alarma sonando cuando ya no quede nadie adentro. |
| Cerrar la llave de gas del laboratorio | La llave de paso amarilla está en el pasillo del piso 2, junto al laboratorio. Si nadie la cierra, a los 150 s de incendio **explota el cilindro de gas** del laboratorio: lanza los objetos cercanos, hiere al jugador según la distancia y aviva el fuego del pasillo (salvo que la puerta cortafuego esté cerrada). |

Además, **Don Ramiro** (piso 3, con un **?** amarillo) se desorienta con la alarma y se queda quieto hasta que
el jugador lo guía con **E**.

## Oficina del decano y puntaje por rescate

En el piso 4, donde antes estaba el Aula 4-1, está el **Decanato**: una secretaría junto al pasillo (escritorio,
computadora, sofá de espera) y, detrás de una pared con puerta, el **despacho del decano** (escritorio con placa
"Ing. Peinado · DECANO", sillón, sillas de visita, biblioteca, cuadro, alfombra y la bandera de Bolivia).
Ahí está el **Ing. Peinado**, atrapado.

Cada persona que el jugador lleva al punto de encuentro suma puntos según su **cargo**. El puntaje se ve en el
panel de misiones durante el juego y en la pantalla de resultados, con el detalle de a quién se rescató.

| Persona | Dónde está | Cargo | Puntos |
|---|---|---|---|
| Ing. Peinado | Piso 4, Decanato (despacho) | Decano | **100** |
| Ing. Rocío | Piso 4, Aula 4-5 | Docente | 50 |
| Ing. Braulio | Piso 3, Aula 3-6 | Docente | 50 |
| Ing. Miranda | Piso 2, Aula 2-6 | Docente | 50 |
| Aux. Marcelo | Piso 2, Aula 2-3 (junto al laboratorio) | Aux. de laboratorio | 30 |
| Don Ramiro (desorientado) | Pasillo del piso 3 | Administrativo | 20 |
| Tomás | Piso 2, Aula 2-2 | Alumno | 10 |
| Elena | Piso 1, Aula 1-6 | Alumno | 10 |

Puntaje máximo: **320**. La ropa también indica el cargo: el decano va de traje con corbata, los docentes con
corbata, el auxiliar con bata blanca y los alumnos con mochila.

| Qué | Dónde |
|---|---|
| Cargos y puntos | `Assets/Scripts/Simulacro/CargoPersona.cs` (enum `CargoPersona`, métodos `Puntos()` y `Titulo()`) |
| Cargo de cada persona, etiqueta flotante, texto "Ayudar a ... (Decano · 100 pts)" | `PersonaNPC.cs` (`cargo`, `Puntos`, `etiqueta`) |
| Puntaje total y regla de éxito (al menos 3 rescates) | `GestorSimulacro.cs` (`Puntaje`, `PuntajeMaximo`, `rescatesParaExito`) |
| Puntaje en el HUD y en los resultados | `HUDSimulacro.cs`, `PantallaResultados.cs` |
| Construcción del Decanato y las personas nuevas | `ConstruirDecanato` y `CrearPersonas` en `Assets/Editor/GeneradorFICCT.cs` |

## Dónde está implementado cada requerimiento

### 1. Ambiente de la FICCT

| Requerimiento | Implementación |
|---|---|
| Edificio de 4 pisos, varias aulas, laboratorio, escalera y patio | `Assets/Editor/GeneradorFICCT.cs` construye la escena `FICCT.unity`: 4 pisos con 6 salas cada uno (`ConstruirPiso`, `ConstruirMobiliario`), el **Laboratorio** en el piso 2 (`PisoLaboratorio`, `AulaLaboratorio`), el **Decanato** en el piso 4 (`ConstruirDecanato`), **dos escaleras** con descansos (`ConstruirEscaleras`, `Rampa`) y el **patio** con el punto de encuentro (`ConstruirTerreno`, `CrearPuntoEncuentro`). |
| Dos salidas, una de emergencia | Salida principal al patio (puerta doble en la fachada, planta baja) y **salida de emergencia** en el muro este de la escalera este (`ConstruirPiso`, `piso == 0`). |
| Colisiones coherentes | Paredes, losas, barandas y escaleras con colliders; paredes invisibles sobre las barandas y un cerco alrededor del predio (`CercoLado`). `Assets/Scripts/LimiteEscenario.cs` devuelve al jugador al inicio si sale de los límites. |

### 2. Más personas en movimiento

| Requerimiento | Implementación |
|---|---|
| 20 o más personas con NavMesh en distintas aulas y pisos | 22 personas con rutina (6, 5, 6 y 5 por piso), más 1 desorientada y 7 atrapadas: `CrearPersonas` en el generador. NavMesh horneado con `NavMeshSurface` (`HornearNavMesh`, guardado en `Assets/Scenes/FICCT/NavMesh-FICCT.asset`). |
| Actividad propia antes de la alarma | `Assets/Scripts/Simulacro/PersonaNPC.cs`, corrutina `Rutina()`: camina entre puntos del pasillo y de las aulas de su piso y espera un rato en cada uno. |
| Al sonar la alarma evacúan al punto de encuentro | `PersonaNPC.AlSonarLaAlarma()` y `Evacuar()`; `Assets/Scripts/Simulacro/PuntoEncuentro.cs` reparte lugares en el patio. |
| Comportamientos distintos | `Assets/Scripts/Simulacro/PerfilPersona.cs`: **Rápida**, **Normal** y **Lenta** (velocidades y tiempos de reacción distintos) y rutas distintas (`rutaEvacuacion`: escalera oeste, escalera este o directo a la salida de emergencia). |
| Una persona desorientada o quieta hasta que el jugador la guía | Perfil `Desorientada` (Don Ramiro): `PersonaNPC.Desorientarse()`; con E pasa a `Siguiendo` y sigue al jugador. |

### 3. Misiones extra

| Requerimiento | Implementación |
|---|---|
| Salvar al menos 3 personas atrapadas o heridas (tecla E, te siguen) | 7 personas atrapadas, cada una con un cargo que da puntos (ver "Oficina del decano y puntaje por rescate"). Perfil `Atrapada` en `PersonaNPC.cs` (`QuedarAtrapada`, `Interactuar`, seguimiento en `Update`). Interacción con E: `Assets/Scripts/Simulacro/InteraccionJugador.cs` + `Interactuable.cs`. Misión: `MisionRescate.cs`. |
| Al menos una misión más | Cuatro: `PulsadorAlarma.cs` + `MisionPulsador.cs`; `PuertaCortafuego.cs` + `MisionPuertaCortafuego.cs`; `MisionRevisarAula.cs`; `ValvulaGas.cs` + `CilindroGas.cs` + `MisionValvulaGas.cs`. Base común: `Mision.cs`. |
| Pantalla de resultados con tiempo, personas salvadas, misiones y éxito o fracaso; reinicio | `Assets/Scripts/Simulacro/GestorSimulacro.cs` (cuándo y cómo termina) y `PantallaResultados.cs` (texto, botón y tecla R). |

### 4. Nuevas implementaciones

| Requerimiento | Implementación |
|---|---|
| **Extintor** con raycast y partículas; los fuegos grandes no se apagan | `Assets/Scripts/Simulacro/Extintor.cs` (recoger con E) y `UsoExtintor.cs` (`Physics.SphereCastNonAlloc` desde la cámara + `ParticleSystem` del chorro). `Assets/Scripts/Emergencia/Fuego.cs`: `Extinguir()` solo afecta fuegos pequeños (`PuedeApagarse`); los grandes avisan que hay que evacuar. |
| **Propagación del fuego y del humo** con temporizadores o corrutinas | `Assets/Scripts/Simulacro/PropagacionFuego.cs`: corrutina `Propagar()` con una línea de tiempo de etapas (`EtapaPropagacion.cs`) que enciende fuegos y zonas de humo nuevas. Cada `Fuego` crece con su temporizador y a los 40 s pasa de pequeño a grande. |
| En el humo se pierde vida más rápido de pie que agachado | `Assets/Scripts/Simulacro/ZonaHumo.cs` (densidad que crece con el tiempo) → `SaludJugador.RespirarHumo()`; `factorHumoAgachado = 0.25` en `Assets/Scripts/Emergencia/SaludJugador.cs`. Agacharse: `ControladorPrimeraPersona.Agacharse()`. Niebla: `HumoAmbiente.cs`. |
| **Ruta bloqueada** con `NavMeshObstacle` (carve) y recálculo de rutas | `Assets/Scripts/Simulacro/RutaBloqueada.cs`: derrumbe en la salida principal que activa un `NavMeshObstacle` con carving y llama a `GestorEmergencia.BloquearRuta()`. `PersonaNPC.RecalcularRuta()` rehace el camino. Los fuegos grandes también tienen `NavMeshObstacle` con carve. |
| **Señalización** con material de Shader Graph según el estado; corte de luces normales (parpadean antes de apagarse) | Shader Graph `Assets/Shaders/SenalSalida.shadergraph` (propiedad `_Estado`: 0 verde fijo, 1 verde que late, 2 rojo que parpadea; nodos Property, Time y Custom Function). Material `Assets/Materiales/FICCT/Mat_SenalSalida.mat`. `Assets/Scripts/Simulacro/SenalSalida.cs` le pasa el estado de `GestorEmergencia` (`EstadoEmergencia.cs`). `Assets/Scripts/Emergencia/LucesAlarma.cs` apaga las luces normales y las lámparas y enciende las de emergencia. |

## Mejoras de física, gráficos y mecánicas

| Área | Qué se agregó | Dónde |
|---|---|---|
| **Física: derrumbe** | Los escombros de la salida principal caen con `Rigidbody` (gravedad, rebotes, cascotes que ruedan). Los grandes se congelan al asentarse para que la puerta quede tapada; si el jugador está debajo, recibe daño. | `RutaBloqueada.cs`, `CrearDerrumbe` en el generador |
| **Física: objetos sueltos** | Sillas, cajas y basureros con `Rigidbody`: el jugador los empuja al caminar (`OnControllerColliderHit`), los levanta con E y los lanza con clic derecho; el chorro del extintor también los empuja. Suenan al chocar. | `ObjetoFisico.cs`, `AgarrarObjetos.cs`, `ControladorPrimeraPersona.cs`, `UsoExtintor.cs` |
| **Física: explosión** | El cilindro de gas usa `AddExplosionForce` sobre todos los `Rigidbody` cercanos, sacude la cámara, da un destello y hace daño según la distancia (menos si hay una pared en medio, con `Physics.Linecast`). | `CilindroGas.cs`, `ValvulaGas.cs`, `MisionValvulaGas.cs` |
| **Gráficos: texturas** | Texturas hechas por código con su mapa de normales: baldosa, terrazo, ladrillo, yeso, concreto, pasto, adoquines y madera. Los cubos usan UV en metros, así la textura tiene el mismo tamaño en una pared chica o grande. | `Assets/Editor/GeneradorTexturas.cs`, `MallaCubo` en el generador, `Assets/Texturas/` |
| **Gráficos: edificio** | Ventanas de vidrio con marco en todas las aulas; sombras de las luces del fuego. | `MuroConVentana`, `CrearFuego` en el generador |
| **Gráficos: post-procesado** | Volumen "Ambiente": tonemapping ACES, bloom (fuego, lámparas, balizas y señales brillan), ajuste de color. Volumen "Estado": en el humo la imagen se desatura y lo lejano se desenfoca; con poca vida o en llamas, viñeta roja que late y aberración cromática; con golpes y explosiones, destello y distorsión. | `CrearVolumenGlobal` en el generador, `EfectosPantalla.cs` |
| **Gráficos: efectos** | Brasas que suben del fuego, vapor al usar el extintor, mancha de quemado en el suelo, balizas de emergencia que brillan, columna de humo negro que sale del edificio y se ve desde el patio, bola de fuego de la explosión. | `Fuego.cs`, `LucesAlarma.cs`, `ColumnaHumo.cs`, generador |
| **Personas** | Brazos y piernas que se balancean al caminar, cabeza con ojos y pelo; un `Rigidbody` cinemático para que empujen los objetos. | `PersonaNPC.cs`, `CrearPersona` en el generador |
| **Cámara** | Balanceo al caminar con pasos, campo de visión más abierto al correr y sacudidas por el derrumbe, la explosión y la tos. | `EfectosCamara.cs` |
| **Mecánicas** | Aliento para correr, tos en el humo, latido con poca vida, jadeo sin aliento, cambiar el extintor por uno lleno, mira que se resalta cuando hay algo para usar, portada, menú de pausa y botón Salir. | `ControladorPrimeraPersona.cs`, `SaludJugador.cs`, `HUDSimulacro.cs`, `PantallaInicio.cs`, `MenuPausa.cs` |
| **Sonido** | Sonidos sintetizados por código (sin archivos externos): pasos, tos, derrumbe, explosión, chorro del extintor, respiración, latido, golpes y la llave de gas. | `Assets/Editor/GeneradorAudio.cs`, `Assets/Audio/Generados/` |

## Estructura del proyecto

```
Assets/
  Editor/
    GeneradorFICCT.cs        Construye la escena FICCT (menú FICCT > Generar escena del simulacro)
    GeneradorTexturas.cs     Texturas y mapas de normales por código (menú FICCT > Regenerar texturas)
    GeneradorAudio.cs        Sonidos sintetizados por código (menú FICCT > Regenerar sonidos)
    ConstruirJuego.cs        Genera los ejecutables (menú FICCT > Construir ejecutable Windows / Linux)
  Scenes/
    FICCT.unity              Escena del parcial
    Escenario.unity          Escena de la clase
  Scripts/
    ControladorPrimeraPersona.cs, LimiteEscenario.cs        (de la clase; se agregó agacharse)
    Emergencia/              Scripts de la clase ampliados: GestorEmergencia, Fuego, SaludJugador,
                             HumoAmbiente, LucesAlarma, PersonaEvacuando, EstadoEmergencia
    Simulacro/               Scripts nuevos del parcial
  Shaders/SenalSalida.shadergraph
  Materiales/FICCT/          Materiales generados para la escena
  Texturas/                  Texturas generadas (PNG + mapas de normales)
  Audio/Generados/           Sonidos generados (WAV)
  Settings/FICCT_*.asset     Perfiles de post-procesado (Ambiente y Estado)
```

## Cómo abrir y compilar

1. Abrir el proyecto con **Unity 6000.4.9f1** (Unity Hub) y abrir `Assets/Scenes/FICCT.unity`.
2. Para regenerar la escena desde cero: menú **FICCT > Generar escena del simulacro**.
3. Para el ejecutable: menú **FICCT > Construir ejecutable Windows** (requiere el módulo *Windows Build
   Support (Mono)*). Queda en `Builds/Windows/SimulacroFICCT.exe`; para entregarlo se comprime la carpeta
   `Builds/Windows` completa (el `.exe` necesita la carpeta `SimulacroFICCT_Data` y las DLL que están a su lado).
   También desde la terminal, con el editor cerrado:

   ```bash
   unity run . -- -executeMethod ConstruirJuego.Windows
   unity run . -- -executeMethod ConstruirJuego.Linux    # Builds/Linux/SimulacroFICCT.x86_64
   ```

La carpeta `Builds/` no se sube al repositorio (está en `.gitignore`): los ejecutables se entregan aparte.
