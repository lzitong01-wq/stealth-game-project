using System.IO;
using UnityEditor;
using UnityEngine;

namespace StealthPrototype.Editor
{
    /// <summary>
    /// Batchmode WebGL 出口：build-web.ps1 调用 BuildWebGL，产物落到项目根 dist/。
    /// </summary>
    public static class WebGLBuilder
    {
        const string DistRelative = "dist";

        public static void BuildWebGL()
        {
            var projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            var outDir = Path.Combine(projectRoot, DistRelative);

            if (Directory.Exists(outDir))
                Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);

            var scenes = EditorBuildSettings.scenes;
            if (scenes == null || scenes.Length == 0)
                throw new System.InvalidOperationException("EditorBuildSettings.scenes is empty. Add at least one enabled scene.");

            var enabled = System.Array.FindAll(scenes, s => s.enabled && !string.IsNullOrEmpty(s.path));
            if (enabled.Length == 0)
                throw new System.InvalidOperationException("No enabled scenes in Build Settings.");

            var paths = new string[enabled.Length];
            for (var i = 0; i < enabled.Length; i++)
                paths[i] = enabled[i].path;

            Debug.Log("[WebGLBuilder] Building " + paths.Length + " scene(s) → " + outDir);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = paths,
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
            });

            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                throw new System.InvalidOperationException(
                    "WebGL build failed: " + report.summary.result + " (" + report.summary.totalErrors + " errors)");
            }

            var index = Path.Combine(outDir, "index.html");
            if (!File.Exists(index))
                throw new System.InvalidOperationException("Build succeeded but index.html is missing under dist/");

            Debug.Log("[WebGLBuilder] Ready: " + index);
        }

        [MenuItem("Tools/Stealth Prototype/Build WebGL → dist/", false, 100)]
        public static void BuildWebGLMenu()
        {
            BuildWebGL();
        }
    }
}
