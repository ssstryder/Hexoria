using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Hexoria.Editor
{
    public static class HexoriaBuild
    {
        /// <summary>Development build for macOS, written to Build/Dev next to the Unity project.</summary>
        [MenuItem("Hexoria/Build macOS (Development)")]
        public static void MacDevelopment() => Build(BuildTarget.StandaloneOSX, "../Build/Dev/Hexoria.app", BuildOptions.Development);

        [MenuItem("Hexoria/Build Web")]
        public static void Web()
        {
            // Static hosts need no special Content-Encoding rules with Unity's fallback loader.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            Build(BuildTarget.WebGL, "../Build/WebGL", BuildOptions.None);
        }

        [MenuItem("Hexoria/Build Windows")]
        public static void Windows() => Build(BuildTarget.StandaloneWindows64, "../Build/Windows/Hexoria.exe", BuildOptions.None);

        [MenuItem("Hexoria/Build Windows (Development)")]
        public static void WindowsDevelopment() => Build(BuildTarget.StandaloneWindows64, "../Build/WinDev/Hexoria.exe", BuildOptions.Development);

        /// <summary>For filming: no "Development Build" mark on screen, but with the scripted players of the trailer.</summary>
        [MenuItem("Hexoria/Build macOS (Filming)")]
        public static void MacFilming() => Build(BuildTarget.StandaloneOSX, "../Build/Film/Hexoria.app", BuildOptions.None, "HEXORIA_CAPTURE");

        /// <summary>"-hexoriaOut path" writes somewhere else, so a copy that is being played is not replaced.</summary>
        private static void Build(BuildTarget target, string path, BuildOptions options, params string[] defines)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-hexoriaOut");
            if (at >= 0 && at + 1 < args.Length) path = args[at + 1];
            if (target == BuildTarget.StandaloneWindows64)
            {
                const string logoPath = "Assets/Art/Textures/Hexoria.png";
                var logo = AssetDatabase.LoadAssetAtPath<Texture2D>(logoPath);
                if (!logo) throw new InvalidOperationException("Missing game icon at " + logoPath);
                int count = PlayerSettings.GetIconSizes(NamedBuildTarget.Standalone, IconKind.Application).Length;
                if (count == 0) throw new InvalidOperationException("No standalone application icon slots.");
                var icons = new Texture2D[count];
                Array.Fill(icons, logo);
                PlayerSettings.SetIcons(NamedBuildTarget.Standalone, icons, IconKind.Application);
                AssetDatabase.SaveAssets();
            }
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { HexoriaSceneBuilder.ScenePath },
                locationPathName = path,
                target = target,
                options = options,
                extraScriptingDefines = defines
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"Build failed with {report.summary.totalErrors} errors.");
            if (target == BuildTarget.StandaloneWindows64)
                System.IO.File.Copy("../Tools/Hexoria.ico", System.IO.Path.ChangeExtension(path, ".ico"), true);
            Debug.Log($"[Hexoria] Build OK: {report.summary.totalSize / 1048576} MB in {report.summary.totalTime.TotalSeconds:0} s.");
        }
    }
}
