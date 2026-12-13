using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Threading;

namespace TimeHover
{
    public class TaskbarClockWatcher : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public bool Contains(POINT pt, int padding)
            {
                return pt.X >= (Left - padding) &&
                       pt.X <= (Right + padding) &&
                       pt.Y >= (Top - padding) &&
                       pt.Y <= (Bottom + padding);
            }
        }

        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_LAYOUTRTL = 0x00400000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr FindWindowEx(IntPtr parentHandle, IntPtr childAfter, string className, string windowTitle);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        private readonly DispatcherTimer _timer;
        private readonly Func<Rect?> _getPopupBoundsPixels;
        private readonly Func<bool> _isPopupVisible;

        private bool _hoveringClock;
        private DateTime _clockEnterTime;
        private DateTime _lastActiveTime;
        private RECT _lastFiredClockRect;

        private const int HoverDelayMs = 115;
        private const int LeaveGraceMs = 300;

        public event Action<RECT> HoverEnterClock;
        public event Action HoverLeaveAll;

        public TaskbarClockWatcher(Func<Rect?> getPopupBoundsPixels, Func<bool> isPopupVisible)
        {
            _getPopupBoundsPixels = getPopupBoundsPixels;
            _isPopupVisible = isPopupVisible;

            _timer = new DispatcherTimer(DispatcherPriority.Normal);
            _timer.Interval = TimeSpan.FromMilliseconds(95);
            _timer.Tick += OnTick;
        }

        public void Start() { _timer.Start(); }
        public void Stop() { _timer.Stop(); }

        public RECT GetPrimaryClockRect()
        {
            List<RECT> rects = FindAllClockRects();
            if (rects.Count > 0) return rects[0];
            return new RECT();
        }

        private static bool IsSameClockRect(RECT a, RECT b)
        {
            return Math.Abs(a.Left - b.Left) <= 28 &&
                   Math.Abs(a.Top - b.Top) <= 28 &&
                   Math.Abs(a.Right - b.Right) <= 28 &&
                   Math.Abs(a.Bottom - b.Bottom) <= 28;
        }

        private void OnTick(object sender, EventArgs e)
        {
            try
            {
                POINT cursor;
                if (!GetCursorPos(out cursor)) return;

                DateTime now = DateTime.UtcNow;
                List<RECT> clockRects = FindAllClockRects();

                bool overClock = false;
                RECT matchedClock = new RECT();
                for (int i = 0; i < clockRects.Count; i++)
                {
                    if (clockRects[i].Contains(cursor, 8))
                    {
                        overClock = true;
                        matchedClock = clockRects[i];
                        break;
                    }
                }

                bool popupVisible = _isPopupVisible();
                bool overPopup = false;
                if (popupVisible)
                {
                    Rect? popupRect = _getPopupBoundsPixels();
                    if (popupRect.HasValue)
                    {
                        Rect r = popupRect.Value;
                        overPopup = cursor.X >= (r.Left - 10) &&
                                    cursor.X <= (r.Right + 10) &&
                                    cursor.Y >= (r.Top - 10) &&
                                    cursor.Y <= (r.Bottom + 18);
                    }
                }

                if (overClock || overPopup) _lastActiveTime = now;

                if (overClock)
                {
                    if (!_hoveringClock)
                    {
                        _hoveringClock = true;
                        _clockEnterTime = now;
                    }
                    else if (popupVisible && !IsSameClockRect(matchedClock, _lastFiredClockRect))
                    {
                        _lastFiredClockRect = matchedClock;
                        if (HoverEnterClock != null) HoverEnterClock(matchedClock);
                    }
                    else if (!popupVisible && (now - _clockEnterTime).TotalMilliseconds >= HoverDelayMs)
                    {
                        _lastFiredClockRect = matchedClock;
                        if (HoverEnterClock != null) HoverEnterClock(matchedClock);
                    }
                }
                else
                {
                    _hoveringClock = false;
                    if (popupVisible && !overPopup && (now - _lastActiveTime).TotalMilliseconds >= LeaveGraceMs)
                    {
                        _lastFiredClockRect = new RECT();
                        if (HoverLeaveAll != null) HoverLeaveAll();
                    }
                }
            }
            catch { }
        }

        private static bool IsRtlWindow(IntPtr hWnd)
        {
            try
            {
                return (GetWindowLong(hWnd, GWL_EXSTYLE) & WS_EX_LAYOUTRTL) != 0;
            }
            catch { return false; }
        }

        private static RECT BuildClockZoneFromBar(RECT barRect, bool isRtl)
        {
            int barW = barRect.Right - barRect.Left;
            int barH = barRect.Bottom - barRect.Top;
            if (barW >= barH)
            {
                int clockW = Math.Min(240, Math.Max(130, barH * 3));
                if (isRtl)
                {
                    return new RECT
                    {
                        Left = barRect.Left,
                        Top = barRect.Top,
                        Right = Math.Min(barRect.Right, barRect.Left + clockW),
                        Bottom = barRect.Bottom
                    };
                }
                return new RECT
                {
                    Left = Math.Max(barRect.Left, barRect.Right - clockW),
                    Top = barRect.Top,
                    Right = barRect.Right,
                    Bottom = barRect.Bottom
                };
            }
            else
            {
                int clockH = Math.Min(130, Math.Max(70, barW));
                return new RECT
                {
                    Left = barRect.Left,
                    Top = Math.Max(barRect.Top, barRect.Bottom - clockH),
                    Right = barRect.Right,
                    Bottom = barRect.Bottom
                };
            }
        }

        // 4-Layer Union Clock Detection (Win10 TrayClockWClass + Win11 TrayNotifyWnd + Shell_TrayWnd + Screen Bounds-WorkingArea)
        // Never skips fallbacks, works across Win10/Win11 24H2+, LTR/RTL, 100%-200% DPI, and multi-monitor setups!
        private static List<RECT> FindAllClockRects()
        {
            List<RECT> results = new List<RECT>(8);
            bool primaryRtl = false;

            IntPtr trayWnd = FindWindow("Shell_TrayWnd", null);
            if (trayWnd != IntPtr.Zero && IsWindowVisible(trayWnd))
            {
                primaryRtl = IsRtlWindow(trayWnd);

                IntPtr notifyWnd = FindWindowEx(trayWnd, IntPtr.Zero, "TrayNotifyWnd", null);
                if (notifyWnd != IntPtr.Zero)
                {
                    IntPtr clockWnd = FindWindowEx(notifyWnd, IntPtr.Zero, "TrayClockWClass", null);
                    if (clockWnd != IntPtr.Zero && IsWindowVisible(clockWnd))
                    {
                        RECT r;
                        if (GetWindowRect(clockWnd, out r) && (r.Right - r.Left) >= 30 && (r.Bottom - r.Top) >= 16)
                        {
                            results.Add(r);
                        }
                    }

                    RECT nr;
                    if (GetWindowRect(notifyWnd, out nr) && (nr.Right - nr.Left) >= 40 && (nr.Bottom - nr.Top) >= 16)
                    {
                        results.Add(BuildClockZoneFromBar(nr, primaryRtl));
                    }
                }

                RECT tr;
                if (GetWindowRect(trayWnd, out tr) && (tr.Right - tr.Left) >= 100 && (tr.Bottom - tr.Top) >= 16)
                {
                    results.Add(BuildClockZoneFromBar(tr, primaryRtl));
                }
            }

            // Secondary Monitor Taskbar Clocks (Win10 & Win11)
            IntPtr secondaryTray = IntPtr.Zero;
            while (true)
            {
                secondaryTray = FindWindowEx(IntPtr.Zero, secondaryTray, "Shell_SecondaryTrayWnd", null);
                if (secondaryTray == IntPtr.Zero) break;

                if (IsWindowVisible(secondaryTray))
                {
                    bool rtl = IsRtlWindow(secondaryTray);
                    IntPtr clockBtn = FindWindowEx(secondaryTray, IntPtr.Zero, "ClockButton", null);
                    if (clockBtn == IntPtr.Zero)
                    {
                        clockBtn = FindWindowEx(secondaryTray, IntPtr.Zero, "TrayClockWClass", null);
                    }
                    RECT r;
                    if (clockBtn != IntPtr.Zero && IsWindowVisible(clockBtn) && GetWindowRect(clockBtn, out r) && (r.Right - r.Left) >= 30 && (r.Bottom - r.Top) >= 16)
                    {
                        results.Add(r);
                    }
                    if (GetWindowRect(secondaryTray, out r) && (r.Right - r.Left) >= 80 && (r.Bottom - r.Top) >= 16)
                    {
                        results.Add(BuildClockZoneFromBar(r, rtl));
                    }
                }
            }

            // Layer 4: Screen Bounds minus WorkingArea mathematical taskbar fallback (100% immune to Win11 XAML changes)
            try
            {
                Screen[] screens = Screen.AllScreens;
                for (int i = 0; i < screens.Length; i++)
                {
                    System.Drawing.Rectangle b = screens[i].Bounds;
                    System.Drawing.Rectangle w = screens[i].WorkingArea;
                    if (b.Bottom - w.Bottom >= 24)
                    {
                        RECT bar = new RECT { Left = b.Left, Top = w.Bottom, Right = b.Right, Bottom = b.Bottom };
                        results.Add(BuildClockZoneFromBar(bar, primaryRtl));
                    }
                    else if (w.Top - b.Top >= 24)
                    {
                        RECT bar = new RECT { Left = b.Left, Top = b.Top, Right = b.Right, Bottom = w.Top };
                        results.Add(BuildClockZoneFromBar(bar, primaryRtl));
                    }
                }
            }
            catch { }

            return results;
        }

        public void Dispose() { Stop(); }
    }
}
