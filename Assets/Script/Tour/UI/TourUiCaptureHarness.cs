#nullable enable
#if UNITY_EDITOR || YARG_DEV_BUILD
using System;
using System.IO;
using Cysharp.Threading.Tasks;
using UnityEngine;
using YARG.Accounts;
using YARG.Core.Logging;
using YARG.Menu;
using YARG.Menu.Persistent;

namespace YARG.Tour.UI
{
    /// <summary>
    /// Siloed offline UI visual-verification harness (strictly dev-build only, dormant unless
    /// <c>-ui-capture-dir &lt;path&gt;</c> is passed on the command line).
    /// Boots into isolated persistent data, dismisses first-run popups, navigates Screens #1–#3,
    /// writes crisp 16:9 PNG screenshots for automated visual QA, and quits cleanly.
    /// </summary>
    public sealed class TourUiCaptureHarness : MonoBehaviour
    {
        private static bool _started;

        public static void TryStartFromCommandLine()
        {
            if (_started)
            {
                return;
            }

            string? captureDir = GetArg("-ui-capture-dir");
            if (string.IsNullOrWhiteSpace(captureDir))
            {
                return;
            }

            _started = true;
            var host = new GameObject("TourUiCaptureHarness");
            DontDestroyOnLoad(host);
            var harness = host.AddComponent<TourUiCaptureHarness>();
            harness.RunAsync(captureDir!).Forget();
        }

        private async UniTaskVoid RunAsync(string captureDir)
        {
            try
            {
                Directory.CreateDirectory(captureDir);
                YargLogger.LogInfo($"[TourUiCaptureHarness] Waiting for menu boot -> {captureDir}");

                // Wait for LoadingScreen to finish and MenuManager + AccountContainer to be ready
                await UniTask.WaitUntil(() =>
                    MenuManager.Instance != null &&
                    !LoadingScreen.IsActive &&
                    AccountContainer.IsInitialized);

                // Give MainMenu startup coroutines a moment to pop any first-run dialog, then dismiss it
                for (int i = 0; i < 6; i++)
                {
                    await UniTask.Delay(150);
                    if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
                    {
                        DialogManager.Instance.ClearDialog();
                    }
                }

                // Wait for the startup "Devices found" toast to fade out so top-right chips are unobstructed
                await UniTask.Delay(4500);

                // Seed a second sample band in the isolated temp DB if only 1 exists so Band Select shows multi-card layout
                if (HasArg("-ui-capture-seed") && AccountContainer.GetAllBands().Count < 2)
                {
                    var active = AccountContainer.GetActiveBand();
                    AccountContainer.CreateBand("Midnight Static");
                    if (active != null)
                    {
                        AccountContainer.SetActiveBand(active.Id);
                    }
                }

                // 1. Screen #1: Game Modes
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GameModes);
                await CaptureScreenAsync(Path.Combine(captureDir, "01_game_modes.png"));

                // 2. Screen #2: Select Your Band
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect);
                await CaptureScreenAsync(Path.Combine(captureDir, "02_band_select.png"));

                // 3. Screen #3: Band Tour Hub (All Campaigns)
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub);
                await CaptureScreenAsync(Path.Combine(captureDir, "03_tour_hub.png"));

                // 4. Screen #3b: Band Tour Hub (Promoter Wager Circuit)
                var hub = MenuManager.Instance.GetComponentInChildren<TourHubMenu>(true);
                if (hub != null)
                {
                    hub.CaptureSelectFilter("wager_circuit");
                    await CaptureScreenAsync(Path.Combine(captureDir, "03b_tour_hub_wagers.png"));

                    // 5. Screen #3c: Inline Song Substitute Picker
                    hub.CaptureSelectFilter("all");
                    hub.CaptureOpenSongPicker();
                    await CaptureScreenAsync(Path.Combine(captureDir, "03c_tour_hub_picker.png"));
                }

                // Wait extra frames so ScreenCapture flushes the final PNG to disk cleanly
                await UniTask.Delay(400);
                YargLogger.LogInfo($"[TourUiCaptureHarness] Completed all UI captures in {captureDir}");
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, "[TourUiCaptureHarness] Capture failed");
            }
            finally
            {
                Application.Quit(0);
            }
        }

        private static async UniTask CaptureScreenAsync(string outputPath)
        {
            if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
            {
                DialogManager.Instance.ClearDialog();
            }

            for (int f = 0; f < 4; f++)
            {
                await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);
            }

            Canvas.ForceUpdateCanvases();
            await UniTask.Yield(PlayerLoopTiming.LastPostLateUpdate);
            ScreenCapture.CaptureScreenshot(outputPath);
            YargLogger.LogInfo($"[TourUiCaptureHarness] Captured {Path.GetFileName(outputPath)}");
            await UniTask.Delay(150);
        }

        private static string? GetArg(string name)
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
            foreach (string arg in Environment.GetCommandLineArgs())
            {
                if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
#endif
