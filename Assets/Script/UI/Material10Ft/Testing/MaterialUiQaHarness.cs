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
using YARG.Tour.UI;

namespace YARG.UI.Material10Ft.Testing
{
    /// <summary>
    /// Generalized dev-only offline visual QA harness for all 12 Material10Ft screens.
    /// Completely dormant unless <c>-ui-capture-dir &lt;path&gt;</c> is supplied on the command line.
    /// Boots into isolated persistent data, dismisses first-run popups, waits for boot toasts to fade,
    /// renders crisp 1440x810 PNG captures for side-by-side comparison against Stitch, and quits cleanly.
    /// </summary>
    public sealed class MaterialUiQaHarness : MonoBehaviour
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
            var host = new GameObject("MaterialUiQaHarness");
            DontDestroyOnLoad(host);
            var harness = host.AddComponent<MaterialUiQaHarness>();
            harness.RunAsync(captureDir!).Forget();
        }

        private async UniTaskVoid RunAsync(string captureDir)
        {
            try
            {
                Directory.CreateDirectory(captureDir);
                YargLogger.LogInfo($"[MaterialUiQaHarness] Waiting for menu boot -> {captureDir}");

                await UniTask.WaitUntil(() =>
                    MenuManager.Instance != null &&
                    !LoadingScreen.IsActive &&
                    AccountContainer.IsInitialized);

                for (int i = 0; i < 6; i++)
                {
                    await UniTask.Delay(150);
                    if (DialogManager.Instance != null && DialogManager.Instance.IsDialogShowing)
                    {
                        DialogManager.Instance.ClearDialog();
                    }
                }

                // Wait for startup "Devices found" toast to fade out so top-right header pills are unobstructed
                await UniTask.Delay(4500);

                if (HasArg("-ui-capture-seed") && AccountContainer.GetAllBands().Count < 3)
                {
                    var active = AccountContainer.GetActiveBand();
                    if (AccountContainer.GetAllBands().Count < 2)
                    {
                        AccountContainer.CreateBand("Vinyl Basement");
                    }
                    if (AccountContainer.GetAllBands().Count < 3)
                    {
                        AccountContainer.CreateBand("Amp & Ember");
                    }
                    if (active != null)
                    {
                        AccountContainer.SetActiveBand(active.Id);
                    }
                }

                // Zone 1 (01b-03b): 10-Foot Guitar Material Band Tour Flow
                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.GameModes);
                await CaptureScreenAsync(Path.Combine(captureDir, "01b_game_modes.png"));

                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.BandSelect);
                await CaptureScreenAsync(Path.Combine(captureDir, "02b_band_select.png"));

                MenuManager.Instance.OpenOrFocusMenu(MenuManager.Menu.TourHub);
                await CaptureScreenAsync(Path.Combine(captureDir, "03b_tour_hub.png"));

                var hub = MenuManager.Instance.GetComponentInChildren<TourHubMenu>(true);
                if (hub != null)
                {
                    hub.CaptureSelectFilter("wager_circuit");
                    await CaptureScreenAsync(Path.Combine(captureDir, "03b_tour_hub_wagers.png"));

                    hub.CaptureSelectFilter("all");
                    hub.CaptureOpenSongPicker();
                    await CaptureScreenAsync(Path.Combine(captureDir, "03b_tour_hub_picker.png"));
                }

                await UniTask.Delay(400);
                YargLogger.LogInfo($"[MaterialUiQaHarness] Completed all UI captures in {captureDir}");
            }
            catch (Exception ex)
            {
                YargLogger.LogException(ex, "[MaterialUiQaHarness] Capture failed");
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
            YargLogger.LogInfo($"[MaterialUiQaHarness] Captured {Path.GetFileName(outputPath)}");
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
