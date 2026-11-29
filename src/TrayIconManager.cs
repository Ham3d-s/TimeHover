using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TimeHover
{
    public class TrayIconManager : IDisposable
    {
        private const string RunRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRegistryName = "TimeHoverPersianCalendar";

        private readonly NotifyIcon _notifyIcon;
        private readonly ToolStripMenuItem _startupItem;
        private readonly ToolStripMenuItem _hijriMinusItem;
        private readonly ToolStripMenuItem _hijriZeroItem;
        private readonly ToolStripMenuItem _hijriPlusItem;
        private Icon _currentIcon;

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern bool DestroyIcon(IntPtr handle);

        public event Action TogglePopupRequested;
        public event Action OpenSettingsRequested;
        public event Action RefreshRequested;
        public event Action<int> HijriAdjustmentChanged;
        public event Action ExitRequested;

        public TrayIconManager(int initialHijriAdjustment)
        {
            _notifyIcon = new NotifyIcon();
            _notifyIcon.Visible = true;
            _notifyIcon.Text = "TimeHover - ساعت، تقویم، تتر و برق من";

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.RightToLeft = RightToLeft.Yes;
            menu.Font = new Font("Tahoma", 9f);

            ToolStripMenuItem showItem = new ToolStripMenuItem("نمایش پنجره");
            showItem.Click += delegate { if (TogglePopupRequested != null) TogglePopupRequested(); };

            ToolStripMenuItem settingsItem = new ToolStripMenuItem("تنظیمات (تقویم، تتر، برق من)");
            settingsItem.Click += delegate { if (OpenSettingsRequested != null) OpenSettingsRequested(); };

            ToolStripMenuItem refreshItem = new ToolStripMenuItem("بروزرسانی اطلاعات");
            refreshItem.Click += delegate { if (RefreshRequested != null) RefreshRequested(); };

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
            string dayText = CalendarEngine.ToPersianDigits(today.ShamsiDay);
            _notifyIcon.Text = string.Format("{0}\n{1}", today.ShamsiFullText, today.QamariFullText);

            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);

                using (GraphicsPath path = CreateRoundedRect(new Rectangle(1, 1, 30, 30), 8))
                using (LinearGradientBrush bg = new LinearGradientBrush(
                    new Rectangle(0, 0, 32, 32),
                    Color.FromArgb(255, 16, 185, 129),
                    Color.FromArgb(255, 15, 118, 110),
                    LinearGradientMode.ForwardDiagonal))
                {
                    g.FillPath(bg, path);
                }

                float fontSize = (today.ShamsiDay >= 10) ? 13.5f : 15.5f;
                using (Font font = new Font("Tahoma", fontSize, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Brush textBrush = new SolidBrush(Color.White))
                {
                    StringFormat sf = new StringFormat();
                    sf.Alignment = StringAlignment.Center;
                    sf.LineAlignment = StringAlignment.Center;
                    g.DrawString(dayText, font, textBrush, new RectangleF(0, 1, 32, 31), sf);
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
