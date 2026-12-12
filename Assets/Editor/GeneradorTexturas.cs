using System.IO;
using UnityEditor;
using UnityEngine;

// Crea por código las texturas del edificio (sin imágenes externas): baldosas, terrazo,
// ladrillo, yeso, concreto, pasto, adoquines y madera. Cada una lleva su mapa de normales,
// calculado a partir de una altura (las juntas quedan hundidas y la luz las marca).
// Todas son "tileables": el borde derecho empata con el izquierdo, así se repiten sin cortes.
public static class GeneradorTexturas
{
    public const string Carpeta = "Assets/Texturas";
    const int Lado = 512;

    static readonly string[] Nombres = { "Baldosa", "Terrazo", "Ladrillo", "Yeso", "Concreto", "Pasto", "Adoquin", "Madera" };

    delegate void Pintor(float u, float v, out Color color, out float altura);

    public static void CrearSiFaltan()
    {
        foreach (string nombre in Nombres)
        {
            if (!File.Exists($"{Carpeta}/{nombre}.png") || !File.Exists($"{Carpeta}/{nombre}_Normal.png"))
            {
                Crear();
                return;
            }
        }
    }

    [MenuItem("FICCT/Regenerar texturas")]
    public static void Crear()
    {
        Directory.CreateDirectory(Carpeta);
        Guardar("Baldosa", Baldosa, 3f);
        Guardar("Terrazo", Terrazo, 2f);
        Guardar("Ladrillo", Ladrillo, 5f);
        Guardar("Yeso", Yeso, 1.5f);
        Guardar("Concreto", Concreto, 3f);
        Guardar("Pasto", Pasto, 2.5f);
        Guardar("Adoquin", Adoquin, 4f);
        Guardar("Madera", Madera, 1.5f);
        AssetDatabase.Refresh();
        foreach (string nombre in Nombres)
        {
            Importar($"{Carpeta}/{nombre}.png", false);
            Importar($"{Carpeta}/{nombre}_Normal.png", true);
        }
        Debug.Log("[FICCT] Texturas generadas en " + Carpeta);
    }

