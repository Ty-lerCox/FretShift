#nullable enable
using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace YARG.UI.Material10Ft
{
    /// <summary>
    /// FretShift AAA UI v3 runtime branding helper:
    /// - Sets the visible Windows window title to "FretShift - A YARG Fork" without altering
    ///   Unity's productName (keeping PersistentDataPath safely pinned to YARC/YARG).
    /// - Loads cached high-DPI sprites for the FretShift mark and compact wordmark from Resources.
    /// </summary>
    public static class FretShiftBranding
    {
        public const string DISPLAY_NAME = "FretShift";
        public const string LINEAGE_SUBTITLE = "Real Guitar 22 · Runtime Transpose Ready";
        public const string WINDOW_TITLE = "FretShift - A YARG Fork";
        public static string FooterAttribution => $"FretShift {MaterialTokens.MidDot()} A YARG Fork";

        private static Sprite? _markSprite;
        private static Sprite? _compactLogoSprite;
        private static bool _markLoaded;
        private static bool _compactLoaded;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool SetWindowTextW(IntPtr hWnd, string lpString);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void ApplyWindowsTitle()
        {
            try
            {
                uint myPid = GetCurrentProcessId();
                IntPtr target = IntPtr.Zero;
                EnumWindows((hWnd, _) =>
                {
                    if (!IsWindowVisible(hWnd)) return true;
                    GetWindowThreadProcessId(hWnd, out uint pid);
                    if (pid == myPid)
                    {
                        target = hWnd;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);

                if (target == IntPtr.Zero)
                {
                    target = GetActiveWindow();
                }

                if (target != IntPtr.Zero)
                {
                    SetWindowTextW(target, WINDOW_TITLE);
                }
            }
            catch
            {
                // Ignore window title errors in headless/sandbox environments
            }
        }
#endif

        public static Sprite? GetMarkSprite()
        {
            if (!_markLoaded)
            {
                _markLoaded = true;
                var tex = V3AssetCache.LoadHighDpiResourceTexture("UI_V3/Brand/fretshift_mark_gold_512")
                    ?? Resources.Load<Texture2D>("FretShift/FretShift_Mark");
                if (tex != null)
                {
                    V3AssetCache.ApplyHighDpiSampling(tex);
                    _markSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                }
            }
            return _markSprite;
        }

        public static Sprite? GetCompactLogoSprite()
        {
            if (!_compactLoaded)
            {
                _compactLoaded = true;
                var tex = Resources.Load<Texture2D>("FretShift/FretShift_Logo_Compact");
                if (tex != null)
                {
                    V3AssetCache.ApplyHighDpiSampling(tex);
                    _compactLogoSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                }
            }
            return _compactLogoSprite;
        }
    }
}
