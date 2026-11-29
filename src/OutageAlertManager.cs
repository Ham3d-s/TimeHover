using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace TimeHover
{
    public class OutageAlertManager : IDisposable
    {
        [DllImport("powrprof.dll", SetLastError = true)]
        private static extern bool SetSuspendState(bool hibernate, bool forceCritical, bool disableWakeEvent);

        private readonly TimeIrService _timeIrService;
        private readonly BargheManService _bargheManService;
        private readonly DispatcherTimer _checkTimer;
        private readonly HashSet<string> _firedAlertKeys;
        private AppSettings _settings;
        private bool _hibernateDialogActive;

        public OutageAlertManager(TimeIrService timeIrService, BargheManService bargheManService, AppSettings settings)
        {
            _timeIrService = timeIrService;
            _bargheManService = bargheManService;
            _settings = settings;
            _firedAlertKeys = new HashSet<string>();

            _checkTimer = new DispatcherTimer();
            _checkTimer.Interval = TimeSpan.FromSeconds(25);
            _checkTimer.Tick += delegate { CheckUpcomingOutages(); };
        }

        public void UpdateSettings(AppSettings settings)
        {
            _settings = settings;
        }

        public void Start()
        {
            _checkTimer.Start();
            CheckUpcomingOutages();
        }

        public void Stop()
        {
            _checkTimer.Stop();
        }

        public void TriggerTestAlert()
        {
            DateTime iranNow = _timeIrService.GetCurrentIranTime();
            OutageItem sample = new OutageItem
            {
                OutageDate = CalendarEngine.FromGregorian(iranNow, iranNow, 0).ShamsiNumeric,
                StartTime = iranNow.AddMinutes(30).ToString("HH:mm"),
                StopTime = iranNow.AddMinutes(150).ToString("HH:mm"),
                PersianWeekday = CalendarEngine.GetPersianWeekday(iranNow.DayOfWeek),
                StartDateTimeIran = iranNow.AddMinutes(30),
                Reason = "هشدار آزمایشی سیستم اطلاع‌رسانی خاموشی"
            };
            FireAlert(sample, _settings.Alert2Minutes, iranNow);
        }

        public void TriggerTestHibernatePreview()
        {
            if (_hibernateDialogActive) return;
            DateTime iranNow = _timeIrService.GetCurrentIranTime();
            OutageItem sample = new OutageItem
            {
                OutageDate = CalendarEngine.FromGregorian(iranNow, iranNow, 0).ShamsiNumeric,
                StartTime = iranNow.AddMinutes(_settings.AutoHibernateBeforeMinutes).ToString("HH:mm"),
                StopTime = iranNow.AddMinutes(_settings.AutoHibernateBeforeMinutes + 120).ToString("HH:mm"),
                PersianWeekday = CalendarEngine.GetPersianWeekday(iranNow.DayOfWeek),
                StartDateTimeIran = iranNow.AddMinutes(_settings.AutoHibernateBeforeMinutes),
                Reason = "پیش‌نمایش آزمایشی (سیستم خاموش نخواهد شد)"
            };
            ShowHibernateCountdown(sample, iranNow, true);
        }

        public void CheckUpcomingOutages()
        {
            if (_settings == null) return;

            BargheManSnapshot snap = _bargheManService.Latest;
            if (snap == null || snap.State != BargheManState.Loaded || snap.Outages == null || snap.Outages.Count == 0)
            {
                return;
            }

            DateTime iranNow = _timeIrService.GetCurrentIranTime();

            for (int i = 0; i < snap.Outages.Count; i++)
            {
                OutageItem item = snap.Outages[i];
                if (!item.StartDateTimeIran.HasValue) continue;

                double minutesLeft = (item.StartDateTimeIran.Value - iranNow).TotalMinutes;
                if (minutesLeft <= 0) continue;

                // 1. Pre-outage Auto-Hibernate trigger (e.g. 5 minutes before outage)
                if (_settings.AutoHibernateEnabled && !_hibernateDialogActive)
                {
                    int lead = Math.Max(1, _settings.AutoHibernateBeforeMinutes);
                    if (minutesLeft <= lead && minutesLeft >= 0.5)
                    {
                        string hKey = BuildKey(item, 99, lead);
                        if (_firedAlertKeys.Add(hKey))
                        {
                            if (!ShouldSkipDueToHealthyBattery())
                            {
                                ShowHibernateCountdown(item, iranNow, false);
                            }
                        }
                    }
                }

                // 2. Standard audio/visual alerts (3h & 30m before)
                if (!_settings.OutageAlertsEnabled) continue;

                if (_settings.Alert1Enabled && _settings.Alert1Minutes > 0)
                {
                    if (minutesLeft <= _settings.Alert1Minutes && minutesLeft >= (_settings.Alert1Minutes - 5))
                    {
                        string key = BuildKey(item, 1, _settings.Alert1Minutes);
                        if (_firedAlertKeys.Add(key)) FireAlert(item, _settings.Alert1Minutes, iranNow);
                    }
                }

                if (_settings.Alert2Enabled && _settings.Alert2Minutes > 0)
                {
                    if (minutesLeft <= _settings.Alert2Minutes && minutesLeft >= (_settings.Alert2Minutes - 5))
                    {
                        string key = BuildKey(item, 2, _settings.Alert2Minutes);
                        if (_firedAlertKeys.Add(key)) FireAlert(item, _settings.Alert2Minutes, iranNow);
                    }
                }
            }
        }

        private bool ShouldSkipDueToHealthyBattery()
        {
            if (!_settings.SkipHibernateOnHealthyBattery) return false;
            try
            {
                System.Windows.Forms.PowerStatus ps = System.Windows.Forms.SystemInformation.PowerStatus;
                bool hasBattery = (ps.BatteryChargeStatus != System.Windows.Forms.BatteryChargeStatus.NoSystemBattery);
                if (hasBattery && ps.BatteryLifePercent >= 0.40f)
                {
                    return true;
                }
            }
            catch { }
            return false;
        }

        private void ShowHibernateCountdown(OutageItem item, DateTime iranNow, bool dryRun)
        {
            _hibernateDialogActive = true;
            if (_settings.OutageSoundEnabled)
            {
                PlaySoftNotificationChime(true);
            }

            int seconds = Math.Max(20, _settings.AutoHibernateCountdownSeconds);
            string actionName = GetActionDisplayName(_settings.AutoHibernateAction);

            HibernateCountdownWindow dlg = new HibernateCountdownWindow(
                item.GetFriendlyScheduleLine(iranNow),
                actionName,
                seconds,
                dryRun,
                _settings.FontFamilyName);

            dlg.ExecuteRequested += delegate
            {
                _hibernateDialogActive = false;
                if (!dryRun)
                {
                    ExecutePowerAction(_settings.AutoHibernateAction);
                }
            };
            dlg.Closed += delegate { _hibernateDialogActive = false; };
            dlg.ShowDialogNonBlocking();
        }

        public static string GetActionDisplayName(string action)
        {
            if (string.Equals(action, "Sleep", StringComparison.OrdinalIgnoreCase)) return "حالت خواب (Sleep)";
            if (string.Equals(action, "Shutdown", StringComparison.OrdinalIgnoreCase)) return "خاموش شدن کامل";
            return "هایبرنت امن (Hibernate)";
        }

        public static void ExecutePowerAction(string action)
        {
            try
            {
                if (string.Equals(action, "Sleep", StringComparison.OrdinalIgnoreCase))
                {
                    SetSuspendState(false, false, false);
                }
                else if (string.Equals(action, "Shutdown", StringComparison.OrdinalIgnoreCase))
                {
                    Process.Start(new ProcessStartInfo("shutdown", "/s /t 0") { CreateNoWindow = true, UseShellExecute = false });
                }
                else
                {
                    // Hibernate preserves all open apps & unsaved work to disk before power loss
                    if (!SetSuspendState(true, false, false))
                    {
                        Process.Start(new ProcessStartInfo("shutdown", "/h") { CreateNoWindow = true, UseShellExecute = false });
                    }
                }
            }
            catch { }
        }

        private static string BuildKey(OutageItem item, int slot, int minutes)
        {
            return string.Format("{0}|{1}|{2}|{3}", item.OutageDate, item.StartTime, slot, minutes);
        }

        private void FireAlert(OutageItem item, int minutesBefore, DateTime iranNow)
        {
            if (_settings.OutageSoundEnabled)
            {
                PlaySoftNotificationChime(false);
            }

            string leadLabel = FormatDurationPersian(minutesBefore);
            string title = string.Format("هشدار خاموشی برق  •  {0} دیگر", leadLabel);
            string schedule = item.GetFriendlyScheduleLine(iranNow);
            string reason = string.IsNullOrEmpty(item.Reason) ? "مدیریت مصرف برق" : item.Reason;

            OutageToastWindow toast = new OutageToastWindow(title, schedule, reason, _settings.FontFamilyName);
            toast.ShowToast();
        }

        public static string FormatDurationPersian(int totalMinutes)
        {
            if (totalMinutes < 60)
            {
                return string.Format("{0} دقیقه", CalendarEngine.ToPersianDigits(totalMinutes));
            }
            int hours = totalMinutes / 60;
            int mins = totalMinutes % 60;
            if (mins == 0)
            {
                return string.Format("{0} ساعت", CalendarEngine.ToPersianDigits(hours));
            }
            return string.Format("{0} ساعت و {1} دقیقه",
                CalendarEngine.ToPersianDigits(hours),
                CalendarEngine.ToPersianDigits(mins));
        }

        public static void PlaySoftNotificationChime(bool urgent)
        {
            try
            {
                int sampleRate = 22050;
                double durationSec = urgent ? 0.95 : 0.72;
                int totalSamples = (int)(sampleRate * durationSec);
                short[] pcm = new short[totalSamples];

                for (int i = 0; i < totalSamples; i++)
                {
                    double t = (double)i / sampleRate;
                    double sample = 0;

                    if (t < 0.42)
                    {
                        double env1 = Math.Exp(-t * 6.5) * Math.Min(1.0, t / 0.015);
                        sample += (Math.Sin(2 * Math.PI * 587.33 * t) * 0.65 + Math.Sin(2 * Math.PI * 1174.66 * t) * 0.25) * env1;
                    }
                    if (t >= 0.16 && t < 0.65)
                    {
                        double t2 = t - 0.16;
                        double env2 = Math.Exp(-t2 * 5.2) * Math.Min(1.0, t2 / 0.015);
                        sample += (Math.Sin(2 * Math.PI * 880.0 * t2) * 0.70 + Math.Sin(2 * Math.PI * 1760.0 * t2) * 0.20) * env2;
                    }
                    if (urgent && t >= 0.36)
                    {
                        double t3 = t - 0.36;
                        double env3 = Math.Exp(-t3 * 4.5) * Math.Min(1.0, t3 / 0.015);
                        sample += (Math.Sin(2 * Math.PI * 1046.5 * t3) * 0.70) * env3;
                    }

                    int val = (int)(sample * 11500);
                    if (val > 32767) val = 32767;
                    if (val < -32768) val = -32768;
                    pcm[i] = (short)val;
                }

                MemoryStream ms = new MemoryStream();
                BinaryWriter bw = new BinaryWriter(ms);
                int dataBytes = totalSamples * 2;
                bw.Write(new char[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new char[] { 'W', 'A', 'V', 'E' });
                bw.Write(new char[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);
                bw.Write(new char[] { 'd', 'a', 't', 'a' });
                bw.Write(dataBytes);
                for (int i = 0; i < totalSamples; i++) bw.Write(pcm[i]);
                bw.Flush();
                ms.Position = 0;

                SoundPlayer player = new SoundPlayer(ms);
                player.Play();
            }
            catch
            {
                SystemSounds.Exclamation.Play();
            }
        }

        public void Dispose()
        {
            Stop();
        }
    }

    public class HibernateCountdownWindow : Window
    {
        private readonly DispatcherTimer _timer;
        private readonly TextBlock _countdownText;
        private readonly Border _progressFill;
        private readonly int _totalSeconds;
        private int _remainingSeconds;
        private bool _completed;

        public event Action ExecuteRequested;

        public HibernateCountdownWindow(string scheduleLine, string actionName, int totalSeconds, bool dryRun, string fontName)
        {
            _totalSeconds = totalSeconds;
            _remainingSeconds = totalSeconds;

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = true;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Height;
            Width = 420;
            FlowDirection = FlowDirection.RightToLeft;
            FontFamily = new FontFamily((string.IsNullOrEmpty(fontName) ? "Vazirmatn" : fontName) + ", Segoe UI, Tahoma");

            Border card = new Border
            {
                Margin = new Thickness(12),
                CornerRadius = new CornerRadius(18),
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F716121C")),
                BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#88F59E0B")),
                BorderThickness = new Thickness(1.4),
                Padding = new Thickness(18, 16, 18, 16),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 26, ShadowDepth = 8, Opacity = 0.65 }
            };

            StackPanel root = new StackPanel();

            root.Children.Add(new TextBlock
            {
                Text = dryRun ? "⚡ پیش‌نمایش محافظت هوشمند خاموشی (آزمایشی)" : "⚡ محافظت هوشمند در برابر قطع برق",
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FBBF24"))
            });

            root.Children.Add(new TextBlock
            {
                Text = string.Format("زمان قطع برق نزدیک است ({0}). برای حفظ برنامه‌ها و جلوگیری از آسیب به سیستم، ویندوز به‌صورت خودکار وارد «{1}» می‌شود.", scheduleLine, actionName),
                FontSize = 11.5,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#E2E8F0")),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 7, 0, 10)
            });

            _countdownText = new TextBlock
            {
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FCA5A5")),
                Margin = new Thickness(0, 0, 0, 6)
            };
            root.Children.Add(_countdownText);

            Border track = new Border
            {
                Height = 6,
                CornerRadius = new CornerRadius(3),
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#24FFFFFF")),
                Margin = new Thickness(0, 0, 0, 14)
            };
            _progressFill = new Border
            {
                Height = 6,
                CornerRadius = new CornerRadius(3),
                HorizontalAlignment = HorizontalAlignment.Right,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F59E0B")),
                Width = 360
            };
            track.Child = _progressFill;
            root.Children.Add(track);

            Grid btnRow = new Grid();
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            btnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button cancelBtn = new Button
            {
                Content = "لغو عملیات (بیدار بمان)",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FFFFFF")),
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#26FFFFFF")),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(10, 8, 10, 8),
                Cursor = Cursors.Hand
            };
            cancelBtn.Click += delegate
            {
                _timer.Stop();
                Close();
            };
            Grid.SetColumn(cancelBtn, 0);
            btnRow.Children.Add(cancelBtn);

            Button nowBtn = new Button
            {
                Content = dryRun ? "پایان تست" : (actionName + " همین الان"),
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#291802")),
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F59E0B")),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(10, 8, 10, 8),
                Cursor = Cursors.Hand
            };
            nowBtn.Click += delegate { TriggerFinish(); };
            Grid.SetColumn(nowBtn, 2);
            btnRow.Children.Add(nowBtn);

            root.Children.Add(btnRow);
            card.Child = root;
            Content = card;

            SourceInitialized += delegate
            {
                WindowBlurHelper.SetAcrylicBlur(this, true, 0xEC1C1216);
            };

            UpdateCountdownUi();
            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromSeconds(1);
            _timer.Tick += delegate
            {
                _remainingSeconds--;
                if (_remainingSeconds <= 0)
                {
                    TriggerFinish();
                }
                else
                {
                    UpdateCountdownUi();
                }
            };
        }

        public void ShowDialogNonBlocking()
        {
            Measure(new Size(Width, double.PositiveInfinity));
            UpdateLayout();
            Rect wa = SystemParameters.WorkArea;
            double h = (DesiredSize.Height > 100) ? DesiredSize.Height : 210;
            Left = wa.Right - Width - 16;
            Top = wa.Bottom - h - 16;
            Show();
            Activate();
            _timer.Start();
        }

        private void UpdateCountdownUi()
        {
            _countdownText.Text = string.Format("اجرای خودکار تا {0} ثانیه دیگر...", CalendarEngine.ToPersianDigits(_remainingSeconds));
            double ratio = Math.Max(0, Math.Min(1.0, (double)_remainingSeconds / _totalSeconds));
            _progressFill.Width = 360.0 * ratio;
        }

        private void TriggerFinish()
        {
            if (_completed) return;
            _completed = true;
            _timer.Stop();
            Close();
            if (ExecuteRequested != null) ExecuteRequested();
        }
    }

    public class OutageToastWindow : Window
    {
        private readonly DispatcherTimer _autoCloseTimer;
        private readonly TranslateTransform _slide;

        public OutageToastWindow(string title, string scheduleLine, string reason, string fontName)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.Height;
            Width = 390;
            FlowDirection = FlowDirection.RightToLeft;
            FontFamily = new FontFamily((string.IsNullOrEmpty(fontName) ? "Vazirmatn" : fontName) + ", Segoe UI, Tahoma");

            _slide = new TranslateTransform(40, 0);

            Border card = new Border
            {
                Margin = new Thickness(10),
                CornerRadius = new CornerRadius(16),
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F5141824")),
                BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#66F59E0B")),
                BorderThickness = new Thickness(1.2),
                Padding = new Thickness(16, 14, 16, 14),
                RenderTransform = _slide,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 22, ShadowDepth = 6, Opacity = 0.6 }
            };

            Grid topRow = new Grid();
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Border badge = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(10),
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#26F59E0B")),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            badge.Child = new TextBlock
            {
                Text = "⚡",
                FontSize = 16,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FBBF24")),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(badge, 0);
            topRow.Children.Add(badge);

            StackPanel textStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            textStack.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FDE68A"))
            });
            textStack.Children.Add(new TextBlock
            {
                Text = scheduleLine,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F8FAFC")),
                Margin = new Thickness(0, 4, 0, 0),
                TextWrapping = TextWrapping.Wrap
            });
            textStack.Children.Add(new TextBlock
            {
                Text = reason,
                FontSize = 11,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#94A3B8")),
                Margin = new Thickness(0, 2, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            Grid.SetColumn(textStack, 1);
            topRow.Children.Add(textStack);

            Button closeBtn = new Button
            {
                Content = "✕",
                Width = 26,
                Height = 26,
                FontSize = 11,
                Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#94A3B8")),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Top,
                Cursor = Cursors.Hand
            };
            closeBtn.Click += delegate { DismissSmoothly(); };
            Grid.SetColumn(closeBtn, 2);
            topRow.Children.Add(closeBtn);

            card.Child = topRow;
            Content = card;

            SourceInitialized += delegate
            {
                WindowBlurHelper.SetNonActivatingMode(this, true);
                WindowBlurHelper.SetAcrylicBlur(this, true, 0xE6241814);
            };

            _autoCloseTimer = new DispatcherTimer();
            _autoCloseTimer.Interval = TimeSpan.FromSeconds(14);
            _autoCloseTimer.Tick += delegate { DismissSmoothly(); };
        }

        public void ShowToast()
        {
            Measure(new Size(Width, double.PositiveInfinity));
            UpdateLayout();
            Rect workArea = SystemParameters.WorkArea;
            double h = (DesiredSize.Height > 60) ? DesiredSize.Height : 115;
            Left = workArea.Right - Width - 12;
            Top = workArea.Bottom - h - 14;

            Opacity = 0;
            Show();
            BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(240)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            _slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(280)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
            _autoCloseTimer.Start();
        }

        private void DismissSmoothly()
        {
            _autoCloseTimer.Stop();
            DoubleAnimation fade = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(180));
            fade.Completed += delegate { Close(); };
            BeginAnimation(OpacityProperty, fade);
            _slide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(30.0, TimeSpan.FromMilliseconds(180)));
        }
    }
}
