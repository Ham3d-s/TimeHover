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
                else if (!popupVisible && (now - _clockEnterTime).TotalMilliseconds >= HoverDelayMs)
                {
                    if (HoverEnterClock != null) HoverEnterClock(matchedClock);
                }
            }
            else
            {
                _hoveringClock = false;
                if (popupVisible && !overPopup && (now - _lastActiveTime).TotalMilliseconds >= LeaveGraceMs)
                {
                    if (HoverLeaveAll != null) HoverLeaveAll();
                }
            }
        }

        // Supports BOTH Windows 10 (TrayClockWClass) AND Windows 11 (XAML TrayNotifyWnd clock zone)
        private static List<RECT> FindAllClockRects()
        {
            List<RECT> results = new List<RECT>(2);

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

                    // Windows 11 fallback: XAML clock sits in the trailing ~96px of TrayNotifyWnd
                    if (!foundWin10Clock)
                    {
                        RECT nr;
                        if (GetWindowRect(notifyWnd, out nr) && (nr.Right > nr.Left) && (nr.Bottom > nr.Top))
                        {
                            RECT win11Clock = new RECT
                            {
                                Left = Math.Max(nr.Left, nr.Right - 96),
                                Top = nr.Top,
                                Right = nr.Right,
                                Bottom = nr.Bottom
                            };
                            results.Add(win11Clock);
                            foundWin10Clock = true;
                        }
                    }
                }

                // Final fallback if TrayNotifyWnd is hidden on newer Win11 builds: trailing 96px of Shell_TrayWnd
                if (!foundWin10Clock)
                {
                    RECT tr;
                    if (GetWindowRect(trayWnd, out tr) && (tr.Right > tr.Left) && (tr.Bottom > tr.Top))
                    {
                        results.Add(new RECT
                        {
                            Left = Math.Max(tr.Left, tr.Right - 96),
                            Top = tr.Top,
                            Right = tr.Right,
                            Bottom = tr.Bottom
                        });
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
                    RECT r;
                    if (clockBtn != IntPtr.Zero && GetWindowRect(clockBtn, out r) && (r.Right > r.Left) && (r.Bottom > r.Top))
                    {
                        results.Add(r);
                    }
                    else if (GetWindowRect(secondaryTray, out r) && (r.Right > r.Left) && (r.Bottom > r.Top))
                    {
                        results.Add(new RECT { Left = Math.Max(r.Left, r.Right - 96), Top = r.Top, Right = r.Right, Bottom = r.Bottom });
                    }
                }
            }

            return results;
        }

        public void Dispose() { Stop(); }
    }
}
