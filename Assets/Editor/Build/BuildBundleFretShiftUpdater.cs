#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using Debug = UnityEngine.Debug;

namespace Editor.Build
{
    /// <summary>
    /// Compiles (when sources are newer or binary is missing) and bundles the standalone NativeAOT
    /// FretShiftUpdater.exe helper directly alongside YARG.exe in Windows x64 Standalone builds.
    /// </summary>
    public sealed class BuildBundleFretShiftUpdater : IPostprocessBuildWithReport
    {
        private const string UPDATER_EXE_NAME = "FretShiftUpdater.exe";

        public int callbackOrder => 50;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.StandaloneWindows64)
            {
                return;
            }

            string outputExePath = report.summary.outputPath;
            string? buildRoot = Path.GetDirectoryName(outputExePath);
            if (string.IsNullOrWhiteSpace(buildRoot) || !Directory.Exists(buildRoot))
            {
                throw new BuildFailedException($"[BuildBundleFretShiftUpdater] Invalid build output directory for '{outputExePath}'.");
            }

            string projectRoot = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));
            string updaterProjectDir = Path.Combine(projectRoot, "Native", "FretShiftUpdater");
            string csprojPath = Path.Combine(updaterProjectDir, "FretShiftUpdater.csproj");

            if (!File.Exists(csprojPath))
            {
                throw new BuildFailedException($"[BuildBundleFretShiftUpdater] Missing updater project at '{csprojPath}'.");
            }

            string publishedExePath = EnsureUpdaterBuilt(updaterProjectDir, csprojPath);
            string destExePath = Path.Combine(buildRoot, UPDATER_EXE_NAME);

            File.Copy(publishedExePath, destExePath, overwrite: true);
            if (!File.Exists(destExePath))
            {
                throw new BuildFailedException($"[BuildBundleFretShiftUpdater] Failed to copy {UPDATER_EXE_NAME} into '{buildRoot}'.");
            }

            var fi = new FileInfo(destExePath);
            Debug.Log($"[BuildBundleFretShiftUpdater] Bundled {UPDATER_EXE_NAME} ({fi.Length / 1024.0:0.0} KB) -> {destExePath}");
        }

        private static string EnsureUpdaterBuilt(string updaterProjectDir, string csprojPath)
        {
            string net9Candidate = Path.Combine(updaterProjectDir, "bin", "Release", "net9.0", "win-x64", "publish", UPDATER_EXE_NAME);
            string net8Candidate = Path.Combine(updaterProjectDir, "bin", "Release", "net8.0", "win-x64", "publish", UPDATER_EXE_NAME);

            string? existing = File.Exists(net9Candidate)
                ? net9Candidate
                : (File.Exists(net8Candidate) ? net8Candidate : null);

            if (existing != null && !AreSourcesNewerThanBinary(updaterProjectDir, existing))
            {
                return existing;
            }

            Debug.Log("[BuildBundleFretShiftUpdater] Publishing NativeAOT FretShiftUpdater.exe (win-x64)...");
            var psi = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = $"publish \"{csprojPath}\" -c Release -r win-x64 --nologo",
                WorkingDirectory = updaterProjectDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            using var proc = Process.Start(psi);
            if (proc == null)
            {
                throw new BuildFailedException("[BuildBundleFretShiftUpdater] Could not start 'dotnet publish' for FretShiftUpdater.");
            }

            string stdout = proc.StandardOutput.ReadToEnd();
            string stderr = proc.StandardError.ReadToEnd();
            proc.WaitForExit();

            if (proc.ExitCode != 0)
            {
                throw new BuildFailedException(
                    $"[BuildBundleFretShiftUpdater] dotnet publish failed (exit {proc.ExitCode}):\n{stderr}\n{stdout}");
            }

            if (File.Exists(net9Candidate))
            {
                return net9Candidate;
            }
            if (File.Exists(net8Candidate))
            {
                return net8Candidate;
            }

            throw new BuildFailedException($"[BuildBundleFretShiftUpdater] Published {UPDATER_EXE_NAME} was not found under bin/Release.");
        }

        private static bool AreSourcesNewerThanBinary(string updaterProjectDir, string binaryPath)
        {
            DateTime binWriteUtc = File.GetLastWriteTimeUtc(binaryPath);
            string[] patterns = { "*.cs", "*.csproj", "*.manifest" };

            foreach (string pattern in patterns)
            {
                foreach (string src in Directory.GetFiles(updaterProjectDir, pattern, SearchOption.TopDirectoryOnly))
                {
                    if (File.GetLastWriteTimeUtc(src) > binWriteUtc)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
