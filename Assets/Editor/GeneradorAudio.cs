using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Sintetiza por código los sonidos que faltaban (sin archivos externos): pasos, tos,
// derrumbe, explosión, chorro del extintor, respiración agitada, latido, golpes de objetos
// y la llave de gas. Se guardan como WAV de 16 bits en Assets/Audio/Generados.
public static class GeneradorAudio
{
    public const string Carpeta = "Assets/Audio/Generados";
    const int Frecuencia = 22050;

    static readonly string[] Nombres =
        { "Paso1", "Paso2", "Paso3", "Tos", "Derrumbe", "Explosion", "Chorro", "Respiracion", "Latido", "Golpe", "Valvula" };

    public static void CrearSiFaltan()
    {
        foreach (string nombre in Nombres)
        {
            if (!File.Exists($"{Carpeta}/{nombre}.wav"))
            {
                Crear();
                return;
            }
        }
    }

    [MenuItem("FICCT/Regenerar sonidos")]
    public static void Crear()
    {
        Directory.CreateDirectory(Carpeta);
        Guardar("Paso1", Paso(1));
        Guardar("Paso2", Paso(2));
        Guardar("Paso3", Paso(3));
        Guardar("Tos", Tos());
        Guardar("Derrumbe", Derrumbe());
        Guardar("Explosion", Explosion());
        Guardar("Chorro", Bucle(Chorro(1.4f), 0.3f));
        Guardar("Respiracion", Respiracion());
        Guardar("Latido", Latido());
        Guardar("Golpe", Golpe());
        Guardar("Valvula", Valvula());
        AssetDatabase.Refresh();
        Debug.Log("[FICCT] Sonidos generados en " + Carpeta);
    }

