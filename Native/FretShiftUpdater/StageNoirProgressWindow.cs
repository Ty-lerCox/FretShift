#nullable enable
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace FretShiftUpdater
{
    /// <summary>
    /// Borderless dark Stage Noir (#151417 + #F5BC4E Studio Gold) 420x130px Win32 GDI progress card.
    /// Zero WinForms/WPF dependencies, NativeAOT safe, double-buffered, and DPI-scaled.
    /// </summary>
    internal sealed class StageNoirProgressWindow : IDisposable
    {
        private const int BASE_WIDTH = 420;
        private const int BASE_HEIGHT = 130;

        private const uint WS_POPUP = 0x80000000;
        private const uint WS_VISIBLE = 0x10000000;
        private const uint WS_EX_TOPMOST = 0x00000008;
        private const uint WS_EX_TOOLWINDOW = 0x00000080;

        private const uint WM_DESTROY = 0x0002;
        private const uint WM_PAINT = 0x000F;
        private const uint WM_ERASEBKGND = 0x0014;
        private const uint WM_CLOSE = 0x0010;
        private const uint WM_APP_REFRESH = 0x8001;

        private const int SM_CXSCREEN = 0;
        private const int SM_CYSCREEN = 1;
        private const int TRANSPARENT = 1;
        private const uint DT_LEFT = 0x00000000;
        private const uint DT_RIGHT = 0x00000002;
        private const uint DT_VCENTER = 0x00000004;
        private const uint DT_SINGLELINE = 0x00000020;
        private const uint DT_END_ELLIPSIS = 0x00008000;
        private const uint DT_NOPREFIX = 0x00000800;
        private const uint SRCCOPY = 0x00CC0020;
        private const int CLEARTYPE_QUALITY = 5;
        private const int FW_SEMIBOLD = 600;
        private const int FW_BOLD = 700;
        private const int DEFAULT_CHARSET = 1;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        // Win32 COLORREF is 0x00BBGGRR
        private static readonly uint ColSurface = Rgb(21, 20, 23);       // #151417
        private static readonly uint ColBorder = Rgb(56, 54, 62);        // #38363E
        private static readonly uint ColTrack = Rgb(45, 43, 50);         // #2D2B32
        private static readonly uint ColGold = Rgb(245, 188, 78);        // #F5BC4E
        private static readonly uint ColGoldBadgeBg = Rgb(63, 46, 13);   // #3F2E0D
        private static readonly uint ColAlabaster = Rgb(246, 243, 236);  // #F6F3EC
        private static readonly uint ColMuted = Rgb(184, 178, 168);      // #B8B2A8
        private static readonly uint ColCrimson = Rgb(242, 109, 99);     // #F26D63

        private static uint Rgb(byte r, byte g, byte b) => (uint) (r | (g << 8) | (b << 16));

        private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct WNDCLASSEXW
        {
            public uint cbSize;
            public uint style;
            public IntPtr lpfnWndProc;
            public int cbClsExtra;
            public int cbWndExtra;
            public IntPtr hInstance;
            public IntPtr hIcon;
            public IntPtr hCursor;
            public IntPtr hbrBackground;
            public IntPtr lpszMenuName;
            public string lpszClassName;
            public IntPtr hIconSm;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public IntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public int pt_x;
            public int pt_y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PAINTSTRUCT
        {
            public IntPtr hdc;
            public int fErase;
            public RECT rcPaint;
            public int fRestore;
            public int fIncUpdate;
            public unsafe fixed byte rgbReserved[32];
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetModuleHandleW(string? lpModuleName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern ushort RegisterClassExW(ref WNDCLASSEXW lpwcx);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateWindowExW(
            uint dwExStyle,
            string lpClassName,
            string lpWindowName,
            uint dwStyle,
            int x,
            int y,
            int nWidth,
            int nHeight,
            IntPtr hWndParent,
            IntPtr hMenu,
            IntPtr hInstance,
            IntPtr lpParam);

        [DllImport("user32.dll")]
        private static extern IntPtr DefWindowProcW(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern int GetMessageW(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessageW(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern bool PostMessageW(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern void PostQuitMessage(int nExitCode);

        [DllImport("user32.dll")]
        private static extern bool DestroyWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool InvalidateRect(IntPtr hWnd, IntPtr lpRect, bool bErase);

        [DllImport("user32.dll")]
        private static extern IntPtr BeginPaint(IntPtr hWnd, out PAINTSTRUCT lpPaint);

        [DllImport("user32.dll")]
        private static extern bool EndPaint(IntPtr hWnd, ref PAINTSTRUCT lpPaint);

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int nIndex);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();

        [DllImport("user32.dll")]
        private static extern int FillRect(IntPtr hDC, ref RECT lprc, IntPtr hbr);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int DrawTextW(IntPtr hdc, string lpchText, int cchText, ref RECT lprc, uint format);

        [DllImport("user32.dll")]
        private static extern IntPtr LoadCursorW(IntPtr hInstance, IntPtr lpCursorName);

        [DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool bRedraw);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int cx, int cy);

        [DllImport("gdi32.dll")]
        private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr ho);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr hdc, int x, int y, int cx, int cy, IntPtr hdcSrc, int x1, int y1, uint rop);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateSolidBrush(uint color);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreatePen(int iStyle, int cWidth, uint color);

        [DllImport("gdi32.dll")]
        private static extern bool RoundRect(IntPtr hdc, int left, int top, int right, int bottom, int width, int height);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int x1, int y1, int x2, int y2, int w, int h);

        [DllImport("gdi32.dll")]
        private static extern int SetBkMode(IntPtr hdc, int mode);

        [DllImport("gdi32.dll")]
        private static extern uint SetTextColor(IntPtr hdc, uint color);

        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateFontW(
            int cHeight,
            int cWidth,
            int cEscapement,
            int cOrientation,
            int cWeight,
            uint bItalic,
            uint bUnderline,
            uint bStrikeOut,
            uint iCharSet,
            uint iOutPrecision,
            uint iClipPrecision,
            uint iQuality,
            uint iPitchAndFamily,
            string pszFaceName);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

        private readonly object _lock = new object();
        private readonly bool _headless;
        private readonly ManualResetEventSlim _readyEvent = new ManualResetEventSlim(false);
        private Thread? _uiThread;
        private WndProcDelegate? _wndProcPin;
        private IntPtr _hwnd;
        private double _scale = 1.0;

        private string _title;
        private string _status;
        private double _fraction;
        private bool _isError;
        private bool _disposed;

        public StageNoirProgressWindow(string targetVersion, bool headless)
        {
            _title = $"Updating FretShift to v{targetVersion}...";
            _status = "Waiting for FretShift to close...";
            _fraction = 0.04;
            _headless = headless;

            if (!_headless)
            {
                _uiThread = new Thread(RunUiLoop)
                {
                    IsBackground = true,
                    Name = "FretShiftUpdaterUI",
                };
                _uiThread.Start();
                _readyEvent.Wait(TimeSpan.FromMilliseconds(1500));
            }
        }

        public void Report(string status, double fraction, bool isError = false)
        {
            lock (_lock)
            {
                _status = status;
                _fraction = Math.Clamp(fraction, 0.0, 1.0);
                _isError = isError;
            }

            IntPtr hwnd = _hwnd;
            if (hwnd != IntPtr.Zero)
            {
                PostMessageW(hwnd, WM_APP_REFRESH, IntPtr.Zero, IntPtr.Zero);
            }
        }

        private void RunUiLoop()
        {
            try
            {
                uint dpi = 96;
                try
                {
                    uint sysDpi = GetDpiForSystem();
                    if (sysDpi >= 96 && sysDpi <= 480)
                    {
                        dpi = sysDpi;
                    }
                }
                catch
                {
                    // Older Windows fallback
                }

                _scale = dpi / 96.0;
                int width = S(BASE_WIDTH);
                int height = S(BASE_HEIGHT);

                int screenW = Math.Max(width, GetSystemMetrics(SM_CXSCREEN));
                int screenH = Math.Max(height, GetSystemMetrics(SM_CYSCREEN));
                int posX = (screenW - width) / 2;
                int posY = (screenH - height) / 2;

                IntPtr hInstance = GetModuleHandleW(null);
                string className = "FretShiftStageNoirUpdater_" + Environment.ProcessId;
                _wndProcPin = WndProc;

                var wc = new WNDCLASSEXW
                {
                    cbSize = (uint) Marshal.SizeOf<WNDCLASSEXW>(),
                    style = 0x0003, // CS_HREDRAW | CS_VREDRAW
                    lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcPin),
                    hInstance = hInstance,
                    hCursor = LoadCursorW(IntPtr.Zero, (IntPtr) 32512), // IDC_ARROW
                    lpszClassName = className,
                };

                RegisterClassExW(ref wc);

                _hwnd = CreateWindowExW(
                    WS_EX_TOPMOST | WS_EX_TOOLWINDOW,
                    className,
                    "FretShift Updater",
                    WS_POPUP | WS_VISIBLE,
                    posX,
                    posY,
                    width,
                    height,
                    IntPtr.Zero,
                    IntPtr.Zero,
                    hInstance,
                    IntPtr.Zero);

                if (_hwnd != IntPtr.Zero)
                {
                    try
                    {
                        int pref = DWMWCP_ROUND;
                        int hr = DwmSetWindowAttribute(_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref pref, sizeof(int));
                        if (hr != 0)
                        {
                            IntPtr rgn = CreateRoundRectRgn(0, 0, width + 1, height + 1, S(24), S(24));
                            if (rgn != IntPtr.Zero)
                            {
                                SetWindowRgn(_hwnd, rgn, true);
                            }
                        }
                    }
                    catch
                    {
                        IntPtr rgn = CreateRoundRectRgn(0, 0, width + 1, height + 1, S(24), S(24));
                        if (rgn != IntPtr.Zero)
                        {
                            SetWindowRgn(_hwnd, rgn, true);
                        }
                    }
                }
            }
            catch
            {
                _hwnd = IntPtr.Zero;
            }
            finally
            {
                _readyEvent.Set();
            }

            if (_hwnd == IntPtr.Zero)
            {
                return;
            }

            while (GetMessageW(out MSG msg, IntPtr.Zero, 0, 0) > 0)
            {
                TranslateMessage(ref msg);
                DispatchMessageW(ref msg);
            }
        }

        private int S(int px) => Math.Max(1, (int) Math.Round(px * _scale));

        private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
        {
            switch (msg)
            {
                case WM_ERASEBKGND:
                    return (IntPtr) 1;

                case WM_APP_REFRESH:
                    InvalidateRect(hWnd, IntPtr.Zero, false);
                    return IntPtr.Zero;

                case WM_PAINT:
                    PaintCard(hWnd);
                    return IntPtr.Zero;

                case WM_CLOSE:
                    DestroyWindow(hWnd);
                    return IntPtr.Zero;

                case WM_DESTROY:
                    PostQuitMessage(0);
                    return IntPtr.Zero;
            }

            return DefWindowProcW(hWnd, msg, wParam, lParam);
        }

        private void PaintCard(IntPtr hWnd)
        {
            IntPtr hdc = BeginPaint(hWnd, out PAINTSTRUCT ps);
            if (hdc == IntPtr.Zero)
            {
                return;
            }

            try
            {
                GetClientRect(hWnd, out RECT rc);
                int w = Math.Max(1, rc.Right - rc.Left);
                int h = Math.Max(1, rc.Bottom - rc.Top);

                IntPtr memDc = CreateCompatibleDC(hdc);
                IntPtr memBmp = CreateCompatibleBitmap(hdc, w, h);
                IntPtr oldBmp = SelectObject(memDc, memBmp);

                try
                {
                    string title;
                    string status;
                    double frac;
                    bool isError;
                    lock (_lock)
                    {
                        title = _title;
                        status = _status;
                        frac = _fraction;
                        isError = _isError;
                    }

                    // 1. Background + Subtle Border
                    IntPtr bgBrush = CreateSolidBrush(ColSurface);
                    IntPtr borderPen = CreatePen(0, S(1), ColBorder);
                    IntPtr oldBrush = SelectObject(memDc, bgBrush);
                    IntPtr oldPen = SelectObject(memDc, borderPen);
                    FillRect(memDc, ref rc, bgBrush);
                    RoundRect(memDc, 0, 0, w, h, S(20), S(20));
                    SelectObject(memDc, oldPen);
                    SelectObject(memDc, oldBrush);
                    DeleteObject(borderPen);
                    DeleteObject(bgBrush);

                    SetBkMode(memDc, TRANSPARENT);

                    int padX = S(24);
                    uint accentCol = isError ? ColCrimson : ColGold;

                    // 2. Eyebrow Pill
                    IntPtr pillBrush = CreateSolidBrush(ColGoldBadgeBg);
                    IntPtr pillPen = CreatePen(0, 1, ColGoldBadgeBg);
                    oldBrush = SelectObject(memDc, pillBrush);
                    oldPen = SelectObject(memDc, pillPen);
                    RoundRect(memDc, padX, S(18), padX + S(114), S(38), S(10), S(10));
                    SelectObject(memDc, oldPen);
                    SelectObject(memDc, oldBrush);
                    DeleteObject(pillPen);
                    DeleteObject(pillBrush);

                    IntPtr fontEyebrow = CreateFontW(-S(11), 0, 0, 0, FW_BOLD, 0, 0, 0, DEFAULT_CHARSET, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
                    IntPtr oldFont = SelectObject(memDc, fontEyebrow);
                    SetTextColor(memDc, accentCol);
                    var eyeRc = new RECT { Left = padX + S(10), Top = S(18), Right = padX + S(110), Bottom = S(38) };
                    DrawTextW(memDc, "FRETSHIFT", -1, ref eyeRc, DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);
                    SelectObject(memDc, oldFont);
                    DeleteObject(fontEyebrow);

                    // 3. Title + Percentage
                    IntPtr fontTitle = CreateFontW(-S(17), 0, 0, 0, FW_BOLD, 0, 0, 0, DEFAULT_CHARSET, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
                    oldFont = SelectObject(memDc, fontTitle);
                    SetTextColor(memDc, ColAlabaster);
                    var titleRc = new RECT { Left = padX, Top = S(44), Right = w - padX - S(52), Bottom = S(70) };
                    DrawTextW(memDc, title, -1, ref titleRc, DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_END_ELLIPSIS | DT_NOPREFIX);

                    SetTextColor(memDc, accentCol);
                    string pctText = $"{(int) Math.Round(frac * 100.0)}%";
                    var pctRc = new RECT { Left = w - padX - S(52), Top = S(44), Right = w - padX, Bottom = S(70) };
                    DrawTextW(memDc, pctText, -1, ref pctRc, DT_RIGHT | DT_VCENTER | DT_SINGLELINE | DT_NOPREFIX);
                    SelectObject(memDc, oldFont);
                    DeleteObject(fontTitle);

                    // 4. Status Line
                    IntPtr fontStatus = CreateFontW(-S(13), 0, 0, 0, FW_SEMIBOLD, 0, 0, 0, DEFAULT_CHARSET, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
                    oldFont = SelectObject(memDc, fontStatus);
                    SetTextColor(memDc, isError ? ColCrimson : ColMuted);
                    var statusRc = new RECT { Left = padX, Top = S(72), Right = w - padX, Bottom = S(94) };
                    DrawTextW(memDc, status, -1, ref statusRc, DT_LEFT | DT_VCENTER | DT_SINGLELINE | DT_END_ELLIPSIS | DT_NOPREFIX);
                    SelectObject(memDc, oldFont);
                    DeleteObject(fontStatus);

                    // 5. Rounded Progress Track + Studio Gold Fill
                    int barLeft = padX;
                    int barRight = w - padX;
                    int barTop = S(102);
                    int barBottom = S(110);
                    int barRadius = S(8);

                    IntPtr trackBrush = CreateSolidBrush(ColTrack);
                    IntPtr trackPen = CreatePen(0, 1, ColTrack);
                    oldBrush = SelectObject(memDc, trackBrush);
                    oldPen = SelectObject(memDc, trackPen);
                    RoundRect(memDc, barLeft, barTop, barRight, barBottom, barRadius, barRadius);
                    SelectObject(memDc, oldPen);
                    SelectObject(memDc, oldBrush);
                    DeleteObject(trackPen);
                    DeleteObject(trackBrush);

                    int barW = Math.Max(1, barRight - barLeft);
                    int fillW = (int) Math.Round(barW * Math.Clamp(frac, 0.0, 1.0));
                    if (fillW > 0)
                    {
                        fillW = Math.Max(barRadius, fillW);
                        IntPtr fillBrush = CreateSolidBrush(accentCol);
                        IntPtr fillPen = CreatePen(0, 1, accentCol);
                        oldBrush = SelectObject(memDc, fillBrush);
                        oldPen = SelectObject(memDc, fillPen);
                        RoundRect(memDc, barLeft, barTop, Math.Min(barRight, barLeft + fillW), barBottom, barRadius, barRadius);
                        SelectObject(memDc, oldPen);
                        SelectObject(memDc, oldBrush);
                        DeleteObject(fillPen);
                        DeleteObject(fillBrush);
                    }

                    BitBlt(hdc, 0, 0, w, h, memDc, 0, 0, SRCCOPY);
                }
                finally
                {
                    SelectObject(memDc, oldBmp);
                    DeleteObject(memBmp);
                    DeleteDC(memDc);
                }
            }
            finally
            {
                EndPaint(hWnd, ref ps);
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            IntPtr hwnd = Interlocked.Exchange(ref _hwnd, IntPtr.Zero);
            if (hwnd != IntPtr.Zero)
            {
                PostMessageW(hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }

            _uiThread?.Join(TimeSpan.FromMilliseconds(500));
            _readyEvent.Dispose();
        }
    }
}
