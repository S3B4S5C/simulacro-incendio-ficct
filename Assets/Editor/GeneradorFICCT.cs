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
    const int PisoDecanato = 3, AulaDecanato = 0;   // oficina del decano: piso 4, donde estaba el Aula 4-1
    const float ZDespacho = 6.5f;                   // pared entre la secretaría y el despacho

    const string RutaEscena = "Assets/Scenes/FICCT.unity";
    const string CarpetaMateriales = "Assets/Materiales/FICCT";

    static readonly Vector3 CentroEncuentro = new Vector3(18f, 0f, -20f);
    static readonly Vector3 TamanoEncuentro = new Vector3(14f, 4f, 10f);

    // ---------- Materiales ----------
    static Material matPared, matFachada, matPiso, matPasillo, matLosa, matEscalera, matPupitre, matPizarra,
        matPatio, matPasto, matEncuentro, matLamparaOn, matLamparaOff, matMarco, matEscombros, matExtintor,
        matNegro, matPulsador, matPuerta, matSenal, matHumo, matTronco, matCopa, matPC, matPeligro,
        matVidrio, matPiel, matPantalon, matCarton, matBasurero, matQuemado, matCilindroGas,
        matChispa, matVapor, matHumoNegro, matBolaFuego,
        matParquet, matAlfombra, matTraje, matCorbata, matBata, matSofa, matPlanta;
    static Material[] matPersonas;
    static AudioClip sonidoGolpe;

    // ---------- Lo que se va creando ----------
    static Transform raizEstatica;  // todo lo que forma el NavMesh
    static readonly List<Light> lucesNormales = new List<Light>();
    static readonly List<Renderer> lamparas = new List<Renderer>();
    static readonly List<Light> lucesEmergencia = new List<Light>();
    static readonly Dictionary<int, List<Transform>> puntosRutina = new Dictionary<int, List<Transform>>();
    static readonly List<Renderer> balizas = new List<Renderer>();

    // Mallas de cubo con UV en metros: la textura se repite igual en una pared chica o grande.
    const string RutaMallas = "Assets/Scenes/FICCT/Mallas.asset";
    static readonly Dictionary<Vector3Int, Mesh> mallasCubo = new Dictionary<Vector3Int, Mesh>();
    static Mesh mallaCuboOriginal;

    [MenuItem("FICCT/Generar escena del simulacro")]
    public static void Generar()
    {
        lucesNormales.Clear();
        lamparas.Clear();
        lucesEmergencia.Clear();
        puntosRutina.Clear();
        balizas.Clear();

        // Texturas y sonidos hechos por código (solo se crean la primera vez).
        GeneradorTexturas.CrearSiFaltan();
        GeneradorAudio.CrearSiFaltan();
        PrepararMallas();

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
        CrearObjetosFisicos(simulacro);
        CrearColumnaHumo(simulacro);
        CilindroGas cilindro = CrearGas(simulacro, propagacion, puertaLab, out ValvulaGas valvula);

        // 3. Gestores, misiones, luces de emergencia e interfaz.
        GestorEmergencia gestor = CrearGestores(simulacro, sol, puertaLab, jugador, propagacion, valvula, cilindro, out GestorSimulacro gestorSimulacro);
        CrearInterfaz(jugador, propagacion, gestorSimulacro);
        CrearVolumenGlobal(jugador);

        AssetDatabase.SaveAssets();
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
        // Los materiales con textura usan color casi blanco: el color ya viene en la textura.
        matPared = Mat("Pared", new Color(1f, 0.99f, 0.97f), 0.1f, null, "Yeso", 2f);
        matPared.SetFloat("_BumpScale", 0.35f);
        EditorUtility.SetDirty(matPared);
        matFachada = Mat("Fachada", Color.white, 0.12f, null, "Ladrillo", 1f);
        matPiso = Mat("PisoAula", Color.white, 0.45f, null, "Baldosa", 1.2f);
        matPasillo = Mat("PisoPasillo", Color.white, 0.55f, null, "Terrazo", 1f);
        matLosa = Mat("Losa", new Color(0.95f, 0.95f, 0.95f), 0.1f, null, "Concreto", 2f);
        matEscalera = Mat("Escalera", new Color(0.95f, 0.95f, 0.97f), 0.25f, null, "Concreto", 1.5f);
        matPupitre = Mat("Pupitre", Color.white, 0.35f, null, "Madera", 1f);
        matPizarra = Mat("Pizarra", new Color(0.08f, 0.25f, 0.15f), 0.3f);
        matPatio = Mat("Patio", Color.white, 0.15f, null, "Adoquin", 1f);
        matPasto = Mat("Pasto", Color.white, 0.05f, null, "Pasto", 2f);
        matEncuentro = Mat("PuntoEncuentro", new Color(0.2f, 0.55f, 0.28f), 0f, new Color(0.01f, 0.07f, 0.02f));
        matLamparaOn = Mat("LamparaEncendida", Color.white, 0f, new Color(2.5f, 2.5f, 2.3f));
        matLamparaOff = Mat("LamparaApagada", new Color(0.3f, 0.3f, 0.3f));
        matMarco = Mat("MarcoPuerta", new Color(0.2f, 0.45f, 0.3f));
        matEscombros = Mat("Escombros", new Color(0.8f, 0.76f, 0.7f), 0.1f, null, "Concreto", 1f);
        matExtintor = Mat("Extintor", new Color(0.8f, 0.05f, 0.05f), 0.6f);
        matNegro = Mat("Negro", new Color(0.05f, 0.05f, 0.05f), 0.5f);
        matPulsador = Mat("Pulsador", new Color(0.85f, 0.08f, 0.08f), 0.4f, new Color(0.3f, 0f, 0f));
        matPuerta = Mat("Puerta", new Color(0.85f, 0.7f, 0.55f), 0.35f, null, "Madera", 1.2f);
        matTronco = Mat("Tronco", new Color(0.35f, 0.24f, 0.14f));
        matCopa = Mat("Copa", new Color(0.2f, 0.42f, 0.16f));
        matPC = Mat("Computadora", new Color(0.12f, 0.12f, 0.14f), 0.5f, new Color(0.05f, 0.15f, 0.3f));
        matPeligro = Mat("Peligro", new Color(0.95f, 0.75f, 0.05f));
        matHumo = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/Mat_Humo.mat");
        matVidrio = MatTransparente("Vidrio", new Color(0.55f, 0.72f, 0.82f, 0.22f));
        matPiel = Mat("Piel", new Color(0.82f, 0.62f, 0.48f), 0.3f);
        matPantalon = Mat("Pantalon", new Color(0.13f, 0.16f, 0.26f), 0.2f);
        matCarton = Mat("Carton", new Color(0.62f, 0.47f, 0.3f), 0.1f);
        matBasurero = Mat("Basurero", new Color(0.12f, 0.36f, 0.62f), 0.5f);
        matQuemado = Mat("Quemado", new Color(0.09f, 0.08f, 0.07f), 0.05f, null, "Concreto", 1f);
        matCilindroGas = Mat("CilindroGas", new Color(0.1f, 0.42f, 0.2f), 0.6f);
        // Oficina del decano y ropa según el cargo.
        matParquet = Mat("Parquet", new Color(1f, 0.93f, 0.84f), 0.45f, null, "Madera", 1.2f);
        matAlfombra = Mat("Alfombra", new Color(0.45f, 0.08f, 0.1f), 0.02f);
        matTraje = Mat("Traje", new Color(0.12f, 0.14f, 0.22f), 0.25f);
        matCorbata = Mat("Corbata", new Color(0.7f, 0.08f, 0.1f), 0.4f);
        matBata = Mat("Bata", new Color(0.95f, 0.96f, 0.97f), 0.2f);
        matSofa = Mat("Sofa", new Color(0.2f, 0.12f, 0.08f), 0.35f);
        matPlanta = Mat("Planta", new Color(0.18f, 0.5f, 0.2f), 0.1f);

        // Partículas: copias de los materiales de la clase con colores HDR (brillan con el bloom).
        Material fuego = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materiales/Mat_Fuego.mat");
        matChispa = CopiaParticula(fuego, "Chispa", new Color(4f, 1.7f, 0.45f, 1f));
        matBolaFuego = CopiaParticula(fuego, "BolaFuego", new Color(3f, 1.3f, 0.35f, 1f));
        matVapor = CopiaParticula(matHumo, "Vapor", new Color(1f, 1f, 1f, 0.5f));
        matHumoNegro = CopiaParticula(matHumo, "HumoNegro", new Color(0.07f, 0.07f, 0.07f, 0.85f));
        sonidoGolpe = GeneradorAudio.Cargar("Golpe");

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

    static Material Mat(string nombre, Color color, float brillo = 0.15f, Color? emision = null, string textura = null, float metros = 1f)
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
        if (textura != null)
        {
            // Textura + mapa de normales; "metros" es cuánto mide una repetición de la textura.
            m.SetTexture("_BaseMap", GeneradorTexturas.Cargar(textura));
            m.SetTexture("_BumpMap", GeneradorTexturas.CargarNormal(textura));
            m.SetFloat("_BumpScale", 1f);
            m.EnableKeyword("_NORMALMAP");
            m.SetTextureScale("_BaseMap", Vector2.one / metros);
        }
        return GuardarMaterial(m, nombre);
    }

    static Material MatTransparente(string nombre, Color color)
    {
        Material m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", 0.95f);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        return GuardarMaterial(m, nombre);
    }

    static Material CopiaParticula(Material original, string nombre, Color color)
    {
        Material m = new Material(original);
        m.SetColor("_BaseColor", color);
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

        // Muro norte (con una ventana por aula), muros de los extremos y fachada sur.
        ParedX("MuroNorte", raiz, FondoAulas, XOeste, 0f, y, AltoPiso, matFachada);
        ParedX("MuroNorte", raiz, FondoAulas, 36f, XEste, y, AltoPiso, matFachada);
        for (int aula = 0; aula < AulasPorPiso; aula++)
        {
            MuroConVentana(raiz, aula * Modulo, y);
        }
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
            if ((piso == PisoLaboratorio && aula == AulaLaboratorio) || (piso == PisoDecanato && aula == AulaDecanato))
            {
                continue;
            }
            lista.Add(Punto($"Aula{aula}a", puntos, new Vector3(aula * Modulo + 1.1f, y, 7.5f)));
            lista.Add(Punto($"Aula{aula}b", puntos, new Vector3(aula * Modulo + 3.0f, y, 4.7f)));
        }
        puntosRutina[piso] = lista;
    }

    // Tramo del muro norte de un aula: antepecho, dintel, pilares y una ventana de vidrio.
    static void MuroConVentana(Transform padre, float x, float y)
    {
        const float alfeizar = 1.0f, tope = 2.6f, margen = 0.7f;
        float z0 = FondoAulas - Grosor / 2f, z1 = FondoAulas + Grosor / 2f;
        CajaMinMax("MuroNorte_Antepecho", padre, new Vector3(x, y, z0), new Vector3(x + Modulo, y + alfeizar, z1), matFachada);
        CajaMinMax("MuroNorte_Dintel", padre, new Vector3(x, y + tope, z0), new Vector3(x + Modulo, y + AltoPiso, z1), matFachada);
        CajaMinMax("MuroNorte_Pilar", padre, new Vector3(x, y + alfeizar, z0), new Vector3(x + margen, y + tope, z1), matFachada);
        CajaMinMax("MuroNorte_Pilar", padre, new Vector3(x + Modulo - margen, y + alfeizar, z0), new Vector3(x + Modulo, y + tope, z1), matFachada);
        GameObject vidrio = CajaMinMax("Vidrio", padre, new Vector3(x + margen, y + alfeizar, FondoAulas - 0.02f),
            new Vector3(x + Modulo - margen, y + tope, FondoAulas + 0.02f), matVidrio);
        vidrio.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        // Marco de aluminio: alféizar, parteluz central y travesaño.
        CajaMinMax("MarcoVentana", padre, new Vector3(x + margen, y + alfeizar - 0.03f, FondoAulas - 0.12f),
            new Vector3(x + Modulo - margen, y + alfeizar + 0.03f, FondoAulas + 0.12f), matNegro, false);
        CajaMinMax("MarcoVentana", padre, new Vector3(x + Modulo / 2f - 0.03f, y + alfeizar, FondoAulas - 0.05f),
            new Vector3(x + Modulo / 2f + 0.03f, y + tope, FondoAulas + 0.05f), matNegro, false);
        CajaMinMax("MarcoVentana", padre, new Vector3(x + margen, y + 2.05f, FondoAulas - 0.05f),
            new Vector3(x + Modulo - margen, y + 2.1f, FondoAulas + 0.05f), matNegro, false);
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
                if (piso == PisoDecanato && aula == AulaDecanato)
                {
                    ConstruirDecanato(sala, x, y);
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

    // Oficina del decano: una secretaría junto al pasillo y, detrás de una pared con puerta,
    // el despacho del Ing. Peinado (escritorio, sillón, biblioteca, bandera y alfombra).
    static void ConstruirDecanato(Transform sala, float x, float y)
    {
        // Piso de parquet sobre la losa (solo se ve: la losa ya tiene colisión).
        CajaMinMax("Parquet", sala, new Vector3(x + 0.1f, y, FinPasillo + 0.1f), new Vector3(x + Modulo - 0.1f, y + 0.012f, FondoAulas - 0.1f), matParquet, false);

        // Pared de la secretaría al despacho, con una puerta del lado este.
        ParedX("ParedDespacho", sala, ZDespacho, x, x + Modulo, y, AltoPiso, matPared, (x + 4.4f, x + 5.6f, 2.3f));
        MarcoPuerta(sala, new Vector3(x + 5f, y, ZDespacho), 1.2f, 2.3f, false);
        Texto(sala, "DESPACHO DEL DECANO", new Vector3(x + 5f, y + 2.55f, ZDespacho - 0.12f), Quaternion.identity, 1.1f, Color.black, 2.4f);

        // Secretaría: escritorio con computadora, sofá de espera y una planta.
        CajaMinMax("EscritorioSecretaria", sala, new Vector3(x + 1.4f, y, 5.35f), new Vector3(x + 3.0f, y + 0.78f, 6.05f), matPuerta);
        Caja("PC", sala, new Vector3(x + 2.2f, y + 1.03f, 5.85f), new Vector3(0.5f, 0.45f, 0.06f), matPC, false);
        CajaMinMax("SofaAsiento", sala, new Vector3(x + 5.25f, y, 3.4f), new Vector3(x + 5.85f, y + 0.45f, 5.3f), matSofa);
        CajaMinMax("SofaRespaldo", sala, new Vector3(x + 5.7f, y + 0.45f, 3.4f), new Vector3(x + 5.88f, y + 0.95f, 5.3f), matSofa, false);
        Primitivo(PrimitiveType.Cylinder, "Maceta", sala, new Vector3(x + 0.45f, y + 0.25f, 4.3f), new Vector3(0.4f, 0.25f, 0.4f), matCarton, true);
        Primitivo(PrimitiveType.Sphere, "Planta", sala, new Vector3(x + 0.45f, y + 0.9f, 4.3f), new Vector3(0.7f, 0.9f, 0.7f), matPlanta, false);

        // Despacho: alfombra, escritorio grande, sillón, biblioteca, cuadro y bandera.
        CajaMinMax("Alfombra", sala, new Vector3(x + 1.0f, y + 0.012f, 7.3f), new Vector3(x + 5.0f, y + 0.025f, 10.4f), matAlfombra, false);
        CajaMinMax("EscritorioDecano", sala, new Vector3(x + 1.9f, y, 8.8f), new Vector3(x + 4.1f, y + 0.8f, 9.8f), matPuerta);
        Caja("Monitor", sala, new Vector3(x + 3.3f, y + 1.06f, 9.55f), new Vector3(0.6f, 0.45f, 0.05f), matPC, false);
        Caja("Carpetas", sala, new Vector3(x + 2.3f, y + 0.86f, 9.2f), new Vector3(0.35f, 0.12f, 0.45f), matPeligro, false);
        Caja("PlacaNombre", sala, new Vector3(x + 3f, y + 0.6f, 8.78f), new Vector3(1.3f, 0.22f, 0.02f), matNegro, false);
        Texto(sala, "Ing. Peinado · DECANO", new Vector3(x + 3f, y + 0.6f, 8.765f), Quaternion.identity, 0.9f, new Color(1f, 0.85f, 0.4f), 1.25f);
        CajaMinMax("SillonAsiento", sala, new Vector3(x + 2.65f, y, 10.05f), new Vector3(x + 3.35f, y + 0.5f, 10.65f), matSofa);
        CajaMinMax("SillonRespaldo", sala, new Vector3(x + 2.65f, y + 0.5f, 10.55f), new Vector3(x + 3.35f, y + 1.3f, 10.7f), matSofa, false);

        CajaMinMax("Biblioteca", sala, new Vector3(x + 5.45f, y, 7.0f), new Vector3(x + 5.9f, y + 2.2f, 10.6f), matPuerta);
        var azar = new System.Random(7);
        for (int estante = 0; estante < 4; estante++)
        {
            for (float z = 7.15f; z < 10.4f; z += 0.32f)
            {
                float alto = 0.28f + (float)azar.NextDouble() * 0.12f;
                Material color = matPersonas[azar.Next(matPersonas.Length)];
                CajaMinMax("Libros", sala, new Vector3(x + 5.38f, y + 0.12f + estante * 0.52f, z),
                    new Vector3(x + 5.46f, y + 0.12f + estante * 0.52f + alto, z + 0.26f), color, false);
            }
        }

        Caja("Cuadro", sala, new Vector3(x + 0.12f, y + 1.7f, 8.6f), new Vector3(0.04f, 0.8f, 1.2f), matMarco, false);
        Caja("Lienzo", sala, new Vector3(x + 0.15f, y + 1.7f, 8.6f), new Vector3(0.02f, 0.65f, 1.05f), matCopa, false);

        // Bandera de Bolivia en un mástil, en la esquina.
        Primitivo(PrimitiveType.Cylinder, "Mastil", sala, new Vector3(x + 0.6f, y + 1.1f, 10.4f), new Vector3(0.05f, 1.1f, 0.05f), matNegro, true);
        Material[] franjas = { Mat("BanderaRojo", new Color(0.85f, 0.1f, 0.1f)), Mat("BanderaAmarillo", new Color(0.98f, 0.82f, 0.1f)), Mat("BanderaVerde", new Color(0.05f, 0.55f, 0.2f)) };
        for (int i = 0; i < 3; i++)
        {
            Caja("Bandera", sala, new Vector3(x + 1.0f, y + 2.0f - i * 0.17f, 10.4f), new Vector3(0.75f, 0.17f, 0.02f), franjas[i], false);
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
                if (piso == PisoDecanato && aula == AulaDecanato)
                {
                    // Decanato: una luz en la secretaría y otra en el despacho.
                    LuzNormal(raiz, new Vector3(aula * Modulo + 3f, y, 4.8f), 5.5f, 1.4f);
                    LuzNormal(raiz, new Vector3(aula * Modulo + 3f, y, 8.8f), 6.5f, 2f);
                    LuzNormal(raiz, new Vector3(aula * Modulo + 3f, y, 1.5f), 6f, 1.3f);
                    continue;
                }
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
                GameObject baliza = Caja("Baliza", go.transform, Vector3.zero, new Vector3(0.25f, 0.12f, 0.25f), matPulsador, false);
                balizas.Add(baliza.GetComponent<Renderer>());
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
                string nombre = piso == PisoLaboratorio && aula == AulaLaboratorio ? "LABORATORIO"
                    : piso == PisoDecanato && aula == AulaDecanato ? "DECANATO"
                    : $"Aula {piso + 1}-{aula + 1}";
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

        // La cabeza es el pivote que mueve el controlador (mirar arriba/abajo, agacharse);
        // la cámara cuelga de ella y le suma el balanceo y las sacudidas (EfectosCamara).
        GameObject cabeza = new GameObject("Cabeza");
        cabeza.transform.SetParent(jugador.transform, false);
        cabeza.transform.localPosition = new Vector3(0, 1.6f, 0);
        GameObject goCamara = new GameObject("Camara");
        goCamara.tag = "MainCamera";
        goCamara.transform.SetParent(cabeza.transform, false);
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
        Set(controlador, "camara", cabeza.transform);
        Set(controlador, "accionMover", Accion("Move"));
        Set(controlador, "accionMirar", Accion("Look"));
        Set(controlador, "accionCorrer", Accion("Sprint"));

        SaludJugador salud = jugador.AddComponent<SaludJugador>();
        Set(salud, "controlador", controlador);

        // Pasos, balanceo de cámara y campo de visión al correr.
        EfectosCamara efectos = goCamara.AddComponent<EfectosCamara>();
        AudioSource pasos = goCamara.AddComponent<AudioSource>();
        pasos.playOnAwake = false;
        pasos.volume = 0.35f;
        Set(efectos, "controlador", controlador);
        Set(efectos, "fuentePasos", pasos);
        Set(efectos, "sonidosPasos", new[] { GeneradorAudio.Cargar("Paso1"), GeneradorAudio.Cargar("Paso2"), GeneradorAudio.Cargar("Paso3") });

        // Tos en el humo, latido con poca vida y jadeo sin aliento.
        AudioSource voz = jugador.AddComponent<AudioSource>();
        voz.playOnAwake = false;
        voz.volume = 0.7f;
        Set(salud, "fuenteVoz", voz);
        Set(salud, "sonidoTos", GeneradorAudio.Cargar("Tos"));
        Set(salud, "latido", BucleSilencioso(jugador, GeneradorAudio.Cargar("Latido")));
        Set(salud, "respiracion", BucleSilencioso(jugador, GeneradorAudio.Cargar("Respiracion")));

        // Levantar y lanzar objetos con física.
        AgarrarObjetos manos = jugador.AddComponent<AgarrarObjetos>();
        Set(manos, "camara", goCamara.transform);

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
        sonidoChorro.volume = 0.4f;
        sonidoChorro.clip = GeneradorAudio.Cargar("Chorro");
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

    static AudioSource BucleSilencioso(GameObject dueno, AudioClip clip)
    {
        AudioSource fuente = dueno.AddComponent<AudioSource>();
        fuente.clip = clip;
        fuente.loop = true;
        fuente.playOnAwake = false;
        fuente.volume = 0f;
        return fuente;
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
        Anclar(fondoArriba.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -10), new Vector2(760, 190));
        Image fondoMisiones = Panel("FondoMisiones", hud.transform, new Color(0, 0, 0, 0.45f));
        Anclar(fondoMisiones.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -10), new Vector2(560, 285));
        Image fondoVida = Panel("FondoVida", hud.transform, new Color(0, 0, 0, 0.45f));
        Anclar(fondoVida.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -15), new Vector2(420, 150));
        fondoArriba.raycastTarget = fondoMisiones.raycastTarget = fondoVida.raycastTarget = false;
        fondoVida.transform.SetAsFirstSibling();

        TMP_Text tiempo = TextoUI("Tiempo", hud.transform, "", 38, TextAlignmentOptions.Top);
        Anclar(tiempo.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(720, 100));
        TMP_Text objetivo = TextoUI("Objetivo", hud.transform, "", 28, TextAlignmentOptions.Top);
        Anclar(objetivo.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -115), new Vector2(720, 80));
        TMP_Text misiones = TextoUI("Misiones", hud.transform, "", 21, TextAlignmentOptions.TopLeft);
        Anclar(misiones.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -20), new Vector2(530, 270));

        // Aliento (para correr) debajo de la vida, y la carga del extintor abajo a la derecha.
        TMP_Text etiquetaAliento = TextoUI("EtiquetaAliento", hud.transform, "ALIENTO", 20, TextAlignmentOptions.Left);
        Anclar(etiquetaAliento.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -102), new Vector2(300, 30));
        Slider barraAliento = Barra("BarraAliento", hud.transform, new Vector2(0, 1), new Vector2(40, -134), new Vector2(380, 16), new Color(0.35f, 0.75f, 1f));
        Slider barraExtintor = Barra("BarraExtintor", hud.transform, new Vector2(1, 0), new Vector2(-40, 112), new Vector2(380, 18), new Color(0.95f, 0.3f, 0.25f));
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
            "WASD mover · Shift correr · C agacharse · E interactuar/levantar · Clic izq. extintor · Clic der. lanzar · Esc pausa", 20, TextAlignmentOptions.Left);
        controles.color = new Color(1, 1, 1, 0.7f);
        Anclar(controles.rectTransform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(30, 30), new Vector2(1300, 40));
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
        Set(hudSimulacro, "manos", jugador.GetComponent<AgarrarObjetos>());
        Set(hudSimulacro, "barraAliento", barraAliento);
        Set(hudSimulacro, "barraExtintor", barraExtintor);
        Set(hudSimulacro, "mira", mira);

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
        Anclar(boton.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-230, 110), new Vector2(420, 80));
        Button botonSalirResultados = Boton("Salir", fondo.transform, "Salir");
        Anclar(botonSalirResultados.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(230, 110), new Vector2(420, 80));

        PantallaResultados resultados = goCanvas.AddComponent<PantallaResultados>();
        Set(resultados, "panel", fondo.gameObject);
        Set(resultados, "fondo", fondo);
        Set(resultados, "titulo", titulo);
        Set(resultados, "detalle", detalle);
        Set(resultados, "botonReiniciar", boton);
        Set(resultados, "botonSalir", botonSalirResultados);
        Set(resultados, "hud", hud);
        Set(gestorSimulacro, "resultados", resultados);

        // Menú de pausa (Esc).
        Image pausa = Panel("Pausa", goCanvas.transform, new Color(0, 0, 0, 0.75f));
        TMP_Text tituloPausa = TextoUI("Titulo", pausa.transform, "PAUSA", 80, TextAlignmentOptions.Center);
        tituloPausa.fontStyle = FontStyles.Bold;
        Anclar(tituloPausa.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 220), new Vector2(800, 120));
        Button continuar = Boton("Continuar", pausa.transform, "Continuar");
        Anclar(continuar.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(420, 80));
        Button reiniciarPausa = Boton("Reiniciar", pausa.transform, "Reiniciar simulacro");
        Anclar(reiniciarPausa.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -40), new Vector2(420, 80));
        Button salirPausa = Boton("Salir", pausa.transform, "Salir");
        Anclar(salirPausa.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -140), new Vector2(420, 80));
        MenuPausa menuPausa = goCanvas.AddComponent<MenuPausa>();
        Set(menuPausa, "panel", pausa.gameObject);
        Set(menuPausa, "botonContinuar", continuar);
        Set(menuPausa, "botonReiniciar", reiniciarPausa);
        Set(menuPausa, "botonSalir", salirPausa);

        // Portada: título, situación, objetivos y controles. El juego espera en pausa.
        Image portada = Panel("Portada", goCanvas.transform, new Color(0.02f, 0.025f, 0.04f, 0.94f));
        TMP_Text tituloPortada = TextoUI("Titulo", portada.transform, "SIMULACRO DE INCENDIO", 92, TextAlignmentOptions.Center);
        tituloPortada.fontStyle = FontStyles.Bold;
        tituloPortada.color = new Color(1f, 0.55f, 0.2f);
        Anclar(tituloPortada.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(1700, 120));
        TMP_Text subtitulo = TextoUI("Subtitulo", portada.transform,
            "FICCT · Facultad de Ingeniería en Ciencias de la Computación y Telecomunicaciones", 30, TextAlignmentOptions.Center);
        subtitulo.color = new Color(0.85f, 0.85f, 0.85f);
        Anclar(subtitulo.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -205), new Vector2(1700, 50));
        TMP_Text cuerpo = TextoUI("Cuerpo", portada.transform,
            "<b><color=#fc6>La situación</color></b>\n" +
            "Es un día normal de clases. En unos segundos empezará un incendio en el laboratorio del piso 2 " +
            "y se propagará por el edificio: humo, fuego, un derrumbe y un cilindro de gas.\n\n" +
            "<b><color=#fc6>Tus misiones</color></b>\n" +
            "•  Da la alarma con un pulsador antes de que salte la automática.\n" +
            "•  Rescata a las personas heridas <color=#f55>(!)</color> y guía a la desorientada <color=#fd3>(?)</color>: al menos 3.\n" +
            "    Cada rescate suma puntos según el cargo: <color=#fc6>Decano 100</color> (Ing. Peinado, en el Decanato del piso 4), " +
            "Docente 50, Aux. de laboratorio 30, Administrativo 20, Alumno 10.\n" +
            "•  Cierra la puerta cortafuego y la llave de gas del laboratorio.\n" +
            "•  Revisa que el Aula 4-3 quede vacía y llega vivo al punto de encuentro del patio.\n\n" +
            "<b><color=#fc6>Controles</color></b>\n" +
            "WASD mover  ·  Shift correr  ·  C agacharse (en el humo)  ·  E interactuar / levantar objetos\n" +
            "Clic izquierdo: extintor  ·  Clic derecho: lanzar  ·  Esc: pausa",
            28, TextAlignmentOptions.TopLeft);
        Anclar(cuerpo.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20), new Vector2(1400, 560));
        Button comenzar = Boton("Comenzar", portada.transform, "Comenzar simulacro");
        Anclar(comenzar.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 110), new Vector2(480, 84));
        TMP_Text pista = TextoUI("Pista", portada.transform, "o pulsa Enter", 22, TextAlignmentOptions.Center);
        pista.color = new Color(1, 1, 1, 0.6f);
        Anclar(pista.rectTransform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 65), new Vector2(600, 40));
        PantallaInicio inicio = goCanvas.AddComponent<PantallaInicio>();
        Set(inicio, "panel", portada.gameObject);
        Set(inicio, "botonComenzar", comenzar);
        Set(inicio, "hud", hud);
    }

    static Slider Barra(string nombre, Transform padre, Vector2 ancla, Vector2 posicion, Vector2 tamano, Color color)
    {
        GameObject go = DefaultControls.CreateSlider(new DefaultControls.Resources());
        go.name = nombre;
        go.transform.SetParent(padre, false);
        Slider barra = go.GetComponent<Slider>();
        barra.interactable = false;
        barra.transition = Selectable.Transition.None;
        Object.DestroyImmediate(barra.handleRect.parent.gameObject);
        barra.handleRect = null;
        barra.minValue = 0f;
        barra.maxValue = 1f;
        barra.value = 1f;
        Anclar(go.GetComponent<RectTransform>(), ancla, ancla, posicion, tamano);
        go.transform.Find("Background").GetComponent<Image>().color = new Color(0, 0, 0, 0.6f);
        barra.fillRect.GetComponent<Image>().color = color;
        return barra;
    }

    // Dos volúmenes globales de post-procesado:
    // - "Ambiente": el aspecto fijo (tonemapping ACES, bloom para fuego, luces y señales, color);
    // - "Estado": lo que cambia con el jugador (humo, vida, golpes), lo maneja EfectosPantalla.
    static void CrearVolumenGlobal(GameObject jugador)
    {
        VolumeProfile ambiente = NuevoPerfil("Assets/Settings/FICCT_Ambiente.asset");
        Tonemapping tonos = ambiente.Add<Tonemapping>();
        tonos.mode.Override(TonemappingMode.ACES);
        Bloom bloom = ambiente.Add<Bloom>();
        bloom.threshold.Override(1.0f);
        bloom.intensity.Override(0.9f);
        bloom.scatter.Override(0.7f);
        ColorAdjustments ajuste = ambiente.Add<ColorAdjustments>();
        ajuste.postExposure.Override(0.35f);
        ajuste.contrast.Override(12f);
        ajuste.saturation.Override(6f);
        ShadowsMidtonesHighlights tonosMedios = ambiente.Add<ShadowsMidtonesHighlights>();
        tonosMedios.shadows.Override(new Vector4(0.97f, 0.99f, 1.05f, 0f));     // sombras un poco frías
        tonosMedios.highlights.Override(new Vector4(1.04f, 1.01f, 0.96f, 0f));  // luces un poco cálidas
        GuardarPerfil(ambiente);

        VolumeProfile estado = NuevoPerfil("Assets/Settings/FICCT_Estado.asset");
        Vignette vineta = estado.Add<Vignette>();
        vineta.intensity.Override(0.2f);
        vineta.smoothness.Override(0.45f);
        vineta.color.Override(Color.black);
        ColorAdjustments color = estado.Add<ColorAdjustments>();
        color.saturation.Override(0f);
        color.colorFilter.Override(Color.white);
        color.postExposure.Override(0f);
        estado.Add<ChromaticAberration>().intensity.Override(0f);
        estado.Add<LensDistortion>().intensity.Override(0f);
        FilmGrain grano = estado.Add<FilmGrain>();
        grano.type.Override(FilmGrainLookup.Thin2);
        grano.intensity.Override(0.12f);
        DepthOfField desenfoque = estado.Add<DepthOfField>();
        desenfoque.mode.Override(DepthOfFieldMode.Off);
        desenfoque.gaussianStart.Override(25f);
        desenfoque.gaussianEnd.Override(50f);
        desenfoque.gaussianMaxRadius.Override(1.2f);
        GuardarPerfil(estado);

        GameObject goAmbiente = new GameObject("Volumen_Ambiente");
        Volume volumenAmbiente = goAmbiente.AddComponent<Volume>();
        volumenAmbiente.isGlobal = true;
        volumenAmbiente.sharedProfile = ambiente;

        GameObject goEstado = new GameObject("Volumen_Estado");
        Volume volumenEstado = goEstado.AddComponent<Volume>();
        volumenEstado.isGlobal = true;
        volumenEstado.priority = 1f;
        volumenEstado.sharedProfile = estado;
        EfectosPantalla efectos = goEstado.AddComponent<EfectosPantalla>();
        Set(efectos, "volumen", volumenEstado);
        Set(efectos, "salud", jugador.GetComponent<SaludJugador>());
    }

    static VolumeProfile NuevoPerfil(string ruta)
    {
        AssetDatabase.DeleteAsset(ruta);
        VolumeProfile perfil = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(perfil, ruta);
        return perfil;
    }

    // Los efectos de un perfil se guardan como sub-assets dentro del mismo archivo.
    static void GuardarPerfil(VolumeProfile perfil)
    {
        foreach (VolumeComponent componente in perfil.components)
        {
            componente.name = componente.GetType().Name;
            AssetDatabase.AddObjectToAsset(componente, perfil);
        }
        EditorUtility.SetDirty(perfil);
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

        // La luz del fuego proyecta sombras que titilan con la llama.
        Light luz = go.GetComponentInChildren<Light>(true);
        if (luz != null)
        {
            luz.shadows = LightShadows.Soft;
            luz.shadowStrength = 0.85f;
            luz.color = new Color(1f, 0.55f, 0.22f);
            // Resolución baja: son varias luces puntuales con sombra a la vez.
            var datosLuz = new SerializedObject(luz.GetUniversalAdditionalLightData());
            SerializedProperty nivel = datosLuz.FindProperty("m_AdditionalLightsShadowResolutionTier");
            if (nivel != null)
            {
                nivel.intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow;
                datosLuz.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        Set(fuego, "chispas", CrearChispas(go.transform));
        Set(fuego, "vapor", CrearVapor(go.transform));

        // Mancha de quemado en el suelo (aparece al encenderse y queda aunque lo apaguen).
        GameObject marca = Primitivo(PrimitiveType.Cylinder, "MarcaQuemadura", go.transform, new Vector3(0, 0.012f, 0),
            new Vector3(0.9f, 0.004f, 0.9f), matQuemado, false);
        marca.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
        Set(fuego, "marcaQuemadura", marca);
        return fuego;
    }

    // Brasas que suben del fuego, brillantes (HDR + bloom) y con turbulencia.
    static ParticleSystem CrearChispas(Transform padre)
    {
        GameObject go = new GameObject("Chispas");
        go.transform.SetParent(padre, false);
        go.transform.localPosition = new Vector3(0, 0.3f, 0);
        go.transform.localRotation = Quaternion.Euler(-90f, 0, 0);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.85f, 0.4f), new Color(1f, 0.45f, 0.1f));
        main.gravityModifier = -0.15f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 120;
        ParticleSystem.EmissionModule emision = ps.emission;
        emision.rateOverTime = 22f;
        ParticleSystem.ShapeModule forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Cone;
        forma.angle = 25f;
        forma.radius = 0.5f;
        ParticleSystem.NoiseModule ruido = ps.noise;
        ruido.enabled = true;
        ruido.strength = 1.2f;
        ruido.frequency = 0.8f;
        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient gradiente = new Gradient();
        gradiente.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(1f, 0.3f, 0.1f), 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.6f), new GradientAlphaKey(0, 1) });
        color.color = gradiente;
        ParticleSystemRenderer render = go.GetComponent<ParticleSystemRenderer>();
        render.sharedMaterial = matChispa;
        render.renderMode = ParticleSystemRenderMode.Stretch;
        render.velocityScale = 0.06f;
        render.lengthScale = 1.5f;
        return ps;
    }

    // Nube de vapor blanco que sale cuando el extintor golpea el fuego (se emite por código).
    static ParticleSystem CrearVapor(Transform padre)
    {
        GameObject go = new GameObject("Vapor");
        go.transform.SetParent(padre, false);
        go.transform.localPosition = new Vector3(0, 0.4f, 0);
        go.transform.localRotation = Quaternion.Euler(-90f, 0, 0);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.5f, 1.2f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 150;
        ParticleSystem.EmissionModule emision = ps.emission;
        emision.rateOverTime = 0f;
        ParticleSystem.ShapeModule forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Cone;
        forma.angle = 35f;
        forma.radius = 0.4f;
        ParticleSystem.SizeOverLifetimeModule tamano = ps.sizeOverLifetime;
        tamano.enabled = true;
        tamano.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2f));
        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient gradiente = new Gradient();
        gradiente.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(0.8f, 0.15f), new GradientAlphaKey(0, 1) });
        color.color = gradiente;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = matVapor;
        return ps;
    }

    static void CrearDerrumbe(Transform padre)
    {
        GameObject go = new GameObject("Derrumbe_SalidaPrincipal");
        go.transform.SetParent(padre, false);
        go.transform.position = new Vector3(18f, 0, 0);

        // Escombros que tapan la puerta principal (sin cortar el pasillo).
        var escombros = new List<Transform>();
        var azar = new System.Random(7);
        // Tres filas que no se tocan entre sí ni con la pared (si al aparecer se superponen,
        // la física las separa de golpe): afuera, dentro del vano de la puerta y en el pasillo.
        foreach ((float z, float fondo) in new[] { (-0.62f, 0.7f), (0f, 0.17f), (0.62f, 0.7f) })
        {
            for (int i = 0; i < 3; i++)
            {
                float x = -0.75f + i * 0.75f;
                float alto = 0.7f + (float)azar.NextDouble() * (fondo < 0.5f ? 1.3f : 0.8f);
                GameObject pieza = Caja("Escombro", go.transform, new Vector3(x, alto / 2f, z), new Vector3(0.68f, alto, fondo), matEscombros);
                pieza.transform.rotation = Quaternion.Euler(0, (float)azar.NextDouble() * 10f - 5f, 0);
                CuerpoFisico(pieza, 120f + alto * 80f);
                escombros.Add(pieza.transform);
            }
        }
        // La viga cae al final, encima de la fila de afuera.
        GameObject viga = Caja("Viga", go.transform, new Vector3(0, 1.75f, -0.62f), new Vector3(2.2f, 0.3f, 0.3f), matPeligro);
        viga.transform.rotation = Quaternion.Euler(0, 0, 12f);
        CuerpoFisico(viga, 250f);
        escombros.Add(viga.transform);

        // Cascotes chicos: ruedan por el suelo y se pueden patear.
        for (int i = 0; i < 14; i++)
        {
            float lado = 0.15f + (float)azar.NextDouble() * 0.25f;
            float z = i % 2 == 0 ? -1.2f - (float)azar.NextDouble() * 0.8f : 1.1f + (float)azar.NextDouble() * 0.6f;
            Vector3 posicion = new Vector3((float)azar.NextDouble() * 2.2f - 1.1f, 0.4f + (float)azar.NextDouble() * 0.8f, z);
            GameObject cascote = Caja("Cascote", go.transform, posicion, new Vector3(lado, lado * 0.7f, lado * 1.2f), matEscombros);
            cascote.transform.rotation = Random.rotation;
            CuerpoFisico(cascote, 8f + lado * 30f);
            escombros.Add(cascote.transform);
        }

        AudioSource sonido = go.AddComponent<AudioSource>();
        sonido.clip = GeneradorAudio.Cargar("Derrumbe");
        sonido.playOnAwake = false;
        sonido.spatialBlend = 0.7f;
        sonido.minDistance = 6f;
        sonido.maxDistance = 90f;

        NavMeshObstacle obstaculo = go.AddComponent<NavMeshObstacle>();
        obstaculo.shape = NavMeshObstacleShape.Box;
        obstaculo.center = new Vector3(0, 1f, 0f);
        obstaculo.size = new Vector3(3f, 2f, 2.2f);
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
        Set(ruta, "sonido", sonido);
        Set(ruta, "segundosTrasLaAlarma", 50f);
        Set(ruta, "alturaCaida", 1.1f);
    }

    // Agrega un Rigidbody (interpolado, con detección continua para que no atraviese el suelo).
    static Rigidbody CuerpoFisico(GameObject go, float masa)
    {
        Rigidbody rb = go.AddComponent<Rigidbody>();
        rb.mass = masa;
        rb.linearDamping = 0.05f;
        rb.angularDamping = 0.3f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.maxDepenetrationVelocity = 1.5f;   // si algo aparece encimado, se separa despacio
        return rb;
    }

    // Objetos sueltos con física: sillas en las aulas, basureros en los pasillos y cajas.
    // Se crean después de hornear el NavMesh: las personas no los esquivan, los empujan.
    static void CrearObjetosFisicos(Transform padre)
    {
        Transform raiz = Grupo("ObjetosFisicos", padre);
        var azar = new System.Random(99);
        float A() => (float)azar.NextDouble();

        for (int piso = 0; piso < Pisos; piso++)
        {
            float y = piso * AltoPiso;
            for (int aula = 0; aula < AulasPorPiso; aula++)
            {
                if ((piso == PisoLaboratorio && aula == AulaLaboratorio) || (piso == PisoDecanato && aula == AulaDecanato))
                {
                    continue;
                }
                float x = aula * Modulo;
                // Dos sillas detrás de la primera fila de pupitres, un poco desordenadas.
                foreach (float columna in new[] { 2.6f, 4.4f })
                {
                    Silla(raiz, new Vector3(x + columna + A() * 0.3f - 0.15f, y, 6.1f + 0.62f + A() * 0.15f), 180f + A() * 30f - 15f);
                }
            }
            // Basureros en el pasillo, pegados a la pared.
            foreach (float x in new[] { 2.4f, 22.6f, 32.6f })
            {
                Basurero(raiz, new Vector3(x + A() * 0.5f, y, FinPasillo - 0.45f));
            }
        }

        // Sillas de visita frente al escritorio del decano.
        float xDec = AulaDecanato * Modulo, yDec = PisoDecanato * AltoPiso;
        Silla(raiz, new Vector3(xDec + 2.4f, yDec, 8.25f), 8f);
        Silla(raiz, new Vector3(xDec + 3.6f, yDec, 8.25f), -6f);

        // Cajas apiladas en el pasillo del piso 2, cerca del laboratorio (la explosión las lanza).
        float p2 = 1 * AltoPiso;
        Caja3D(raiz, new Vector3(28.3f, p2 + 0.25f, 2.5f), new Vector3(0.6f, 0.5f, 0.5f), 0f);
        Caja3D(raiz, new Vector3(29.0f, p2 + 0.25f, 2.55f), new Vector3(0.6f, 0.5f, 0.45f), 10f);
        Caja3D(raiz, new Vector3(28.6f, p2 + 0.7f, 2.5f), new Vector3(0.5f, 0.4f, 0.4f), -8f);
        Caja3D(raiz, new Vector3(16.8f, p2 + 0.2f, 2.55f), new Vector3(0.5f, 0.4f, 0.4f), 5f);
        Silla(raiz, new Vector3(17.6f, p2, 2.2f), 70f);
        // Sillas del laboratorio (salen volando si explota el cilindro de gas).
        float xLab = AulaLaboratorio * Modulo;
        Silla(raiz, new Vector3(xLab + 1.6f, p2, 6.6f), 100f);
        Silla(raiz, new Vector3(xLab + 1.7f, p2, 7.8f), 75f);
        Silla(raiz, new Vector3(xLab + 3.4f, p2, 9.3f), 170f);
        Caja3D(raiz, new Vector3(xLab + 5.2f, p2 + 0.25f, 4.2f), new Vector3(0.6f, 0.5f, 0.5f), 20f);
        // Y en la planta baja, junto a la salida principal (el derrumbe las alcanza).
        Caja3D(raiz, new Vector3(15.2f, 0.25f, 2.55f), new Vector3(0.6f, 0.5f, 0.5f), 12f);
        Caja3D(raiz, new Vector3(20.9f, 0.2f, 2.6f), new Vector3(0.5f, 0.4f, 0.4f), -5f);
    }

    static ObjetoFisico ObjetoSuelto(GameObject go, string nombre, float masa)
    {
        CuerpoFisico(go, masa).collisionDetectionMode = CollisionDetectionMode.Discrete;
        AudioSource golpe = go.AddComponent<AudioSource>();
        golpe.playOnAwake = false;
        golpe.spatialBlend = 1f;
        golpe.minDistance = 1.5f;
        golpe.maxDistance = 20f;
        golpe.volume = 0.8f;
        ObjetoFisico objeto = go.AddComponent<ObjetoFisico>();
        Set(objeto, "nombreObjeto", nombre);
        Set(objeto, "fuenteGolpe", golpe);
        Set(objeto, "sonidoGolpe", sonidoGolpe);
        return objeto;
    }

    static void Silla(Transform padre, Vector3 posicion, float giro)
    {
        GameObject silla = new GameObject("Silla");
        silla.transform.SetParent(padre, false);
        silla.transform.SetPositionAndRotation(posicion, Quaternion.Euler(0, giro, 0));
        Caja("Asiento", silla.transform, new Vector3(0, 0.45f, 0), new Vector3(0.44f, 0.05f, 0.42f), matPupitre);
        Caja("Respaldo", silla.transform, new Vector3(0, 0.72f, -0.19f), new Vector3(0.44f, 0.45f, 0.04f), matPupitre);
        foreach (Vector2 pata in new[] { new Vector2(-0.19f, -0.18f), new Vector2(0.19f, -0.18f), new Vector2(-0.19f, 0.18f), new Vector2(0.19f, 0.18f) })
        {
            Caja("Pata", silla.transform, new Vector3(pata.x, 0.215f, pata.y), new Vector3(0.035f, 0.43f, 0.035f), matNegro, false);
        }
        // Una caja de colisión para las patas: así la silla se apoya en el suelo.
        BoxCollider patas = silla.AddComponent<BoxCollider>();
        patas.center = new Vector3(0, 0.215f, 0);
        patas.size = new Vector3(0.42f, 0.43f, 0.4f);
        ObjetoSuelto(silla, "la silla", 5f);
    }

    static void Basurero(Transform padre, Vector3 posicion)
    {
        GameObject basurero = Primitivo(PrimitiveType.Cylinder, "Basurero", padre, posicion + Vector3.up * 0.35f,
            new Vector3(0.38f, 0.35f, 0.38f), matBasurero, false);
        CapsuleCollider colision = basurero.AddComponent<CapsuleCollider>();
        colision.height = 2f;
        colision.radius = 0.5f;
        ObjetoSuelto(basurero, "el basurero", 4f);
    }

    static void Caja3D(Transform padre, Vector3 posicion, Vector3 tamano, float giro)
    {
        GameObject caja = Caja("CajaCarton", padre, posicion, tamano, matCarton);
        caja.transform.rotation = Quaternion.Euler(0, giro, 0);
        ObjetoSuelto(caja, "la caja", 3f);
    }

    // Llave de paso en el pasillo del piso 2 y cilindro de gas dentro del laboratorio.
    static CilindroGas CrearGas(Transform padre, PropagacionFuego propagacion, PuertaCortafuego puerta, out ValvulaGas valvula)
    {
        float y = PisoLaboratorio * AltoPiso;
        Transform raiz = Grupo("Gas", padre);

        // Tubería amarilla por la pared del pasillo hasta el laboratorio.
        CajaMinMax("Tuberia", raiz, new Vector3(15.6f, y + 2.95f, FinPasillo - 0.16f), new Vector3(19.4f, y + 3.03f, FinPasillo - 0.08f), matPeligro, false);
        CajaMinMax("TuberiaBajada", raiz, new Vector3(15.56f, y + 1.3f, FinPasillo - 0.16f), new Vector3(15.64f, y + 3.03f, FinPasillo - 0.08f), matPeligro, false);

        GameObject goValvula = new GameObject("LlaveDeGas");
        goValvula.transform.SetParent(raiz, false);
        goValvula.transform.position = new Vector3(15.6f, y + 1.25f, FinPasillo - 0.12f);
        Caja("Cuerpo", goValvula.transform, Vector3.zero, new Vector3(0.18f, 0.18f, 0.12f), matPeligro);
        Transform volante = Grupo("Volante", goValvula.transform);
        volante.localPosition = new Vector3(0, 0, -0.14f);
        volante.localRotation = Quaternion.Euler(90f, 0, 0);
        Primitivo(PrimitiveType.Cylinder, "Rueda", volante, Vector3.zero, new Vector3(0.32f, 0.02f, 0.32f), matPulsador, false);
        Caja("Radio", volante, Vector3.zero, new Vector3(0.3f, 0.03f, 0.04f), matNegro, false);
        Caja("Radio", volante, Vector3.zero, new Vector3(0.04f, 0.03f, 0.3f), matNegro, false);
        BoxCollider zonaValvula = goValvula.AddComponent<BoxCollider>();
        zonaValvula.center = new Vector3(0, 0, -0.1f);
        zonaValvula.size = new Vector3(0.45f, 0.45f, 0.3f);
        Texto(raiz, "LLAVE DE GAS\nLABORATORIO", goValvula.transform.position + new Vector3(-0.6f, 0.25f, -0.02f), Quaternion.identity, 0.7f, new Color(0.1f, 0.1f, 0.1f), 0.9f);
        Caja("Placa", raiz, goValvula.transform.position + new Vector3(-0.6f, 0.25f, 0.02f), new Vector3(0.8f, 0.4f, 0.02f), matPeligro, false);
        AudioSource sonidoValvula = goValvula.AddComponent<AudioSource>();
        sonidoValvula.clip = GeneradorAudio.Cargar("Valvula");
        sonidoValvula.playOnAwake = false;
        sonidoValvula.spatialBlend = 0.8f;
        valvula = goValvula.AddComponent<ValvulaGas>();
        Set(valvula, "volante", volante);
        Set(valvula, "sonido", sonidoValvula);

        // El cilindro, al fondo del laboratorio.
        GameObject goCilindro = new GameObject("CilindroGas");
        goCilindro.transform.SetParent(raiz, false);
        goCilindro.transform.position = new Vector3(AulaLaboratorio * Modulo + 0.6f, y, 9.6f);
        Transform modelo = Grupo("Modelo", goCilindro.transform);
        Primitivo(PrimitiveType.Cylinder, "Cuerpo", modelo, new Vector3(0, 0.7f, 0), new Vector3(0.4f, 0.6f, 0.4f), matCilindroGas, true);
        Primitivo(PrimitiveType.Sphere, "Cupula", modelo, new Vector3(0, 1.3f, 0), new Vector3(0.4f, 0.25f, 0.4f), matCilindroGas, false);
        Primitivo(PrimitiveType.Cylinder, "Valvula", modelo, new Vector3(0, 1.5f, 0), new Vector3(0.1f, 0.08f, 0.1f), matNegro, false);
        Texto(modelo, "GAS", goCilindro.transform.position + new Vector3(0, 0.8f, -0.21f), Quaternion.identity, 1.6f, Color.white, 0.6f);

        ParticleSystem bola = Estallido(goCilindro.transform, "BolaDeFuego", matBolaFuego, 70, new Vector2(4f, 11f), new Vector2(0.5f, 1.1f), new Vector2(0.8f, 2.2f), 0f);
        ParticleSystem humo = Estallido(goCilindro.transform, "HumoExplosion", matHumoNegro, 50, new Vector2(1.5f, 5f), new Vector2(3f, 6f), new Vector2(1.5f, 3.5f), -0.05f);
        GameObject goDestello = new GameObject("Destello");
        goDestello.transform.SetParent(goCilindro.transform, false);
        goDestello.transform.localPosition = new Vector3(0, 1.2f, 0);
        Light destello = goDestello.AddComponent<Light>();
        destello.type = LightType.Point;
        destello.color = new Color(1f, 0.6f, 0.25f);
        destello.range = 18f;
        destello.intensity = 25f;
        destello.enabled = false;
        AudioSource sonido = goCilindro.AddComponent<AudioSource>();
        sonido.clip = GeneradorAudio.Cargar("Explosion");
        sonido.playOnAwake = false;
        sonido.spatialBlend = 0.5f;
        sonido.minDistance = 10f;
        sonido.maxDistance = 120f;

        CilindroGas cilindro = goCilindro.AddComponent<CilindroGas>();
        Set(cilindro, "valvula", valvula);
        Set(cilindro, "propagacion", propagacion);
        Set(cilindro, "puerta", puerta);
        Set(cilindro, "segundosDeIncendio", 150f);
        Set(cilindro, "radio", 12f);
        Set(cilindro, "velocidadMaxima", 18f);
        Set(cilindro, "modelo", modelo.gameObject);
        Set(cilindro, "bolaDeFuego", bola);
        Set(cilindro, "humo", humo);
        Set(cilindro, "destello", destello);
        Set(cilindro, "sonido", sonido);
        Set(cilindro, "fuegosQueAviva", new[] { "Fuego_Pasillo2_A", "Fuego_Pasillo2_B" }
            .Select(n => GameObject.Find(n)).Where(g => g != null).Select(g => g.GetComponent<Fuego>()).ToArray());
        return cilindro;
    }

    // Un estallido de partículas que sale en todas direcciones (bola de fuego, humo).
    static ParticleSystem Estallido(Transform padre, string nombre, Material material, int cantidad, Vector2 velocidad,
        Vector2 vida, Vector2 tamano, float gravedad)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        go.transform.localPosition = new Vector3(0, 1f, 0);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(vida.x, vida.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(velocidad.x, velocidad.y);
        main.startSize = new ParticleSystem.MinMaxCurve(tamano.x, tamano.y);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.gravityModifier = gravedad;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = cantidad * 2;
        ParticleSystem.EmissionModule emision = ps.emission;
        emision.rateOverTime = 0f;
        emision.SetBursts(new[] { new ParticleSystem.Burst(0f, cantidad) });
        ParticleSystem.ShapeModule forma = ps.shape;
        forma.shapeType = ParticleSystemShapeType.Sphere;
        forma.radius = 0.4f;
        ParticleSystem.LimitVelocityOverLifetimeModule freno = ps.limitVelocityOverLifetime;
        freno.enabled = true;
        freno.limit = 1.5f;
        freno.dampen = 0.15f;
        ParticleSystem.SizeOverLifetimeModule crecer = ps.sizeOverLifetime;
        crecer.enabled = true;
        crecer.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.5f, 1, 2.2f));
        ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
        color.enabled = true;
        Gradient gradiente = new Gradient();
        gradiente.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0, 1) });
        color.color = gradiente;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        return ps;
    }

    // Columna de humo negro que sale del pasillo del piso 2 y sube por encima del techo.
    static void CrearColumnaHumo(Transform padre)
    {
        foreach (Vector3 origen in new[] { new Vector3(20f, 1 * AltoPiso + 2.8f, -0.9f), new Vector3(21f, 1 * AltoPiso + 2.2f, FondoAulas + 0.5f) })
        {
            GameObject go = new GameObject("ColumnaHumo");
            go.transform.SetParent(padre, false);
            go.transform.position = origen;
            go.transform.rotation = Quaternion.Euler(-90f, 0, 0);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new Color(1f, 1f, 1f, 0.75f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 220;
            ParticleSystem.EmissionModule emision = ps.emission;
            emision.rateOverTime = 0f;
            ParticleSystem.ShapeModule forma = ps.shape;
            forma.shapeType = ParticleSystemShapeType.Cone;
            forma.angle = 12f;
            forma.radius = 1.5f;
            ParticleSystem.VelocityOverLifetimeModule viento = ps.velocityOverLifetime;
            viento.enabled = true;
            viento.space = ParticleSystemSimulationSpace.World;
            viento.x = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            viento.y = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
            viento.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            ParticleSystem.NoiseModule ruido = ps.noise;
            ruido.enabled = true;
            ruido.strength = 0.6f;
            ruido.frequency = 0.15f;
            ParticleSystem.SizeOverLifetimeModule crecer = ps.sizeOverLifetime;
            crecer.enabled = true;
            crecer.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 3.2f));
            ParticleSystem.ColorOverLifetimeModule color = ps.colorOverLifetime;
            color.enabled = true;
            Gradient gradiente = new Gradient();
            gradiente.SetKeys(new[] { new GradientColorKey(new Color(0.5f, 0.5f, 0.5f), 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.1f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0, 1) });
            color.color = gradiente;
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = matHumoNegro;
            ColumnaHumo columna = go.AddComponent<ColumnaHumo>();
            Set(columna, "particulas", ps);
        }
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
            puntosRutina[2].Where(p => p.position.x > 24f).ToArray(), new Transform[0], 0.9f, 1.8f, 1f, CargoPersona.Administrativo);

        // Personas atrapadas o heridas: esperan ayuda (tecla E). Cada una da puntos según su cargo.
        var nadie = new Transform[0];
        void Atrapada(string nombre, CargoPersona cargo, Vector3 posicion, Material material, float? giro = null) =>
            CrearPersona(raiz, nombre, PerfilPersona.Atrapada, posicion, material, nadie, nadie, 1f, 3f, 0f, cargo, giro);

        // El decano, en su despacho del piso 4: tendido entre la puerta y el escritorio.
        Atrapada("Ing. Peinado", CargoPersona.Decano, new Vector3(AulaDecanato * Modulo + 1.0f, PisoDecanato * AltoPiso, 7.3f), matTraje, 90f);
        // Docentes.
        Atrapada("Ing. Rocío", CargoPersona.Docente, new Vector3(4 * Modulo + 1.2f, 3 * AltoPiso, 9.6f), matPersonas[6]);
        Atrapada("Ing. Braulio", CargoPersona.Docente, new Vector3(5 * Modulo + 1.2f, 2 * AltoPiso, 9.6f), matPersonas[3]);
        Atrapada("Ing. Miranda", CargoPersona.Docente, new Vector3(5 * Modulo + 1.2f, 1 * AltoPiso, 9.6f), matPersonas[1]);
        // Auxiliar del laboratorio: se refugió en el aula de al lado (Aula 2-3).
        Atrapada("Aux. Marcelo", CargoPersona.AuxiliarLaboratorio, new Vector3(2 * Modulo + 1.2f, 1 * AltoPiso, 9.6f), matBata);
        // Alumnos.
        Atrapada("Tomás", CargoPersona.Alumno, new Vector3(1 * Modulo + 1.2f, 1 * AltoPiso, 9.6f), matPersonas[2]);
        Atrapada("Elena", CargoPersona.Alumno, new Vector3(5 * Modulo + 1.2f, 0, 9.6f), matPersonas[4]);
    }

    static void CrearPersona(Transform padre, string nombre, PerfilPersona perfil, Vector3 posicion, Material material,
        Transform[] rutina, Transform[] rutaEvacuacion, float velocidadRutina, float velocidadEvacuacion, float reaccion,
        CargoPersona cargo = CargoPersona.Alumno, float? giro = null)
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
        go.transform.rotation = Quaternion.Euler(0, giro ?? Random.Range(0f, 360f), 0);

        NavMeshAgent agente = go.AddComponent<NavMeshAgent>();
        agente.radius = 0.3f;
        agente.height = 1.8f;
        agente.speed = velocidadRutina;
        agente.angularSpeed = 360f;
        agente.acceleration = 10f;
        agente.stoppingDistance = 0.3f;
        agente.avoidancePriority = Random.Range(30, 70);

        // Rigidbody cinemático: el agente lo mueve y así empuja bien las sillas y basureros.
        Rigidbody rb = go.AddComponent<Rigidbody>();
        rb.isKinematic = true;

        // El cuerpo es un pivote en los pies: así puede quedar tendido en el suelo.
        // Torso, cabeza con ojos, mochila, y brazos y piernas que se balancean al caminar.
        Transform cuerpo = Grupo("Cuerpo", go.transform);
        Primitivo(PrimitiveType.Capsule, "Torso", cuerpo, new Vector3(0, 1.17f, 0), new Vector3(0.46f, 0.36f, 0.34f), material, true);
        Primitivo(PrimitiveType.Sphere, "Cabeza", cuerpo, new Vector3(0, 1.7f, 0), new Vector3(0.27f, 0.3f, 0.27f), matPiel, false);
        Primitivo(PrimitiveType.Sphere, "Ojo", cuerpo, new Vector3(-0.055f, 1.73f, 0.12f), Vector3.one * 0.045f, matNegro, false);
        Primitivo(PrimitiveType.Sphere, "Ojo", cuerpo, new Vector3(0.055f, 1.73f, 0.12f), Vector3.one * 0.045f, matNegro, false);
        Primitivo(PrimitiveType.Sphere, "Pelo", cuerpo, new Vector3(0, 1.78f, -0.02f), new Vector3(0.28f, 0.2f, 0.28f), matNegro, false);
        // La ropa dice el cargo: mochila los alumnos, corbata el decano y los docentes, bata el auxiliar.
        if (cargo == CargoPersona.Alumno)
        {
            Caja("Mochila", cuerpo, new Vector3(0, 1.2f, -0.22f), new Vector3(0.34f, 0.42f, 0.14f), matNegro, false);
        }
        if (cargo == CargoPersona.Decano || cargo == CargoPersona.Docente)
        {
            Caja("Corbata", cuerpo, new Vector3(0, 1.3f, 0.175f), new Vector3(0.07f, 0.34f, 0.03f), matCorbata, false);
        }
        if (cargo == CargoPersona.AuxiliarLaboratorio)
        {
            Primitivo(PrimitiveType.Cylinder, "FaldonBata", cuerpo, new Vector3(0, 0.72f, 0), new Vector3(0.44f, 0.16f, 0.34f), matBata, false);
        }
        Transform[] piernas = new Transform[2];
        Transform[] brazos = new Transform[2];
        for (int lado = 0; lado < 2; lado++)
        {
            float x = lado == 0 ? -1f : 1f;
            piernas[lado] = Grupo(lado == 0 ? "PiernaIzq" : "PiernaDer", cuerpo);
            piernas[lado].localPosition = new Vector3(x * 0.11f, 0.82f, 0);
            // La cápsula de Unity mide 2 de alto: con escala 0.42 la pierna mide 0.84 m.
            Primitivo(PrimitiveType.Capsule, "Pierna", piernas[lado], new Vector3(0, -0.41f, 0), new Vector3(0.16f, 0.42f, 0.16f), matPantalon, false);
            brazos[lado] = Grupo(lado == 0 ? "BrazoIzq" : "BrazoDer", cuerpo);
            brazos[lado].localPosition = new Vector3(x * 0.29f, 1.45f, 0);
            Primitivo(PrimitiveType.Capsule, "Brazo", brazos[lado], new Vector3(0, -0.28f, 0), new Vector3(0.12f, 0.3f, 0.12f), material, false);
            Primitivo(PrimitiveType.Sphere, "Mano", brazos[lado], new Vector3(0, -0.6f, 0), Vector3.one * 0.1f, matPiel, false);
        }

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

        // Etiqueta con nombre, cargo y puntos sobre la cabeza (solo de quien necesita ayuda).
        Transform etiqueta = null;
        if (marcador != null)
        {
            etiqueta = new GameObject("Etiqueta").transform;
            etiqueta.SetParent(go.transform, false);
            etiqueta.localPosition = new Vector3(0, 3.05f, 0);
            etiqueta.rotation = Quaternion.identity;
            Color colorCargo = cargo == CargoPersona.Decano ? new Color(1f, 0.8f, 0.25f) : Color.white;
            Texto(etiqueta, $"<b>{nombre}</b>\n<size=70%>{cargo.Titulo()} · {cargo.Puntos()} pts</size>",
                etiqueta.position, Quaternion.identity, 3f, colorCargo, 4f);
        }

        PersonaNPC persona = go.AddComponent<PersonaNPC>();
        Set(persona, "nombre", nombre);
        Set(persona, "perfil", perfil);
        Set(persona, "cargo", cargo);
        Set(persona, "etiqueta", etiqueta);
        Set(persona, "cuerpo", cuerpo);
        Set(persona, "marcadorAyuda", marcador);
        Set(persona, "brazos", brazos);
        Set(persona, "piernas", piernas);
        Set(persona, "puntosRutina", rutina);
        Set(persona, "rutaEvacuacion", rutaEvacuacion);
        Set(persona, "velocidadRutina", velocidadRutina);
        Set(persona, "velocidadEvacuacion", velocidadEvacuacion);
        Set(persona, "segundosDeReaccion", reaccion);
    }

    static GestorEmergencia CrearGestores(Transform padre, Light sol, PuertaCortafuego puerta, GameObject jugador,
        PropagacionFuego propagacion, ValvulaGas valvula, CilindroGas cilindro, out GestorSimulacro gestorSimulacro)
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
        Set(luces, "balizas", balizas.ToArray());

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
        MisionValvulaGas misionGas = Grupo("LlaveDeGas", misiones).gameObject.AddComponent<MisionValvulaGas>();
        Set(misionGas, "orden", 5);
        Set(misionGas, "valvula", valvula);
        Set(misionGas, "cilindro", cilindro);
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
            if (material != null && material.HasProperty("_BaseMap") && material.GetTexture("_BaseMap") != null)
            {
                MeshFilter filtro = go.GetComponent<MeshFilter>();
                mallaCuboOriginal ??= filtro.sharedMesh;
                filtro.sharedMesh = MallaCubo(tamano);
            }
        }
        return go;
    }

    static void PrepararMallas()
    {
        mallasCubo.Clear();
        mallaCuboOriginal = null;
        if (!AssetDatabase.IsValidFolder("Assets/Scenes/FICCT"))
        {
            AssetDatabase.CreateFolder("Assets/Scenes", "FICCT");
        }
        AssetDatabase.DeleteAsset(RutaMallas);
    }

    // Un cubo igual al de Unity pero con las UV medidas en metros según su tamaño.
    // Así una baldosa mide lo mismo en un piso de 36 m que en un escalón.
    static Mesh MallaCubo(Vector3 tamano)
    {
        Vector3Int clave = new Vector3Int(Mathf.RoundToInt(Mathf.Abs(tamano.x) * 100f),
            Mathf.RoundToInt(Mathf.Abs(tamano.y) * 100f), Mathf.RoundToInt(Mathf.Abs(tamano.z) * 100f));
        if (mallasCubo.TryGetValue(clave, out Mesh malla))
        {
            return malla;
        }
        Vector3 metros = (Vector3)clave / 100f;
        malla = Object.Instantiate(mallaCuboOriginal);
        malla.name = $"Cubo_{clave.x}x{clave.y}x{clave.z}";
        Vector3[] vertices = malla.vertices;
        Vector3[] normales = malla.normals;
        var uv = new Vector2[vertices.Length];
        for (int i = 0; i < vertices.Length; i++)
        {
            Vector3 p = Vector3.Scale(vertices[i], metros);
            Vector3 n = normales[i];
            if (Mathf.Abs(n.x) > 0.5f) uv[i] = new Vector2(p.z * Mathf.Sign(n.x), p.y);
            else if (Mathf.Abs(n.y) > 0.5f) uv[i] = new Vector2(p.x, p.z * Mathf.Sign(n.y));
            else uv[i] = new Vector2(-p.x * Mathf.Sign(n.z), p.y);
        }
        malla.uv = uv;
        malla.RecalculateTangents();
        if (mallasCubo.Count == 0)
        {
            AssetDatabase.CreateAsset(malla, RutaMallas);
        }
        else
        {
            AssetDatabase.AddObjectToAsset(malla, RutaMallas);
        }
        mallasCubo[clave] = malla;
        return malla;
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