    public static AudioClip Cargar(string nombre) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Carpeta}/{nombre}.wav");

    // ---------------------------------------------------------------------
    // Herramientas de síntesis
    // ---------------------------------------------------------------------

    static float[] Vacio(float segundos) => new float[Mathf.CeilToInt(segundos * Frecuencia)];

    // Filtro paso bajo de un polo: deja pasar lo grave y suaviza lo agudo.
    sealed class PasoBajo
    {
        readonly float a;
        float y;
        public PasoBajo(float corte) { a = 1f - Mathf.Exp(-2f * Mathf.PI * corte / Frecuencia); }
        public float Filtrar(float x) { y += a * (x - y); return y; }
    }

    static float Envolvente(float t, float ataque, float caida)
    {
        if (t < 0f) return 0f;
        return t < ataque ? t / ataque : Mathf.Exp(-(t - ataque) * caida);
    }

    // Una ráfaga de ruido filtrado entre dos frecuencias, sumada sobre "destino".
    static void Rafaga(float[] destino, System.Random azar, float inicio, float duracion, float grave, float agudo,
        float volumen, float ataque, float caida)
    {
        var bajoA = new PasoBajo(agudo);
        var bajoB = new PasoBajo(grave);
        int desde = Mathf.FloorToInt(inicio * Frecuencia);
        int cuantas = Mathf.FloorToInt(duracion * Frecuencia);
        for (int i = 0; i < cuantas && desde + i < destino.Length; i++)
        {
            float ruido = (float)azar.NextDouble() * 2f - 1f;
            float banda = bajoA.Filtrar(ruido) - bajoB.Filtrar(ruido);
            destino[desde + i] += banda * volumen * Envolvente(i / (float)Frecuencia, ataque, caida);
        }
    }

    static float[] Normalizar(float[] muestras, float pico = 0.9f)
    {
        float maximo = 0.0001f;
        foreach (float m in muestras) maximo = Mathf.Max(maximo, Mathf.Abs(m));
        for (int i = 0; i < muestras.Length; i++) muestras[i] *= pico / maximo;
        return muestras;
    }

    // Une el final con el principio (fundido cruzado) para que el bucle no haga "clic".
    static float[] Bucle(float[] muestras, float segundosFundido)
    {
        int fundido = Mathf.FloorToInt(segundosFundido * Frecuencia);
        int largo = muestras.Length - fundido;
        var resultado = new float[largo];
        Array.Copy(muestras, resultado, largo);
        for (int i = 0; i < fundido; i++)
        {
            float t = i / (float)fundido;
            resultado[i] = muestras[i] * t + muestras[largo + i] * (1f - t);
        }
        return resultado;
    }

    // ---------------------------------------------------------------------
    // Los sonidos
    // ---------------------------------------------------------------------

    static float[] Paso(int semilla)
    {
        var azar = new System.Random(semilla * 13);
        float[] m = Vacio(0.22f);
        Rafaga(m, azar, 0f, 0.22f, 60f, 900f + semilla * 150f, 1f, 0.004f, 28f);
        Rafaga(m, azar, 0.01f, 0.08f, 1500f, 5000f, 0.25f, 0.002f, 60f);   // roce de la suela
        return Normalizar(m, 0.8f);
    }

    static float[] Tos()
    {
        var azar = new System.Random(5);
        float[] m = Vacio(0.9f);
        foreach (float inicio in new[] { 0f, 0.36f })
        {
            Rafaga(m, azar, inicio, 0.35f, 250f, 2200f, 1f, 0.015f, 9f);
            // Un poco de "voz" grave debajo del aire.
            for (int i = 0; i < 0.3f * Frecuencia; i++)
            {
                int j = Mathf.FloorToInt(inicio * Frecuencia) + i;
                if (j >= m.Length) break;
                float t = i / (float)Frecuencia;
                float diente = Mathf.Repeat(t * 160f, 1f) * 2f - 1f;
                m[j] += diente * 0.18f * Envolvente(t, 0.01f, 12f);
            }
        }
        return Normalizar(m);
    }

    static float[] Derrumbe()
    {
        var azar = new System.Random(17);
        float[] m = Vacio(3.5f);
        Rafaga(m, azar, 0f, 3.5f, 20f, 180f, 1.6f, 0.03f, 1.1f);             // retumbo
        for (int i = 0; i < 9; i++)                                            // piedras que chocan
        {
            float inicio = (float)azar.NextDouble() * 1.6f;
            Rafaga(m, azar, inicio, 0.4f, 300f, 3500f, 0.5f + (float)azar.NextDouble() * 0.5f, 0.002f, 14f);
        }
        return Normalizar(m);
    }

    static float[] Explosion()
    {
        var azar = new System.Random(23);
        float[] m = Vacio(4f);
        Rafaga(m, azar, 0f, 4f, 15f, 260f, 2f, 0.005f, 1.2f);                 // estruendo
        Rafaga(m, azar, 0f, 0.6f, 400f, 6000f, 1.2f, 0.001f, 7f);            // estallido
        for (int i = 0; i < m.Length; i++)                                    // golpe de presión grave
        {
            float t = i / (float)Frecuencia;
            float frecuencia = Mathf.Lerp(70f, 28f, Mathf.Clamp01(t / 1.2f));
            m[i] += Mathf.Sin(2f * Mathf.PI * frecuencia * t) * 0.9f * Envolvente(t, 0.004f, 2.2f);
        }
        for (int i = 0; i < 25; i++)                                          // crepitar de escombros
        {
            float inicio = 0.4f + (float)azar.NextDouble() * 2.5f;
            Rafaga(m, azar, inicio, 0.12f, 800f, 5000f, 0.15f, 0.001f, 40f);
        }
        return Normalizar(m);
    }

    static float[] Chorro(float segundos)
    {
        var azar = new System.Random(31);
        float[] m = Vacio(segundos);
        var bajo = new PasoBajo(900f);
        var alto = new PasoBajo(7000f);
        for (int i = 0; i < m.Length; i++)
        {
            float ruido = (float)azar.NextDouble() * 2f - 1f;
            float t = i / (float)Frecuencia;
            float temblor = 0.85f + 0.15f * Mathf.Sin(t * 2f * Mathf.PI * 7f);
            m[i] = (alto.Filtrar(ruido) - bajo.Filtrar(ruido)) * temblor;
        }
        return Normalizar(m, 0.7f);
    }

    static float[] Respiracion()
    {
        var azar = new System.Random(41);
        float[] m = Vacio(1.6f);
        // Inspirar (más agudo) y espirar (más grave), dos veces por ciclo: jadeo.
        Rafaga(m, azar, 0f, 0.35f, 600f, 3000f, 0.8f, 0.12f, 6f);
        Rafaga(m, azar, 0.4f, 0.4f, 300f, 1800f, 1f, 0.05f, 5f);
        Rafaga(m, azar, 0.8f, 0.35f, 600f, 3000f, 0.8f, 0.12f, 6f);
        Rafaga(m, azar, 1.2f, 0.4f, 300f, 1800f, 1f, 0.05f, 5f);
        return Normalizar(m, 0.6f);
    }

    static float[] Latido()
    {
        float[] m = Vacio(0.85f);
        foreach ((float inicio, float volumen) in new[] { (0f, 1f), (0.26f, 0.7f) })
        {
            for (int i = 0; i < 0.25f * Frecuencia; i++)
            {
                int j = Mathf.FloorToInt(inicio * Frecuencia) + i;
                float t = i / (float)Frecuencia;
                m[j] += Mathf.Sin(2f * Mathf.PI * 52f * t) * volumen * Envolvente(t, 0.008f, 18f);
            }
        }
        return Normalizar(m, 0.85f);
    }

    static float[] Golpe()
    {
        var azar = new System.Random(53);
        float[] m = Vacio(0.3f);
        Rafaga(m, azar, 0f, 0.3f, 80f, 1600f, 1f, 0.002f, 22f);
        for (int i = 0; i < m.Length; i++)
        {
            float t = i / (float)Frecuencia;
            m[i] += Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.5f * Envolvente(t, 0.002f, 25f);
        }
        return Normalizar(m, 0.8f);
    }

    static float[] Valvula()
    {
        var azar = new System.Random(61);
        float[] m = Vacio(1.6f);
        for (int i = 0; i < 12; i++)   // chirridos metálicos del volante
        {
            Rafaga(m, azar, i * 0.12f, 0.1f, 1800f, 4500f, 0.6f, 0.01f, 20f);
        }
        Rafaga(m, azar, 1.45f, 0.15f, 100f, 1200f, 1f, 0.002f, 25f);   // tope final
        return Normalizar(m, 0.8f);
    }

    // ---------------------------------------------------------------------
    // WAV PCM de 16 bits, mono
    // ---------------------------------------------------------------------

    static void Guardar(string nombre, float[] muestras)
    {
        string ruta = $"{Carpeta}/{nombre}.wav";
        using var archivo = new FileStream(ruta, FileMode.Create);
        using var escritor = new BinaryWriter(archivo);
        int bytesDatos = muestras.Length * 2;
        escritor.Write(Encoding.ASCII.GetBytes("RIFF"));
        escritor.Write(36 + bytesDatos);
        escritor.Write(Encoding.ASCII.GetBytes("WAVE"));
        escritor.Write(Encoding.ASCII.GetBytes("fmt "));
        escritor.Write(16);
        escritor.Write((short)1);              // PCM
        escritor.Write((short)1);              // mono
        escritor.Write(Frecuencia);
        escritor.Write(Frecuencia * 2);        // bytes por segundo
        escritor.Write((short)2);              // bytes por muestra
        escritor.Write((short)16);
        escritor.Write(Encoding.ASCII.GetBytes("data"));
        escritor.Write(bytesDatos);
        foreach (float muestra in muestras)
        {
            escritor.Write((short)Mathf.RoundToInt(Mathf.Clamp(muestra, -1f, 1f) * 32767f));
        }
    }
}
