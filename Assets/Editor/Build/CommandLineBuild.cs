using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Build;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Editor.Build
{
    public static class CommandLineBuild
    {
        private static readonly string DEFAULT_OUTPUT = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YARC", "YARG-RealGuitar-Custom", "YARG.exe");

        public static void BuildWindows64()
        {
            string outputPath = GetArg("-buildOutput") ?? DEFAULT_OUTPUT;
            bool skipAddressables = HasArg("-skipAddressables");
            string defineSymbol = GetArg("-defineSymbol") ?? "YARG_DEV_BUILD";

            string outputDir = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDir))
            {
                Directory.CreateDirectory(outputDir);
            }

            Debug.Log($"[CommandLineBuild] Starting Windows64 Mono build -> {outputPath} (skipAddressables={skipAddressables})");

            // Ensure Windows x64 Mono scripting backend
            var namedTarget = NamedBuildTarget.Standalone;
            PlayerSettings.SetScriptingBackend(namedTarget, ScriptingImplementation.Mono2x);
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64);

            // Build Addressables content unless explicitly skipped (e.g. script-only rebuild)
            if (!skipAddressables)
            {
                var settings = AddressableAssetSettingsDefaultObject.Settings;
                if (settings != null)
                {
                    Debug.Log("[CommandLineBuild] Building Addressables player content...");
                    AddressableAssetSettings.BuildPlayerContent(out AddressablesPlayerBuildResult addrResult);
                    if (!string.IsNullOrEmpty(addrResult.Error))
                    {
                        Debug.LogError($"[CommandLineBuild] Addressables build failed: {addrResult.Error}");
                        EditorApplication.Exit(2);
                        return;
                    }
                    Debug.Log($"[CommandLineBuild] Addressables built in {addrResult.Duration:0.0}s");
                }
                else
                {
                    Debug.LogWarning("[CommandLineBuild] AddressableAssetSettingsDefaultObject.Settings is null; skipping Addressables.");
                }
            }

            string[] scenes = EditorBuildSettings.scenes
                .Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
                extraScriptingDefines = string.IsNullOrEmpty(defineSymbol)
                    ? Array.Empty<string>()
                    : new[] { defineSymbol },
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;

            Debug.Log($"[CommandLineBuild] Build result: {summary.result}, errors={summary.totalErrors}, warnings={summary.totalWarnings}, size={summary.totalSize / (1024.0 * 1024.0):0.1} MB, time={summary.totalTime}");

            if (summary.result != BuildResult.Succeeded)
            {
                EditorApplication.Exit(1);
                return;
            }

            EditorApplication.Exit(0);
        }

        private static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], name, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return null;
        }

        private static bool HasArg(string name)
        {
            return Environment.GetCommandLineArgs()
                .Any(a => string.Equals(a, name, StringComparison.OrdinalIgnoreCase));
        }
    }
}
