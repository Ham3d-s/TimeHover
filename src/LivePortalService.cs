using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace TimeHover
{
    // Pro Live DWM Window-Crop & Full-Window Portal (Picture-in-Picture Anything)
    // Features:
    //  1. Drag-to-crop ANY arbitrary region OR single-click ANY window for instant full-window PiP
    //  2. 60fps GPU-composited projection via dwmapi.dll DwmRegisterThumbnail (~0% CPU)
    //  3. Ghost Click-Through mode (mouse passes through + hover-fade, Alt temporarily unlocks)
    //  4. Compact Auto-Hide Header mode (pure borderless floating video/chart until mouse hovers top edge)
    //  5. One-click 4-Corner Smart Snap, Instant Frame Snapshot to Clipboard, Scroll-Wheel Aspect Zoom
    //  6. Self-Healing: Minimized-source restore prompt, Per-Monitor DPI live tracking, Auto-cleanup on close
    public class LivePortalManager : IDisposable
    {
        private const int WM_HOTKEY = 0x0312;
        private const int PortalHotkeyId = 0x5450; // 'TP'
        private const uint MOD_ALT = 0x0001;
        private const uint MOD_CONTROL = 0x0002;
        private const uint MOD_SHIFT = 0x0004;
        private const uint MOD_NOREPEAT = 0x4000;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        private readonly List<LivePortalWindow> _portals = new List<LivePortalWindow>();
        private PortalRegionSelectorWindow _selector;
        private HwndSource _hwndSource;
        private IntPtr _hwnd = IntPtr.Zero;
        private bool _hotkeyRegistered;
        private bool _disposed;

        public event Action HotkeyPressed;
        public event Action<int> ActiveCountChanged;

        public int ActiveCount { get { return _portals.Count; } }
        public bool IsHotkeyRegistered { get { return _hotkeyRegistered; } }

        public void RegisterHotkey(AppSettings settings)
        {
            try
            {
                if (_hwndSource == null)
                {
                    HwndSourceParameters p = new HwndSourceParameters("TimeHoverPortalHotkeySink");
                    p.Width = 0;
                    p.Height = 0;
                    p.WindowStyle = 0;
                    p.ParentWindow = new IntPtr(-3); // HWND_MESSAGE
                    _hwndSource = new HwndSource(p);
                    _hwndSource.AddHook(WndProc);
                    _hwnd = _hwndSource.Handle;
                }
                if (_hwnd == IntPtr.Zero) return;

                UnregisterHotkey();
                if (settings == null || !settings.PortalEnabled) return;
                string spec = settings.PortalHotkey;
                if (string.IsNullOrWhiteSpace(spec) || string.Equals(spec, "Off", StringComparison.OrdinalIgnoreCase)) return;

                uint mods;
                uint vk;
                ParseHotkeySpec(spec, out mods, out vk);
                _hotkeyRegistered = RegisterHotKey(_hwnd, PortalHotkeyId, mods | MOD_NOREPEAT, vk);
            }
            catch { _hotkeyRegistered = false; }
        }

        public void UnregisterHotkey()
        {
            try
            {
                if (_hotkeyRegistered && _hwnd != IntPtr.Zero)
                {
                    UnregisterHotKey(_hwnd, PortalHotkeyId);
                    _hotkeyRegistered = false;
                }
            }
            catch { }
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_HOTKEY && wParam.ToInt32() == PortalHotkeyId)
            {
                handled = true;
                if (HotkeyPressed != null) HotkeyPressed();
            }
            return IntPtr.Zero;
        }

        private static void ParseHotkeySpec(string spec, out uint mods, out uint vk)
        {
            string s = (spec ?? "Alt+P").Trim().ToUpperInvariant();
            if (s == "CTRL+SHIFT+P") { mods = MOD_CONTROL | MOD_SHIFT; vk = 0x50; return; }
            if (s == "ALT+SHIFT+P") { mods = MOD_ALT | MOD_SHIFT; vk = 0x50; return; }
            if (s == "CTRL+ALT+P") { mods = MOD_CONTROL | MOD_ALT; vk = 0x50; return; }
            mods = MOD_ALT;
            vk = 0x50; // 'P'
        }

        public void StartRegionSelection(string fontFamilyName)
        {
            if (_selector != null)
            {
                try { _selector.Close(); } catch { }
                _selector = null;
            }

            _selector = new PortalRegionSelectorWindow(fontFamilyName);
            _selector.RegionSelected += delegate (IntPtr targetHwnd, string title, DwmNative.RECT srcCrop, bool isFullWindow, double initialW, double initialH, Point screenTopLeftDip)
            {
                _selector = null;
                CreatePortal(targetHwnd, title, srcCrop, isFullWindow, initialW, initialH, screenTopLeftDip, fontFamilyName);
            };
            _selector.Closed += delegate { _selector = null; };
            _selector.Show();
            _selector.Activate();
        }

        private void CreatePortal(IntPtr targetHwnd, string title, DwmNative.RECT srcCrop, bool isFullWindow, double initialW, double initialH, Point screenTopLeftDip, string fontFamilyName)
        {
            LivePortalWindow portal = new LivePortalWindow(targetHwnd, title, srcCrop, isFullWindow, initialW, initialH, screenTopLeftDip, fontFamilyName);
            portal.Closed += delegate
            {
                _portals.Remove(portal);
                if (ActiveCountChanged != null) ActiveCountChanged(_portals.Count);
            };
            _portals.Add(portal);
            portal.Show();
            if (ActiveCountChanged != null) ActiveCountChanged(_portals.Count);
        }

        public void CloseAll()
        {
            LivePortalWindow[] copy = _portals.ToArray();
            for (int i = 0; i < copy.Length; i++)
            {
                try { copy[i].Close(); } catch { }
            }
            _portals.Clear();
            if (ActiveCountChanged != null) ActiveCountChanged(0);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            CloseAll();
            if (_selector != null)
            {
                try { _selector.Close(); } catch { }
                _selector = null;
            }
            UnregisterHotkey();
            if (_hwndSource != null)
            {
                try
                {
                    _hwndSource.RemoveHook(WndProc);
                    _hwndSource.Dispose();
                }
                catch { }
                _hwndSource = null;
                _hwnd = IntPtr.Zero;
            }
        }
    }

    internal static class DwmNative
    {
        public const int DWM_TNP_RECTDESTINATION = 0x00000001;
        public const int DWM_TNP_RECTSOURCE = 0x00000002;
        public const int DWM_TNP_OPACITY = 0x00000004;
        public const int DWM_TNP_VISIBLE = 0x00000008;
        public const int DWM_TNP_SOURCECLIENTAREAONLY = 0x00000010;
        public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const uint GA_ROOT = 2;
        public const int VK_MENU = 0x12; // Alt key
        public const int SW_RESTORE = 9;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct PSIZE
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct DWM_THUMBNAIL_PROPERTIES
        {
            public int dwFlags;
            public RECT rcDestination;
            public RECT rcSource;
            public byte opacity;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fVisible;
            [MarshalAs(UnmanagedType.Bool)]
            public bool fSourceClientAreaOnly;
        }

        [DllImport("dwmapi.dll")]
        public static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);

        [DllImport("dwmapi.dll")]
        public static extern int DwmUnregisterThumbnail(IntPtr thumb);

        [DllImport("dwmapi.dll")]
        public static extern int DwmQueryThumbnailSourceSize(IntPtr thumb, out PSIZE size);

        [DllImport("dwmapi.dll")]
        public static extern int DwmUpdateThumbnailProperties(IntPtr hThumb, ref DWM_THUMBNAIL_PROPERTIES props);

        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

        [DllImport("user32.dll")]
        public static extern IntPtr WindowFromPoint(POINT pt);

        [DllImport("user32.dll")]
        public static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        public static bool GetAccurateWindowBounds(IntPtr hwnd, out RECT rect)
        {
            if (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf(typeof(RECT))) == 0 &&
                rect.Right > rect.Left && rect.Bottom > rect.Top)
            {
                return true;
            }
            return GetWindowRect(hwnd, out rect);
        }

        public static string GetTitle(IntPtr hwnd)
        {
            StringBuilder sb = new StringBuilder(256);
            GetWindowText(hwnd, sb, sb.Capacity);
            string s = sb.ToString().Trim();
            return string.IsNullOrEmpty(s) ? "پنجره زنده" : s;
        }

        public static string GetClass(IntPtr hwnd)
        {
            StringBuilder sb = new StringBuilder(128);
            GetClassName(hwnd, sb, sb.Capacity);
            return sb.ToString();
        }
    }

    // Full-virtual-screen translucent selection overlay:
    // Drag rectangle = crop specific region | Single click = instant full-window Picture-in-Picture!
    internal class PortalRegionSelectorWindow : Window
    {
        private readonly Canvas _canvas;
        private readonly Rectangle _selectionRect;
        private readonly Border _sizeBadge;
        private readonly TextBlock _sizeText;
        private Point _startPt;
        private bool _dragging;

        public event Action<IntPtr, string, DwmNative.RECT, bool, double, double, Point> RegionSelected;

        public PortalRegionSelectorWindow(string fontFamilyName)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Topmost = true;
            ShowInTaskbar = false;
            ResizeMode = ResizeMode.NoResize;
            Cursor = Cursors.Cross;
            Background = new SolidColorBrush(Color.FromArgb(100, 8, 12, 22));

            Left = SystemParameters.VirtualScreenLeft;
            Top = SystemParameters.VirtualScreenTop;
            Width = SystemParameters.VirtualScreenWidth;
            Height = SystemParameters.VirtualScreenHeight;

            if (!string.IsNullOrWhiteSpace(fontFamilyName))
            {
                try { FontFamily = new FontFamily(fontFamilyName); } catch { }
            }

            _canvas = new Canvas { Background = Brushes.Transparent };

            Border hintPill = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(238, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(190, 16, 185, 129)),
                BorderThickness = new Thickness(1.2),
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(18, 9, 18, 9),
                FlowDirection = FlowDirection.RightToLeft,
                IsHitTestVisible = false
            };
            StackPanel hintStack = new StackPanel();
            hintStack.Children.Add(new TextBlock
            {
                Text = "⧉ کادر بکشید = برش زنده آن قسمت  •  تک‌کلیک = پرتال کل پنجره  •  Esc / کلیک راست = لغو",
                Foreground = new SolidColorBrush(Color.FromRgb(241, 245, 249)),
                FontSize = 12.2,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center
            });
            hintPill.Child = hintStack;

            double primaryLeft = -SystemParameters.VirtualScreenLeft;
            Canvas.SetLeft(hintPill, primaryLeft + Math.Max(20, (SystemParameters.PrimaryScreenWidth - 610) / 2.0));
            Canvas.SetTop(hintPill, -SystemParameters.VirtualScreenTop + 26);
            _canvas.Children.Add(hintPill);

            _selectionRect = new Rectangle
            {
                Stroke = new SolidColorBrush(Color.FromRgb(52, 211, 153)),
                StrokeThickness = 2,
                Fill = new SolidColorBrush(Color.FromArgb(35, 16, 185, 129)),
                RadiusX = 6,
                RadiusY = 6,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            _canvas.Children.Add(_selectionRect);

            _sizeText = new TextBlock
            {
                Foreground = Brushes.White,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                FlowDirection = FlowDirection.LeftToRight
            };
            _sizeBadge = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(230, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(170, 52, 211, 153)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(7, 3, 7, 3),
                Child = _sizeText,
                Visibility = Visibility.Collapsed,
                IsHitTestVisible = false
            };
            _canvas.Children.Add(_sizeBadge);

            Content = _canvas;

            KeyDown += delegate (object s, KeyEventArgs e)
            {
                if (e.Key == Key.Escape) Close();
            };

            MouseRightButtonDown += delegate { Close(); };

            MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e)
            {
                _startPt = e.GetPosition(_canvas);
                _dragging = true;
                CaptureMouse();
                Canvas.SetLeft(_selectionRect, _startPt.X);
                Canvas.SetTop(_selectionRect, _startPt.Y);
                _selectionRect.Width = 0;
                _selectionRect.Height = 0;
                _selectionRect.Visibility = Visibility.Visible;
                _sizeBadge.Visibility = Visibility.Visible;
            };

            MouseMove += delegate (object s, MouseEventArgs e)
            {
                if (!_dragging) return;
                Point cur = e.GetPosition(_canvas);
                double x = Math.Min(_startPt.X, cur.X);
                double y = Math.Min(_startPt.Y, cur.Y);
                double w = Math.Abs(cur.X - _startPt.X);
                double h = Math.Abs(cur.Y - _startPt.Y);
                Canvas.SetLeft(_selectionRect, x);
                Canvas.SetTop(_selectionRect, y);
                _selectionRect.Width = w;
                _selectionRect.Height = h;
                _sizeText.Text = (w < 14 && h < 14)
                    ? "تک‌کلیک: کل پنجره"
                    : string.Format(CultureInfo.InvariantCulture, "{0} × {1}", (int)Math.Round(w), (int)Math.Round(h));
                Canvas.SetLeft(_sizeBadge, x);
                Canvas.SetTop(_sizeBadge, Math.Max(4, y - 28));
            };

            MouseLeftButtonUp += delegate (object s, MouseButtonEventArgs e)
            {
                if (!_dragging) return;
                _dragging = false;
                ReleaseMouseCapture();

                Point endPt = e.GetPosition(_canvas);
                double x = Math.Min(_startPt.X, endPt.X);
                double y = Math.Min(_startPt.Y, endPt.Y);
                double w = Math.Abs(endPt.X - _startPt.X);
                double h = Math.Abs(endPt.Y - _startPt.Y);

                bool fullWindowMode = (w < 16 && h < 16);
                if (!fullWindowMode && (w < 35 || h < 25))
                {
                    Close();
                    return;
                }

                Point physTL = PointToScreen(new Point(x, y));
                Point physBR = PointToScreen(new Point(x + Math.Max(1, w), y + Math.Max(1, h)));
                Point dipTL = new Point(Left + x, Top + y);

                Hide();

                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
                {
                    try
                    {
                        ResolveAndEmit(physTL, physBR, fullWindowMode, w, h, dipTL);
                    }
                    finally
                    {
                        Close();
                    }
                }));
            };
        }

        private void ResolveAndEmit(Point physTL, Point physBR, bool fullWindowMode, double dipW, double dipH, Point dipTL)
        {
            uint myPid = (uint)Process.GetCurrentProcess().Id;
            int cx = (int)Math.Round((physTL.X + physBR.X) / 2.0);
            int cy = (int)Math.Round((physTL.Y + physBR.Y) / 2.0);

            DwmNative.POINT[] probePoints = fullWindowMode
                ? new DwmNative.POINT[] { new DwmNative.POINT { X = cx, Y = cy } }
                : new DwmNative.POINT[]
                {
                    new DwmNative.POINT { X = cx, Y = cy },
                    new DwmNative.POINT { X = (int)physTL.X + 8, Y = (int)physTL.Y + 8 },
                    new DwmNative.POINT { X = (int)physBR.X - 8, Y = (int)physBR.Y - 8 },
                    new DwmNative.POINT { X = (int)physTL.X + 8, Y = (int)physBR.Y - 8 }
                };

            IntPtr target = IntPtr.Zero;
            for (int i = 0; i < probePoints.Length; i++)
            {
                IntPtr hit = DwmNative.WindowFromPoint(probePoints[i]);
                if (hit == IntPtr.Zero) continue;
                IntPtr root = DwmNative.GetAncestor(hit, DwmNative.GA_ROOT);
                if (root == IntPtr.Zero) root = hit;
                if (!DwmNative.IsWindow(root)) continue;

                uint pid;
                DwmNative.GetWindowThreadProcessId(root, out pid);
                if (pid == myPid) continue;

                string cls = DwmNative.GetClass(root);
                if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd" || cls == "Shell_SecondaryTrayWnd") continue;

                target = root;
                break;
            }

            if (target == IntPtr.Zero) return;

            DwmNative.RECT rawWinRect;
            if (!DwmNative.GetWindowRect(target, out rawWinRect)) return;

            int winW = Math.Max(20, rawWinRect.Right - rawWinRect.Left);
            int winH = Math.Max(20, rawWinRect.Bottom - rawWinRect.Top);

            DwmNative.RECT srcCrop;
            double outW = dipW;
            double outH = dipH;

            if (fullWindowMode)
            {
                // Account for Win10/11 invisible shadow frame via DWMWA_EXTENDED_FRAME_BOUNDS
                DwmNative.RECT visRect;
                if (DwmNative.GetAccurateWindowBounds(target, out visRect))
                {
                    srcCrop = new DwmNative.RECT
                    {
                        Left = Math.Max(0, visRect.Left - rawWinRect.Left),
                        Top = Math.Max(0, visRect.Top - rawWinRect.Top),
                        Right = Math.Min(winW, visRect.Right - rawWinRect.Left),
                        Bottom = Math.Min(winH, visRect.Bottom - rawWinRect.Top)
                    };
                }
                else
                {
                    srcCrop = new DwmNative.RECT { Left = 0, Top = 0, Right = winW, Bottom = winH };
                }
                outW = 380;
                double aspect = Math.Max(0.4, Math.Min(3.0, (double)(srcCrop.Right - srcCrop.Left) / Math.Max(1, srcCrop.Bottom - srcCrop.Top)));
                outH = Math.Round(outW / aspect);
                Rect wa = SystemParameters.WorkArea;
                dipTL = new Point(wa.Right - outW - 18, wa.Bottom - outH - 48);
            }
            else
            {
                int cropL = Math.Max(0, Math.Min(winW - 10, (int)Math.Round(physTL.X - rawWinRect.Left)));
                int cropT = Math.Max(0, Math.Min(winH - 10, (int)Math.Round(physTL.Y - rawWinRect.Top)));
                int cropR = Math.Max(cropL + 20, Math.Min(winW, (int)Math.Round(physBR.X - rawWinRect.Left)));
                int cropB = Math.Max(cropT + 20, Math.Min(winH, (int)Math.Round(physBR.Y - rawWinRect.Top)));
                srcCrop = new DwmNative.RECT { Left = cropL, Top = cropT, Right = cropR, Bottom = cropB };
            }

            string title = DwmNative.GetTitle(target);
            if (RegionSelected != null)
            {
                RegionSelected(target, title, srcCrop, fullWindowMode, outW, outH, dipTL);
            }
        }
    }

    // Pro Floating 60fps GPU-composited Picture-in-Picture portal window
    internal class LivePortalWindow : Window
    {
        private const int HeaderHeightDip = 28;
        private readonly IntPtr _targetHwnd;
        private readonly DwmNative.RECT _srcCrop;
        private readonly double _cropAspect;
        private IntPtr _thumbHandle = IntPtr.Zero;
        private IntPtr _myHwnd = IntPtr.Zero;

        private readonly DispatcherTimer _healthTimer;
        private readonly DispatcherTimer _ghostTimer;
        private readonly Button _ghostBtn;
        private readonly Button _compactBtn;
        private readonly Button _opacityBtn;
        private readonly TextBlock _statusBadge;
        private readonly Border _headerBar;
        private readonly Border _minimizedOverlay;

        private bool _ghostMode;
        private bool _compactMode;
        private bool _headerRevealedInCompact;
        private bool _isCurrentlyClickThrough;
        private int _snapCornerIndex = 0;
        private int _opacityStep = 0;
        private readonly byte[] _opacityLevels = new byte[] { 255, 220, 175, 120 };
        private byte _activeOpacity = 255;

        public LivePortalWindow(IntPtr targetHwnd, string title, DwmNative.RECT srcCrop, bool isFullWindow, double initialW, double initialH, Point initialPosDip, string fontFamilyName)
        {
            _targetHwnd = targetHwnd;
            _srcCrop = srcCrop;
            double sw = Math.Max(20, srcCrop.Right - srcCrop.Left);
            double sh = Math.Max(20, srcCrop.Bottom - srcCrop.Top);
            _cropAspect = sw / sh;

            // CRITICAL: AllowsTransparency MUST be false for DwmRegisterThumbnail GPU projection!
            WindowStyle = WindowStyle.None;
            AllowsTransparency = false;
            ResizeMode = ResizeMode.NoResize;
            Topmost = true;
            ShowInTaskbar = false;
            Background = new SolidColorBrush(Color.FromRgb(11, 15, 25));

            if (!string.IsNullOrWhiteSpace(fontFamilyName))
            {
                try { FontFamily = new FontFamily(fontFamilyName); } catch { }
            }

            double clampedW = Math.Max(240, Math.Min(680, initialW));
            double clampedH = Math.Max(80, Math.Round(clampedW / _cropAspect));
            if (clampedH > 520)
            {
                clampedH = 520;
                clampedW = Math.Max(240, Math.Round(clampedH * _cropAspect));
            }

            Width = clampedW + 2;
            Height = clampedH + HeaderHeightDip + 2;

            Rect wa = SystemParameters.WorkArea;
            Left = Math.Max(wa.Left + 8, Math.Min(wa.Right - Width - 8, initialPosDip.X));
            Top = Math.Max(wa.Top + 8, Math.Min(wa.Bottom - Height - 8, initialPosDip.Y));

            Border rootBorder = new Border
            {
                BorderBrush = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
                BorderThickness = new Thickness(1),
                Background = new SolidColorBrush(Color.FromRgb(11, 15, 25))
            };

            DockPanel dock = new DockPanel();

            _headerBar = new Border
            {
                Height = HeaderHeightDip,
                Background = new SolidColorBrush(Color.FromRgb(15, 23, 42)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(30, 41, 59)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(6, 0, 6, 0),
                FlowDirection = FlowDirection.RightToLeft,
                Cursor = Cursors.SizeAll
            };
            DockPanel.SetDock(_headerBar, Dock.Top);

            Grid hdrGrid = new Grid();
            hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdrGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new Ellipse
            {
                Width = 7,
                Height = 7,
                Fill = new SolidColorBrush(Color.FromRgb(16, 185, 129)),
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            string shortTitle = (title != null && title.Length > 20) ? (title.Substring(0, 19) + "…") : (title ?? "پرتال زنده");
            titleStack.Children.Add(new TextBlock
            {
                Text = shortTitle,
                Foreground = new SolidColorBrush(Color.FromRgb(226, 232, 240)),
                FontSize = 10.4,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            _statusBadge = new TextBlock
            {
                Text = isFullWindow ? "PiP" : string.Empty,
                Foreground = new SolidColorBrush(Color.FromRgb(52, 211, 153)),
                FontSize = 9.2,
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            titleStack.Children.Add(_statusBadge);
            Grid.SetColumn(titleStack, 0);
            hdrGrid.Children.Add(titleStack);

            StackPanel actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, FlowDirection = FlowDirection.LeftToRight };

            Button btnClose = MakeHeaderBtn("✕", "بستن پرتال", Color.FromRgb(248, 113, 113));
            btnClose.Click += delegate { Close(); };

            Button btnFocus = MakeHeaderBtn("↗", "رفتن به پنجره اصلی (یا دابل‌کلیک روی تصویر)", Color.FromRgb(148, 163, 184));
            btnFocus.Click += delegate { RestoreAndFocusSource(); };

            Button btnSnap = MakeHeaderBtn("⌖", "چسباندن هوشمند به گوشه‌های مانیتور", Color.FromRgb(148, 163, 184));
            btnSnap.Click += delegate { SnapToNextCorner(); };

            Button btnSnapShot = MakeHeaderBtn("📷", "عکسبرداری فوری از کادر زنده و کپی در کلیپ‌بورد", Color.FromRgb(148, 163, 184));
            btnSnapShot.Click += delegate { CapturePortalFrameToClipboard(); };

            _compactBtn = MakeHeaderBtn("▾", "حالت بدون نوار بالا (نمایش خالص بدون حاشیه)", Color.FromRgb(148, 163, 184));
            _compactBtn.Click += delegate { ToggleCompactMode(); };

            _ghostBtn = MakeHeaderBtn("👻", "حالت شبح (عبور کلیک + محو با ماوس • Alt برای کنترل)", Color.FromRgb(148, 163, 184));
            _ghostBtn.Click += delegate { ToggleGhostMode(); };

            _opacityBtn = MakeHeaderBtn("◐", "تغییر شفافیت (۱۰۰٪ / ۸۵٪ / ۶۵٪ / ۴۵٪)", Color.FromRgb(148, 163, 184));
            _opacityBtn.Click += delegate
            {
                _opacityStep = (_opacityStep + 1) % _opacityLevels.Length;
                _activeOpacity = _opacityLevels[_opacityStep];
                UpdateThumbnailLayout(_activeOpacity);
            };

            Button btnZoomIn = MakeHeaderBtn("+", "بزرگ‌نمایی (یا اسکرول ماوس)", Color.FromRgb(148, 163, 184));
            btnZoomIn.Click += delegate { ScalePortal(1.15); };

            Button btnZoomOut = MakeHeaderBtn("−", "کوچک‌نمایی (یا اسکرول ماوس)", Color.FromRgb(148, 163, 184));
            btnZoomOut.Click += delegate { ScalePortal(0.87); };

            actions.Children.Add(btnZoomOut);
            actions.Children.Add(btnZoomIn);
            actions.Children.Add(_opacityBtn);
            actions.Children.Add(_ghostBtn);
            actions.Children.Add(_compactBtn);
            actions.Children.Add(btnSnapShot);
            actions.Children.Add(btnSnap);
            actions.Children.Add(btnFocus);
            actions.Children.Add(btnClose);
            Grid.SetColumn(actions, 1);
            hdrGrid.Children.Add(actions);

            _headerBar.Child = hdrGrid;
            _headerBar.MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e)
            {
                if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
            };

            dock.Children.Add(_headerBar);

            // Surface host with self-healing minimized-window recovery overlay
            Grid surfaceGrid = new Grid { Background = Brushes.Transparent };
            surfaceGrid.MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2) RestoreAndFocusSource();
                else if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } }
            };

            _minimizedOverlay = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(225, 15, 23, 42)),
                Visibility = Visibility.Collapsed,
                Cursor = Cursors.Hand,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Thickness(12)
            };
            _minimizedOverlay.Child = new TextBlock
            {
                Text = "پنجره مبدا مینیمایز شده است\nبرای بازیابی کلیک کنید ↗",
                Foreground = new SolidColorBrush(Color.FromRgb(251, 191, 36)),
                FontSize = 11.2,
                FontWeight = FontWeights.SemiBold,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _minimizedOverlay.MouseLeftButtonUp += delegate { RestoreAndFocusSource(); };
            surfaceGrid.Children.Add(_minimizedOverlay);

            dock.Children.Add(surfaceGrid);
            rootBorder.Child = dock;
            Content = rootBorder;

            MouseWheel += delegate (object s, MouseWheelEventArgs e)
            {
                ScalePortal(e.Delta > 0 ? 1.10 : 0.91);
            };

            SourceInitialized += delegate
            {
                _myHwnd = new WindowInteropHelper(this).Handle;
                if (_myHwnd != IntPtr.Zero)
                {
                    int ex = DwmNative.GetWindowLong(_myHwnd, DwmNative.GWL_EXSTYLE);
                    DwmNative.SetWindowLong(_myHwnd, DwmNative.GWL_EXSTYLE, ex | DwmNative.WS_EX_TOOLWINDOW | DwmNative.WS_EX_NOACTIVATE);
                    RegisterThumbnail();
                }
            };

            SizeChanged += delegate { UpdateThumbnailLayout(_activeOpacity); };
            LocationChanged += delegate { UpdateThumbnailLayout(_activeOpacity); };

            _healthTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            _healthTimer.Tick += delegate
            {
                if (!DwmNative.IsWindow(_targetHwnd))
                {
                    Close();
                    return;
                }
                bool isMin = DwmNative.IsIconic(_targetHwnd);
                _minimizedOverlay.Visibility = isMin ? Visibility.Visible : Visibility.Collapsed;
            };
            _healthTimer.Start();

            _ghostTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(65) };
            _ghostTimer.Tick += OnInteractiveTick;
        }

        private void RestoreAndFocusSource()
        {
            if (DwmNative.IsWindow(_targetHwnd))
            {
                if (DwmNative.IsIconic(_targetHwnd)) DwmNative.ShowWindow(_targetHwnd, DwmNative.SW_RESTORE);
                DwmNative.SetForegroundWindow(_targetHwnd);
            }
        }

        private void SnapToNextCorner()
        {
            Rect wa = SystemParameters.WorkArea;
            const double margin = 16;
            int idx = _snapCornerIndex % 4;
            _snapCornerIndex++;
            if (idx == 0) { Left = wa.Right - Width - margin; Top = wa.Bottom - Height - margin; }
            else if (idx == 1) { Left = wa.Right - Width - margin; Top = wa.Top + margin; }
            else if (idx == 2) { Left = wa.Left + margin; Top = wa.Top + margin; }
            else { Left = wa.Left + margin; Top = wa.Bottom - Height - margin; }
            UpdateThumbnailLayout(_activeOpacity);
        }

        private void CapturePortalFrameToClipboard()
        {
            if (_myHwnd == IntPtr.Zero) return;
            try
            {
                DwmNative.RECT r;
                if (!DwmNative.GetWindowRect(_myHwnd, out r)) return;
                double dpiX, dpiY;
                WindowBlurHelper.GetMonitorDpiForPoint(r.Left + 10, r.Top + 10, out dpiX, out dpiY);
                int hdrPx = GetEffectiveHeaderHeightDip() > 0 ? (int)Math.Round((HeaderHeightDip + 1) * dpiY) : 1;
                int x = r.Left + 1;
                int y = r.Top + hdrPx;
                int w = Math.Max(10, (r.Right - r.Left) - 2);
                int h = Math.Max(10, (r.Bottom - r.Top) - hdrPx - 1);

                using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(w, h))
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(x, y, 0, 0, new System.Drawing.Size(w, h));
                    IntPtr hBmp = bmp.GetHbitmap();
                    try
                    {
                        BitmapSource src = Imaging.CreateBitmapSourceFromHBitmap(hBmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                        Clipboard.SetImage(src);
                    }
                    finally
                    {
                        DeleteObject(hBmp);
                    }
                }
                _statusBadge.Text = "✓ کپی شد!";
                DispatcherTimer reset = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.8) };
                reset.Tick += delegate { reset.Stop(); if (!_ghostMode) _statusBadge.Text = string.Empty; };
                reset.Start();
            }
            catch { }
        }

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        private int GetEffectiveHeaderHeightDip()
        {
            if (!_compactMode || _headerRevealedInCompact) return HeaderHeightDip;
            return 0;
        }

        private void ToggleCompactMode()
        {
            _compactMode = !_compactMode;
            _headerRevealedInCompact = false;
            _compactBtn.Foreground = _compactMode
                ? new SolidColorBrush(Color.FromRgb(52, 211, 153))
                : new SolidColorBrush(Color.FromRgb(148, 163, 184));
            _headerBar.Visibility = _compactMode ? Visibility.Collapsed : Visibility.Visible;
            if (_compactMode || _ghostMode) _ghostTimer.Start();
            else _ghostTimer.Stop();
            UpdateThumbnailLayout(_activeOpacity);
        }

        private static Button MakeHeaderBtn(string text, string tip, Color fg)
        {
            return new Button
            {
                Content = text,
                Width = 21,
                Height = 20,
                FontSize = 10.2,
                Foreground = new SolidColorBrush(fg),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Padding = new Thickness(0),
                Margin = new Thickness(1, 0, 1, 0),
                ToolTip = tip
            };
        }

        private void ToggleGhostMode()
        {
            _ghostMode = !_ghostMode;
            if (_ghostMode)
            {
                _ghostBtn.Foreground = new SolidColorBrush(Color.FromRgb(196, 181, 253));
                _statusBadge.Text = "شبح (Alt)";
                _ghostTimer.Start();
            }
            else
            {
                _ghostBtn.Foreground = new SolidColorBrush(Color.FromRgb(148, 163, 184));
                _statusBadge.Text = string.Empty;
                if (!_compactMode) _ghostTimer.Stop();
                SetClickThrough(false);
                UpdateThumbnailLayout(_activeOpacity);
            }
        }

        private void OnInteractiveTick(object sender, EventArgs e)
        {
            if (_myHwnd == IntPtr.Zero) return;
            DwmNative.POINT pt;
            DwmNative.RECT r;
            if (!DwmNative.GetCursorPos(out pt) || !DwmNative.GetWindowRect(_myHwnd, out r)) return;

            bool inside = (pt.X >= r.Left && pt.X <= r.Right && pt.Y >= r.Top && pt.Y <= r.Bottom);
            bool altHeld = (DwmNative.GetAsyncKeyState(DwmNative.VK_MENU) & 0x8000) != 0;

            if (_compactMode)
            {
                bool nearTop = inside && (pt.Y <= r.Top + 34);
                if (nearTop != _headerRevealedInCompact)
                {
                    _headerRevealedInCompact = nearTop;
                    _headerBar.Visibility = _headerRevealedInCompact ? Visibility.Visible : Visibility.Collapsed;
                    UpdateThumbnailLayout(_activeOpacity);
                }
            }

            if (_ghostMode)
            {
                if (altHeld)
                {
                    SetClickThrough(false);
                    UpdateThumbnailLayout(_activeOpacity);
                }
                else if (inside)
                {
                    SetClickThrough(true);
                    UpdateThumbnailLayout(45);
                }
                else
                {
                    SetClickThrough(true);
                    UpdateThumbnailLayout(_activeOpacity);
                }
            }
        }

        private void SetClickThrough(bool enable)
        {
            if (_myHwnd == IntPtr.Zero || _isCurrentlyClickThrough == enable) return;
            _isCurrentlyClickThrough = enable;
            int ex = DwmNative.GetWindowLong(_myHwnd, DwmNative.GWL_EXSTYLE);
            if (enable) ex |= DwmNative.WS_EX_TRANSPARENT;
            else ex &= ~DwmNative.WS_EX_TRANSPARENT;
            DwmNative.SetWindowLong(_myHwnd, DwmNative.GWL_EXSTYLE, ex);
        }

        private void ScalePortal(double factor)
        {
            double curContentW = Math.Max(180, Width - 2);
            double newContentW = Math.Max(200, Math.Min(980, Math.Round(curContentW * factor)));
            double newContentH = Math.Max(65, Math.Round(newContentW / _cropAspect));
            if (newContentH > 720)
            {
                newContentH = 720;
                newContentW = Math.Max(200, Math.Round(newContentH * _cropAspect));
            }
            Width = newContentW + 2;
            Height = newContentH + HeaderHeightDip + 2;
            UpdateThumbnailLayout(_activeOpacity);
        }

        private void RegisterThumbnail()
        {
            if (_myHwnd == IntPtr.Zero || !DwmNative.IsWindow(_targetHwnd)) { Close(); return; }
            int hr = DwmNative.DwmRegisterThumbnail(_myHwnd, _targetHwnd, out _thumbHandle);
            if (hr != 0 || _thumbHandle == IntPtr.Zero)
            {
                Close();
                return;
            }
            UpdateThumbnailLayout(_activeOpacity);
        }

        private void UpdateThumbnailLayout(byte opacity)
        {
            if (_thumbHandle == IntPtr.Zero || _myHwnd == IntPtr.Zero) return;
            try
            {
                double dpiX, dpiY;
                DwmNative.RECT myRect;
                if (DwmNative.GetWindowRect(_myHwnd, out myRect))
                {
                    WindowBlurHelper.GetMonitorDpiForPoint(myRect.Left + 10, myRect.Top + 10, out dpiX, out dpiY);
                }
                else
                {
                    WindowBlurHelper.GetSystemDpiScale(out dpiX, out dpiY);
                }

                int destW = (int)Math.Round(ActualWidth * dpiX);
                int destH = (int)Math.Round(ActualHeight * dpiY);
                int effHdrDip = GetEffectiveHeaderHeightDip();
                int hdrPx = effHdrDip > 0 ? (int)Math.Round((effHdrDip + 1) * dpiY) : (int)Math.Max(1, Math.Round(dpiY));
                int padPx = (int)Math.Max(1, Math.Round(dpiX));

                if (destW <= padPx * 2 || destH <= hdrPx + padPx) return;

                DwmNative.RECT clampedSrc = _srcCrop;
                DwmNative.PSIZE srcSize;
                if (DwmNative.DwmQueryThumbnailSourceSize(_thumbHandle, out srcSize) == 0 && srcSize.x > 0 && srcSize.y > 0)
                {
                    clampedSrc.Left = Math.Max(0, Math.Min(srcSize.x - 10, clampedSrc.Left));
                    clampedSrc.Top = Math.Max(0, Math.Min(srcSize.y - 10, clampedSrc.Top));
                    clampedSrc.Right = Math.Max(clampedSrc.Left + 10, Math.Min(srcSize.x, clampedSrc.Right));
                    clampedSrc.Bottom = Math.Max(clampedSrc.Top + 10, Math.Min(srcSize.y, clampedSrc.Bottom));
                }

                DwmNative.DWM_THUMBNAIL_PROPERTIES props = new DwmNative.DWM_THUMBNAIL_PROPERTIES
                {
                    dwFlags = DwmNative.DWM_TNP_RECTDESTINATION | DwmNative.DWM_TNP_RECTSOURCE | DwmNative.DWM_TNP_OPACITY | DwmNative.DWM_TNP_VISIBLE | DwmNative.DWM_TNP_SOURCECLIENTAREAONLY,
                    rcDestination = new DwmNative.RECT
                    {
                        Left = padPx,
                        Top = hdrPx,
                        Right = destW - padPx,
                        Bottom = destH - padPx
                    },
                    rcSource = clampedSrc,
                    opacity = opacity,
                    fVisible = true,
                    fSourceClientAreaOnly = false
                };

                DwmNative.DwmUpdateThumbnailProperties(_thumbHandle, ref props);
            }
            catch { }
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            try { _healthTimer.Stop(); } catch { }
            try { _ghostTimer.Stop(); } catch { }
            SetClickThrough(false);
            if (_thumbHandle != IntPtr.Zero)
            {
                try { DwmNative.DwmUnregisterThumbnail(_thumbHandle); } catch { }
                _thumbHandle = IntPtr.Zero;
            }
        }
    }
}
