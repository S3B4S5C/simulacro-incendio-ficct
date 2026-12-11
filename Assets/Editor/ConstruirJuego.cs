using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Genera los ejecutables sin abrir el menú Build Profiles.
// Menú: FICCT > Construir ejecutable Windows / Linux. En modo batch:
//   unity run <proyecto> -- -executeMethod ConstruirJuego.Windows
public static class ConstruirJuego
{
    [MenuItem("FICCT/Construir ejecutable Windows")]
    public static void Windows()
    {
        Construir("Builds/Windows/SimulacroFICCT.exe", BuildTarget.StandaloneWindows64);
    }

    [MenuItem("FICCT/Construir ejecutable Linux")]
    public static void Linux()
    {
        Construir("Builds/Linux/SimulacroFICCT.x86_64", BuildTarget.StandaloneLinux64);
    }

    static void Construir(string ruta, BuildTarget destino)
    {
        string[] escenas = EditorBuildSettings.scenes.Where(e => e.enabled).Select(e => e.path).ToArray();
        BuildPlayerOptions opciones = new BuildPlayerOptions
        {
            scenes = escenas,
            locationPathName = ruta,
            target = destino,
            options = BuildOptions.None
        };
        BuildReport reporte = BuildPipeline.BuildPlayer(opciones);
        Debug.Log($"[FICCT] Build {destino}: {reporte.summary.result}, {reporte.summary.totalSize / (1024 * 1024)} MB, errores: {reporte.summary.totalErrors}");
        if (Application.isBatchMode && reporte.summary.result != BuildResult.Succeeded)
        {
            EditorApplication.Exit(1);
        }
    }
}
