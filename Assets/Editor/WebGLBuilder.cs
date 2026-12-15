using System.Collections.Generic;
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

            var kept = new List<EditorBuildSettingsScene>();
            var paths = new List<string>();
            foreach (var s in scenes)
            {
                if (!s.enabled || string.IsNullOrEmpty(s.path))
                    continue;
                var full = Path.Combine(projectRoot, s.path.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(full))
                {
                    Debug.LogWarning("[WebGLBuilder] Skipping missing scene: " + s.path);
                    continue;
                }
                kept.Add(new EditorBuildSettingsScene(s.path, true));
                paths.Add(s.path);
            }

            if (paths.Count == 0)
                throw new System.InvalidOperationException("No enabled scenes in Build Settings.");

            // BuildPlayer also validates EditorBuildSettings; drop missing entries first.
            EditorBuildSettings.scenes = kept.ToArray();

            Debug.Log("[WebGLBuilder] Building " + paths.Count + " scene(s) → " + outDir);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = paths.ToArray(),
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
