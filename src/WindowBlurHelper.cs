using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace TimeHover
{
    public static class WindowBlurHelper
    {
        private enum AccentState
        {
            ACCENT_DISABLED = 0,
            ACCENT_ENABLE_BLURBEHIND = 3,
            ACCENT_ENABLE_ACRYLICBLURBEHIND = 4
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public AccentState AccentState;
            public int AccentFlags;
            public uint GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN32_RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WIN32_POINT
        {
            public int X;
            public int Y;
        }

        private const int WCA_ACCENT_POLICY = 19;
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private const int LOGPIXELSX = 88;
        private const int LOGPIXELSY = 90;
        private const uint MONITOR_DEFAULTTONEAREST = 2;
        private const int MDT_EFFECTIVE_DPI = 0;

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out WIN32_RECT lpRect);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll")]
        private static extern int GetDeviceCaps(IntPtr hdc, int nIndex);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromPoint(WIN32_POINT pt, uint dwFlags);

        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        public static void GetSystemDpiScale(out double dpiX, out double dpiY)
        {
            dpiX = 1.0;
            dpiY = 1.0;
            IntPtr hdc = IntPtr.Zero;
            try
            {
                hdc = GetDC(IntPtr.Zero);
                if (hdc != IntPtr.Zero)
                {
                    int x = GetDeviceCaps(hdc, LOGPIXELSX);
                    int y = GetDeviceCaps(hdc, LOGPIXELSY);
                    if (x > 0) dpiX = x / 96.0;
                    if (y > 0) dpiY = y / 96.0;
                }
            }
            catch { }
            finally
            {
                if (hdc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, hdc);
            }
        }

        // Exact Per-Monitor DPI scale for the monitor containing physical screen point (x, y)
        public static void GetMonitorDpiForPoint(int x, int y, out double dpiX, out double dpiY)
        {
            try
            {
                WIN32_POINT pt = new WIN32_POINT { X = x, Y = y };
                IntPtr hMon = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
                if (hMon != IntPtr.Zero)
                {
                    uint dx = 96;
                    uint dy = 96;
                    int hr = GetDpiForMonitor(hMon, MDT_EFFECTIVE_DPI, out dx, out dy);
                    if (hr == 0 && dx > 0 && dy > 0)
                    {
                        dpiX = dx / 96.0;
                        dpiY = dy / 96.0;
                        return;
                    }
                }
            }
            catch { }

            GetSystemDpiScale(out dpiX, out dpiY);
        }

        public static bool TryGetWindowRectPixels(Window window, out Rect rect)
        {
            rect = Rect.Empty;
            if (window == null) return false;
            try
            {
                WindowInteropHelper helper = new WindowInteropHelper(window);
                if (helper.Handle == IntPtr.Zero) return false;
                WIN32_RECT r;
                if (!GetWindowRect(helper.Handle, out r)) return false;
                if (r.Right <= r.Left || r.Bottom <= r.Top) return false;
                rect = new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void SetNonActivatingMode(Window window, bool nonActivating)
        {
            WindowInteropHelper helper = new WindowInteropHelper(window);
            if (helper.Handle == IntPtr.Zero) return;

            int exStyle = GetWindowLong(helper.Handle, GWL_EXSTYLE);
            exStyle |= WS_EX_TOOLWINDOW;
            if (nonActivating)
            {
                exStyle |= WS_EX_NOACTIVATE;
            }
            else
            {
                exStyle &= ~WS_EX_NOACTIVATE;
            }
            SetWindowLong(helper.Handle, GWL_EXSTYLE, exStyle);
        }

        public static void SetAcrylicBlur(Window window, bool enabled, uint abgrTintColor)
        {
            try
            {
                WindowInteropHelper helper = new WindowInteropHelper(window);
                if (helper.Handle == IntPtr.Zero) return;

                AccentPolicy accent = new AccentPolicy();
                accent.AccentState = enabled ? AccentState.ACCENT_ENABLE_ACRYLICBLURBEHIND : AccentState.ACCENT_DISABLED;
                accent.AccentFlags = enabled ? 2 : 0;
                accent.GradientColor = enabled ? abgrTintColor : 0;

                int size = Marshal.SizeOf(accent);
                IntPtr ptr = Marshal.AllocHGlobal(size);
                try
                {
                    Marshal.StructureToPtr(accent, ptr, false);
                    WindowCompositionAttributeData data = new WindowCompositionAttributeData();
                    data.Attribute = WCA_ACCENT_POLICY;
                    data.SizeOfData = size;
                    data.Data = ptr;
                    SetWindowCompositionAttribute(helper.Handle, ref data);
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }
            }
            catch { }
        }
    }
}
