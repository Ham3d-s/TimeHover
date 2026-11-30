using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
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

        private readonly DispatcherTimer _timer;
        private readonly Func<Rect?> _getPopupBoundsPixels;
        private readonly Func<bool> _isPopupVisible;

        private bool _hoveringClock;
        private DateTime _clockEnterTime;
        private DateTime _lastActiveTime;
        private RECT _lastFiredClockRect;

        private const int HoverDelayMs = 140;
        private const int LeaveGraceMs = 280;

        public event Action<RECT> HoverEnterClock;
        public event Action HoverLeaveAll;

        public TaskbarClockWatcher(Func<Rect?> getPopupBoundsPixels, Func<bool> isPopupVisible)
        {
            _getPopupBoundsPixels = getPopupBoundsPixels;
            _isPopupVisible = isPopupVisible;

            _timer = new DispatcherTimer(DispatcherPriority.Background);
            _timer.Interval = TimeSpan.FromMilliseconds(110);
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
            return Math.Abs(a.Left - b.Left) <= 24 &&
                   Math.Abs(a.Top - b.Top) <= 24 &&
                   Math.Abs(a.Right - b.Right) <= 24 &&
                   Math.Abs(a.Bottom - b.Bottom) <= 24;
        }

        private void OnTick(object sender, EventArgs e)
        {
            POINT cursor;
            if (!GetCursorPos(out cursor)) return;

            DateTime now = DateTime.UtcNow;
            List<RECT> clockRects = FindAllClockRects();

            bool overClock = false;
            RECT matchedClock = new RECT();
            for (int i = 0; i < clockRects.Count; i++)
            {
                if (clockRects[i].Contains(cursor, 3))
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
                    overPopup = cursor.X >= (r.Left - 8) &&
                                cursor.X <= (r.Right + 8) &&
                                cursor.Y >= (r.Top - 8) &&
                                cursor.Y <= (r.Bottom + 14);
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
                    // User moved directly to a clock on another monitor while popup was visible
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

        private static RECT BuildTrailingClockFallback(RECT barRect)
        {
            int barW = barRect.Right - barRect.Left;
            int barH = barRect.Bottom - barRect.Top;
            if (barW >= barH)
            {
                // Horizontal taskbar (bottom or top): scale clock zone width with taskbar height/DPI
                int clockW = Math.Min(180, Math.Max(96, barH * 2 + 16));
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
                // Vertical taskbar (left or right)
                int clockH = Math.Min(120, Math.Max(64, barW));
                return new RECT
                {
                    Left = barRect.Left,
                    Top = Math.Max(barRect.Top, barRect.Bottom - clockH),
                    Right = barRect.Right,
                    Bottom = barRect.Bottom
                };
            }
        }

        // Supports BOTH Windows 10 (TrayClockWClass) AND Windows 11 (XAML TrayNotifyWnd clock zone)
        private static List<RECT> FindAllClockRects()
        {
            List<RECT> results = new List<RECT>(4);

            IntPtr trayWnd = FindWindow("Shell_TrayWnd", null);
            if (trayWnd != IntPtr.Zero && IsWindowVisible(trayWnd))
            {
                IntPtr notifyWnd = FindWindowEx(trayWnd, IntPtr.Zero, "TrayNotifyWnd", null);
                bool foundWin10Clock = false;

                if (notifyWnd != IntPtr.Zero)
                {
                    IntPtr clockWnd = FindWindowEx(notifyWnd, IntPtr.Zero, "TrayClockWClass", null);
                    if (clockWnd != IntPtr.Zero)
                    {
                        RECT r;
                        if (GetWindowRect(clockWnd, out r) && (r.Right > r.Left) && (r.Bottom > r.Top))
                        {
                            results.Add(r);
                            foundWin10Clock = true;
                        }
                    }

                    // Windows 11 fallback: XAML clock sits in the trailing zone of TrayNotifyWnd
                    if (!foundWin10Clock)
                    {
                        RECT nr;
                        if (GetWindowRect(notifyWnd, out nr) && (nr.Right > nr.Left) && (nr.Bottom > nr.Top))
                        {
                            results.Add(BuildTrailingClockFallback(nr));
                            foundWin10Clock = true;
                        }
                    }
                }

                // Final fallback if TrayNotifyWnd is hidden on newer Win11 builds: trailing zone of Shell_TrayWnd
                if (!foundWin10Clock)
                {
                    RECT tr;
                    if (GetWindowRect(trayWnd, out tr) && (tr.Right > tr.Left) && (tr.Bottom > tr.Top))
                    {
                        results.Add(BuildTrailingClockFallback(tr));
                    }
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
                    IntPtr clockBtn = FindWindowEx(secondaryTray, IntPtr.Zero, "ClockButton", null);
                    if (clockBtn == IntPtr.Zero)
                    {
                        clockBtn = FindWindowEx(secondaryTray, IntPtr.Zero, "TrayClockWClass", null);
                    }
                    RECT r;
                    if (clockBtn != IntPtr.Zero && GetWindowRect(clockBtn, out r) && (r.Right > r.Left) && (r.Bottom > r.Top))
                    {
                        results.Add(r);
                    }
                    else if (GetWindowRect(secondaryTray, out r) && (r.Right > r.Left) && (r.Bottom > r.Top))
                    {
                        results.Add(BuildTrailingClockFallback(r));
                    }
                }
            }

            return results;
        }

        public void Dispose() { Stop(); }
    }
}
