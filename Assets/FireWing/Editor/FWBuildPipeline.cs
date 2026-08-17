using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace FireWing.EditorTools
{
    /// <summary>
    /// One-button builds for the three FireWing artefacts. Also callable from CI:
    ///   Unity -quit -batchmode -executeMethod FireWing.EditorTools.FWBuildPipeline.BuildClientCI
    /// </summary>
    public static class FWBuildPipeline
    {
        const string ClientDir = "Build/Client";
        const string ServerDir = "Build/Server";
        const string EditorDistDir = "Build/FWEditor";

        static string[] Scenes()
        {
            var scenes = new List<string>();
            foreach (var s in EditorBuildSettings.scenes)
                if (s.enabled) scenes.Add(s.path);

            if (scenes.Count == 0)
                throw new InvalidOperationException(
                    "No scenes enabled in Build Settings. Add the FireWing bootstrap scene first.");

            return scenes.ToArray();
        }

        [MenuItem("FWEditor/Build/Game Client", priority = 60)]
        public static void BuildClient() => Run(new BuildPlayerOptions
        {
            scenes = Scenes(),
            locationPathName = Path.Combine(ClientDir, "FireWing.exe"),
            target = BuildTarget.StandaloneWindows64,
            subtarget = (int)StandaloneBuildSubtarget.Player,
            options = BuildOptions.None
        });

        [MenuItem("FWEditor/Build/Dedicated Server", priority = 61)]
        public static void BuildServer() => Run(new BuildPlayerOptions
        {
            scenes = Scenes(),
            locationPathName = Path.Combine(ServerDir, "FireWingServer.exe"),
            target = BuildTarget.StandaloneWindows64,
            // The server subtarget strips graphics entirely — a headless host must not
            // require a GPU or a display.
            subtarget = (int)StandaloneBuildSubtarget.Server,
            options = BuildOptions.None
        });

        [MenuItem("FWEditor/Build/Dedicated Server (Linux)", priority = 62)]
        public static void BuildServerLinux() => Run(new BuildPlayerOptions
        {
            scenes = Scenes(),
            locationPathName = Path.Combine(ServerDir + "-linux", "FireWingServer"),
            target = BuildTarget.StandaloneLinux64,
            subtarget = (int)StandaloneBuildSubtarget.Server,
            options = BuildOptions.None
        });

        // CI entry points — non-interactive, fail the process on error.
        public static void BuildClientCI() => RunCI(BuildClient);
        public static void BuildServerCI() => RunCI(BuildServerLinux);

        static void RunCI(Action action)
        {
            try
            {
                action();
            }
            catch (Exception e)
            {
                Debug.LogError($"[FWEditor] CI build failed: {e}");
                EditorApplication.Exit(1);
                return;
            }
            EditorApplication.Exit(0);
        }

        static void Run(BuildPlayerOptions options)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(options.locationPathName)!);

            BuildReport report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;

            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[FWEditor] Build succeeded: {summary.outputPath} " +
                          $"({summary.totalSize / (1024 * 1024)} MB, {summary.totalTime:mm\\:ss})");
            }
            else
            {
                throw new Exception($"Build {summary.result} with {summary.totalErrors} error(s). " +
                                    "See the console for details.");
            }
        }

        /// <summary>
        /// Exports FWEditör's own source into a distributable folder that
        /// installer/FWEditor.iss packages into installer.exe.
        /// </summary>
        [MenuItem("FWEditor/Build/Export FWEditor Package", priority = 63)]
        public static void ExportEditorPackage()
        {
            Directory.CreateDirectory(EditorDistDir);
            string output = Path.Combine(EditorDistDir, "FWEditor.unitypackage");

            AssetDatabase.ExportPackage(
                "Assets/FireWing",
                output,
                ExportPackageOptions.Recurse | ExportPackageOptions.IncludeDependencies);

            Debug.Log($"[FWEditor] Exported editor package to {output}");
            EditorUtility.RevealInFinder(output);
        }
    }
}