    public static Texture2D Cargar(string nombre) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Carpeta}/{nombre}.png");
    public static Texture2D CargarNormal(string nombre) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Carpeta}/{nombre}_Normal.png");

    // ---------------------------------------------------------------------
    // Guardado e importación
    // ---------------------------------------------------------------------

    static void Guardar(string nombre, Pintor pintor, float relieve)
    {
        var colores = new Color[Lado * Lado];
        var alturas = new float[Lado * Lado];
        for (int y = 0; y < Lado; y++)
        {
            for (int x = 0; x < Lado; x++)
            {
                pintor((x + 0.5f) / Lado, (y + 0.5f) / Lado, out Color c, out float h);
                c.a = 1f;
                colores[y * Lado + x] = c;
                alturas[y * Lado + x] = h;
            }
        }

        // Normales a partir de la altura (diferencias centrales, dando la vuelta en los bordes).
        var normales = new Color[Lado * Lado];
        for (int y = 0; y < Lado; y++)
        {
            for (int x = 0; x < Lado; x++)
            {
                float dx = alturas[y * Lado + (x + 1) % Lado] - alturas[y * Lado + (x - 1 + Lado) % Lado];
                float dy = alturas[((y + 1) % Lado) * Lado + x] - alturas[((y - 1 + Lado) % Lado) * Lado + x];
                Vector3 n = new Vector3(-dx * relieve, -dy * relieve, 1f).normalized;
                normales[y * Lado + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        }

        Escribir($"{Carpeta}/{nombre}.png", colores);
        Escribir($"{Carpeta}/{nombre}_Normal.png", normales);
    }

    static void Escribir(string ruta, Color[] pixeles)
    {
        var textura = new Texture2D(Lado, Lado, TextureFormat.RGBA32, false, true);
        textura.SetPixels(pixeles);
        textura.Apply();
        File.WriteAllBytes(ruta, textura.EncodeToPNG());
        Object.DestroyImmediate(textura);
    }

    static void Importar(string ruta, bool esNormal)
    {
        AssetDatabase.ImportAsset(ruta);
        TextureImporter importador = (TextureImporter)AssetImporter.GetAtPath(ruta);
        importador.textureType = esNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importador.sRGBTexture = !esNormal;
        importador.wrapMode = TextureWrapMode.Repeat;
        importador.mipmapEnabled = true;
        importador.anisoLevel = 8;
        importador.maxTextureSize = Lado;
        importador.SaveAndReimport();
    }

    // ---------------------------------------------------------------------
    // Ruido que se repite (tileable)
    // ---------------------------------------------------------------------

    static float Azar(int x, int y, int semilla)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + semilla * 982451653);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }

    static float Ruido(float u, float v, int periodo, int semilla)
    {
        float x = u * periodo, y = v * periodo;
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        int Envolver(int a) => ((a % periodo) + periodo) % periodo;
        int xa = Envolver(x0), xb = Envolver(x0 + 1), ya = Envolver(y0), yb = Envolver(y0 + 1);
        float a1 = Mathf.Lerp(Azar(xa, ya, semilla), Azar(xb, ya, semilla), fx);
        float a2 = Mathf.Lerp(Azar(xa, yb, semilla), Azar(xb, yb, semilla), fx);
        return Mathf.Lerp(a1, a2, fy);
    }

    static float Fbm(float u, float v, int periodo, int octavas, int semilla)
    {
        float suma = 0f, amplitud = 0.5f, total = 0f;
        for (int i = 0; i < octavas; i++)
        {
            suma += Ruido(u, v, periodo, semilla + i * 17) * amplitud;
            total += amplitud;
            amplitud *= 0.5f;
            periodo *= 2;
        }
        return suma / total;
    }

    static float Frac(float a) => a - Mathf.Floor(a);

    // Transición suave de 0 a 1 cuando x va de a a b (como smoothstep de los shaders;
    // Mathf.SmoothStep de Unity hace otra cosa: interpola entre a y b).
    static float Suave(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // Distancia al borde más cercano de la celda (0 en la junta, 0.5 en el centro).
    static float Borde(float fu, float fv) => Mathf.Min(Mathf.Min(fu, 1f - fu), Mathf.Min(fv, 1f - fv));

    // ---------------------------------------------------------------------
    // Los "pintores": color y altura de cada punto (u, v) entre 0 y 1
    // ---------------------------------------------------------------------

    // Baldosas de cerámica de 60 cm (la textura cubre 1.2 m: 2 x 2 baldosas).
    static void Baldosa(float u, float v, out Color color, out float altura)
    {
        float tu = u * 2f, tv = v * 2f;
        int iu = Mathf.FloorToInt(tu), iv = Mathf.FloorToInt(tv);
        float borde = Borde(Frac(tu), Frac(tv));
        float variacion = 0.95f + 0.07f * Azar(iu, iv, 3);
        float manchas = 0.93f + 0.07f * Fbm(u, v, 8, 4, 5);
        Color baldosa = new Color(0.86f, 0.82f, 0.74f) * variacion * manchas;
        Color junta = new Color(0.5f, 0.48f, 0.45f);
        float t = Suave(0.008f, 0.02f, borde);
        color = Color.Lerp(junta, baldosa, t);
        altura = t + Fbm(u, v, 32, 2, 9) * 0.05f;
    }

    // Terrazo gris de pasillo, con granitos claros y oscuros, en paños de 1 m.
    static void Terrazo(float u, float v, out Color color, out float altura)
    {
        float baseRuido = Fbm(u, v, 6, 4, 11);
        color = new Color(0.6f, 0.6f, 0.58f) * (0.92f + 0.12f * baseRuido);
        // Granitos: un punto por celda de una grilla fina.
        const int celdas = 72;
        float cu = u * celdas, cv = v * celdas;
        int iu = Mathf.FloorToInt(cu), iv = Mathf.FloorToInt(cv);
        float px = Azar(iu, iv, 21), py = Azar(iu, iv, 22), radio = 0.15f + 0.3f * Azar(iu, iv, 23);
        float d = new Vector2(Frac(cu) - px, Frac(cv) - py).magnitude;
        if (d < radio)
        {
            float tono = Azar(iu, iv, 24);
            color = tono < 0.5f ? new Color(0.32f, 0.31f, 0.3f) : tono < 0.85f ? new Color(0.85f, 0.84f, 0.8f) : new Color(0.62f, 0.45f, 0.35f);
        }
        float borde = Borde(u, v);
        float t = Suave(0.002f, 0.006f, borde);
        color = Color.Lerp(new Color(0.42f, 0.42f, 0.4f), color, t);
        altura = t;
    }

    // Ladrillo visto: 4 ladrillos por metro, 14 hiladas por metro, con traba.
    static void Ladrillo(float u, float v, out Color color, out float altura)
    {
        const int hiladas = 14;
        float tv = v * hiladas;
        int fila = Mathf.FloorToInt(tv);
        float tu = u * 4f + (fila % 2 == 0 ? 0f : 0.5f);
        int columna = Mathf.FloorToInt(tu);
        float fu = Frac(tu), fv = Frac(tv);
        float bordeU = Mathf.Min(fu, 1f - fu) / 4f;          // en metros (1 m = 1 de textura)
        float bordeV = Mathf.Min(fv, 1f - fv) / hiladas;
        float borde = Mathf.Min(bordeU, bordeV);

        int id = columna % 4;
        float tono = Azar(id, fila, 31);
        Color ladrillo = Color.Lerp(new Color(0.6f, 0.26f, 0.16f), new Color(0.72f, 0.38f, 0.24f), tono);
        if (Azar(id, fila, 32) > 0.88f)
        {
            ladrillo *= 0.75f;   // algunos más quemados
        }
        ladrillo *= 0.88f + 0.18f * Fbm(u, v, 16, 3, 33);
        Color mortero = new Color(0.7f, 0.68f, 0.63f) * (0.9f + 0.1f * Fbm(u, v, 64, 2, 34));
        float t = Suave(0.004f, 0.009f, borde);
        color = Color.Lerp(mortero, ladrillo, t);
        altura = t * (0.85f + 0.15f * Fbm(u, v, 32, 2, 35));
    }

    // Yeso pintado de las paredes interiores: casi liso, con un poco de textura.
    static void Yeso(float u, float v, out Color color, out float altura)
    {
        float grande = Fbm(u, v, 4, 3, 41);
        float fino = Fbm(u, v, 64, 2, 42);
        color = new Color(0.9f, 0.88f, 0.83f) * (0.95f + 0.05f * grande) * (0.97f + 0.03f * fino);
        altura = fino * 0.4f + grande * 0.2f;
    }

    // Concreto: losas, escaleras y escombros.
    static void Concreto(float u, float v, out Color color, out float altura)
    {
        float ruido = Fbm(u, v, 8, 5, 51);
        float poros = Ruido(u, v, 128, 52) > 0.82f ? 0.82f : 1f;
        color = new Color(0.62f, 0.61f, 0.58f) * (0.82f + 0.3f * ruido) * poros;
        altura = ruido * 0.6f + (poros < 1f ? -0.3f : 0f);
    }

    // Pasto: verdes mezclados, con briznas finas.
    static void Pasto(float u, float v, out Color color, out float altura)
    {
        float manchas = Fbm(u, v, 6, 4, 61);
        float briznas = Ruido(u, v, 192, 62);
        color = Color.Lerp(new Color(0.2f, 0.34f, 0.12f), new Color(0.38f, 0.52f, 0.2f), manchas);
        color *= 0.8f + 0.35f * briznas;
        if (Fbm(u, v, 12, 2, 63) > 0.68f)
        {
            color = Color.Lerp(color, new Color(0.45f, 0.4f, 0.25f), 0.5f);   // partes secas
        }
        altura = briznas;
    }

    // Adoquines de concreto del patio: 20 x 10 cm con traba.
    static void Adoquin(float u, float v, out Color color, out float altura)
    {
        const int filas = 10;
        float tv = v * filas;
        int fila = Mathf.FloorToInt(tv);
        float tu = u * 5f + (fila % 2 == 0 ? 0f : 0.5f);
        int columna = Mathf.FloorToInt(tu);
        float borde = Mathf.Min(Mathf.Min(Frac(tu), 1f - Frac(tu)) / 5f, Mathf.Min(Frac(tv), 1f - Frac(tv)) / filas);
        float tono = Azar(columna % 5, fila, 71);
        Color piedra = Color.Lerp(new Color(0.6f, 0.58f, 0.54f), new Color(0.68f, 0.65f, 0.6f), tono);
        if (Azar(columna % 5, fila, 72) > 0.9f)
        {
            piedra = Color.Lerp(piedra, new Color(0.6f, 0.42f, 0.34f), 0.3f);   // algunos rojizos
        }
        piedra *= 0.88f + 0.16f * Fbm(u, v, 16, 3, 73);
        float t = Suave(0.003f, 0.009f, borde);
        color = Color.Lerp(new Color(0.4f, 0.39f, 0.37f), piedra, t);
        altura = t;
    }

    // Madera: vetas a lo largo, onduladas con ruido.
    static void Madera(float u, float v, out Color color, out float altura)
    {
        float distorsion = Fbm(u, v, 4, 3, 81) * 6f;
        float vetas = Mathf.Sin((v * 28f + distorsion) * Mathf.PI * 2f) * 0.5f + 0.5f;
        vetas = Mathf.Pow(vetas, 3f);
        float fino = Ruido(u, v, 128, 82);
        color = Color.Lerp(new Color(0.62f, 0.42f, 0.25f), new Color(0.42f, 0.26f, 0.13f), vetas * 0.7f + fino * 0.15f);
        altura = 1f - vetas * 0.5f;
    }
}
