using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TimeHover
{
    public class TrayTelemetryState
    {
        public bool TelemetryEnabled { get; set; }
        public string RingColorHex { get; set; }
        public bool OutageImminent { get; set; }
        public bool KeyboardRescuePending { get; set; }
        public string StatusSummary { get; set; }
    }

    public class TrayIconManager : IDisposable
    {
        private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRegistryName = "TimeHoverPersianCalendar";

        private readonly NotifyIcon _notifyIcon;
        private readonly ToolStripMenuItem _startupItem;
        private readonly ToolStripMenuItem _closePortalsItem;
        private readonly ToolStripMenuItem _hijriMinusItem;
        private readonly ToolStripMenuItem _hijriZeroItem;
        private readonly ToolStripMenuItem _hijriPlusItem;
        private Icon _currentIcon;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        public event Action TogglePopupRequested;
        public event Action OpenSettingsRequested;
        public event Action RefreshRequested;
        public event Action PortalCaptureRequested;
        public event Action PortalCloseAllRequested;
        public event Action WormholeRequested;
        public event Action<int> HijriAdjustmentChanged;
        public event Action ExitRequested;

        public TrayIconManager(int initialHijriAdjustment)
        {
            _notifyIcon = new NotifyIcon();
            _notifyIcon.Visible = true;
            _notifyIcon.Text = string.Format("TimeHover {0} - دستیار هوشمند دسکتاپ", AppVersion.Tag);

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.RightToLeft = RightToLeft.Yes;
            menu.Font = new Font("Tahoma", 9f);

            ToolStripMenuItem showItem = new ToolStripMenuItem("نمایش پنجره");
            showItem.Click += delegate { if (TogglePopupRequested != null) TogglePopupRequested(); };

            ToolStripMenuItem settingsItem = new ToolStripMenuItem("تنظیمات و شخصی‌سازی");
            settingsItem.Click += delegate { if (OpenSettingsRequested != null) OpenSettingsRequested(); };

            ToolStripMenuItem refreshItem = new ToolStripMenuItem("بروزرسانی اطلاعات و اتصال");
            refreshItem.Click += delegate { if (RefreshRequested != null) RefreshRequested(); };

            ToolStripMenuItem portalItem = new ToolStripMenuItem("⧉ پرتال زنده از صفحه (Picture-in-Picture)");
            portalItem.Click += delegate { if (PortalCaptureRequested != null) PortalCaptureRequested(); };

            _closePortalsItem = new ToolStripMenuItem("بستن همه پرتال‌های زنده (۰)");
            _closePortalsItem.Visible = false;
            _closePortalsItem.Click += delegate { if (PortalCloseAllRequested != null) PortalCloseAllRequested(); };

            ToolStripMenuItem wormholeItem = new ToolStripMenuItem("⚡ کرم‌چاله بی‌سیم گوشی ⇄ PC (QR)");
            wormholeItem.Click += delegate { if (WormholeRequested != null) WormholeRequested(); };

            _startupItem = new ToolStripMenuItem("اجرای خودکار با ویندوز");
            _startupItem.CheckOnClick = true;
            _startupItem.Checked = IsStartupEnabled();
            _startupItem.Click += delegate { SetStartupEnabled(_startupItem.Checked); };

            ToolStripMenuItem hijriMenu = new ToolStripMenuItem("تنظیم روز هجری قمری");
            _hijriMinusItem = new ToolStripMenuItem("۱- روز");
            _hijriZeroItem = new ToolStripMenuItem("پیش‌فرض (۰)");
            _hijriPlusItem = new ToolStripMenuItem("۱+ روز");

            _hijriMinusItem.Click += delegate { SelectHijriOffset(-1); };
            _hijriZeroItem.Click += delegate { SelectHijriOffset(0); };
            _hijriPlusItem.Click += delegate { SelectHijriOffset(1); };

            hijriMenu.DropDownItems.Add(_hijriMinusItem);
            hijriMenu.DropDownItems.Add(_hijriZeroItem);
            hijriMenu.DropDownItems.Add(_hijriPlusItem);
            UpdateHijriChecks(initialHijriAdjustment);

            ToolStripMenuItem exitItem = new ToolStripMenuItem("خروج");
            exitItem.Click += delegate { if (ExitRequested != null) ExitRequested(); };

            menu.Items.Add(showItem);
            menu.Items.Add(settingsItem);
            menu.Items.Add(refreshItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(portalItem);
            menu.Items.Add(_closePortalsItem);
            menu.Items.Add(wormholeItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_startupItem);
            menu.Items.Add(hijriMenu);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            _notifyIcon.ContextMenuStrip = menu;
            _notifyIcon.MouseClick += delegate (object s, MouseEventArgs args)
            {
                if (args.Button == MouseButtons.Left && TogglePopupRequested != null)
                {
                    TogglePopupRequested();
                }
            };
        }

        public void SetActivePortalsCount(int count)
        {
            _closePortalsItem.Visible = (count > 0);
            _closePortalsItem.Text = string.Format("بستن همه پرتال‌های زنده ({0})", CalendarEngine.ToPersianDigits(count));
        }

        private void SelectHijriOffset(int offset)
        {
            UpdateHijriChecks(offset);
            if (HijriAdjustmentChanged != null)
            {
                HijriAdjustmentChanged(offset);
            }
        }

        private void UpdateHijriChecks(int offset)
        {
            _hijriMinusItem.Checked = (offset == -1);
            _hijriZeroItem.Checked = (offset == 0);
            _hijriPlusItem.Checked = (offset == 1);
        }

        public void UpdateDayIcon(CalendarDateInfo today)
        {
            UpdateDayIcon(today, null);
        }

        public void UpdateDayIcon(CalendarDateInfo today, TrayTelemetryState telemetry)
        {
            string dayText = CalendarEngine.ToPersianDigits(today.ShamsiDay);
            string tip = today.ShamsiFullText;
            if (telemetry != null && !string.IsNullOrEmpty(telemetry.StatusSummary))
            {
                tip = tip + "\n" + telemetry.StatusSummary;
            }
            else
            {
                tip = tip + "\n" + today.QamariFullText;
            }
            // NotifyIcon.Text has a strict 63-char limit in .NET WinForms
            if (tip.Length > 63) tip = tip.Substring(0, 62);
            _notifyIcon.Text = tip;

            bool hasRing = (telemetry != null && telemetry.TelemetryEnabled && !string.IsNullOrEmpty(telemetry.RingColorHex));
            bool outageDot = (telemetry != null && telemetry.OutageImminent);
            bool kbRescueDot = (telemetry != null && telemetry.KeyboardRescuePending);

            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                Color topCol = Color.FromArgb(255, 16, 185, 129);
                Color botCol = Color.FromArgb(255, 15, 118, 110);

                using (GraphicsPath path = CreateRoundedRect(new Rectangle(2, 2, 28, 28), 8))
                using (LinearGradientBrush bg = new LinearGradientBrush(
                    new Rectangle(0, 0, 32, 32), topCol, botCol, LinearGradientMode.ForwardDiagonal))
                {
                    g.FillPath(bg, path);

                    if (hasRing)
                    {
                        Color ringColor = ParseHexColor(telemetry.RingColorHex, Color.FromArgb(255, 52, 211, 153));
                        using (Pen ringPen = new Pen(ringColor, 2.4f))
                        {
                            g.DrawPath(ringPen, path);
                        }
                    }
                }

                float fontSize = (today.ShamsiDay >= 10) ? 13.0f : 15.0f;
                using (Font font = new Font("Tahoma", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Brush textBrush = new SolidBrush(Color.White))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(dayText, font, textBrush, new RectangleF(0, 1, 32, 31), sf);
                }

                // Top-right corner telemetry dot: Amber for imminent outage, Cyan for Keyboard Rescue ready
                if (outageDot || kbRescueDot)
                {
                    Color dotColor = outageDot
                        ? Color.FromArgb(255, 245, 158, 11)
                        : Color.FromArgb(255, 34, 211, 238);
                    using (Brush outline = new SolidBrush(Color.FromArgb(230, 15, 23, 42)))
                    using (Brush dotBrush = new SolidBrush(dotColor))
                    {
                        g.FillEllipse(outline, 21, 0, 11, 11);
                        g.FillEllipse(dotBrush, 22.5f, 1.5f, 8f, 8f);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                Icon newIcon = (Icon)Icon.FromHandle(hIcon).Clone();
                DestroyIcon(hIcon);

                Icon oldIcon = _currentIcon;
                _currentIcon = newIcon;
                _notifyIcon.Icon = _currentIcon;
                if (oldIcon != null) oldIcon.Dispose();
            }
        }

        private static Color ParseHexColor(string hex, Color fallback)
        {
            try
            {
                if (string.IsNullOrEmpty(hex)) return fallback;
                return ColorTranslator.FromHtml(hex);
            }
            catch
            {
                return fallback;
            }
        }

        private static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, false))
                {
                    return key != null && key.GetValue(AppRegistryName) != null;
                }
            }
            catch
            {
                return false;
            }
        }

        private static void SetStartupEnabled(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunRegistryPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                        key.SetValue(AppRegistryName, "\"" + exePath + "\"");
                    }
                    else
                    {
                        key.DeleteValue(AppRegistryName, false);
                    }
                }
            }
            catch { }
        }

        public void Dispose()
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            if (_currentIcon != null) _currentIcon.Dispose();
        }
    }
}
