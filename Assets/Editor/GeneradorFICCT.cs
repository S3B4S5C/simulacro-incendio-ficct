using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Construye la escena "FICCT" del segundo parcial con código: edificio de 4 pisos, aulas,
// laboratorio, escaleras, patio, personas, fuego, humo, misiones y la interfaz.
// Menú: FICCT > Generar escena del simulacro. También se puede correr en modo batch:
//   unity run <proyecto> -- -executeMethod GeneradorFICCT.Generar
public static class GeneradorFICCT
{
    // ---------- Medidas del edificio ----------
    const int Pisos = 4;
    const float AltoPiso = 3.5f;
    const float Modulo = 6f;      // ancho de cada aula
    const int AulasPorPiso = 6;   // de x = 0 a x = 36
    const float Grosor = 0.2f;
    const float FinPasillo = 3f;  // el pasillo va de z = 0 a z = 3
    const float FondoAulas = 11f; // las aulas van de z = 3 a z = 11
    const float XOeste = -6f;     // escalera oeste: x de -6 a 0
    const float XEste = 42f;      // escalera este: x de 36 a 42
    const int PisoLaboratorio = 1, AulaLaboratorio = 3;

    const string RutaEscena = "Assets/Scenes/FICCT.unity";
    const string CarpetaMateriales = "Assets/Materiales/FICCT";

    static readonly Vector3 CentroEncuentro = new Vector3(18f, 0f, -20f);
    static readonly Vector3 TamanoEncuentro = new Vector3(14f, 4f, 10f);

    // ---------- Materiales ----------
    static Material matPared, matFachada, matPiso, matPasillo, matLosa, matEscalera, matPupitre, matPizarra,
        matPatio, matPasto, matEncuentro, matLamparaOn, matLamparaOff, matMarco, matEscombros, matExtintor,
        matNegro, matPulsador, matPuerta, matSenal, matHumo, matTronco, matCopa, matPC, matPeligro;
    static Material[] matPersonas;

    // ---------- Lo que se va creando ----------
    static Transform raizEstatica;  // todo lo que forma el NavMesh
    static readonly List<Light> lucesNormales = new List<Light>();
    static readonly List<Renderer> lamparas = new List<Renderer>();
    static readonly List<Light> lucesEmergencia = new List<Light>();
    static readonly Dictionary<int, List<Transform>> puntosRutina = new Dictionary<int, List<Transform>>();

    [MenuItem("FICCT/Generar escena del simulacro")]
    public static void Generar()
    {
        lucesNormales.Clear();
        lamparas.Clear();
        lucesEmergencia.Clear();
        puntosRutina.Clear();

        Scene escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CrearMateriales();
        ConfigurarAmbiente();

        // 1. Geometría fija: edificio, patio, cerco. Con esto se hornea el NavMesh.
        raizEstatica = new GameObject("FICCT").transform;
        ConstruirTerreno();
        for (int piso = 0; piso < Pisos; piso++)
        {
            ConstruirPiso(piso);
        }
        ConstruirEscaleras();
        ConstruirTecho();
        ConstruirMobiliario();
        ConstruirIluminacion();
        ConstruirCartelesYEtiquetas();
        NavMeshSurface superficie = HornearNavMesh();

        // 2. Lo dinámico, creado después del horneado para que no recorte el NavMesh.
        Transform simulacro = new GameObject("Simulacro").transform;
        Light sol = CrearSol();
        GameObject jugador = CrearJugador(out Camera camara);
        GameObject puntoEncuentro = CrearPuntoEncuentro(simulacro);
        PuertaCortafuego puertaLab = CrearPuertaLaboratorio(simulacro);
        Dictionary<string, ZonaHumo> humos = CrearZonasHumo(simulacro);
        Set(puertaLab, "zonasProtegidas", new[] { humos["pasillo2"], humos["pasillo3"] });
        PropagacionFuego propagacion = CrearFuegos(simulacro, humos, puertaLab);
        CrearDerrumbe(simulacro);
        CrearPulsadores(simulacro);
        CrearExtintores(simulacro);
        CrearSenales(simulacro);
        CrearPersonas(simulacro);

        // 3. Gestores, misiones, luces de emergencia e interfaz.
        GestorEmergencia gestor = CrearGestores(simulacro, sol, puertaLab, jugador, propagacion, out GestorSimulacro gestorSimulacro);
        CrearInterfaz(jugador, propagacion, gestorSimulacro);
        CrearVolumenGlobal();

        EditorSceneManager.SaveScene(escena, RutaEscena);
        GuardarNavMesh(superficie);
        EditorSceneManager.SaveScene(escena, RutaEscena);
        AgregarAEscenasDelBuild();
        Debug.Log("[FICCT] Escena generada en " + RutaEscena);
    }

    // =====================================================================
    // Materiales y ambiente
    // =====================================================================

    static void CrearMateriales()
    {
        if (!AssetDatabase.IsValidFolder(CarpetaMateriales))
        {
            AssetDatabase.CreateFolder("Assets/Materiales", "FICCT");
        }
        matPared = Mat("Pared", new Color(0.86f, 0.84f, 0.78f));
        matFachada = Mat("Fachada", new Color(0.72f, 0.36f, 0.24f));
        matPiso = Mat("PisoAula", new Color(0.55f, 0.5f, 0.45f), 0.3f);
        matPasillo = Mat("PisoPasillo", new Color(0.42f, 0.43f, 0.45f), 0.4f);
        matLosa = Mat("Losa", new Color(0.7f, 0.7f, 0.7f));
        matEscalera = Mat("Escalera", new Color(0.6f, 0.6f, 0.62f));
        matPupitre = Mat("Pupitre", new Color(0.55f, 0.36f, 0.2f));
        matPizarra = Mat("Pizarra", new Color(0.08f, 0.25f, 0.15f));
        matPatio = Mat("Patio", new Color(0.62f, 0.6f, 0.56f));
        matPasto = Mat("Pasto", new Color(0.27f, 0.45f, 0.2f));
        matEncuentro = Mat("PuntoEncuentro", new Color(0.1f, 0.75f, 0.3f), 0f, new Color(0.02f, 0.25f, 0.05f));
        matLamparaOn = Mat("LamparaEncendida", Color.white, 0f, new Color(2.5f, 2.5f, 2.3f));
        matLamparaOff = Mat("LamparaApagada", new Color(0.3f, 0.3f, 0.3f));
        matMarco = Mat("MarcoPuerta", new Color(0.2f, 0.45f, 0.3f));
        matEscombros = Mat("Escombros", new Color(0.4f, 0.37f, 0.33f));
        matExtintor = Mat("Extintor", new Color(0.8f, 0.05f, 0.05f), 0.6f);
        matNegro = Mat("Negro", new Color(0.05f, 0.05f, 0.05f), 0.5f);
        matPulsador = Mat("Pulsador", new Color(0.85f, 0.08f, 0.08f), 0.4f, new Color(0.3f, 0f, 0f));
        matPuerta = Mat("Puerta", new Color(0.45f, 0.3f, 0.18f));
        matTronco = Mat("Tronco", new Color(0.35f, 0.24f, 0.14f));
        matCopa = Mat("Copa", new Color(0.2f, 0.42f, 0.16f));
        matPC = Mat("Computadora", new Color(0.12f, 0.12f, 0.14f), 0.5f, new Color(0.05f, 0.15f, 0.3f));
        matPeligro = Mat("Peligro", new Color(0.95f, 0.75f, 0.05f));
        matHumo = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/Mat_Humo.mat");

        Color[] colores =
        {
            new Color(0.2f, 0.4f, 0.85f), new Color(0.85f, 0.55f, 0.15f), new Color(0.6f, 0.2f, 0.7f),
            new Color(0.15f, 0.65f, 0.6f), new Color(0.9f, 0.85f, 0.3f), new Color(0.3f, 0.3f, 0.35f),
            new Color(0.75f, 0.25f, 0.3f), new Color(0.95f, 0.95f, 0.95f)
        };
        matPersonas = colores.Select((c, i) => Mat("Persona" + i, c)).ToArray();

        // El material de las señales de salida usa el Shader Graph hecho para el parcial.
        Shader shaderSenal = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/SenalSalida.shadergraph");
        if (shaderSenal == null)
        {
            Debug.LogError("[FICCT] No se encontró Assets/Shaders/SenalSalida.shadergraph");
            shaderSenal = Shader.Find("Universal Render Pipeline/Unlit");
        }
        matSenal = GuardarMaterial(new Material(shaderSenal), "SenalSalida");
    }

    static Material Mat(string nombre, Color color, float brillo = 0.15f, Color? emision = null)
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", brillo);
        if (emision.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emision.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        return GuardarMaterial(m, nombre);
    }

    static Material GuardarMaterial(Material m, string nombre)
    {
        string ruta = $"{CarpetaMateriales}/Mat_{nombre}.mat";
        AssetDatabase.DeleteAsset(ruta);
        AssetDatabase.CreateAsset(m, ruta);
        return m;
    }

