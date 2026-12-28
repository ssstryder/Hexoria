using System;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Hexoria.Editor
{
    public static class HexoriaBuild
    {
        /// <summary>Development build for macOS, written to Build/Dev next to the Unity project.</summary>
        [MenuItem("Hexoria/Build macOS (Development)")]
        public static void MacDevelopment() => Build("../Build/Dev/Hexoria.app", BuildOptions.Development);

        /// <summary>For filming: no "Development Build" mark on screen, but with the scripted players of the trailer.</summary>
        [MenuItem("Hexoria/Build macOS (Filming)")]
        public static void MacFilming() => Build("../Build/Film/Hexoria.app", BuildOptions.None, "HEXORIA_CAPTURE");

        /// <summary>"-hexoriaOut path" writes somewhere else, so a copy that is being played is not replaced.</summary>
        private static void Build(string path, BuildOptions options, params string[] defines)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-hexoriaOut");
            if (at >= 0 && at + 1 < args.Length) path = args[at + 1];
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { HexoriaSceneBuilder.ScenePath },
                locationPathName = path,
                target = BuildTarget.StandaloneOSX,
                options = options,
                extraScriptingDefines = defines
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Build failed with {report.summary.totalErrors} errors.");
            Debug.Log($"[Hexoria] Build OK: {report.summary.totalSize / 1048576} MB in {report.summary.totalTime.TotalSeconds:0} s.");
        }
    }
}
