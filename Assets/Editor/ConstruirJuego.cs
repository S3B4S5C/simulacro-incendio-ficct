using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Genera el ejecutable para Windows sin abrir el menú Build Profiles.
// Menú: FICCT > Construir ejecutable Windows. En modo batch:
//   unity run <proyecto> -- -executeMethod ConstruirJuego.Windows
public static class ConstruirJuego
{
    [MenuItem("FICCT/Construir ejecutable Windows")]
    public static void Windows()
    {
        string[] escenas = EditorBuildSettings.scenes.Where(e => e.enabled).Select(e => e.path).ToArray();
        BuildPlayerOptions opciones = new BuildPlayerOptions
        {
            scenes = escenas,
            locationPathName = "Builds/Windows/SimulacroFICCT.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        BuildReport reporte = BuildPipeline.BuildPlayer(opciones);
        Debug.Log($"[FICCT] Build: {reporte.summary.result}, {reporte.summary.totalSize / (1024 * 1024)} MB, errores: {reporte.summary.totalErrors}");
        if (Application.isBatchMode && reporte.summary.result != BuildResult.Succeeded)
        {
            EditorApplication.Exit(1);
        }
    }
}