    static void ConfigurarAmbiente()
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.62f, 0.72f);
        RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.42f);
        RenderSettings.ambientGroundColor = new Color(0.25f, 0.23f, 0.2f);
        RenderSettings.ambientIntensity = 1f;
        RenderSettings.fog = false;
    }

    // =====================================================================
    // Edificio
    // =====================================================================

    static void ConstruirTerreno()
    {
        Transform terreno = Grupo("Terreno", raizEstatica);
        CajaMinMax("Suelo", terreno, new Vector3(-30f, -0.5f, -45f), new Vector3(72f, 0f, 30f), matPasto);
        CajaMinMax("Patio", terreno, new Vector3(-8f, -0.48f, -32f), new Vector3(46f, 0.01f, -0.2f), matPatio);
        CajaMinMax("VeredaEste", terreno, new Vector3(42f, -0.48f, -32f), new Vector3(48f, 0.01f, 12f), matPatio);
        CajaMinMax("Encuentro", terreno, CentroEncuentro - new Vector3(TamanoEncuentro.x / 2f, 0f, TamanoEncuentro.z / 2f) + Vector3.up * 0.011f,
            CentroEncuentro + new Vector3(TamanoEncuentro.x / 2f, 0.02f, TamanoEncuentro.z / 2f), matEncuentro, false);

        // Cerco del predio: no se puede salir del escenario.
        Transform cerco = Grupo("Cerco", terreno);
        Vector3 min = new Vector3(-26f, 0f, -41f), max = new Vector3(68f, 0f, 26f);
        CercoLado(cerco, new Vector3(min.x, 0, min.z), new Vector3(max.x, 0, min.z));
        CercoLado(cerco, new Vector3(min.x, 0, max.z), new Vector3(max.x, 0, max.z));
        CercoLado(cerco, new Vector3(min.x, 0, min.z), new Vector3(min.x, 0, max.z));
        CercoLado(cerco, new Vector3(max.x, 0, min.z), new Vector3(max.x, 0, max.z));

        // Árboles en el patio.
        Vector3[] arboles =
        {
            new Vector3(-4f, 0, -10f), new Vector3(-4f, 0, -26f), new Vector3(6f, 0, -30f), new Vector3(30f, 0, -30f),
            new Vector3(40f, 0, -10f), new Vector3(40f, 0, -26f), new Vector3(55f, 0, -5f), new Vector3(-15f, 0, 5f)
        };
        Transform grupoArboles = Grupo("Arboles", terreno);
        foreach (Vector3 p in arboles)
        {
            Transform arbol = Grupo("Arbol", grupoArboles);
            arbol.position = p;
            Primitivo(PrimitiveType.Cylinder, "Tronco", arbol, new Vector3(0, 1.5f, 0), new Vector3(0.4f, 1.5f, 0.4f), matTronco, true);
            Primitivo(PrimitiveType.Sphere, "Copa", arbol, new Vector3(0, 3.6f, 0), new Vector3(3.2f, 2.8f, 3.2f), matCopa, false);
        }
    }

    static void CercoLado(Transform padre, Vector3 a, Vector3 b)
    {
        Vector3 centro = (a + b) / 2f;
        Vector3 tamano = new Vector3(Mathf.Max(0.15f, Mathf.Abs(b.x - a.x)), 1.2f, Mathf.Max(0.15f, Mathf.Abs(b.z - a.z)));
        Caja("Reja", padre, centro + Vector3.up * 0.6f, tamano, matNegro, false);
        Caja("ColisionCerco", padre, centro + Vector3.up * 2f, new Vector3(tamano.x, 4f, tamano.z), null, true, false);
    }

    static void ConstruirPiso(int piso)
    {
        float y = piso * AltoPiso;
        Transform raiz = Grupo($"Piso{piso + 1}", raizEstatica);

        // Losas: en planta baja el piso; arriba, la losa con huecos donde están las escaleras.
        if (piso == 0)
        {
            CajaMinMax("PisoAulas", raiz, new Vector3(0, -0.1f, FinPasillo), new Vector3(36, 0.02f, FondoAulas), matPiso);
            CajaMinMax("PisoPasillo", raiz, new Vector3(XOeste, -0.1f, 0), new Vector3(XEste, 0.02f, FinPasillo), matPasillo);
            CajaMinMax("PisoEscaleraOeste", raiz, new Vector3(XOeste, -0.1f, FinPasillo), new Vector3(0, 0.02f, FondoAulas), matEscalera);
            CajaMinMax("PisoEscaleraEste", raiz, new Vector3(36, -0.1f, FinPasillo), new Vector3(XEste, 0.02f, FondoAulas), matEscalera);
        }
        else
        {
            CajaMinMax("LosaAulas", raiz, new Vector3(0, y - 0.25f, FinPasillo), new Vector3(36, y, FondoAulas), matPiso);
            CajaMinMax("LosaPasillo", raiz, new Vector3(XOeste, y - 0.25f, -0.2f), new Vector3(XEste, y, FinPasillo), matPasillo);
        }

        // Muro norte, muros de los extremos y fachada sur.
        ParedX("MuroNorte", raiz, FondoAulas, XOeste, XEste, y, AltoPiso, matFachada);
        ParedZ("MuroOeste", raiz, XOeste, 0, FondoAulas, y, AltoPiso, matFachada);
        if (piso == 0)
        {
            // Salida de emergencia: puerta en el muro este de la escalera.
            ParedZ("MuroEste", raiz, XEste, 0, FondoAulas, y, AltoPiso, matFachada, (0.6f, 2.4f, 2.6f));
            // Salida principal: puerta doble al patio.
            ParedX("Fachada", raiz, 0f, XOeste, XEste, y, AltoPiso, matFachada, (16.8f, 19.2f, 2.6f));
            MarcoPuerta(raiz, new Vector3(18f, 0, 0f), 2.4f, 2.6f, false);
            MarcoPuerta(raiz, new Vector3(XEste, 0, 1.5f), 1.8f, 2.6f, true);
        }
        else
        {
            ParedZ("MuroEste", raiz, XEste, 0, FondoAulas, y, AltoPiso, matFachada);
            // Pasillo abierto al patio con baranda; encima, una pared invisible para no caer.
            ParedX("FachadaOeste", raiz, 0f, XOeste, 0f, y, AltoPiso, matFachada);
            ParedX("FachadaEste", raiz, 0f, 36f, XEste, y, AltoPiso, matFachada);
            CajaMinMax("Baranda", raiz, new Vector3(0, y, -0.1f), new Vector3(36, y + 1.1f, 0.1f), matFachada);
            CajaMinMax("BarandaInvisible", raiz, new Vector3(0, y, -0.1f), new Vector3(36, y + AltoPiso, 0.1f), null, true, false);
        }

        // Pared entre el pasillo y las aulas, con una puerta por aula.
        var puertas = new List<(float, float, float)>();
        for (int aula = 0; aula < AulasPorPiso; aula++)
        {
            puertas.Add((aula * Modulo + 0.6f, aula * Modulo + 2.0f, 2.3f));
        }
        ParedX("ParedPasillo", raiz, FinPasillo, 0, 36, y, AltoPiso, matPared, puertas.ToArray());

        // Paredes entre aulas (x = 0 y x = 36 separan las escaleras).
        for (int i = 0; i <= AulasPorPiso; i++)
        {
            ParedZ($"Division{i}", raiz, i * Modulo, FinPasillo, FondoAulas, y, AltoPiso, matPared);
        }

        // Puntos de rutina: el pasillo y dentro de cada aula (menos el laboratorio).
        Transform puntos = Grupo("PuntosRutina", raiz);
        var lista = new List<Transform>();
        for (int aula = 0; aula < AulasPorPiso; aula++)
        {
            lista.Add(Punto($"Pasillo{aula}", puntos, new Vector3(aula * Modulo + 3f, y, 1.5f)));
            if (piso == PisoLaboratorio && aula == AulaLaboratorio)
            {
                continue;
            }
            lista.Add(Punto($"Aula{aula}a", puntos, new Vector3(aula * Modulo + 1.1f, y, 7.5f)));
            lista.Add(Punto($"Aula{aula}b", puntos, new Vector3(aula * Modulo + 3.0f, y, 4.7f)));
        }
        puntosRutina[piso] = lista;
    }

    static void MarcoPuerta(Transform padre, Vector3 centro, float ancho, float alto, bool enX)
    {
        Vector3 lado = enX ? Vector3.forward : Vector3.right;
        Vector3 grosor = enX ? new Vector3(0.3f, 0, 0.12f) : new Vector3(0.12f, 0, 0.3f);
        Caja("Marco", padre, centro + lado * (ancho / 2f) + Vector3.up * alto / 2f, grosor + Vector3.up * alto, matMarco, false);
        Caja("Marco", padre, centro - lado * (ancho / 2f) + Vector3.up * alto / 2f, grosor + Vector3.up * alto, matMarco, false);
        Vector3 dintel = enX ? new Vector3(0.3f, 0.12f, ancho + 0.12f) : new Vector3(ancho + 0.12f, 0.12f, 0.3f);
        Caja("Marco", padre, centro + Vector3.up * alto, dintel, matMarco, false);
    }

    static void ConstruirEscaleras()
    {
        Transform raiz = Grupo("Escaleras", raizEstatica);
        float altoTotal = Pisos * AltoPiso;
        foreach (bool este in new[] { false, true })
        {
            string lado = este ? "Este" : "Oeste";
            float x0 = este ? 36f : XOeste;   // borde oeste de la caja de escalera
            Transform escalera = Grupo("Escalera" + lado, raiz);

            // Muro central entre los dos tramos, de arriba abajo.
            CajaMinMax("MuroCentral", escalera, new Vector3(x0 + 2.9f, 0, FinPasillo), new Vector3(x0 + 3.1f, altoTotal, 9f), matPared);

            // Tramo A sube junto al pasillo; tramo B baja por el otro lado. Cada uno sube medio piso.
            float xA0 = este ? x0 + 0.1f : x0 + 3.1f, xA1 = este ? x0 + 2.9f : x0 + 5.9f;
            float xB0 = este ? x0 + 3.1f : x0 + 0.1f, xB1 = este ? x0 + 5.9f : x0 + 2.9f;
            for (int piso = 0; piso < Pisos - 1; piso++)
            {
                float y = piso * AltoPiso;
                Transform tramo = Grupo($"Piso{piso + 1}a{piso + 2}", escalera);
                Rampa("TramoA", tramo, xA0, xA1, FinPasillo, 9f, y, y + AltoPiso / 2f);
                CajaMinMax("Descanso", tramo, new Vector3(x0, y + AltoPiso / 2f - 0.25f, 9f), new Vector3(x0 + 6f, y + AltoPiso / 2f, FondoAulas), matEscalera);
                Rampa("TramoB", tramo, xB0, xB1, 9f, FinPasillo, y + AltoPiso / 2f, y + AltoPiso);
                if (piso == 0)
                {
                    // Cierra el hueco bajo el tramo B de la planta baja.
                    CajaMinMax("CierreBajoEscalera", tramo, new Vector3(xB0 - 0.1f, 0, FinPasillo - 0.1f), new Vector3(xB1 + 0.1f, 3.2f, FinPasillo + 0.1f), matPared);
                }
            }
            // En el último piso no hay tramo que suba: baranda sobre el hueco.
            float yTop = (Pisos - 1) * AltoPiso;
            CajaMinMax("BarandaUltimoPiso", escalera, new Vector3(xA0, yTop, FinPasillo - 0.1f), new Vector3(xA1, yTop + 1.1f, FinPasillo + 0.1f), matNegro);
            CajaMinMax("BarandaInvisible", escalera, new Vector3(xA0, yTop, FinPasillo - 0.1f), new Vector3(xA1, yTop + AltoPiso, FinPasillo + 0.1f), null, true, false);
        }
    }

    // Una rampa invisible (por ella camina todo el mundo) con escalones visibles encima.
    static void Rampa(string nombre, Transform padre, float x0, float x1, float zIni, float zFin, float yIni, float yFin)
    {
        float dz = zFin - zIni, dy = yFin - yIni;
        Vector3 direccion = new Vector3(0, dy, dz).normalized;
        Quaternion rotacion = Quaternion.LookRotation(direccion, Vector3.up);
        Vector3 centroSuperficie = new Vector3((x0 + x1) / 2f, (yIni + yFin) / 2f, (zIni + zFin) / 2f);
        Vector3 arriba = rotacion * Vector3.up;
        float largo = new Vector2(dz, dy).magnitude + 0.4f;

        GameObject rampa = Caja(nombre, padre, centroSuperficie - arriba * 0.1f, new Vector3(x1 - x0, 0.2f, largo), null, true, false);
        rampa.transform.rotation = rotacion;

        const int escalones = 10;
        for (int i = 0; i < escalones; i++)
        {
            float za = zIni + dz * i / escalones, zb = zIni + dz * (i + 1) / escalones;
            float tope = yIni + dy * (i + 1) / escalones;
            Vector3 min = new Vector3(x0, tope - 0.3f, Mathf.Min(za, zb));
            Vector3 max = new Vector3(x1, tope, Mathf.Max(za, zb));
            CajaMinMax("Escalon", padre, min, max, matEscalera, false);
        }
    }

    static void ConstruirTecho()
    {
        float y = Pisos * AltoPiso;
        CajaMinMax("Techo", raizEstatica, new Vector3(XOeste - 0.3f, y - 0.25f, -1.2f), new Vector3(XEste + 0.3f, y + 0.2f, FondoAulas + 0.3f), matLosa);
        CajaMinMax("Cornisa", raizEstatica, new Vector3(XOeste - 0.3f, y + 0.2f, -1.2f), new Vector3(XEste + 0.3f, y + 0.8f, -0.9f), matFachada, false);
    }

    static void ConstruirMobiliario()
    {
        Transform raiz = Grupo("Mobiliario", raizEstatica);
        for (int piso = 0; piso < Pisos; piso++)
        {
            float y = piso * AltoPiso;
            for (int aula = 0; aula < AulasPorPiso; aula++)
            {
                float x = aula * Modulo;
                Transform sala = Grupo($"Aula{piso + 1}-{aula + 1}", raiz);
                if (piso == PisoLaboratorio && aula == AulaLaboratorio)
                {
                    // Laboratorio: mesones con computadoras.
                    CajaMinMax("MesonFondo", sala, new Vector3(x + 0.3f, y, 10.1f), new Vector3(x + 5.7f, y + 0.8f, 10.9f), matPupitre);
                    CajaMinMax("MesonCentral", sala, new Vector3(x + 2.4f, y, 6.2f), new Vector3(x + 4.6f, y + 0.8f, 8.0f), matPupitre);
                    for (int i = 0; i < 5; i++)
                    {
                        Caja("PC", sala, new Vector3(x + 0.9f + i * 1.1f, y + 1.05f, 10.6f), new Vector3(0.5f, 0.45f, 0.08f), matPC, false);
                    }
                    for (int i = 0; i < 2; i++)
                    {
                        Caja("PC", sala, new Vector3(x + 3f + i * 1f, y + 1.05f, 6.7f), new Vector3(0.5f, 0.45f, 0.08f), matPC, false);
                        Caja("PC", sala, new Vector3(x + 3f + i * 1f, y + 1.05f, 7.5f), new Vector3(0.5f, 0.45f, 0.08f), matPC, false);
                    }
                    continue;
                }
                // Aula: pizarra, escritorio del docente y pupitres.
                Caja("Pizarra", sala, new Vector3(x + 5.88f, y + 1.6f, 6.5f), new Vector3(0.05f, 1.2f, 3f), matPizarra, false);
                Caja("Escritorio", sala, new Vector3(x + 4.4f, y + 0.4f, 4.3f), new Vector3(1.4f, 0.8f, 0.7f), matPupitre);
                foreach (float columna in new[] { 2.6f, 4.4f })
                {
                    foreach (float fila in new[] { 6.1f, 7.6f, 9.1f, 10.3f })
                    {
                        Caja("Pupitre", sala, new Vector3(x + columna, y + 0.4f, fila), new Vector3(1.2f, 0.8f, 0.55f), matPupitre);
                    }
                }
            }
        }
    }

    static void ConstruirIluminacion()
    {
        Transform raiz = Grupo("Iluminacion", raizEstatica);
        for (int piso = 0; piso < Pisos; piso++)
        {
            float y = piso * AltoPiso + AltoPiso - 0.3f;
            for (int aula = 0; aula < AulasPorPiso; aula++)
            {
                LuzNormal(raiz, new Vector3(aula * Modulo + 3f, y, 7f), 9f, 2.2f);
                LuzNormal(raiz, new Vector3(aula * Modulo + 3f, y, 1.5f), 6f, 1.3f);
            }
            LuzNormal(raiz, new Vector3(-3f, y, 5f), 8f, 1.5f);
            LuzNormal(raiz, new Vector3(39f, y, 5f), 8f, 1.5f);

            // Luces de emergencia: rojas, apagadas hasta la alarma.
            foreach (float x in new[] { -3f, 6f, 18f, 30f, 39f })
            {
                GameObject go = new GameObject("LuzEmergencia");
                go.transform.SetParent(raiz, false);
                go.transform.position = new Vector3(x, y - 0.1f, 1.5f);
                Light luz = go.AddComponent<Light>();
                luz.type = LightType.Point;
                luz.color = new Color(1f, 0.15f, 0.08f);
                luz.range = 9f;
                luz.intensity = 0f;
                luz.shadows = LightShadows.None;
                lucesEmergencia.Add(luz);
                Caja("Baliza", go.transform, Vector3.zero, new Vector3(0.25f, 0.12f, 0.25f), matPulsador, false);
            }
        }
    }

    static void LuzNormal(Transform padre, Vector3 posicion, float alcance, float intensidad)
    {
        GameObject go = new GameObject("Luz");
        go.transform.SetParent(padre, false);
        go.transform.position = posicion;
        Light luz = go.AddComponent<Light>();
        luz.type = LightType.Point;
        luz.color = new Color(1f, 0.97f, 0.9f);
        luz.range = alcance;
        luz.intensity = intensidad;
        luz.shadows = LightShadows.None;
        lucesNormales.Add(luz);
        GameObject lampara = Caja("Lampara", go.transform, new Vector3(0, 0.22f, 0), new Vector3(1.2f, 0.05f, 0.3f), matLamparaOn, false);
        lamparas.Add(lampara.GetComponent<Renderer>());
    }

    static void ConstruirCartelesYEtiquetas()
    {
        Transform raiz = Grupo("Carteles", raizEstatica);
        for (int piso = 0; piso < Pisos; piso++)
        {
            float y = piso * AltoPiso;
            for (int aula = 0; aula < AulasPorPiso; aula++)
            {
                string nombre = piso == PisoLaboratorio && aula == AulaLaboratorio ? "LABORATORIO" : $"Aula {piso + 1}-{aula + 1}";
                Texto(raiz, nombre, new Vector3(aula * Modulo + 1.3f, y + 2.55f, FinPasillo - 0.12f), Quaternion.identity, 1.6f, Color.black, 2.2f);
            }
            foreach (float x in new[] { -3f, 39f })
            {
                Texto(raiz, $"PISO {piso + 1}", new Vector3(x, y + 2.6f, 0.12f), Quaternion.Euler(0, 180f, 0), 2.2f, new Color(0.1f, 0.1f, 0.1f), 2.5f);
            }
        }
        Texto(raiz, "FICCT", new Vector3(18f, Pisos * AltoPiso + 0.5f, -1.25f), Quaternion.identity, 9f, Color.white, 8f);
        Texto(raiz, "Facultad de Ingeniería en Ciencias de la Computación y Telecomunicaciones",
            new Vector3(18f, 3.1f, -0.25f), Quaternion.identity, 1.5f, Color.white, 30f);
    }

    static NavMeshSurface HornearNavMesh()
    {
        NavMeshSurface superficie = raizEstatica.gameObject.AddComponent<NavMeshSurface>();
        superficie.collectObjects = CollectObjects.Children;
        superficie.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        superficie.BuildNavMesh();
        return superficie;
    }

    static void GuardarNavMesh(NavMeshSurface superficie)
    {
        const string carpeta = "Assets/Scenes/FICCT";
        if (!AssetDatabase.IsValidFolder(carpeta))
        {
            AssetDatabase.CreateFolder("Assets/Scenes", "FICCT");
        }
        string ruta = carpeta + "/NavMesh-FICCT.asset";
        AssetDatabase.DeleteAsset(ruta);
        AssetDatabase.CreateAsset(superficie.navMeshData, ruta);
        EditorUtility.SetDirty(superficie);
    }

    // =====================================================================
    // Jugador e interfaz
    // =====================================================================

    static Light CrearSol()
    {
        GameObject go = new GameObject("Sol");
        go.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
        Light sol = go.AddComponent<Light>();
        sol.type = LightType.Directional;
        sol.intensity = 1.3f;
        sol.color = new Color(1f, 0.96f, 0.88f);
        sol.shadows = LightShadows.Soft;
        RenderSettings.sun = sol;
        return sol;
    }

    static GameObject CrearJugador(out Camera camara)
    {
        GameObject jugador = new GameObject("Jugador");
        jugador.tag = "Player";
        jugador.transform.position = new Vector3(2.5f, 2 * AltoPiso + 0.05f, 1.5f);
        jugador.transform.rotation = Quaternion.Euler(0, 90f, 0);

        CharacterController cc = jugador.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = new Vector3(0, 0.9f, 0);
        cc.stepOffset = 0.4f;
        cc.slopeLimit = 50f;

        GameObject goCamara = new GameObject("Camara");
        goCamara.tag = "MainCamera";
        goCamara.transform.SetParent(jugador.transform, false);
        goCamara.transform.localPosition = new Vector3(0, 1.6f, 0);
        camara = goCamara.AddComponent<Camera>();
        camara.nearClipPlane = 0.05f;
        camara.fieldOfView = 70f;
        goCamara.AddComponent<AudioListener>();
        UniversalAdditionalCameraData datos = goCamara.AddComponent<UniversalAdditionalCameraData>();
        datos.renderPostProcessing = true;

        // Acciones de movimiento del Input System (las mismas de la clase).
        Object[] acciones = AssetDatabase.LoadAllAssetsAtPath("Assets/InputSystem_Actions.inputactions");
        InputActionReference Accion(string nombre) => acciones.OfType<InputActionReference>()
            .First(r => r.name.EndsWith("/" + nombre) || r.name == nombre || (r.action != null && r.action.name == nombre && r.action.actionMap.name == "Player"));

        ControladorPrimeraPersona controlador = jugador.AddComponent<ControladorPrimeraPersona>();
        Set(controlador, "camara", goCamara.transform);
        Set(controlador, "accionMover", Accion("Move"));
        Set(controlador, "accionMirar", Accion("Look"));
        Set(controlador, "accionCorrer", Accion("Sprint"));

        SaludJugador salud = jugador.AddComponent<SaludJugador>();
        Set(salud, "controlador", controlador);

        InteraccionJugador interaccion = jugador.AddComponent<InteraccionJugador>();
        Set(interaccion, "camara", goCamara.transform);

        // Extintor en la mano (oculto hasta tomarlo) con su chorro de partículas.
        UsoExtintor uso = jugador.AddComponent<UsoExtintor>();
        Transform modelo = Grupo("ExtintorEnMano", goCamara.transform);
        modelo.localPosition = new Vector3(0.32f, -0.38f, 0.55f);
        Primitivo(PrimitiveType.Cylinder, "Cuerpo", modelo, Vector3.zero, new Vector3(0.14f, 0.2f, 0.14f), matExtintor, false);
        Primitivo(PrimitiveType.Cylinder, "Boquilla", modelo, new Vector3(-0.03f, 0.12f, 0.12f), new Vector3(0.04f, 0.12f, 0.04f), matNegro, false)
            .transform.localRotation = Quaternion.Euler(90f, 0, 0);
        ParticleSystem chorro = CrearChorro(goCamara.transform);
        AudioSource sonidoChorro = goCamara.AddComponent<AudioSource>();
        sonidoChorro.playOnAwake = false;
        sonidoChorro.loop = true;
        sonidoChorro.volume = 0.25f;
        sonidoChorro.pitch = 2.2f;
        sonidoChorro.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Fuego.wav");
        Set(uso, "camara", goCamara.transform);
        Set(uso, "modeloEnMano", modelo.gameObject);
        Set(uso, "chorro", chorro);
        Set(uso, "sonido", sonidoChorro);

        // Llamas delante de la cámara cuando el jugador se quema (copiadas del prefab de fuego).
        GameObject prefabFuego = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Fuego.prefab");
        GameObject llamas = Object.Instantiate(prefabFuego.transform.Find("Llamas").gameObject, goCamara.transform);
        llamas.name = "LlamasEnVista";
        llamas.transform.localPosition = new Vector3(0, -0.7f, 0.8f);
        llamas.transform.localRotation = Quaternion.Euler(-90f, 0, 0);
        llamas.transform.localScale = Vector3.one * 0.5f;
        AudioSource quemadura = jugador.AddComponent<AudioSource>();
        quemadura.playOnAwake = false;
        quemadura.loop = true;
        quemadura.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Fuego.wav");
        Set(salud, "llamasEnVista", llamas.GetComponent<ParticleSystem>());
        Set(salud, "sonidoQuemadura", quemadura);

        LimiteEscenario limite = jugador.AddComponent<LimiteEscenario>();
        Set(limite, "controlador", controlador);
        Set(limite, "limites", new Bounds(new Vector3(21f, 15f, -7f), new Vector3(100f, 50f, 72f)));
        return jugador;
    }

    static ParticleSystem CrearChorro(Transform camara)
    {
        GameObject go = new GameObject("ChorroExtintor");
        go.transform.SetParent(camara, false);
        go.transform.localPosition = new Vector3(0.25f, -0.25f, 0.8f);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = 0.6f;
        main.startSpeed = 9f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
        main.startColor = new Color(1f, 1f, 1f, 0.75f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;
        main.gravityModifier = 0.25f;
        ParticleSystem.EmissionModule emision = ps.emission;
        emision.rateOverTime = 140f;
        ParticleSystem.ShapeModule forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Cone;
        forma.angle = 7f;
        forma.radius = 0.04f;
        ParticleSystem.SizeOverLifetimeModule tamano = ps.sizeOverLifetime;
        tamano.enabled = true;
        tamano.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.4f, 1, 3f));
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = matHumo;
        return ps;
    }

    static void CrearInterfaz(GameObject jugador, PropagacionFuego propagacion, GestorSimulacro gestorSimulacro)
    {
        GameObject goCanvas = new GameObject("Interfaz", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = goCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler escalador = goCanvas.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920, 1080);
        escalador.matchWidthOrHeight = 0.5f;

        GameObject eventos = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem), typeof(InputSystemUIInputModule));
        eventos.transform.SetParent(null);

        Image pantallaRoja = Panel("PantallaRoja", goCanvas.transform, new Color(0.8f, 0f, 0f, 0f));
        pantallaRoja.raycastTarget = false;

        GameObject hud = new GameObject("HUD", typeof(RectTransform));
        hud.transform.SetParent(goCanvas.transform, false);
        Estirar(hud.GetComponent<RectTransform>());

        // Barra de vida arriba a la izquierda.
        GameObject goBarra = DefaultControls.CreateSlider(new DefaultControls.Resources());
        goBarra.name = "BarraVida";
        goBarra.transform.SetParent(hud.transform, false);
        Slider barra = goBarra.GetComponent<Slider>();
        barra.interactable = false;
        barra.transition = Selectable.Transition.None;
        Object.DestroyImmediate(barra.handleRect.parent.gameObject);
        barra.handleRect = null;
        Anclar(goBarra.GetComponent<RectTransform>(), new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -70), new Vector2(380, 26));
        goBarra.transform.Find("Background").GetComponent<Image>().color = new Color(0, 0, 0, 0.6f);
        barra.fillRect.GetComponent<Image>().color = new Color(0.85f, 0.2f, 0.2f);
        TMP_Text etiquetaVida = TextoUI("EtiquetaVida", hud.transform, "VIDA", 26, TextAlignmentOptions.Left);
        Anclar(etiquetaVida.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -30), new Vector2(300, 36));

        // Paneles oscuros detrás de los textos para que se lean sobre cualquier fondo.
        Image fondoArriba = Panel("FondoArriba", hud.transform, new Color(0, 0, 0, 0.45f));
        Anclar(fondoArriba.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(1160, 200));
        Image fondoMisiones = Panel("FondoMisiones", hud.transform, new Color(0, 0, 0, 0.45f));
        Anclar(fondoMisiones.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -10), new Vector2(640, 200));
        Image fondoVida = Panel("FondoVida", hud.transform, new Color(0, 0, 0, 0.45f));
        Anclar(fondoVida.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -15), new Vector2(420, 100));
        fondoArriba.raycastTarget = fondoMisiones.raycastTarget = fondoVida.raycastTarget = false;
        fondoVida.transform.SetAsFirstSibling();

        TMP_Text tiempo = TextoUI("Tiempo", hud.transform, "", 38, TextAlignmentOptions.Top);
        Anclar(tiempo.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(900, 100));
        TMP_Text objetivo = TextoUI("Objetivo", hud.transform, "", 28, TextAlignmentOptions.Top);
        Anclar(objetivo.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -120), new Vector2(1100, 80));
        TMP_Text misiones = TextoUI("Misiones", hud.transform, "", 22, TextAlignmentOptions.TopLeft);
        Anclar(misiones.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -20), new Vector2(620, 220));
        TMP_Text mensaje = TextoUI("Mensaje", hud.transform, "", 30, TextAlignmentOptions.Center);
        mensaje.color = new Color(1f, 0.95f, 0.7f);
        Anclar(mensaje.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 230), new Vector2(1400, 90));
        TMP_Text interaccion = TextoUI("Interaccion", hud.transform, "", 30, TextAlignmentOptions.Center);
        Anclar(interaccion.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -90), new Vector2(1000, 50));
        TMP_Text extintor = TextoUI("Extintor", hud.transform, "", 30, TextAlignmentOptions.Right);
        Anclar(extintor.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 60), new Vector2(700, 50));
        TMP_Text aviso = TextoUI("AvisoHumo", hud.transform, "", 40, TextAlignmentOptions.Center);
        aviso.color = new Color(1f, 0.6f, 0.2f);
        Anclar(aviso.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 170), new Vector2(1200, 60));
        TMP_Text controles = TextoUI("Controles", hud.transform,
            "WASD mover · Shift correr · C agacharse · E interactuar · Clic izq. usar extintor", 20, TextAlignmentOptions.Left);
        controles.color = new Color(1, 1, 1, 0.7f);
        Anclar(controles.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(30, 30), new Vector2(1000, 40));
        Image mira = Panel("Mira", hud.transform, new Color(1, 1, 1, 0.8f));
        Anclar(mira.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6, 6));

        HUDSimulacro hudSimulacro = hud.AddComponent<HUDSimulacro>();
        Set(hudSimulacro, "textoTiempo", tiempo);
        Set(hudSimulacro, "textoObjetivo", objetivo);
        Set(hudSimulacro, "textoMisiones", misiones);
        Set(hudSimulacro, "textoMensaje", mensaje);
        Set(hudSimulacro, "textoInteraccion", interaccion);
        Set(hudSimulacro, "textoExtintor", extintor);
        Set(hudSimulacro, "textoAviso", aviso);
        Set(hudSimulacro, "interaccion", jugador.GetComponent<InteraccionJugador>());
        Set(hudSimulacro, "extintor", jugador.GetComponent<UsoExtintor>());
        Set(hudSimulacro, "salud", jugador.GetComponent<SaludJugador>());
        Set(hudSimulacro, "controlador", jugador.GetComponent<ControladorPrimeraPersona>());
        Set(hudSimulacro, "propagacion", propagacion);

        SaludJugador salud = jugador.GetComponent<SaludJugador>();
        Set(salud, "barraVida", barra);
        Set(salud, "pantallaRoja", pantallaRoja);

        // Pantalla de resultados (oculta hasta el final).
        Image fondo = Panel("Resultados", goCanvas.transform, new Color(0, 0, 0, 0.9f));
        TMP_Text titulo = TextoUI("Titulo", fondo.transform, "SIMULACRO", 80, TextAlignmentOptions.Center);
        titulo.fontStyle = FontStyles.Bold;
        Anclar(titulo.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -110), new Vector2(1400, 120));
        TMP_Text detalle = TextoUI("Detalle", fondo.transform, "", 32, TextAlignmentOptions.TopLeft);
        Anclar(detalle.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(1200, 560));
        Button boton = Boton("Reiniciar", fondo.transform, "Reiniciar simulacro");
        Anclar(boton.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(420, 80));

        PantallaResultados resultados = goCanvas.AddComponent<PantallaResultados>();
        Set(resultados, "panel", fondo.gameObject);
        Set(resultados, "fondo", fondo);
        Set(resultados, "titulo", titulo);
        Set(resultados, "detalle", detalle);
        Set(resultados, "botonReiniciar", boton);
        Set(resultados, "hud", hud);
        Set(gestorSimulacro, "resultados", resultados);
    }

    static void CrearVolumenGlobal()
    {
        GameObject go = new GameObject("Global Volume");
        Volume volumen = go.AddComponent<Volume>();
        volumen.isGlobal = true;
        volumen.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
    }

    // =====================================================================
    // Simulacro: fuego, humo, derrumbe, misiones, personas
    // =====================================================================

    static GameObject CrearPuntoEncuentro(Transform padre)
    {
        GameObject go = new GameObject("PuntoEncuentro");
        go.transform.SetParent(padre, false);
        go.transform.position = CentroEncuentro;
        PuntoEncuentro punto = go.AddComponent<PuntoEncuentro>();
        Set(punto, "tamano", TamanoEncuentro);

        // Cartel en un poste.
        Vector3 poste = CentroEncuentro + new Vector3(0, 0, TamanoEncuentro.z / 2f + 0.5f);
        Primitivo(PrimitiveType.Cylinder, "Poste", go.transform, poste - CentroEncuentro + Vector3.up * 1.3f, new Vector3(0.12f, 1.3f, 0.12f), matNegro, true);
        Caja("Cartel", go.transform, poste - CentroEncuentro + Vector3.up * 2.9f, new Vector3(3.4f, 1.1f, 0.08f), matEncuentro, false);
        Texto(go.transform, "PUNTO DE\nENCUENTRO", poste + Vector3.up * 2.9f + Vector3.forward * 0.05f, Quaternion.Euler(0, 180f, 0), 3.2f, Color.white, 3.2f);
        Texto(go.transform, "PUNTO DE\nENCUENTRO", poste + Vector3.up * 2.9f - Vector3.forward * 0.05f, Quaternion.identity, 3.2f, Color.white, 3.2f);
        return go;
    }

    static PuertaCortafuego CrearPuertaLaboratorio(Transform padre)
    {
        float y = PisoLaboratorio * AltoPiso;
        float x = AulaLaboratorio * Modulo + 0.6f;
        GameObject go = new GameObject("PuertaLaboratorio");
        go.transform.SetParent(padre, false);
        go.transform.position = new Vector3(x, y, FinPasillo);
        Transform bisagra = Grupo("Bisagra", go.transform);
        Caja("Hoja", bisagra, new Vector3(0.7f, 1.15f, 0), new Vector3(1.4f, 2.3f, 0.06f), matPuerta);
        Caja("Manija", bisagra, new Vector3(1.25f, 1.05f, -0.06f), new Vector3(0.12f, 0.04f, 0.04f), matNegro, false);
        Texto(bisagra, "PUERTA\nCORTAFUEGO", new Vector3(x + 0.7f, y + 1.6f, FinPasillo - 0.04f), Quaternion.identity, 1.2f, Color.white, 1.3f);
        PuertaCortafuego puerta = go.AddComponent<PuertaCortafuego>();
        Set(puerta, "bisagra", bisagra);
        return puerta;
    }

    static Dictionary<string, ZonaHumo> CrearZonasHumo(Transform padre)
    {
        Transform raiz = Grupo("ZonasHumo", padre);
        var zonas = new Dictionary<string, ZonaHumo>();
        float labX = AulaLaboratorio * Modulo + 3f;
        zonas["lab"] = ZonaHumoEn(raiz, "HumoLaboratorio", new Vector3(labX, 1 * AltoPiso + 1.75f, 7f), new Vector3(6f, 3.5f, 8f), 30f);
        zonas["aula2-5"] = ZonaHumoEn(raiz, "HumoAula2-5", new Vector3(27f, 1 * AltoPiso + 1.75f, 7f), new Vector3(6f, 3.5f, 8f), 40f);
        zonas["aula3-4"] = ZonaHumoEn(raiz, "HumoAula3-4", new Vector3(21f, 2 * AltoPiso + 1.75f, 7f), new Vector3(6f, 3.5f, 8f), 40f);
        for (int piso = 0; piso < Pisos; piso++)
        {
            zonas[$"pasillo{piso + 1}"] = ZonaHumoEn(raiz, $"HumoPasillo{piso + 1}", new Vector3(18f, piso * AltoPiso + 1.75f, 1.5f), new Vector3(36f, 3.5f, 3f), 60f);
        }
        return zonas;
    }

    static ZonaHumo ZonaHumoEn(Transform padre, string nombre, Vector3 centro, Vector3 tamano, float segundos)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        go.transform.position = centro;
        ZonaHumo zona = go.AddComponent<ZonaHumo>();
        Set(zona, "tamano", tamano);
        Set(zona, "segundosHastaLlenarse", segundos);
        Set(zona, "particulasMaximas", Mathf.Clamp(tamano.x * tamano.z * 0.25f, 8f, 30f));

        // Partículas de humo pegadas al techo.
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = 9f;
        main.startSpeed = 0.15f;
        main.startSize = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
        main.startColor = new Color(0.22f, 0.22f, 0.22f, 0.45f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 160;
        ParticleSystem.EmissionModule emision = ps.emission;
        emision.rateOverTime = 0f;
        ParticleSystem.ShapeModule forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Box;
        forma.scale = new Vector3(tamano.x - 0.6f, 1.2f, tamano.z - 0.6f);
        forma.position = new Vector3(0, tamano.y / 2f - 1.0f, 0);
        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient gradiente = new Gradient();
        gradiente.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
        color.color = gradiente;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = matHumo;
        Set(zona, "particulas", ps);
        return zona;
    }

    static PropagacionFuego CrearFuegos(Transform padre, Dictionary<string, ZonaHumo> humos, PuertaCortafuego puerta)
    {
        Transform raiz = Grupo("Fuegos", padre);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Fuego.prefab");
        float p2 = 1 * AltoPiso, p3 = 2 * AltoPiso, p4 = 3 * AltoPiso;

        Fuego F(string nombre, Vector3 posicion, bool grande) => CrearFuego(raiz, prefab, nombre, posicion, grande);

        Fuego labA = F("Fuego_Laboratorio_A", new Vector3(19.3f, p2, 7.2f), true);
        Fuego labB = F("Fuego_Laboratorio_B", new Vector3(22.8f, p2, 9.5f), true);
        Fuego pasillo2A = F("Fuego_Pasillo2_A", new Vector3(22f, p2, 2.3f), false);
        Fuego aula25 = F("Fuego_Aula2-5", new Vector3(27.5f, p2, 5.4f), false);
        Fuego pasillo3A = F("Fuego_Pasillo3_A", new Vector3(20f, p3, 2.3f), false);
        Fuego pasillo2B = F("Fuego_Pasillo2_B", new Vector3(14.5f, p2, 2.3f), false);
        Fuego aula34 = F("Fuego_Aula3-4", new Vector3(21f, p3, 5.4f), false);
        Fuego pasillo3B = F("Fuego_Pasillo3_B", new Vector3(26f, p3, 0.8f), false);
        Fuego pasillo1 = F("Fuego_Pasillo1", new Vector3(9.5f, 0, 2.3f), false);
        Fuego pasillo4 = F("Fuego_Pasillo4", new Vector3(24.5f, p4, 2.3f), false);

        EtapaPropagacion E(float segundo, Fuego fuego, ZonaHumo humo, bool frenada = false) =>
            new EtapaPropagacion { segundo = segundo, fuego = fuego, humo = humo, frenadaPorPuerta = frenada };

        EtapaPropagacion[] etapas =
        {
            E(0f, labA, humos["lab"]),
            E(10f, labB, null),
            E(25f, null, humos["pasillo2"]),
            E(35f, pasillo2A, null, true),
            E(50f, aula25, humos["aula2-5"]),
            E(65f, null, humos["pasillo3"]),
            E(75f, pasillo3A, null),
            E(90f, pasillo2B, null, true),
            E(105f, aula34, humos["aula3-4"]),
            E(120f, pasillo3B, null),
            E(140f, null, humos["pasillo1"]),
            E(150f, pasillo1, null),
            E(170f, pasillo4, humos["pasillo4"]),
        };

        GameObject go = new GameObject("PropagacionFuego");
        go.transform.SetParent(padre, false);
        PropagacionFuego propagacion = go.AddComponent<PropagacionFuego>();
        Set(propagacion, "segundosHastaElIncendio", 15f);
        Set(propagacion, "puertaLaboratorio", puerta);
        Set(propagacion, "etapas", etapas);
        return propagacion;
    }

    static Fuego CrearFuego(Transform padre, GameObject prefab, string nombre, Vector3 posicion, bool grande)
    {
        // Object.Instantiate en el editor crea una copia normal (sin vínculo al prefab).
        GameObject go = Object.Instantiate(prefab, padre);
        go.name = nombre;
        go.transform.position = posicion;
        Fuego fuego = go.GetComponent<Fuego>();

        BoxCollider zona = go.GetComponent<BoxCollider>();
        // El prefab de la clase ya trae un NavMeshObstacle: se reutiliza.
        NavMeshObstacle obstaculo = go.GetComponent<NavMeshObstacle>();
        if (obstaculo == null)
        {
            obstaculo = go.AddComponent<NavMeshObstacle>();
        }
        obstaculo.shape = NavMeshObstacleShape.Box;
        obstaculo.center = zona.center;
        obstaculo.size = zona.size;
        obstaculo.carving = true;
        obstaculo.enabled = false;

        Set(fuego, "empiezaGrande", grande);
        Set(fuego, "segundosParaCrecer", grande ? 0f : 40f);
        Set(fuego, "escalaPequeno", 0.75f);
        Set(fuego, "escalaGrande", 1.6f);
        Set(fuego, "resistencia", 100f);
        Set(fuego, "obstaculo", obstaculo);
        return fuego;
    }

    static void CrearDerrumbe(Transform padre)
    {
        GameObject go = new GameObject("Derrumbe_SalidaPrincipal");
        go.transform.SetParent(padre, false);
        go.transform.position = new Vector3(18f, 0, 0);

        // Escombros que tapan la puerta principal (sin cortar el pasillo).
        var escombros = new List<Transform>();
        var azar = new System.Random(7);
        for (int i = 0; i < 9; i++)
        {
            float x = 16.6f + (i % 5) * 0.75f;
            float z = i < 5 ? -0.5f : 0.35f;
            float alto = 0.6f + (float)azar.NextDouble() * 1.4f;
            GameObject pieza = Caja("Escombro", go.transform, new Vector3(x - 18f, alto / 2f, z), new Vector3(1.0f, alto, 0.8f), matEscombros);
            pieza.transform.rotation = Quaternion.Euler((float)azar.NextDouble() * 20f - 10f, (float)azar.NextDouble() * 40f - 20f, (float)azar.NextDouble() * 20f - 10f);
            escombros.Add(pieza.transform);
        }
        GameObject viga = Caja("Viga", go.transform, new Vector3(0, 1.1f, 0.1f), new Vector3(3.4f, 0.35f, 0.35f), matPeligro);
        viga.transform.rotation = Quaternion.Euler(0, 0, 18f);
        escombros.Add(viga.transform);

        NavMeshObstacle obstaculo = go.AddComponent<NavMeshObstacle>();
        obstaculo.shape = NavMeshObstacleShape.Box;
        obstaculo.center = new Vector3(0, 1f, -0.2f);
        obstaculo.size = new Vector3(3.4f, 2f, 1.4f);
        obstaculo.carving = true;

        ParticleSystem polvo = go.AddComponent<ParticleSystem>();
        polvo.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = polvo.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 1f;
        main.startLifetime = 4f;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 2.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(1f, 2.5f);
        main.startColor = new Color(0.55f, 0.5f, 0.42f, 0.6f);
        ParticleSystem.EmissionModule emision = polvo.emission;
        emision.rateOverTime = 0f;
        emision.SetBursts(new[] { new ParticleSystem.Burst(0f, 60) });
        ParticleSystem.ShapeModule forma = polvo.shape;
        forma.shapeType = ParticleSystemShapeType.Box;
        forma.scale = new Vector3(3f, 1f, 2f);
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = matHumo;

        RutaBloqueada ruta = go.AddComponent<RutaBloqueada>();
        Set(ruta, "escombros", escombros.ToArray());
        Set(ruta, "obstaculo", obstaculo);
        Set(ruta, "polvo", polvo);
        Set(ruta, "segundosTrasLaAlarma", 50f);
    }

    static void CrearPulsadores(Transform padre)
    {
        Transform raiz = Grupo("PulsadoresAlarma", padre);
        for (int piso = 0; piso < Pisos; piso++)
        {
            Vector3 posicion = new Vector3(10.5f, piso * AltoPiso + 1.4f, FinPasillo - 0.13f);
            GameObject caja = Caja($"Pulsador_Piso{piso + 1}", raiz, posicion, new Vector3(0.22f, 0.22f, 0.08f), matPulsador);
            Transform boton = Caja("Boton", caja.transform, new Vector3(0, 0, -0.6f), new Vector3(0.45f, 0.45f, 0.4f), matLamparaOn, false).transform;
            GameObject goLuz = new GameObject("LuzAviso");
            goLuz.transform.SetParent(caja.transform, false);
            goLuz.transform.localPosition = new Vector3(0, 0, -3f);
            Light luz = goLuz.AddComponent<Light>();
            luz.type = LightType.Point;
            luz.color = Color.red;
            luz.range = 2f;
            luz.intensity = 2f;
            Texto(raiz, "ALARMA\nCONTRA INCENDIOS", posicion + new Vector3(0, 0.32f, -0.02f), Quaternion.identity, 0.9f, new Color(0.7f, 0, 0), 1f);
            PulsadorAlarma pulsador = caja.AddComponent<PulsadorAlarma>();
            Set(pulsador, "boton", boton);
            Set(pulsador, "luzAviso", luz);
        }
    }

    static void CrearExtintores(Transform padre)
    {
        Transform raiz = Grupo("Extintores", padre);
        Vector3[] posiciones =
        {
            new Vector3(4.2f, 2 * AltoPiso + 0.45f, FinPasillo - 0.2f),   // piso 3, cerca del inicio
            new Vector3(13.5f, 1 * AltoPiso + 0.45f, FinPasillo - 0.2f),  // piso 2, cerca del laboratorio
            new Vector3(25.2f, 0.45f, FinPasillo - 0.2f),                  // planta baja
        };
        foreach (Vector3 p in posiciones)
        {
            GameObject cuerpo = Primitivo(PrimitiveType.Cylinder, "Extintor", raiz, p, new Vector3(0.22f, 0.32f, 0.22f), matExtintor, true);
            Primitivo(PrimitiveType.Cylinder, "Valvula", cuerpo.transform, new Vector3(0, 1.1f, 0), new Vector3(0.4f, 0.15f, 0.4f), matNegro, false);
            Caja("Cartel", raiz, p + new Vector3(0, 0.75f, 0.08f), new Vector3(0.35f, 0.35f, 0.02f), matExtintor, false);
            Texto(raiz, "EXTINTOR", p + new Vector3(0, 0.75f, 0.06f), Quaternion.identity, 0.7f, Color.white, 0.4f);
            cuerpo.AddComponent<Extintor>();
        }
    }

    static void CrearSenales(Transform padre)
    {
        Transform raiz = Grupo("SenalesSalida", padre);
        // Rotación 90: la lee quien camina hacia +X (este); -90: quien camina hacia -X (oeste).
        Quaternion haciaEste = Quaternion.Euler(0, 90f, 0), haciaOeste = Quaternion.Euler(0, -90f, 0);

        // Planta baja: salida principal (estas señales se ponen rojas con el derrumbe).
        Senal(raiz, "SALIDA", new Vector3(18f, 2.9f, 0.12f), Quaternion.Euler(0, 180f, 0), true, null);
        Senal(raiz, "SALIDA PRINCIPAL", new Vector3(10f, 2.95f, 1.5f), haciaEste, true, "SALIDA DETRÁS");
        Senal(raiz, "SALIDA PRINCIPAL", new Vector3(26f, 2.95f, 1.5f), haciaOeste, true, "SALIDA DETRÁS");
        // Salida de emergencia, en el extremo este.
        Senal(raiz, "SALIDA DE\nEMERGENCIA", new Vector3(XEste - 0.12f, 2.9f, 1.5f), haciaEste, false, null);
        Senal(raiz, "EMERGENCIA", new Vector3(32f, 2.95f, 1.5f), haciaEste, false, "EMERGENCIA DETRÁS");
        // Pisos de arriba: hacia las escaleras.
        for (int piso = 1; piso < Pisos; piso++)
        {
            float y = piso * AltoPiso + 2.95f;
            Senal(raiz, "ESCALERA\nSALIDA", new Vector3(6f, y, 1.5f), haciaOeste, false, "ESCALERA DETRÁS");
            Senal(raiz, "ESCALERA\nSALIDA", new Vector3(30f, y, 1.5f), haciaEste, false, "ESCALERA DETRÁS");
        }
    }

    static void Senal(Transform padre, string texto, Vector3 posicion, Quaternion rotacion, bool bloqueable, string textoAtras)
    {
        GameObject go = new GameObject("Senal_" + texto.Replace("\n", " "));
        go.transform.SetParent(padre, false);
        go.transform.position = posicion;
        go.transform.rotation = rotacion;
        GameObject placa = Caja("Placa", go.transform, Vector3.zero, new Vector3(1.4f, 0.45f, 0.05f), matSenal, false);
        Texto(go.transform, texto, posicion + rotacion * new Vector3(0, 0, -0.03f), rotacion, 1.1f, Color.white, 1.3f);
        if (textoAtras != null)
        {
            Texto(go.transform, textoAtras, posicion + rotacion * new Vector3(0, 0, 0.03f), rotacion * Quaternion.Euler(0, 180f, 0), 0.9f, Color.white, 1.3f);
        }
        // Colgante del techo.
        Caja("Colgante", go.transform, new Vector3(0, 0.35f, 0), new Vector3(0.03f, 0.3f, 0.03f), matNegro, false);
        SenalSalida senal = go.AddComponent<SenalSalida>();
        Set(senal, "pantalla", placa.GetComponent<Renderer>());
        Set(senal, "indicaSalidaBloqueable", bloqueable);
    }

    static void CrearPersonas(Transform padre)
    {
        Transform raiz = Grupo("Personas", padre);
        string[] nombres =
        {
            "Ana", "Luis", "Carla", "Jorge", "Valeria", "Diego", "Camila", "Mateo", "Lucía", "Andrés", "Sofía", "Daniel",
            "Paola", "Marco", "Gabriela", "Rodrigo", "Natalia", "Kevin", "Fernanda", "Javier", "Mariana", "Bruno"
        };
        var azar = new System.Random(2024);
        float A() => (float)azar.NextDouble();

        Transform Ref(string nombre, Vector3 p) => Punto(nombre, raiz, p);
        Transform escOeste(int piso) => Ref($"RutaEscaleraOeste{piso + 1}", new Vector3(-1.5f, piso * AltoPiso, 1.5f));
        Transform escEste(int piso) => Ref($"RutaEscaleraEste{piso + 1}", new Vector3(37.5f, piso * AltoPiso, 1.5f));
        Transform salidaEmergencia = Ref("RutaSalidaEmergencia", new Vector3(XEste + 2.5f, 0, 1.5f));
        Transform[] rutasOeste = Enumerable.Range(0, Pisos).Select(escOeste).ToArray();
        Transform[] rutasEste = Enumerable.Range(0, Pisos).Select(escEste).ToArray();

        // Personas con actividad propia: 6 + 5 + 6 + 5 = 22, repartidas en los 4 pisos.
        int[] porPiso = { 6, 5, 6, 5 };
        int n = 0;
        for (int piso = 0; piso < Pisos; piso++)
        {
            List<Transform> puntos = puntosRutina[piso];
            for (int i = 0; i < porPiso[piso]; i++, n++)
            {
                PerfilPersona perfil = (n % 5) switch { 0 => PerfilPersona.Rapida, 3 => PerfilPersona.Lenta, _ => PerfilPersona.Normal };
                float velocidad = perfil switch
                {
                    PerfilPersona.Rapida => 3.6f + A() * 0.6f,
                    PerfilPersona.Lenta => 1.4f + A() * 0.4f,
                    _ => 2.4f + A() * 0.8f
                };

                // Rutas distintas: unos usan la escalera oeste, otros la este; en planta baja
                // algunos van directo a la salida de emergencia.
                Transform[] ruta;
                if (piso == 0)
                {
                    ruta = n % 3 == 0 ? new[] { salidaEmergencia } : new Transform[0];
                }
                else
                {
                    ruta = new[] { (n % 2 == 0) ? rutasOeste[piso] : rutasEste[piso] };
                }

                Vector3 inicio = puntos[(i * 3 + piso) % puntos.Count].position + new Vector3(A() - 0.5f, 0, A() - 0.5f);
                CrearPersona(raiz, nombres[n % nombres.Length], perfil, inicio, matPersonas[n % matPersonas.Length],
                    puntos.ToArray(), ruta, 1.0f + A() * 0.6f, velocidad, 0.5f + A() * 2f);
            }
        }

        // Persona desorientada: con la alarma se queda quieta hasta que la guían.
        CrearPersona(raiz, "Don Ramiro", PerfilPersona.Desorientada, new Vector3(33f, 2 * AltoPiso, 1.5f), matPersonas[5],
            puntosRutina[2].Where(p => p.position.x > 24f).ToArray(), new Transform[0], 0.9f, 1.8f, 1f);

        // Personas atrapadas o heridas: esperan ayuda (tecla E).
        CrearPersona(raiz, "Ing. Rocío", PerfilPersona.Atrapada, new Vector3(4 * Modulo + 1.2f, 3 * AltoPiso, 9.6f), matPersonas[6],
            new Transform[0], new Transform[0], 1f, 3f, 0f);
        CrearPersona(raiz, "Tomás", PerfilPersona.Atrapada, new Vector3(1 * Modulo + 1.2f, 1 * AltoPiso, 9.6f), matPersonas[2],
            new Transform[0], new Transform[0], 1f, 3f, 0f);
        CrearPersona(raiz, "Elena", PerfilPersona.Atrapada, new Vector3(5 * Modulo + 1.2f, 0, 9.6f), matPersonas[4],
            new Transform[0], new Transform[0], 1f, 3f, 0f);
    }

    static void CrearPersona(Transform padre, string nombre, PerfilPersona perfil, Vector3 posicion, Material material,
        Transform[] rutina, Transform[] rutaEvacuacion, float velocidadRutina, float velocidadEvacuacion, float reaccion)
    {
        if (NavMesh.SamplePosition(posicion, out NavMeshHit hit, 2f, NavMesh.AllAreas))
        {
            posicion = hit.position;
        }
        else
        {
            Debug.LogWarning($"[FICCT] {nombre} quedó fuera del NavMesh en {posicion}");
        }

        GameObject go = new GameObject($"Persona_{nombre}_{perfil}");
        go.transform.SetParent(padre, false);
        go.transform.position = posicion;
        go.transform.rotation = Quaternion.Euler(0, Random.Range(0f, 360f), 0);

        NavMeshAgent agente = go.AddComponent<NavMeshAgent>();
        agente.radius = 0.3f;
        agente.height = 1.8f;
        agente.speed = velocidadRutina;
        agente.angularSpeed = 360f;
        agente.acceleration = 10f;
        agente.stoppingDistance = 0.3f;
        agente.avoidancePriority = Random.Range(30, 70);

        // El cuerpo es un pivote en los pies: así puede quedar tendido en el suelo.
        Transform cuerpo = Grupo("Cuerpo", go.transform);
        Primitivo(PrimitiveType.Capsule, "Torso", cuerpo, new Vector3(0, 0.85f, 0), new Vector3(0.55f, 0.82f, 0.45f), material, true);
        Primitivo(PrimitiveType.Sphere, "Cabeza", cuerpo, new Vector3(0, 1.68f, 0), new Vector3(0.3f, 0.32f, 0.3f), matPersonas[7], false);
        Caja("Mochila", cuerpo, new Vector3(0, 1.15f, -0.28f), new Vector3(0.38f, 0.45f, 0.15f), matNegro, false);

        GameObject marcador = null;
        if (perfil == PerfilPersona.Atrapada || perfil == PerfilPersona.Desorientada)
        {
            bool herida = perfil == PerfilPersona.Atrapada;
            marcador = new GameObject("MarcadorAyuda");
            marcador.transform.SetParent(go.transform, false);
            marcador.transform.localPosition = new Vector3(0, 2.3f, 0);
            Texto(marcador.transform, herida ? "!" : "?", posicion + new Vector3(0, 2.3f, 0), Quaternion.identity, 6f,
                herida ? new Color(1f, 0.2f, 0.15f) : new Color(1f, 0.85f, 0.1f), 1f);
            Texto(marcador.transform, herida ? "!" : "?", posicion + new Vector3(0, 2.3f, 0), Quaternion.Euler(0, 180f, 0), 6f,
                herida ? new Color(1f, 0.2f, 0.15f) : new Color(1f, 0.85f, 0.1f), 1f);
        }

        PersonaNPC persona = go.AddComponent<PersonaNPC>();
        Set(persona, "nombre", nombre);
        Set(persona, "perfil", perfil);
        Set(persona, "cuerpo", cuerpo);
        Set(persona, "marcadorAyuda", marcador);
        Set(persona, "puntosRutina", rutina);
        Set(persona, "rutaEvacuacion", rutaEvacuacion);
        Set(persona, "velocidadRutina", velocidadRutina);
        Set(persona, "velocidadEvacuacion", velocidadEvacuacion);
        Set(persona, "segundosDeReaccion", reaccion);
    }

    static GestorEmergencia CrearGestores(Transform padre, Light sol, PuertaCortafuego puerta, GameObject jugador,
        PropagacionFuego propagacion, out GestorSimulacro gestorSimulacro)
    {
        GameObject goGestor = new GameObject("GestorEmergencia");
        goGestor.transform.SetParent(padre, false);
        GestorEmergencia gestor = goGestor.AddComponent<GestorEmergencia>();
        AudioSource sirena = goGestor.AddComponent<AudioSource>();
        sirena.clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/Alarma.wav");
        sirena.loop = true;
        sirena.playOnAwake = false;
        sirena.volume = 0.35f;
        sirena.spatialBlend = 0f;
        // El incendio empieza a los 15 s y la alarma automática salta 30 s después.
        Set(gestor, "segundosAntesDeEmpezar", 45f);
        Set(gestor, "sirena", sirena);

        GameObject goLuces = new GameObject("LucesEmergencia");
        goLuces.transform.SetParent(padre, false);
        LucesAlarma luces = goLuces.AddComponent<LucesAlarma>();
        Set(luces, "luces", lucesEmergencia.ToArray());
        Set(luces, "sol", sol);
        Set(luces, "intensidadMaxima", 3f);
        Set(luces, "intendidadSolEmergencia", 0.35f);
        Set(luces, "intensidadCieloEmergencia", 0.35f);
        Set(luces, "lucesNormales", lucesNormales.ToArray());
        Set(luces, "lamparas", lamparas.ToArray());
        Set(luces, "materialLamparaApagada", matLamparaOff);

        GameObject goHumo = new GameObject("HumoAmbiente");
        goHumo.transform.SetParent(padre, false);
        HumoAmbiente humo = goHumo.AddComponent<HumoAmbiente>();
        Set(humo, "densidadMaxima", 0.012f);
        Set(humo, "segundosHastaMaximo", 60f);

        // Igual que en clase: el evento "Al Iniciar Emergencia" enciende las luces y el humo.
        UnityEvent alIniciar = (UnityEvent)Get(gestor, "alIniciarEmergencia");
        UnityEventTools.AddVoidPersistentListener(alIniciar, luces.Activar);
        UnityEventTools.AddVoidPersistentListener(alIniciar, humo.Activar);

        GameObject goSimulacro = new GameObject("GestorSimulacro");
        goSimulacro.transform.SetParent(padre, false);
        gestorSimulacro = goSimulacro.AddComponent<GestorSimulacro>();
        Set(gestorSimulacro, "controlador", jugador.GetComponent<ControladorPrimeraPersona>());
        Set(gestorSimulacro, "salud", jugador.GetComponent<SaludJugador>());
        Set(gestorSimulacro, "segundosLimite", 300f);

        Transform misiones = Grupo("Misiones", padre);
        Set(Grupo("Rescate", misiones).gameObject.AddComponent<MisionRescate>(), "orden", 1);
        Set(Grupo("Pulsador", misiones).gameObject.AddComponent<MisionPulsador>(), "orden", 2);
        MisionPuertaCortafuego misionPuerta = Grupo("PuertaCortafuego", misiones).gameObject.AddComponent<MisionPuertaCortafuego>();
        Set(misionPuerta, "orden", 3);
        Set(misionPuerta, "puerta", puerta);
        Transform aula = Grupo("RevisarAula", misiones);
        aula.position = new Vector3(2 * Modulo + 3f, 3 * AltoPiso, 7f);
        MisionRevisarAula misionAula = aula.gameObject.AddComponent<MisionRevisarAula>();
        Set(misionAula, "orden", 4);
        Set(misionAula, "nombreAula", "Aula 4-3");
        Set(misionAula, "tamano", new Vector3(5.8f, 3f, 7.8f));
        return gestor;
    }

    static void AgregarAEscenasDelBuild()
    {
        var escenas = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(RutaEscena, true) };
        escenas.AddRange(EditorBuildSettings.scenes.Where(e => e.path != RutaEscena));
        EditorBuildSettings.scenes = escenas.ToArray();
    }

    // =====================================================================
    // Ayudantes de construcción
    // =====================================================================

    static Transform Grupo(string nombre, Transform padre)
    {
        Transform t = new GameObject(nombre).transform;
        t.SetParent(padre, false);
        return t;
    }

    static Transform Punto(string nombre, Transform padre, Vector3 posicion)
    {
        Transform t = Grupo(nombre, padre);
        t.position = posicion;
        return t;
    }

    // Caja con colisión y/o visible. "centro" es local al padre (los grupos están en el origen).
    static GameObject Caja(string nombre, Transform padre, Vector3 centro, Vector3 tamano, Material material,
        bool colision = true, bool visible = true)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = centro;
        go.transform.localScale = tamano;
        if (!colision)
        {
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }
        if (!visible)
        {
            Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(go.GetComponent<MeshFilter>());
        }
        else
        {
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
        return go;
    }

    static GameObject CajaMinMax(string nombre, Transform padre, Vector3 min, Vector3 max, Material material,
        bool colision = true, bool visible = true)
    {
        return Caja(nombre, padre, (min + max) / 2f, max - min, material, colision, visible);
    }

    static GameObject Primitivo(PrimitiveType tipo, string nombre, Transform padre, Vector3 posicionLocal, Vector3 escala,
        Material material, bool colision)
    {
        GameObject go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = posicionLocal;
        go.transform.localScale = escala;
        go.GetComponent<MeshRenderer>().sharedMaterial = material;
        if (!colision)
        {
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }
        return go;
    }

    // Pared a lo largo de X (z fijo) con huecos (desde x, hasta x, alto del hueco).
    static void ParedX(string nombre, Transform padre, float z, float x0, float x1, float y, float alto, Material material,
        params (float desde, float hasta, float altoHueco)[] huecos)
    {
        float cursor = x0;
        foreach (var hueco in huecos.OrderBy(h => h.desde))
        {
            if (hueco.desde > cursor)
            {
                CajaMinMax(nombre, padre, new Vector3(cursor, y, z - Grosor / 2f), new Vector3(hueco.desde, y + alto, z + Grosor / 2f), material);
            }
            CajaMinMax(nombre + "_Dintel", padre, new Vector3(hueco.desde, y + hueco.altoHueco, z - Grosor / 2f),
                new Vector3(hueco.hasta, y + alto, z + Grosor / 2f), material);
            cursor = hueco.hasta;
        }
        if (cursor < x1)
        {
            CajaMinMax(nombre, padre, new Vector3(cursor, y, z - Grosor / 2f), new Vector3(x1, y + alto, z + Grosor / 2f), material);
        }
    }

    // Pared a lo largo de Z (x fijo) con huecos.
    static void ParedZ(string nombre, Transform padre, float x, float z0, float z1, float y, float alto, Material material,
        params (float desde, float hasta, float altoHueco)[] huecos)
    {
        float cursor = z0;
        foreach (var hueco in huecos.OrderBy(h => h.desde))
        {
            if (hueco.desde > cursor)
            {
                CajaMinMax(nombre, padre, new Vector3(x - Grosor / 2f, y, cursor), new Vector3(x + Grosor / 2f, y + alto, hueco.desde), material);
            }
            CajaMinMax(nombre + "_Dintel", padre, new Vector3(x - Grosor / 2f, y + hueco.altoHueco, hueco.desde),
                new Vector3(x + Grosor / 2f, y + alto, hueco.hasta), material);
            cursor = hueco.hasta;
        }
        if (cursor < z1)
        {
            CajaMinMax(nombre, padre, new Vector3(x - Grosor / 2f, y, cursor), new Vector3(x + Grosor / 2f, y + alto, z1), material);
        }
    }

    // Texto 3D (TextMeshPro). Por defecto se lee mirando hacia +Z.
    static TextMeshPro Texto(Transform padre, string texto, Vector3 posicion, Quaternion rotacion, float tamano, Color color, float ancho)
    {
        GameObject go = new GameObject("Texto_" + texto.Replace("\n", " "));
        go.transform.SetParent(padre, true);
        go.transform.position = posicion;
        go.transform.rotation = rotacion;
        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.text = texto;
        tmp.fontSize = tamano;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.rectTransform.sizeDelta = new Vector2(ancho, tamano * 0.4f * (texto.Count(c => c == '\n') + 1));
        return tmp;
    }

    static TMP_Text TextoUI(string nombre, Transform padre, string texto, float tamano, TextAlignmentOptions alineacion)
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform));
        go.transform.SetParent(padre, false);
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = texto;
        tmp.fontSize = tamano;
        tmp.alignment = alineacion;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        return tmp;
    }

    static Image Panel(string nombre, Transform padre, Color color)
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform));
        go.transform.SetParent(padre, false);
        Image imagen = go.AddComponent<Image>();
        imagen.color = color;
        Estirar(imagen.rectTransform);
        return imagen;
    }

    static Button Boton(string nombre, Transform padre, string texto)
    {
        GameObject go = new GameObject(nombre, typeof(RectTransform));
        go.transform.SetParent(padre, false);
        Image imagen = go.AddComponent<Image>();
        imagen.color = new Color(0.95f, 0.95f, 0.95f);
        Button boton = go.AddComponent<Button>();
        boton.targetGraphic = imagen;
        TMP_Text etiqueta = TextoUI("Texto", go.transform, texto, 34, TextAlignmentOptions.Center);
        etiqueta.color = new Color(0.1f, 0.1f, 0.1f);
        Estirar(etiqueta.rectTransform);
        return boton;
    }

    static void Estirar(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static void Anclar(RectTransform rt, Vector2 anclaMin, Vector2 anclaMax, Vector2 posicion, Vector2 tamano)
    {
        rt.anchorMin = anclaMin;
        rt.anchorMax = anclaMax;
        rt.pivot = new Vector2(anclaMin.x, anclaMin.y == anclaMax.y ? anclaMin.y : 0.5f);
        rt.anchoredPosition = posicion;
        rt.sizeDelta = tamano;
    }

    // Asigna un campo [SerializeField] privado (como arrastrarlo en el Inspector).
    static void Set(Object objeto, string campo, object valor)
    {
        FieldInfo info = BuscarCampo(objeto.GetType(), campo);
        info.SetValue(objeto, valor);
        EditorUtility.SetDirty(objeto);
    }

    static object Get(Object objeto, string campo)
    {
        return BuscarCampo(objeto.GetType(), campo).GetValue(objeto);
    }

    static FieldInfo BuscarCampo(System.Type tipo, string campo)
    {
        for (System.Type t = tipo; t != null; t = t.BaseType)
        {
            FieldInfo info = t.GetField(campo, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (info != null)
            {
                return info;
            }
        }
        throw new System.ArgumentException($"[FICCT] {tipo.Name} no tiene el campo '{campo}'");
    }
}
