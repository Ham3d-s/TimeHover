using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace TimeHover
{
    public class CalendarPopupWindow : Window
    {
        private readonly TimeIrService _timeIrService;
        private readonly NetworkClientFactory _net;
        private readonly DispatcherTimer _clockTimer;
        private AppSettings _settings;
        private ThemePalette _theme;

        private DateTime _selectedDate;
        private int _viewShamsiYear;
        private int _viewShamsiMonth;
        private bool _isHiding;
        private bool _isSettingsOpen;
        private bool _isRefreshing;
        private TaskbarClockWatcher.RECT _lastClockRect;

        // Root & Motion Transforms
        private Border _rootCard;
        private ScaleTransform _rootScale;
        private TranslateTransform _rootSlide;
        private ScaleTransform _uiZoomTransform;

        private StackPanel _mainView;
        private TranslateTransform _mainViewSlide;
        private StackPanel _settingsView;
        private TranslateTransform _settingsViewSlide;

        // Header (strict LTR layout: Left = actions, Right = clock)
        private TextBlock _clockMainText;
        private TextBlock _clockSecText;
        private Button _refreshBtn;
        private TextBlock _refreshGlyph;
        private RotateTransform _refreshSpin;
        private DispatcherTimer _refreshBadgeResetTimer;
        private Button _settingsBtn;

        // Hero Date Card
        private Border _heroDateCard;
        private Border _heroDivider;
        private Border _heroVDivider;
        private TextBlock _shamsiMainText;
        private Border _shamsiNumBadge;
        private TextBlock _shamsiNumericPill;
        private TextBlock _qamariLabel;
        private TextBlock _qamariMainText;
        private TextBlock _miladiLabel;
        private TextBlock _miladiMainText;

        // Minimal Weather + AQI strip
        private Border _weatherCard;
        private Border _weatherIconBadge;
        private TextBlock _weatherGlyphText;
        private TextBlock _weatherCondText;
        private TextBlock _weatherTempText;
        private TextBlock _weatherRangeText;
        private Border _aqiBadge;
        private TextBlock _aqiBadgeText;
        private TextBlock _aqiValueText;
        private WeatherAqiSnapshot _lastWeatherSnap;

        // Smart 20-Day Holiday / Bridge Travel Card (auto-hidden when none)
        private Border _holidayCard;
        private TextBlock _holidayHeadlineText;
        private TextBlock _holidayDetailsText;

        // Occasions strip
        private Border _occasionsBorder;
        private StackPanel _occasionsPanel;

        // USDT Card
        private Border _usdtCard;
        private Border _usdtIconBadge;
        private TextBlock _usdtIconGlyph;
        private TextBlock _usdtTitleText;
        private TextBlock _usdtPriceText;
        private TextBlock _usdtUnitText;
        private TextBlock _usdtSubText;

        // BargheMan Card
        private Border _bargheManCard;
        private TextBlock _bargheManTitleText;
        private TextBlock _bargheManStatusText;
        private StackPanel _bargheManBodyPanel;
        private BargheManSnapshot _lastBargheManSnap;

        // Optional Monthly Calendar
        private Border _calendarContainer;
        private TextBlock _monthTitleText;
        private TextBlock _monthSpanText;
        private UniformGrid _daysGrid;

        // 4-Tab Settings
        private Button _tabBtnAppearance;
        private Button _tabBtnGeneral;
        private Button _tabBtnBargheMan;
        private Button _tabBtnAbout;
        private StackPanel _tabAppearancePanel;
        private StackPanel _tabGeneralPanel;
        private StackPanel _tabBargheManPanel;
        private StackPanel _tabAboutPanel;
        private ScrollViewer _settingsScroll;

        // Appearance controls
        private Dictionary<string, Border> _themeSwatchBorders;
        private ComboBox _cmbFont;
        private Slider _sldScale;
        private TextBlock _lblScaleVal;
        private Slider _sldOpacity;
        private TextBlock _lblOpacityVal;
        private Slider _sldRadius;
        private TextBlock _lblRadiusVal;
        private CheckBox _chkAcrylic;

        // General + Weather + Holiday controls
        private CheckBox _chkShowCalendar;
        private CheckBox _chkShowUsdt;
        private CheckBox _chkShowWeather;
        private CheckBox _chkShowHoliday;
        private CheckBox _chkShowBargheMan;
        private ComboBox _cmbCity;
        private ComboBox _cmbHijriOffset;
        private TextBox _txtHolidayDays;
        private CheckBox _chkThursdayOff;
        private ComboBox _cmbMaxBridge;

        // v2rayN Proxy & Per-Module Routing controls
        private CheckBox _chkProxyEnabled;
        private TextBox _txtProxyHost;
        private TextBox _txtProxyPort;
        private TextBlock _lblProxyLiveStatus;
        private ComboBox _cmbRouteWeather;
        private ComboBox _cmbRouteUsdt;
        private ComboBox _cmbRouteTimeIr;
        private ComboBox _cmbRouteBargheMan;

        // BargheMan + OTP + Alerts + Auto-Hibernate controls
        private TextBox _txtBillId;
        private TextBox _txtMobile;
        private TextBox _txtOtpCode;
        private TextBlock _lblOtpStatus;
        private CheckBox _chkAutoOtp;
        private TextBox _txtToken;
        private CheckBox _chkAlertsEnabled;
        private CheckBox _chkAlertSound;
        private CheckBox _chkAlert1;
        private TextBox _txtAlert1Mins;
        private CheckBox _chkAlert2;
        private TextBox _txtAlert2Mins;
        private CheckBox _chkAutoHibernate;
        private TextBox _txtHiberBeforeMins;
        private TextBox _txtHiberCountdownSec;
        private ComboBox _cmbHiberAction;
        private CheckBox _chkSkipHealthyBattery;

        public bool IsSettingsOpen
        {
            get { return _isSettingsOpen; }
        }

        public event Action ManualRefreshRequested;
        public event Action<AppSettings> SettingsSaved;
        public event Action TestAlertRequested;
        public event Action TestHibernateRequested;
        public event Action<string> SendOtpRequested;
        public event Action<string, string> VerifyOtpRequested;

        public CalendarPopupWindow(TimeIrService timeIrService, NetworkClientFactory net, AppSettings settings)
        {
            _timeIrService = timeIrService;
            _net = net;
            _settings = settings;
            _theme = ThemePalette.GetById(_settings.ThemeId);
            _themeSwatchBorders = new Dictionary<string, Border>();

            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            FlowDirection = FlowDirection.RightToLeft;

            BuildVisualTree();

            DateTime iranNow = _timeIrService.GetCurrentIranTime();
            CalendarDateInfo todayInfo = CalendarEngine.FromGregorian(iranNow, iranNow, _settings.HijriAdjustment);
            _selectedDate = iranNow.Date;
            _viewShamsiYear = todayInfo.ShamsiYear;
            _viewShamsiMonth = todayInfo.ShamsiMonth;

            ApplyAppearanceLive();
            ApplyVisibilityFromSettings();
            RefreshClockAndDates();
            RefreshHolidayPlanner();
            RebuildMonthGrid();

            SizeChanged += delegate
            {
                if (IsVisible) ClampWindowInsideWorkArea();
            };

            SourceInitialized += delegate
            {
                WindowBlurHelper.SetNonActivatingMode(this, true);
                WindowBlurHelper.SetAcrylicBlur(this, _settings.EnableAcrylic, _theme.GetAcrylicAbgr(_settings.BackgroundOpacity));
            };

            _clockTimer = new DispatcherTimer();
            _clockTimer.Interval = TimeSpan.FromSeconds(1);
            _clockTimer.Tick += delegate { RefreshClockAndDates(); };
            _clockTimer.Start();
        }

        public void OpenSettingsView(TaskbarClockWatcher.RECT clockRect, int tabIndex)
        {
            if (!IsVisible) ShowNearClock(clockRect);
            SetSettingsMode(true);
            SwitchSettingsTab(tabIndex);
        }

        public void ApplySettings(AppSettings settings)
        {
            _settings = settings;
            _theme = ThemePalette.GetById(_settings.ThemeId);
            ApplyAppearanceLive();
            ApplyVisibilityFromSettings();
            RefreshClockAndDates();
            RefreshHolidayPlanner();
            RebuildMonthGrid();
        }

        public void ShowOtpFeedback(string message, bool success, string receivedToken)
        {
            if (_lblOtpStatus != null)
            {
                _lblOtpStatus.Text = message;
                _lblOtpStatus.Foreground = success ? CreateBrush("#34D399") : CreateBrush("#FBBF24");
                _lblOtpStatus.Visibility = Visibility.Visible;
            }
            if (success && !string.IsNullOrEmpty(receivedToken))
            {
                _settings.BargheManToken = receivedToken;
                _settings.BargheManMobile = (_txtMobile.Text ?? string.Empty).Trim();
                _settings.Save();
                if (_txtToken != null) _txtToken.Text = receivedToken;
                if (SettingsSaved != null) SettingsSaved(_settings);
            }
        }

        public void SetRefreshingAnimation(bool active)
        {
            _isRefreshing = active;
            if (active)
            {
                if (_refreshBadgeResetTimer != null) _refreshBadgeResetTimer.Stop();
                _refreshGlyph.Text = "↻";
                _refreshGlyph.Foreground = CreateBrush(_theme.TextSecondaryHex);
                _refreshBtn.BorderBrush = CreateBrush(_theme.CardBorderHex);
                _refreshBtn.ToolTip = CreateStyledTooltip("در حال بروزرسانی تمام سرویس‌ها...");

                DoubleAnimation spin = new DoubleAnimation(0, 360, TimeSpan.FromMilliseconds(750));
                spin.RepeatBehavior = RepeatBehavior.Forever;
                _refreshSpin.BeginAnimation(RotateTransform.AngleProperty, spin);
            }
            else
            {
                double current = _refreshSpin.Angle % 360;
                DoubleAnimation finish = new DoubleAnimation(current, 360, TimeSpan.FromMilliseconds(280));
                finish.EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut };
                _refreshSpin.BeginAnimation(RotateTransform.AngleProperty, finish);

                PulseElement(_heroDateCard);
                if (_weatherCard.Visibility == Visibility.Visible) PulseElement(_weatherCard);
                if (_usdtCard.Visibility == Visibility.Visible) PulseElement(_usdtCard);
                if (_bargheManCard.Visibility == Visibility.Visible) PulseElement(_bargheManCard);
            }
        }

        public void ShowRefreshReport(TimeIrSnapshot timeSnap, UsdtPriceSnapshot usdtSnap, WeatherAqiSnapshot weatherSnap, BargheManSnapshot bmSnap)
        {
            DateTime nowIran = _timeIrService.GetCurrentIranTime();
            bool anyIssue = false;

            StringBuilder sb = new StringBuilder();
            sb.AppendFormat("آخرین بروزرسانی: {0}", CalendarEngine.ToPersianDigits(nowIran.ToString("HH:mm:ss")));
            sb.AppendLine();

            // 1. time.ir
            if (timeSnap != null && timeSnap.IsLive)
            {
                sb.AppendLine("✓  ساعت و مناسبت‌ها: متصل به time.ir");
            }
            else
            {
                anyIssue = true;
                sb.AppendLine("⚠  ساعت و مناسبت‌ها: حالت آفلاین");
            }

            // 2. Weather & AQI
            if (_settings.ShowWeatherAqi)
            {
                if (weatherSnap != null && weatherSnap.HasData && weatherSnap.LastFetchSucceeded)
                {
                    string aqiNote = weatherSnap.HasAqi ? " + آلودگی هوا" : " (بدون AQI)";
                    sb.AppendFormat("✓  آب‌وهوا: {0}{1}", weatherSnap.SourceName, aqiNote);
                    sb.AppendLine();
                }
                else if (weatherSnap != null && weatherSnap.HasData)
                {
                    anyIssue = true;
                    sb.AppendLine("⚠  آب‌وهوا: داده قبلی (خطا در آخرین رفرش)");
                }
                else
                {
                    anyIssue = true;
                    sb.AppendLine("⚠  آب‌وهوا: عدم دریافت");
                }
            }

            // 3. USDT
            if (_settings.ShowUsdtPrice)
            {
                if (usdtSnap != null && usdtSnap.HasData && usdtSnap.LastFetchSucceeded)
                {
                    sb.AppendFormat("✓  قیمت تتر: موفق ({0} صرافی)", CalendarEngine.ToPersianDigits(usdtSnap.Quotes.Count));
                    sb.AppendLine();
                }
                else if (usdtSnap != null && usdtSnap.HasData)
                {
                    anyIssue = true;
                    sb.AppendLine("⚠  قیمت تتر: داده قبلی (خطا در آخرین رفرش)");
                }
                else
                {
                    anyIssue = true;
                    sb.AppendLine("⚠  قیمت تتر: عدم دریافت");
                }
            }

            // 4. BargheMan
            if (_settings.ShowBargheMan)
            {
                if (bmSnap == null || bmSnap.State == BargheManState.NotConfigured)
                {
                    sb.Append("—  برق من: تنظیم نشده");
                }
                else if (bmSnap.State == BargheManState.Loaded)
                {
                    sb.AppendFormat("✓  برق من: موفق ({0})", bmSnap.Message);
                }
                else if (bmSnap.State == BargheManState.AuthError)
                {
                    anyIssue = true;
                    sb.Append("⚠  برق من: نیاز به تمدید توکن");
                }
                else
                {
                    anyIssue = true;
                    sb.Append("⚠  برق من: خطا در ارتباط با سامانه");
                }
            }

            _refreshBtn.ToolTip = CreateStyledTooltip(sb.ToString().TrimEnd());

            // Brief 2.2s visual confirmation icon on the refresh button (✓ emerald or ! amber)
            _refreshSpin.BeginAnimation(RotateTransform.AngleProperty, null);
            _refreshSpin.Angle = 0;

            if (!anyIssue)
            {
                _refreshGlyph.Text = "✓";
                _refreshGlyph.Foreground = CreateBrush("#34D399");
                _refreshBtn.BorderBrush = CreateBrush("#6610B981");
            }
            else
            {
                _refreshGlyph.Text = "!";
                _refreshGlyph.Foreground = CreateBrush("#FBBF24");
                _refreshBtn.BorderBrush = CreateBrush("#66F59E0B");
            }

            if (_refreshBadgeResetTimer == null)
            {
                _refreshBadgeResetTimer = new DispatcherTimer();
                _refreshBadgeResetTimer.Tick += delegate
                {
                    _refreshBadgeResetTimer.Stop();
                    if (!_isRefreshing)
                    {
                        _refreshGlyph.Text = "↻";
                        _refreshGlyph.Foreground = CreateBrush(_theme.TextSecondaryHex);
                        _refreshBtn.BorderBrush = anyIssue ? CreateBrush("#55F59E0B") : CreateBrush(_theme.CardBorderHex);
                    }
                };
            }
            _refreshBadgeResetTimer.Interval = TimeSpan.FromMilliseconds(anyIssue ? 2600 : 2100);
            _refreshBadgeResetTimer.Stop();
            _refreshBadgeResetTimer.Start();
        }

        private static void PulseElement(UIElement el)
        {
            if (el == null) return;
            el.BeginAnimation(OpacityProperty, new DoubleAnimation(0.75, 1.0, TimeSpan.FromMilliseconds(340))
            {
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
            });
        }

        public void ApplyTimeIrSnapshot(TimeIrSnapshot snapshot)
        {
            if (snapshot == null) return;
            RefreshClockAndDates();
            RenderOccasions(snapshot);
            RefreshHolidayPlanner();
        }

        public void ApplyWeatherSnapshot(WeatherAqiSnapshot snapshot)
        {
            _lastWeatherSnap = snapshot;

            if (snapshot == null || !snapshot.HasData)
            {
                _weatherGlyphText.Text = "☁";
                _weatherGlyphText.Foreground = CreateBrush("#94A3B8");
                _weatherTempText.Text = (snapshot != null && snapshot.Attempted) ? "عدم دریافت آب‌وهوا" : "در حال دریافت...";
                _weatherCondText.Text = string.Empty;
                _weatherRangeText.Text = string.Empty;
                _aqiBadge.Visibility = Visibility.Collapsed;
                _weatherCard.ToolTip = (snapshot != null && !string.IsNullOrEmpty(snapshot.ErrorHint))
                    ? CreateStyledTooltip(snapshot.ErrorHint) : null;
                return;
            }

            _weatherGlyphText.Text = snapshot.WeatherGlyph;
            if (snapshot.WeatherGlyph == "☀") { _weatherGlyphText.Foreground = CreateBrush("#FBBF24"); _weatherIconBadge.Background = CreateBrush("#22F59E0B"); }
            else if (snapshot.WeatherGlyph == "🌧" || snapshot.WeatherGlyph == "🌦" || snapshot.WeatherGlyph == "⛈") { _weatherGlyphText.Foreground = CreateBrush("#60A5FA"); _weatherIconBadge.Background = CreateBrush("#223B82F6"); }
            else if (snapshot.WeatherGlyph == "❄") { _weatherGlyphText.Foreground = CreateBrush("#E0F2FE"); _weatherIconBadge.Background = CreateBrush("#2238BDF8"); }
            else { _weatherGlyphText.Foreground = CreateBrush("#38BDF8"); _weatherIconBadge.Background = CreateBrush("#2238BDF8"); }

            _weatherTempText.Text = string.Format("{0}°  {1}",
                CalendarEngine.ToPersianDigits(snapshot.CurrentTempC),
                snapshot.CityName);
            _weatherCondText.Text = string.IsNullOrEmpty(snapshot.WeatherLabel) ? string.Empty : ("•  " + snapshot.WeatherLabel);
            _weatherRangeText.Text = string.Format("سردترین {0}°   •   گرم‌ترین {1}°",
                CalendarEngine.ToPersianDigits(snapshot.MinTempC),
                CalendarEngine.ToPersianDigits(snapshot.MaxTempC));

            StringBuilder tip = new StringBuilder();
            tip.AppendFormat("منبع آب‌وهوا: {0}", snapshot.SourceName);
            if (snapshot.HasAqi)
            {
                tip.AppendLine();
                tip.AppendFormat("شاخص آلودگی (US AQI): {0} — {1}",
                    CalendarEngine.ToPersianDigits(snapshot.UsAqi), snapshot.AqiLabel);
                if (snapshot.HasPm25)
                {
                    tip.AppendFormat("  (PM2.5: {0} µg/m³)",
                        CalendarEngine.ToPersianDigits(snapshot.Pm25.ToString("0.#", CultureInfo.InvariantCulture)));
                }
                if (!string.IsNullOrEmpty(snapshot.AqiSourceNote))
                {
                    tip.AppendLine();
                    tip.AppendFormat("منبع آلودگی هوا: {0}", snapshot.AqiSourceNote);
                }
            }
            else
            {
                tip.AppendLine();
                tip.Append("شاخص آلودگی هوا دریافت نشد (مسیر شبکه یا پروکسی آب‌وهوا را بررسی کنید)");
            }
            _weatherCard.ToolTip = CreateStyledTooltip(tip.ToString());

            if (snapshot.HasAqi)
            {
                _aqiBadge.Visibility = Visibility.Visible;
                _aqiBadge.Background = CreateBrush(snapshot.AqiBgHex);
                _aqiBadgeText.Foreground = CreateBrush(snapshot.AqiColorHex);
                _aqiValueText.Foreground = CreateBrush(_theme.IsLight ? "#334155" : "#CBD5E1");
                _aqiBadgeText.Text = snapshot.AqiLabel;
                _aqiValueText.Text = "شاخص " + CalendarEngine.ToPersianDigits(snapshot.UsAqi);
            }
            else
            {
                _aqiBadge.Visibility = Visibility.Visible;
                _aqiBadge.Background = CreateBrush(_theme.IsLight ? "#1464748B" : "#1F334155");
                _aqiBadgeText.Foreground = CreateBrush(_theme.TextMutedHex);
                _aqiValueText.Foreground = CreateBrush(_theme.TextMutedHex);
                _aqiBadgeText.Text = "آلودگی --";
                _aqiValueText.Text = "نامشخص";
            }
        }

        public void RefreshHolidayPlanner()
        {
            if (!_settings.ShowHolidayPlanner)
            {
                _holidayCard.Visibility = Visibility.Collapsed;
                return;
            }

            DateTime iranToday = _timeIrService.GetCurrentIranTime().Date;
            TravelOpportunity op = HolidayPlannerService.FindBestOpportunity(iranToday, _settings);
            if (op == null)
            {
                _holidayCard.Visibility = Visibility.Collapsed;
                return;
            }

            _holidayHeadlineText.Text = op.Headline;
            _holidayDetailsText.Text = op.Details;
            _holidayCard.Visibility = Visibility.Visible;
        }

        public void ApplyUsdtSnapshot(UsdtPriceSnapshot snapshot)
        {
            if (snapshot == null || !snapshot.HasData)
            {
                _usdtPriceText.Text = "---";
                _usdtSubText.Text = "در حال دریافت از صرافی‌ها...";
                _usdtCard.ToolTip = null;
                return;
            }

            _usdtPriceText.Text = UsdtPriceService.FormatToman(snapshot.AverageToman);
            _usdtSubText.Text = string.Format("میانگین {0} صرافی معتبر", CalendarEngine.ToPersianDigits(snapshot.Quotes.Count));

            StringBuilder tip = new StringBuilder();
            tip.AppendLine("جزئیات قیمت لحظه‌ای تتر (تومان):");
            for (int i = 0; i < snapshot.Quotes.Count; i++)
            {
                ExchangeQuote q = snapshot.Quotes[i];
                tip.AppendFormat("• {0}: {1} تومان", q.SourceName, UsdtPriceService.FormatToman(q.PriceToman));
                if (i < snapshot.Quotes.Count - 1) tip.AppendLine();
            }
            _usdtCard.ToolTip = CreateStyledTooltip(tip.ToString());
        }

        public void ApplyBargheManSnapshot(BargheManSnapshot snapshot)
        {
            _lastBargheManSnap = snapshot;
            _bargheManBodyPanel.Children.Clear();

            if (snapshot == null || snapshot.State == BargheManState.NotConfigured)
            {
                _bargheManStatusText.Text = "تنظیم نشده";
                _bargheManStatusText.Foreground = CreateBrush(_theme.TextMutedHex);
                Button setupBtn = CreateLinkButton("تنظیم شناسه قبض و ورود پیامکی برق من  ←");
                setupBtn.Click += delegate { SetSettingsMode(true); SwitchSettingsTab(2); };
                _bargheManBodyPanel.Children.Add(setupBtn);
                return;
            }

            if (snapshot.State == BargheManState.AuthError)
            {
                _bargheManStatusText.Text = "توکن منقضی شده";
                _bargheManStatusText.Foreground = CreateBrush("#F87171");
                Button fixBtn = CreateLinkButton("تمدید سریع با کد پیامکی (OTP)  ←");
                fixBtn.Click += delegate { SetSettingsMode(true); SwitchSettingsTab(2); };
                _bargheManBodyPanel.Children.Add(fixBtn);
                return;
            }

            if (snapshot.State == BargheManState.NetworkError)
            {
                _bargheManStatusText.Text = "خطا در ارتباط با سامانه";
                _bargheManStatusText.Foreground = CreateBrush("#F59E0B");
                return;
            }

            if (snapshot.Outages == null || snapshot.Outages.Count == 0)
            {
                _bargheManStatusText.Text = "خاموشی برنامه‌ریزی‌شده‌ای ثبت نشده";
                _bargheManStatusText.Foreground = CreateBrush(_theme.AccentHex);
                return;
            }

            DateTime iranToday = _timeIrService.GetCurrentIranTime();
            _bargheManStatusText.Text = string.Format("{0} نوبت خاموشی پیش‌رو", CalendarEngine.ToPersianDigits(snapshot.Outages.Count));
            _bargheManStatusText.Foreground = CreateBrush("#F59E0B");

            for (int i = 0; i < snapshot.Outages.Count; i++)
            {
                OutageItem item = snapshot.Outages[i];
                Border pill = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Background = CreateBrush(_theme.IsLight ? "#18F59E0B" : "#1AF59E0B"),
                    BorderBrush = CreateBrush("#38F59E0B"),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(11, 7, 11, 7),
                    Margin = new Thickness(0, 7, 0, 0)
                };

                StackPanel sp = new StackPanel();
                sp.Children.Add(new TextBlock
                {
                    Text = item.GetFriendlyScheduleLine(iranToday),
                    FontSize = 11.3,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = CreateBrush(_theme.IsLight ? "#92400E" : "#FDE68A"),
                    TextWrapping = TextWrapping.Wrap
                });

                if (!string.IsNullOrEmpty(item.Reason))
                {
                    sp.Children.Add(new TextBlock
                    {
                        Text = item.Reason,
                        FontSize = 10.3,
                        Foreground = CreateBrush(_theme.TextSecondaryHex),
                        TextTrimming = TextTrimming.CharacterEllipsis,
                        Margin = new Thickness(0, 2, 0, 0)
                    });
                }

                pill.Child = sp;
                _bargheManBodyPanel.Children.Add(pill);
            }
        }

        private void GetDpiScaleForClock(TaskbarClockWatcher.RECT clockRect, out double dpiX, out double dpiY)
        {
            if (clockRect.Right > clockRect.Left && clockRect.Bottom > clockRect.Top)
            {
                int cx = clockRect.Left + (clockRect.Right - clockRect.Left) / 2;
                int cy = clockRect.Top + (clockRect.Bottom - clockRect.Top) / 2;
                WindowBlurHelper.GetMonitorDpiForPoint(cx, cy, out dpiX, out dpiY);
                if (dpiX > 0.1 && dpiY > 0.1) return;
            }
            PresentationSource src = PresentationSource.FromVisual(this);
            if (src != null && src.CompositionTarget != null)
            {
                dpiX = src.CompositionTarget.TransformToDevice.M11;
                dpiY = src.CompositionTarget.TransformToDevice.M22;
                if (dpiX > 0.1 && dpiY > 0.1) return;
            }
            WindowBlurHelper.GetSystemDpiScale(out dpiX, out dpiY);
        }

        // Resolve the WorkingArea (in WPF DIPs) of the monitor containing the hovered taskbar clock
        private Rect GetWorkAreaForClock(TaskbarClockWatcher.RECT clockRect, double dpiX, double dpiY)
        {
            try
            {
                System.Drawing.Point pt;
                if (clockRect.Right > clockRect.Left && clockRect.Bottom > clockRect.Top)
                {
                    int cx = clockRect.Left + (clockRect.Right - clockRect.Left) / 2;
                    int cy = clockRect.Top + (clockRect.Bottom - clockRect.Top) / 2;
                    pt = new System.Drawing.Point(cx, cy);
                }
                else
                {
                    pt = System.Windows.Forms.Cursor.Position;
                }

                System.Windows.Forms.Screen screen = System.Windows.Forms.Screen.FromPoint(pt);
                if (screen != null)
                {
                    System.Drawing.Rectangle waPx = screen.WorkingArea;
                    return new Rect(
                        waPx.Left / dpiX,
                        waPx.Top / dpiY,
                        waPx.Width / dpiX,
                        waPx.Height / dpiY);
                }
            }
            catch { }

            return SystemParameters.WorkArea;
        }

        public void ShowNearClock(TaskbarClockWatcher.RECT clockRect)
        {
            _isHiding = false;
            _lastClockRect = clockRect;

            DateTime iranNow = _timeIrService.GetCurrentIranTime();
            CalendarDateInfo todayInfo = CalendarEngine.FromGregorian(iranNow, iranNow, _settings.HijriAdjustment);
            _selectedDate = iranNow.Date;
            _viewShamsiYear = todayInfo.ShamsiYear;
            _viewShamsiMonth = todayInfo.ShamsiMonth;
            RefreshClockAndDates();
            if (_settings.ShowMonthlyCalendar) RebuildMonthGrid();

            Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            UpdateLayout();

            double dpiX, dpiY;
            GetDpiScaleForClock(_lastClockRect, out dpiX, out dpiY);

            double popupW = (ActualWidth > 100) ? ActualWidth : ((DesiredSize.Width > 100) ? DesiredSize.Width : 416);
            double popupH = (ActualHeight > 80) ? ActualHeight : ((DesiredSize.Height > 80) ? DesiredSize.Height : 380);
            Rect workArea = GetWorkAreaForClock(clockRect, dpiX, dpiY);

            double targetLeft, targetTop;
            if (clockRect.Right > clockRect.Left && clockRect.Bottom > clockRect.Top)
            {
                double clockRight = clockRect.Right / dpiX;
                double clockTop = clockRect.Top / dpiY;
                double clockBottom = clockRect.Bottom / dpiY;
                double workMidY = workArea.Top + (workArea.Height / 2.0);

                targetLeft = clockRight - popupW + 6;
                targetTop = (clockTop > workMidY) ? (clockTop - popupH - 10) : (clockBottom + 10);
            }
            else
            {
                targetLeft = workArea.Right - popupW - 12;
                targetTop = workArea.Bottom - popupH - 12;
            }

            if (targetLeft < workArea.Left + 8) targetLeft = workArea.Left + 8;
            if (targetLeft + popupW > workArea.Right - 8) targetLeft = workArea.Right - popupW - 8;
            if (targetTop < workArea.Top + 8) targetTop = workArea.Top + 8;
            if (targetTop + popupH > workArea.Bottom - 8) targetTop = workArea.Bottom - popupH - 8;

            Left = targetLeft;
            Top = targetTop;

            if (!IsVisible)
            {
                Opacity = 0;
                _rootSlide.Y = 12;
                _rootScale.ScaleX = 0.96;
                _rootScale.ScaleY = 0.96;
                Show();
                Dispatcher.BeginInvoke(new Action(delegate { ClampWindowInsideWorkArea(); }), DispatcherPriority.Loaded);
            }
            else
            {
                ClampWindowInsideWorkArea();
            }

            CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
            _rootSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(230)) { EasingFunction = ease });
            _rootScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(230)) { EasingFunction = ease });
            _rootScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(230)) { EasingFunction = ease });
        }

        public void HideSmoothly()
        {
            if (!IsVisible || _isHiding || _isSettingsOpen) return;
            _isHiding = true;

            CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseIn };
            DoubleAnimation fadeOut = new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(150)) { EasingFunction = ease };
            fadeOut.Completed += delegate
            {
                if (_isHiding) { Hide(); _isHiding = false; }
            };
            BeginAnimation(OpacityProperty, fadeOut);
            _rootSlide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8.0, TimeSpan.FromMilliseconds(150)) { EasingFunction = ease });
            _rootScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.97, TimeSpan.FromMilliseconds(150)) { EasingFunction = ease });
            _rootScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.97, TimeSpan.FromMilliseconds(150)) { EasingFunction = ease });
        }

        private void UpdateSettingsScrollHeight()
        {
            if (_settingsScroll == null) return;
            double dpiX, dpiY;
            GetDpiScaleForClock(_lastClockRect, out dpiX, out dpiY);
            Rect wa = GetWorkAreaForClock(_lastClockRect, dpiX, dpiY);
            double scale = Math.Max(0.85, _settings.UiScale);
            double maxUnscaledTotal = (wa.Height - 36.0) / scale;
            // Reserve ~185px unscaled for Settings header, tabs, save button, and card margins
            _settingsScroll.MaxHeight = Math.Max(180.0, Math.Min(430.0, maxUnscaledTotal - 185.0));
        }

        private void ClampWindowInsideWorkArea()
        {
            if (!IsVisible) return;
            double w = (ActualWidth > 80) ? ActualWidth : Width;
            double h = (ActualHeight > 80) ? ActualHeight : Height;
            if (double.IsNaN(w) || double.IsNaN(h) || w <= 0 || h <= 0) return;

            double dpiX, dpiY;
            GetDpiScaleForClock(_lastClockRect, out dpiX, out dpiY);
            Rect wa = GetWorkAreaForClock(_lastClockRect, dpiX, dpiY);

            double targetLeft = Left;
            double targetTop = Top;

            if (_lastClockRect.Right > _lastClockRect.Left && _lastClockRect.Bottom > _lastClockRect.Top)
            {
                double clockRight = _lastClockRect.Right / dpiX;
                double clockTop = _lastClockRect.Top / dpiY;
                double clockBottom = _lastClockRect.Bottom / dpiY;
                double waMidY = wa.Top + (wa.Height / 2.0);
                targetLeft = clockRight - w + 6;
                targetTop = (clockTop > waMidY) ? (clockTop - h - 8) : (clockBottom + 8);
            }

            if (targetLeft + w > wa.Right - 6) targetLeft = wa.Right - w - 6;
            if (targetLeft < wa.Left + 6) targetLeft = wa.Left + 6;
            if (targetTop + h > wa.Bottom - 6) targetTop = wa.Bottom - h - 6;
            if (targetTop < wa.Top + 6) targetTop = wa.Top + 6;

            Left = targetLeft;
            Top = targetTop;
        }

        public Rect? GetScreenBoundsPixels()
        {
            if (!IsVisible) return null;
            Rect winRect;
            if (WindowBlurHelper.TryGetWindowRectPixels(this, out winRect))
            {
                return winRect;
            }
            double dpiX, dpiY;
            GetDpiScaleForClock(_lastClockRect, out dpiX, out dpiY);
            return new Rect(Left * dpiX, Top * dpiY, ActualWidth * dpiX, ActualHeight * dpiY);
        }

        private void SetSettingsMode(bool open)
        {
            if (_isSettingsOpen == open) return;
            _isSettingsOpen = open;
            CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };

            if (open)
            {
                UpdateSettingsScrollHeight();
                SyncSettingsControlsFromModel();
                SwitchSettingsTab(0);

                _mainView.Visibility = Visibility.Collapsed;
                _settingsView.Opacity = 0;
                _settingsViewSlide.X = -22;
                _settingsView.Visibility = Visibility.Visible;

                _settingsView.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
                _settingsViewSlide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(250)) { EasingFunction = ease });

                WindowBlurHelper.SetNonActivatingMode(this, false);
                Activate();
                Dispatcher.BeginInvoke(new Action(delegate { ClampWindowInsideWorkArea(); }), DispatcherPriority.Loaded);
            }
            else
            {
                _settingsView.Visibility = Visibility.Collapsed;
                _mainView.Opacity = 0;
                _mainViewSlide.X = 22;
                _mainView.Visibility = Visibility.Visible;

                _mainView.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
                _mainViewSlide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(250)) { EasingFunction = ease });

                WindowBlurHelper.SetNonActivatingMode(this, true);
            }
        }

        private void SyncSettingsControlsFromModel()
        {
            _chkShowCalendar.IsChecked = _settings.ShowMonthlyCalendar;
            _chkShowUsdt.IsChecked = _settings.ShowUsdtPrice;
            _chkShowWeather.IsChecked = _settings.ShowWeatherAqi;
            _chkShowHoliday.IsChecked = _settings.ShowHolidayPlanner;
            _chkShowBargheMan.IsChecked = _settings.ShowBargheMan;
            _cmbHijriOffset.SelectedIndex = _settings.HijriAdjustment + 1;

            _txtHolidayDays.Text = _settings.HolidayLookaheadDays.ToString(CultureInfo.InvariantCulture);
            _chkThursdayOff.IsChecked = _settings.ThursdayIsWeekend;
            _cmbMaxBridge.SelectedIndex = Math.Max(0, Math.Min(2, _settings.MaxBridgeLeaveDays));

            _chkProxyEnabled.IsChecked = _settings.ProxyEnabled;
            _txtProxyHost.Text = _settings.ProxyHost ?? "127.0.0.1";
            _txtProxyPort.Text = _settings.ProxyPort.ToString(CultureInfo.InvariantCulture);
            _cmbRouteWeather.SelectedIndex = RouteStringToIndex(_settings.RouteWeather);
            _cmbRouteUsdt.SelectedIndex = RouteStringToIndex(_settings.RouteUsdt);
            _cmbRouteTimeIr.SelectedIndex = RouteStringToIndex(_settings.RouteTimeIr);
            _cmbRouteBargheMan.SelectedIndex = RouteStringToIndex(_settings.RouteBargheMan);
            UpdateProxyLiveBadge();

            if (_settings.WeatherCity == "AUTO")
            {
                _cmbCity.SelectedIndex = 0;
            }
            else
            {
                for (int i = 1; i < _cmbCity.Items.Count; i++)
                {
                    if (_cmbCity.Items[i].ToString() == _settings.WeatherCity) { _cmbCity.SelectedIndex = i; break; }
                }
            }

            _txtBillId.Text = _settings.BargheManBillId ?? string.Empty;
            _txtMobile.Text = _settings.BargheManMobile ?? string.Empty;
            _chkAutoOtp.IsChecked = _settings.BargheManAutoOtp;
            _txtToken.Text = _settings.BargheManToken ?? string.Empty;
            _lblOtpStatus.Visibility = Visibility.Collapsed;

            _chkAlertsEnabled.IsChecked = _settings.OutageAlertsEnabled;
            _chkAlertSound.IsChecked = _settings.OutageSoundEnabled;
            _chkAlert1.IsChecked = _settings.Alert1Enabled;
            _txtAlert1Mins.Text = _settings.Alert1Minutes.ToString(CultureInfo.InvariantCulture);
            _chkAlert2.IsChecked = _settings.Alert2Enabled;
            _txtAlert2Mins.Text = _settings.Alert2Minutes.ToString(CultureInfo.InvariantCulture);

            _chkAutoHibernate.IsChecked = _settings.AutoHibernateEnabled;
            _txtHiberBeforeMins.Text = _settings.AutoHibernateBeforeMinutes.ToString(CultureInfo.InvariantCulture);
            _txtHiberCountdownSec.Text = _settings.AutoHibernateCountdownSeconds.ToString(CultureInfo.InvariantCulture);
            _chkSkipHealthyBattery.IsChecked = _settings.SkipHibernateOnHealthyBattery;
            if (_settings.AutoHibernateAction == "Sleep") _cmbHiberAction.SelectedIndex = 1;
            else if (_settings.AutoHibernateAction == "Shutdown") _cmbHiberAction.SelectedIndex = 2;
            else _cmbHiberAction.SelectedIndex = 0;

            _sldScale.Value = _settings.UiScale;
            _sldOpacity.Value = _settings.BackgroundOpacity;
            _sldRadius.Value = _settings.CornerRadius;
            _chkAcrylic.IsChecked = _settings.EnableAcrylic;

            for (int i = 0; i < _cmbFont.Items.Count; i++)
            {
                if (string.Equals(_cmbFont.Items[i].ToString(), _settings.FontFamilyName, StringComparison.OrdinalIgnoreCase))
                {
                    _cmbFont.SelectedIndex = i;
                    break;
                }
            }
            UpdateSwatchHighlights();
            UpdateSettingsScrollHeight();
            if (IsVisible) Dispatcher.BeginInvoke(new Action(delegate { ClampWindowInsideWorkArea(); }), DispatcherPriority.Loaded);
        }

        private void ApplyAppearanceLive()
        {
            _theme = ThemePalette.GetById(_settings.ThemeId);
            FontFamily = new FontFamily((string.IsNullOrEmpty(_settings.FontFamilyName) ? "Vazirmatn" : _settings.FontFamilyName) + ", Segoe UI, Tahoma");

            _uiZoomTransform.ScaleX = _settings.UiScale;
            _uiZoomTransform.ScaleY = _settings.UiScale;

            _rootCard.CornerRadius = new CornerRadius(_settings.CornerRadius);
            _rootCard.Background = new LinearGradientBrush(
                ThemePalette.WithOpacity(_theme.BgTopHex, _settings.BackgroundOpacity),
                ThemePalette.WithOpacity(_theme.BgBottomHex, Math.Min(1.0, _settings.BackgroundOpacity + 0.03)),
                new Point(0, 0),
                new Point(1, 1));
            _rootCard.BorderBrush = CreateBrush(_theme.RootBorderHex);

            WindowBlurHelper.SetAcrylicBlur(this, _settings.EnableAcrylic, _theme.GetAcrylicAbgr(_settings.BackgroundOpacity));

            _clockMainText.Foreground = CreateBrush(_theme.TextPrimaryHex);
            _clockSecText.Foreground = CreateBrush(_theme.TextMutedHex);
            StyleGhostCircleButton(_refreshBtn);
            StyleGhostCircleButton(_settingsBtn);

            StyleGlassCard(_heroDateCard);
            _heroDivider.Background = CreateBrush(_theme.DividerHex);
            _heroVDivider.Background = CreateBrush(_theme.DividerHex);
            _shamsiMainText.Foreground = CreateBrush(_theme.TextPrimaryHex);
            _shamsiNumBadge.Background = CreateBrush(_theme.AccentSoftHex);
            _shamsiNumericPill.Foreground = CreateBrush(_theme.AccentHex);
            _qamariLabel.Foreground = CreateBrush(_theme.TextMutedHex);
            _qamariMainText.Foreground = CreateBrush(_theme.TextSecondaryHex);
            _miladiLabel.Foreground = CreateBrush(_theme.TextMutedHex);
            _miladiMainText.Foreground = CreateBrush(_theme.TextSecondaryHex);

            StyleGlassCard(_weatherCard);
            _weatherTempText.Foreground = CreateBrush(_theme.TextPrimaryHex);
            _weatherRangeText.Foreground = CreateBrush(_theme.TextMutedHex);
            if (_lastWeatherSnap != null) ApplyWeatherSnapshot(_lastWeatherSnap);

            StyleGlassCard(_usdtCard);
            _usdtIconBadge.Background = CreateBrush(_theme.AccentSoftHex);
            _usdtIconGlyph.Foreground = CreateBrush(_theme.AccentHex);
            _usdtTitleText.Foreground = CreateBrush(_theme.TextPrimaryHex);
            _usdtSubText.Foreground = CreateBrush(_theme.TextMutedHex);
            _usdtPriceText.Foreground = CreateBrush(_theme.AccentHex);
            _usdtUnitText.Foreground = CreateBrush(_theme.TextMutedHex);

            StyleGlassCard(_bargheManCard);
            _bargheManTitleText.Foreground = CreateBrush(_theme.TextPrimaryHex);
            if (_lastBargheManSnap != null) ApplyBargheManSnapshot(_lastBargheManSnap);

            StyleGlassCard(_calendarContainer);
            _monthTitleText.Foreground = CreateBrush(_theme.TextPrimaryHex);
            _monthSpanText.Foreground = CreateBrush(_theme.TextMutedHex);

            UpdateSwatchHighlights();
            UpdateSettingsScrollHeight();
            if (IsVisible) Dispatcher.BeginInvoke(new Action(delegate { ClampWindowInsideWorkArea(); }), DispatcherPriority.Loaded);
        }

        private void StyleGlassCard(Border card)
        {
            if (card == null) return;
            card.Background = CreateBrush(_theme.CardBgHex);
            card.BorderBrush = CreateBrush(_theme.CardBorderHex);
        }

        private void StyleGhostCircleButton(Button btn)
        {
            if (btn == null) return;
            btn.Foreground = CreateBrush(_theme.TextSecondaryHex);
            btn.Background = CreateBrush(_theme.ButtonBgHex);
            btn.BorderBrush = CreateBrush(_theme.CardBorderHex);
            btn.Template = CreateRoundedButtonTemplate(16, _theme.ButtonHoverHex);
        }

        private void ApplyVisibilityFromSettings()
        {
            _weatherCard.Visibility = _settings.ShowWeatherAqi ? Visibility.Visible : Visibility.Collapsed;
            _usdtCard.Visibility = _settings.ShowUsdtPrice ? Visibility.Visible : Visibility.Collapsed;
            _bargheManCard.Visibility = _settings.ShowBargheMan ? Visibility.Visible : Visibility.Collapsed;
            _calendarContainer.Visibility = _settings.ShowMonthlyCalendar ? Visibility.Visible : Visibility.Collapsed;
            if (!_settings.ShowHolidayPlanner) _holidayCard.Visibility = Visibility.Collapsed;
        }

        private void BuildVisualTree()
        {
            _rootScale = new ScaleTransform(1.0, 1.0);
            _rootSlide = new TranslateTransform(0, 0);
            TransformGroup tg = new TransformGroup();
            tg.Children.Add(_rootScale);
            tg.Children.Add(_rootSlide);

            _uiZoomTransform = new ScaleTransform(1.0, 1.0);

            _rootCard = new Border
            {
                Width = 398,
                Margin = new Thickness(12),
                CornerRadius = new CornerRadius(20),
                BorderThickness = new Thickness(1),
                RenderTransformOrigin = new Point(0.5, 1.0),
                RenderTransform = tg,
                LayoutTransform = _uiZoomTransform,
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 26, ShadowDepth = 8, Opacity = 0.56 }
            };

            Grid container = new Grid { Margin = new Thickness(19, 17, 19, 17) };

            _mainViewSlide = new TranslateTransform(0, 0);
            _mainView = BuildMainDashboardView();
            _mainView.RenderTransform = _mainViewSlide;

            _settingsViewSlide = new TranslateTransform(0, 0);
            _settingsView = BuildSettingsView();
            _settingsView.RenderTransform = _settingsViewSlide;
            _settingsView.Visibility = Visibility.Collapsed;

            container.Children.Add(_mainView);
            container.Children.Add(_settingsView);

            _rootCard.Child = container;
            Content = _rootCard;
        }

        private StackPanel BuildMainDashboardView()
        {
            StackPanel stack = new StackPanel();
            stack.Children.Add(BuildHeaderZone());
            stack.Children.Add(BuildHeroDateCard());
            stack.Children.Add(BuildWeatherAqiStrip());
            stack.Children.Add(BuildHolidayOpportunityCard());
            stack.Children.Add(BuildOccasionsStrip());
            stack.Children.Add(BuildUsdtCard());
            stack.Children.Add(BuildBargheManCard());
            stack.Children.Add(BuildOptionalCalendarSection());
            return stack;
        }

        private UIElement BuildHeaderZone()
        {
            Grid header = new Grid { FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(0, 0, 0, 12) };
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel leftActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _settingsBtn = new Button
            {
                Content = "⚙",
                Width = 32,
                Height = 32,
                FontSize = 14,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                Margin = new Thickness(0, 0, 8, 0),
                ToolTip = CreateStyledTooltip("تنظیمات و شخصی‌سازی")
            };
            _settingsBtn.Click += delegate { SetSettingsMode(true); };

            _refreshSpin = new RotateTransform(0);
            _refreshGlyph = new TextBlock
            {
                Text = "↻",
                FontSize = 15,
                RenderTransformOrigin = new Point(0.5, 0.5),
                RenderTransform = _refreshSpin,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };

            _refreshBtn = new Button
            {
                Content = _refreshGlyph,
                Width = 32,
                Height = 32,
                BorderThickness = new Thickness(1),
                Cursor = Cursors.Hand,
                ToolTip = CreateStyledTooltip("بروزرسانی اطلاعات")
            };
            _refreshBtn.Click += delegate
            {
                if (!_isRefreshing && ManualRefreshRequested != null) ManualRefreshRequested();
            };

            leftActions.Children.Add(_settingsBtn);
            leftActions.Children.Add(_refreshBtn);
            Grid.SetColumn(leftActions, 0);
            header.Children.Add(leftActions);

            StackPanel rightClock = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _clockMainText = new TextBlock { FontSize = 36, FontWeight = FontWeights.SemiBold, LineHeight = 38 };
            _clockSecText = new TextBlock { FontSize = 16, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(3, 0, 0, 5) };
            rightClock.Children.Add(_clockMainText);
            rightClock.Children.Add(_clockSecText);
            Grid.SetColumn(rightClock, 2);
            header.Children.Add(rightClock);

            return header;
        }

        private UIElement BuildHeroDateCard()
        {
            _heroDateCard = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 9)
            };

            StackPanel sp = new StackPanel();
            Grid shamsiRow = new Grid();
            shamsiRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            shamsiRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _shamsiMainText = new TextBlock { FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            Grid.SetColumn(_shamsiMainText, 0);
            shamsiRow.Children.Add(_shamsiMainText);

            _shamsiNumBadge = new Border { CornerRadius = new CornerRadius(7), Padding = new Thickness(8, 3, 8, 3), VerticalAlignment = VerticalAlignment.Center };
            _shamsiNumericPill = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, FlowDirection = FlowDirection.LeftToRight };
            _shamsiNumBadge.Child = _shamsiNumericPill;
            Grid.SetColumn(_shamsiNumBadge, 1);
            shamsiRow.Children.Add(_shamsiNumBadge);

            sp.Children.Add(shamsiRow);

            _heroDivider = new Border { Height = 1, Margin = new Thickness(0, 9, 0, 9) };
            sp.Children.Add(_heroDivider);

            Grid subDates = new Grid();
            subDates.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            subDates.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            subDates.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel qamariStack = new StackPanel();
            _qamariLabel = new TextBlock { Text = "هجری قمری", FontSize = 10 };
            _qamariMainText = new TextBlock { FontSize = 12, FontWeight = FontWeights.Medium, Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            qamariStack.Children.Add(_qamariLabel);
            qamariStack.Children.Add(_qamariMainText);
            Grid.SetColumn(qamariStack, 0);
            subDates.Children.Add(qamariStack);

            _heroVDivider = new Border { Width = 1, Margin = new Thickness(12, 2, 12, 2) };
            Grid.SetColumn(_heroVDivider, 1);
            subDates.Children.Add(_heroVDivider);

            StackPanel miladiStack = new StackPanel();
            _miladiLabel = new TextBlock { Text = "میلادی", FontSize = 10 };
            _miladiMainText = new TextBlock
            {
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                FlowDirection = FlowDirection.LeftToRight,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 3, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            miladiStack.Children.Add(_miladiLabel);
            miladiStack.Children.Add(_miladiMainText);
            Grid.SetColumn(miladiStack, 2);
            subDates.Children.Add(miladiStack);

            sp.Children.Add(subDates);
            _heroDateCard.Child = sp;
            return _heroDateCard;
        }

        // Full-width, bold, high-contrast Weather (Current / Min / Max) + AQI Card
        private UIElement BuildWeatherAqiStrip()
        {
            _weatherCard = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 11, 14, 11),
                Margin = new Thickness(0, 0, 0, 9)
            };

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _weatherIconBadge = new Border
            {
                Width = 38,
                Height = 38,
                CornerRadius = new CornerRadius(11),
                Background = CreateBrush("#2238BDF8"),
                Margin = new Thickness(0, 0, 12, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _weatherGlyphText = new TextBlock
            {
                Text = "⛅",
                FontSize = 19,
                Foreground = CreateBrush("#38BDF8"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _weatherIconBadge.Child = _weatherGlyphText;
            Grid.SetColumn(_weatherIconBadge, 0);
            row.Children.Add(_weatherIconBadge);

            StackPanel midStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            StackPanel topLine = new StackPanel { Orientation = Orientation.Horizontal };
            _weatherTempText = new TextBlock
            {
                Text = "در حال دریافت...",
                FontSize = 15,
                FontWeight = FontWeights.Bold,
                VerticalAlignment = VerticalAlignment.Center
            };
            _weatherCondText = new TextBlock
            {
                Text = string.Empty,
                FontSize = 11,
                Foreground = CreateBrush("#94A3B8"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 1, 7, 0)
            };
            topLine.Children.Add(_weatherTempText);
            topLine.Children.Add(_weatherCondText);

            _weatherRangeText = new TextBlock
            {
                Text = string.Empty,
                FontSize = 10.8,
                Margin = new Thickness(0, 3, 0, 0)
            };
            midStack.Children.Add(topLine);
            midStack.Children.Add(_weatherRangeText);
            Grid.SetColumn(midStack, 1);
            row.Children.Add(midStack);

            _aqiBadge = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 5, 10, 5),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            StackPanel aqiStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            _aqiBadgeText = new TextBlock
            {
                FontSize = 11.2,
                FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _aqiValueText = new TextBlock
            {
                FontSize = 9.5,
                Foreground = CreateBrush("#CBD5E1"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 1, 0, 0)
            };
            aqiStack.Children.Add(_aqiBadgeText);
            aqiStack.Children.Add(_aqiValueText);
            _aqiBadge.Child = aqiStack;
            Grid.SetColumn(_aqiBadge, 2);
            row.Children.Add(_aqiBadge);

            _weatherCard.Child = row;
            return _weatherCard;
        }

        // Smart 20-Day Holiday / Travel Opportunity Banner (auto-collapsed if none!)
        private UIElement BuildHolidayOpportunityCard()
        {
            _holidayCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = CreateBrush("#18A78BFA"),
                BorderBrush = CreateBrush("#36A78BFA"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 9),
                Visibility = Visibility.Collapsed
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock icon = new TextBlock
            {
                Text = "✈",
                FontSize = 15,
                Foreground = CreateBrush("#C4B5FD"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 9, 0)
            };
            Grid.SetColumn(icon, 0);
            g.Children.Add(icon);

            StackPanel sp = new StackPanel();
            _holidayHeadlineText = new TextBlock
            {
                FontSize = 11.5,
                FontWeight = FontWeights.Bold,
                Foreground = CreateBrush("#EDE9FE")
            };
            _holidayDetailsText = new TextBlock
            {
                FontSize = 10.3,
                Foreground = CreateBrush("#CBD5E1"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            };
            sp.Children.Add(_holidayHeadlineText);
            sp.Children.Add(_holidayDetailsText);
            Grid.SetColumn(sp, 1);
            g.Children.Add(sp);

            _holidayCard.Child = g;
            return _holidayCard;
        }

        private UIElement BuildOccasionsStrip()
        {
            _occasionsBorder = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = CreateBrush("#1238BDF8"),
                BorderBrush = CreateBrush("#2638BDF8"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 9),
                Visibility = Visibility.Collapsed
            };
            _occasionsPanel = new StackPanel();
            _occasionsBorder.Child = _occasionsPanel;
            return _occasionsBorder;
        }

        private UIElement BuildUsdtCard()
        {
            _usdtCard = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 10, 14, 10),
                Margin = new Thickness(0, 0, 0, 9)
            };

            Grid grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _usdtIconBadge = new Border { Width = 33, Height = 33, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center };
            _usdtIconGlyph = new TextBlock { Text = "₮", FontSize = 15.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _usdtIconBadge.Child = _usdtIconGlyph;
            Grid.SetColumn(_usdtIconBadge, 0);
            grid.Children.Add(_usdtIconBadge);

            StackPanel titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _usdtTitleText = new TextBlock { Text = "قیمت لحظه‌ای تتر", FontSize = 12.2, FontWeight = FontWeights.SemiBold };
            _usdtSubText = new TextBlock { Text = "در حال دریافت...", FontSize = 10.2, Margin = new Thickness(0, 2, 0, 0) };
            titleStack.Children.Add(_usdtTitleText);
            titleStack.Children.Add(_usdtSubText);
            Grid.SetColumn(titleStack, 1);
            grid.Children.Add(titleStack);

            StackPanel priceStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            _usdtPriceText = new TextBlock { Text = "---", FontSize = 15.5, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Left };
            _usdtUnitText = new TextBlock { Text = "تومان", FontSize = 10, HorizontalAlignment = HorizontalAlignment.Left };
            priceStack.Children.Add(_usdtPriceText);
            priceStack.Children.Add(_usdtUnitText);
            Grid.SetColumn(priceStack, 2);
            grid.Children.Add(priceStack);

            _usdtCard.Child = grid;
            return _usdtCard;
        }

        private UIElement BuildBargheManCard()
        {
            _bargheManCard = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 10, 14, 10)
            };

            StackPanel wrapper = new StackPanel();
            Grid header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Border iconBadge = new Border { Width = 33, Height = 33, CornerRadius = new CornerRadius(10), Background = CreateBrush("#22F59E0B"), Margin = new Thickness(0, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center };
            iconBadge.Child = new TextBlock { Text = "⚡", FontSize = 15, Foreground = CreateBrush("#F59E0B"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(iconBadge, 0);
            header.Children.Add(iconBadge);

            StackPanel titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _bargheManTitleText = new TextBlock { Text = "برنامه خاموشی برق من", FontSize = 12.2, FontWeight = FontWeights.SemiBold };
            _bargheManStatusText = new TextBlock { Text = "تنظیم نشده", FontSize = 10.2, Margin = new Thickness(0, 2, 0, 0) };
            titleStack.Children.Add(_bargheManTitleText);
            titleStack.Children.Add(_bargheManStatusText);
            Grid.SetColumn(titleStack, 1);
            header.Children.Add(titleStack);

            wrapper.Children.Add(header);
            _bargheManBodyPanel = new StackPanel { Margin = new Thickness(0, 3, 0, 0) };
            wrapper.Children.Add(_bargheManBodyPanel);

            _bargheManCard.Child = wrapper;
            return _bargheManCard;
        }

        private UIElement BuildOptionalCalendarSection()
        {
            _calendarContainer = new Border
            {
                CornerRadius = new CornerRadius(14),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 10, 12, 10),
                Margin = new Thickness(0, 9, 0, 0),
                Visibility = Visibility.Collapsed
            };

            StackPanel section = new StackPanel();
            Grid navGrid = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            navGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _monthTitleText = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold };
            _monthSpanText = new TextBlock { FontSize = 10, Margin = new Thickness(0, 2, 0, 0) };
            titleStack.Children.Add(_monthTitleText);
            titleStack.Children.Add(_monthSpanText);
            Grid.SetColumn(titleStack, 0);
            navGrid.Children.Add(titleStack);

            StackPanel navButtons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button todayBtn = CreateSmallPillButton("امروز");
            todayBtn.Margin = new Thickness(0, 0, 4, 0);
            todayBtn.Click += delegate { JumpToToday(); };
            Button prevBtn = CreateSmallPillButton("‹");
            prevBtn.Margin = new Thickness(0, 0, 4, 0);
            prevBtn.Click += delegate { ChangeMonth(-1); };
            Button nextBtn = CreateSmallPillButton("›");
            nextBtn.Click += delegate { ChangeMonth(1); };

            navButtons.Children.Add(todayBtn);
            navButtons.Children.Add(prevBtn);
            navButtons.Children.Add(nextBtn);
            Grid.SetColumn(navButtons, 1);
            navGrid.Children.Add(navButtons);
            section.Children.Add(navGrid);

            UniformGrid weekdayHeader = new UniformGrid { Columns = 7, Margin = new Thickness(0, 0, 0, 5) };
            for (int i = 0; i < CalendarEngine.ShamsiWeekdaysShort.Length; i++)
            {
                weekdayHeader.Children.Add(new TextBlock
                {
                    Text = CalendarEngine.ShamsiWeekdaysShort[i],
                    FontSize = 10.8,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Foreground = (i == 6) ? CreateBrush("#F87171") : CreateBrush("#94A3B8")
                });
            }
            section.Children.Add(weekdayHeader);

            _daysGrid = new UniformGrid { Columns = 7, Rows = 6 };
            section.Children.Add(_daysGrid);
            _calendarContainer.Child = section;
            return _calendarContainer;
        }

        private StackPanel BuildSettingsView()
        {
            StackPanel sp = new StackPanel();

            Grid topBar = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            topBar.Children.Add(new TextBlock
            {
                Text = "تنظیمات TimeHover",
                FontSize = 14.5,
                FontWeight = FontWeights.Bold,
                Foreground = CreateBrush("#F8FAFC"),
                VerticalAlignment = VerticalAlignment.Center
            });

            Button backBtn = CreateSmallPillButton("← بازگشت");
            backBtn.Click += delegate { SetSettingsMode(false); };
            Grid.SetColumn(backBtn, 1);
            topBar.Children.Add(backBtn);
            sp.Children.Add(topBar);

            // 4-Tab Bar
            Border tabShell = new Border
            {
                CornerRadius = new CornerRadius(11),
                Background = CreateBrush("#14FFFFFF"),
                Padding = new Thickness(3),
                Margin = new Thickness(0, 0, 0, 10)
            };
            UniformGrid tabGrid = new UniformGrid { Columns = 4 };
            _tabBtnAppearance = CreateTabButton("ظاهر");
            _tabBtnGeneral = CreateTabButton("عمومی");
            _tabBtnBargheMan = CreateTabButton("برق من");
            _tabBtnAbout = CreateTabButton("سازنده");

            _tabBtnAppearance.Click += delegate { SwitchSettingsTab(0); };
            _tabBtnGeneral.Click += delegate { SwitchSettingsTab(1); };
            _tabBtnBargheMan.Click += delegate { SwitchSettingsTab(2); };
            _tabBtnAbout.Click += delegate { SwitchSettingsTab(3); };

            tabGrid.Children.Add(_tabBtnAppearance);
            tabGrid.Children.Add(_tabBtnGeneral);
            tabGrid.Children.Add(_tabBtnBargheMan);
            tabGrid.Children.Add(_tabBtnAbout);
            tabShell.Child = tabGrid;
            sp.Children.Add(tabShell);

            // Scrollable Settings Body so it never overflows small screens
            _settingsScroll = new ScrollViewer
            {
                MaxHeight = 420,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };

            StackPanel scrollContent = new StackPanel();
            _tabAppearancePanel = BuildAppearanceTab();
            _tabGeneralPanel = BuildGeneralTab();
            _tabGeneralPanel.Visibility = Visibility.Collapsed;
            _tabBargheManPanel = BuildBargheManTab();
            _tabBargheManPanel.Visibility = Visibility.Collapsed;
            _tabAboutPanel = AboutCreatorBuilder.BuildAboutPanel();
            _tabAboutPanel.Visibility = Visibility.Collapsed;

            scrollContent.Children.Add(_tabAppearancePanel);
            scrollContent.Children.Add(_tabGeneralPanel);
            scrollContent.Children.Add(_tabBargheManPanel);
            scrollContent.Children.Add(_tabAboutPanel);
            _settingsScroll.Content = scrollContent;
            sp.Children.Add(_settingsScroll);

            Button saveBtn = new Button
            {
                Content = "ذخیره تنظیمات و اعمال",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = CreateBrush("#042F1E"),
                Background = CreateBrush("#10B981"),
                BorderThickness = new Thickness(0),
                Padding = new Thickness(14, 8, 14, 8),
                Margin = new Thickness(0, 10, 0, 0),
                Cursor = Cursors.Hand
            };
            saveBtn.Template = CreateRoundedButtonTemplate(10, "#34D399");
            saveBtn.Click += delegate { SaveAndCloseSettings(); };
            sp.Children.Add(saveBtn);

            return sp;
        }

        private StackPanel BuildAppearanceTab()
        {
            StackPanel panel = new StackPanel();

            Border swatchCard = CreateSettingsCard();
            StackPanel swStack = new StackPanel();
            swStack.Children.Add(CreateFieldLabel("انتخاب تم رنگی (پیش‌نمایش زنده):"));
            UniformGrid swGrid = new UniformGrid { Columns = 6, Margin = new Thickness(0, 6, 0, 0) };
            for (int i = 0; i < ThemePalette.Presets.Length; i++)
            {
                ThemePalette p = ThemePalette.Presets[i];
                Border outer = new Border
                {
                    Width = 38, Height = 38, CornerRadius = new CornerRadius(11),
                    Padding = new Thickness(3), BorderThickness = new Thickness(2),
                    BorderBrush = Brushes.Transparent, Cursor = Cursors.Hand,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    ToolTip = CreateStyledTooltip(p.DisplayName)
                };
                outer.Child = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Background = new LinearGradientBrush(
                        (Color)ColorConverter.ConvertFromString(p.BgTopHex),
                        (Color)ColorConverter.ConvertFromString(p.AccentHex),
                        new Point(0, 0), new Point(1, 1))
                };
                string capturedId = p.Id;
                outer.MouseLeftButtonDown += delegate { _settings.ThemeId = capturedId; ApplyAppearanceLive(); };
                _themeSwatchBorders[p.Id] = outer;
                swGrid.Children.Add(outer);
            }
            swStack.Children.Add(swGrid);
            swatchCard.Child = swStack;
            panel.Children.Add(swatchCard);

            Border styleCard = CreateSettingsCard();
            StackPanel stStack = new StackPanel();

            Grid fontRow = new Grid { Margin = new Thickness(0, 0, 0, 9) };
            fontRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fontRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            fontRow.Children.Add(CreateFieldLabel("فونت برنامه:"));
            _cmbFont = new ComboBox { Width = 140, FontSize = 11.2 };
            string[] fonts = new string[] { "Vazirmatn", "Segoe UI", "Tahoma", "IRANSans", "B Nazanin", "Calibri" };
            for (int i = 0; i < fonts.Length; i++) _cmbFont.Items.Add(fonts[i]);
            _cmbFont.SelectionChanged += delegate
            {
                if (_cmbFont.SelectedItem != null) { _settings.FontFamilyName = _cmbFont.SelectedItem.ToString(); ApplyAppearanceLive(); }
            };
            Grid.SetColumn(_cmbFont, 1);
            fontRow.Children.Add(_cmbFont);
            stStack.Children.Add(fontRow);

            stStack.Children.Add(CreateSliderRow("اندازه پنجره و فونت:", 0.85, 1.25, 0.05, out _sldScale, out _lblScaleVal));
            _sldScale.ValueChanged += delegate
            {
                _settings.UiScale = _sldScale.Value;
                _lblScaleVal.Text = CalendarEngine.ToPersianDigits(((int)Math.Round(_sldScale.Value * 100)).ToString()) + "٪";
                ApplyAppearanceLive();
            };

            stStack.Children.Add(CreateSliderRow("شفافیت پس‌زمینه:", 0.60, 1.00, 0.02, out _sldOpacity, out _lblOpacityVal));
            _sldOpacity.ValueChanged += delegate
            {
                _settings.BackgroundOpacity = _sldOpacity.Value;
                _lblOpacityVal.Text = CalendarEngine.ToPersianDigits(((int)Math.Round(_sldOpacity.Value * 100)).ToString()) + "٪";
                ApplyAppearanceLive();
            };

            stStack.Children.Add(CreateSliderRow("گردی گوشه‌ها:", 8, 26, 2, out _sldRadius, out _lblRadiusVal));
            _sldRadius.ValueChanged += delegate
            {
                _settings.CornerRadius = _sldRadius.Value;
                _lblRadiusVal.Text = CalendarEngine.ToPersianDigits(((int)Math.Round(_sldRadius.Value)).ToString()) + "px";
                ApplyAppearanceLive();
            };

            _chkAcrylic = CreateDarkCheckBox("افکت شیشه‌ای تار ویندوز (Acrylic Blur)");
            _chkAcrylic.Margin = new Thickness(0, 4, 0, 0);
            _chkAcrylic.Click += delegate { _settings.EnableAcrylic = (_chkAcrylic.IsChecked == true); ApplyAppearanceLive(); };
            stStack.Children.Add(_chkAcrylic);

            styleCard.Child = stStack;
            panel.Children.Add(styleCard);
            return panel;
        }

        private StackPanel BuildGeneralTab()
        {
            StackPanel panel = new StackPanel();

            Border modCard = CreateSettingsCard();
            StackPanel sp = new StackPanel();
            _chkShowCalendar = CreateDarkCheckBox("نمایش جدول تقویم ماهانه در پنجره هاور");
            _chkShowWeather = CreateDarkCheckBox("نمایش آب‌وهوا و شاخص آلودگی هوا (AQI)");
            _chkShowHoliday = CreateDarkCheckBox("هشدار هوشمند تعطیلات متصل و فرصت سفر");
            _chkShowUsdt = CreateDarkCheckBox("نمایش میانگین لحظه‌ای قیمت تتر (USDT)");
            _chkShowBargheMan = CreateDarkCheckBox("نمایش برنامه خاموشی سامانه برق من");
            sp.Children.Add(_chkShowCalendar);
            sp.Children.Add(_chkShowWeather);
            sp.Children.Add(_chkShowHoliday);
            sp.Children.Add(_chkShowUsdt);
            sp.Children.Add(_chkShowBargheMan);

            // City selector for Weather/AQI
            Grid cityRow = new Grid { Margin = new Thickness(0, 8, 0, 0) };
            cityRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            cityRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            cityRow.Children.Add(CreateFieldLabel("شهر آب‌وهوا و آلودگی:"));
            _cmbCity = new ComboBox { Width = 135, FontSize = 11 };
            _cmbCity.Items.Add("خودکار (بر اساس IP)");
            for (int i = 0; i < WeatherAqiService.IranCities.Length; i++) _cmbCity.Items.Add(WeatherAqiService.IranCities[i].NameFa);
            Grid.SetColumn(_cmbCity, 1);
            cityRow.Children.Add(_cmbCity);
            sp.Children.Add(cityRow);

            // Hijri offset
            Grid hijriRow = new Grid { Margin = new Thickness(0, 7, 0, 0) };
            hijriRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hijriRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hijriRow.Children.Add(CreateFieldLabel("اختلاف روز هجری قمری:"));
            _cmbHijriOffset = new ComboBox { Width = 135, FontSize = 11 };
            _cmbHijriOffset.Items.Add("۱- روز");
            _cmbHijriOffset.Items.Add("پیش‌فرض (۰)");
            _cmbHijriOffset.Items.Add("۱+ روز");
            Grid.SetColumn(_cmbHijriOffset, 1);
            hijriRow.Children.Add(_cmbHijriOffset);
            sp.Children.Add(hijriRow);

            modCard.Child = sp;
            panel.Children.Add(modCard);

            // Holiday planner deep customization card
            Border holCard = CreateSettingsCard();
            StackPanel hs = new StackPanel();
            hs.Children.Add(new TextBlock { Text = "تنظیمات هوشمند تعطیلات و سفر", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = CreateBrush("#C4B5FD"), Margin = new Thickness(0, 0, 0, 6) });

            Grid daysRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            daysRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            daysRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            daysRow.Children.Add(CreateFieldLabel("بازه بررسی روزهای آینده (روز):"));
            _txtHolidayDays = CreateDarkTextBox();
            _txtHolidayDays.Width = 58;
            _txtHolidayDays.TextAlignment = TextAlignment.Center;
            Grid.SetColumn(_txtHolidayDays, 1);
            daysRow.Children.Add(_txtHolidayDays);
            hs.Children.Add(daysRow);

            Grid brRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            brRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            brRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            brRow.Children.Add(CreateFieldLabel("حداکثر مرخصی پیشنهادی (پُل):"));
            _cmbMaxBridge = new ComboBox { Width = 115, FontSize = 11 };
            _cmbMaxBridge.Items.Add("بدون مرخصی (۰)");
            _cmbMaxBridge.Items.Add("تا ۱ روز مرخصی");
            _cmbMaxBridge.Items.Add("تا ۲ روز مرخصی");
            Grid.SetColumn(_cmbMaxBridge, 1);
            brRow.Children.Add(_cmbMaxBridge);
            hs.Children.Add(brRow);

            _chkThursdayOff = CreateDarkCheckBox("پنج‌شنبه‌ها نیز روز تعطیل کاری من است");
            hs.Children.Add(_chkThursdayOff);

            holCard.Child = hs;
            panel.Children.Add(holCard);

            // Smart v2rayN Proxy & Per-Module Routing Card
            Border proxyCard = CreateSettingsCard();
            StackPanel ps = new StackPanel();

            Grid pHead = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            pHead.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pHead.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pHead.Children.Add(new TextBlock { Text = "شبکه و پروکسی (v2rayN)", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = CreateBrush("#38BDF8") });
            _lblProxyLiveStatus = new TextBlock { FontSize = 10, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_lblProxyLiveStatus, 1);
            pHead.Children.Add(_lblProxyLiveStatus);
            ps.Children.Add(pHead);

            _chkProxyEnabled = CreateDarkCheckBox("استفاده از پروکسی محلی v2rayN (پورت mixed)");
            ps.Children.Add(_chkProxyEnabled);

            Grid hpRow = new Grid { Margin = new Thickness(0, 4, 0, 7) };
            hpRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hpRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            hpRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(76) });
            _txtProxyHost = CreateDarkTextBox();
            _txtProxyHost.ToolTip = CreateStyledTooltip("آدرس میزبان پروکسی (معمولاً 127.0.0.1)");
            Grid.SetColumn(_txtProxyHost, 0);
            hpRow.Children.Add(_txtProxyHost);
            _txtProxyPort = CreateDarkTextBox();
            _txtProxyPort.TextAlignment = TextAlignment.Center;
            _txtProxyPort.ToolTip = CreateStyledTooltip("پورت محلی v2rayN (پیش‌فرض 10808)");
            Grid.SetColumn(_txtProxyPort, 2);
            hpRow.Children.Add(_txtProxyPort);
            ps.Children.Add(hpRow);

            ps.Children.Add(CreateRouteSelectorRow("مسیریابی آب‌وهوا و آلودگی:", out _cmbRouteWeather));
            ps.Children.Add(CreateRouteSelectorRow("مسیریابی قیمت تتر (صرافی‌ها):", out _cmbRouteUsdt));
            ps.Children.Add(CreateRouteSelectorRow("مسیریابی سایت time.ir:", out _cmbRouteTimeIr));
            ps.Children.Add(CreateRouteSelectorRow("مسیریابی سامانه برق من:", out _cmbRouteBargheMan));

            proxyCard.Child = ps;
            panel.Children.Add(proxyCard);

            return panel;
        }

        private UIElement CreateRouteSelectorRow(string label, out ComboBox cmb)
        {
            Grid row = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(CreateFieldLabel(label));
            cmb = new ComboBox { Width = 128, FontSize = 10.6 };
            cmb.Items.Add("پیش‌فرض سیستم (پیشنهادی)");
            cmb.Items.Add("پروکسی v2rayN");
            cmb.Items.Add("مستقیم (بدون پروکسی)");
            Grid.SetColumn(cmb, 1);
            row.Children.Add(cmb);
            return row;
        }

        private void UpdateProxyLiveBadge()
        {
            if (_lblProxyLiveStatus == null || _net == null) return;
            bool up = _net.IsLocalProxyListening();
            _lblProxyLiveStatus.Text = up ? "● v2rayN فعال" : "● پروکسی خاموش";
            _lblProxyLiveStatus.Foreground = up ? CreateBrush("#34D399") : CreateBrush("#94A3B8");
        }

        private static int RouteStringToIndex(string mode)
        {
            if (string.Equals(mode, "Proxy", StringComparison.OrdinalIgnoreCase)) return 1;
            if (string.Equals(mode, "Direct", StringComparison.OrdinalIgnoreCase)) return 2;
            return 0; // Auto
        }

        private static string IndexToRouteString(int idx)
        {
            if (idx == 1) return "Proxy";
            if (idx == 2) return "Direct";
            return "System";
        }

        private StackPanel BuildBargheManTab()
        {
            StackPanel panel = new StackPanel();

            // 1. Credentials + In-App OTP (Manual & Auto)
            Border credCard = CreateSettingsCard();
            StackPanel cs = new StackPanel();
            cs.Children.Add(new TextBlock { Text = "اتصال و تمدید ورود برق من (OTP)", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = CreateBrush("#FBBF24"), Margin = new Thickness(0, 0, 0, 6) });

            cs.Children.Add(CreateFieldLabel("شناسه قبض ۱۳ رقمی:"));
            _txtBillId = CreateDarkTextBox();
            _txtBillId.Margin = new Thickness(0, 3, 0, 7);
            cs.Children.Add(_txtBillId);

            // Mobile + Send OTP row
            cs.Children.Add(CreateFieldLabel("ورود پیامکی سریع (شماره موبایل):"));
            Grid mobRow = new Grid { Margin = new Thickness(0, 3, 0, 6) };
            mobRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            mobRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            mobRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _txtMobile = CreateDarkTextBox();
            Grid.SetColumn(_txtMobile, 0);
            mobRow.Children.Add(_txtMobile);
            Button sendOtpBtn = CreateSmallPillButton("ارسال کد");
            sendOtpBtn.Click += delegate { if (SendOtpRequested != null) SendOtpRequested(_txtMobile.Text); };
            Grid.SetColumn(sendOtpBtn, 2);
            mobRow.Children.Add(sendOtpBtn);
            cs.Children.Add(mobRow);

            // OTP Code + Verify row
            Grid otpRow = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            otpRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            otpRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            otpRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _txtOtpCode = CreateDarkTextBox();
            Grid.SetColumn(_txtOtpCode, 0);
            otpRow.Children.Add(_txtOtpCode);
            Button verifyOtpBtn = CreateSmallPillButton("تایید و دریافت توکن");
            verifyOtpBtn.Click += delegate { if (VerifyOtpRequested != null) VerifyOtpRequested(_txtMobile.Text, _txtOtpCode.Text); };
            Grid.SetColumn(verifyOtpBtn, 2);
            otpRow.Children.Add(verifyOtpBtn);
            cs.Children.Add(otpRow);

            _lblOtpStatus = new TextBlock { FontSize = 10.3, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Justify, Margin = new Thickness(0, 2, 0, 4), Visibility = Visibility.Collapsed };
            cs.Children.Add(_lblOtpStatus);

            _chkAutoOtp = CreateDarkCheckBox("ارسال خودکار کد پیامکی هنگام انقضای توکن");
            cs.Children.Add(_chkAutoOtp);

            cs.Children.Add(CreateFieldLabel("توکن دستی (Bearer Token - جایگزین):"));
            _txtToken = CreateDarkTextBox();
            _txtToken.Margin = new Thickness(0, 3, 0, 0);
            cs.Children.Add(_txtToken);
            credCard.Child = cs;
            panel.Children.Add(credCard);

            // 2. Audio & Visual Outage Alerts
            Border alertCard = CreateSettingsCard();
            StackPanel als = new StackPanel();
            als.Children.Add(new TextBlock { Text = "هشدار صوتی و بصری قبل از خاموشی", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = CreateBrush("#38BDF8"), Margin = new Thickness(0, 0, 0, 5) });
            _chkAlertsEnabled = CreateDarkCheckBox("فعال‌سازی نوتیفیکیشن بصری خاموشی");
            _chkAlertSound = CreateDarkCheckBox("پخش صدای زنگ هشدار");
            als.Children.Add(_chkAlertsEnabled);
            als.Children.Add(_chkAlertSound);
            als.Children.Add(CreateAlertTimingRow("هشدار اول (دقیقه قبل):", out _chkAlert1, out _txtAlert1Mins));
            als.Children.Add(CreateAlertTimingRow("هشدار دوم (دقیقه قبل):", out _chkAlert2, out _txtAlert2Mins));

            Button testAlertBtn = CreateSmallPillButton("🔔 تست صدا و نوتیفیکیشن");
            testAlertBtn.Margin = new Thickness(0, 8, 0, 0);
            testAlertBtn.HorizontalAlignment = HorizontalAlignment.Right;
            testAlertBtn.Click += delegate
            {
                _settings.OutageSoundEnabled = (_chkAlertSound.IsChecked == true);
                if (TestAlertRequested != null) TestAlertRequested();
            };
            als.Children.Add(testAlertBtn);
            alertCard.Child = als;
            panel.Children.Add(alertCard);

            // 3. Smart Pre-Outage Auto-Hibernate
            Border hibCard = CreateSettingsCard();
            StackPanel hbs = new StackPanel();
            hbs.Children.Add(new TextBlock { Text = "محافظت هوشمند سیستم (هایبرنت خودکار)", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = CreateBrush("#FCA5A5"), Margin = new Thickness(0, 0, 0, 5) });
            _chkAutoHibernate = CreateDarkCheckBox("هایبرنت خودکار ویندوز قبل از قطع برق");
            hbs.Children.Add(_chkAutoHibernate);

            hbs.Children.Add(CreateInlineNumberRow("چند دقیقه قبل از خاموشی اجرا شود:", out _txtHiberBeforeMins));
            hbs.Children.Add(CreateInlineNumberRow("مهلت لغو توسط کاربر (ثانیه):", out _txtHiberCountdownSec));

            Grid actRow = new Grid { Margin = new Thickness(0, 6, 0, 4) };
            actRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            actRow.Children.Add(CreateFieldLabel("عملیات حفاظتی سیستم:"));
            _cmbHiberAction = new ComboBox { Width = 135, FontSize = 11 };
            _cmbHiberAction.Items.Add("هایبرنت (پیشنهادی)");
            _cmbHiberAction.Items.Add("حالت خواب (Sleep)");
            _cmbHiberAction.Items.Add("خاموشی کامل");
            Grid.SetColumn(_cmbHiberAction, 1);
            actRow.Children.Add(_cmbHiberAction);
            hbs.Children.Add(actRow);

            _chkSkipHealthyBattery = CreateDarkCheckBox("در لپ‌تاپ با شارژ بالای ۴۰٪ اجرا نشود");
            hbs.Children.Add(_chkSkipHealthyBattery);

            Button testHibBtn = CreateSmallPillButton("⚡ پیش‌نمایش پنجره هایبرنت (آزمایشی)");
            testHibBtn.Margin = new Thickness(0, 8, 0, 0);
            testHibBtn.HorizontalAlignment = HorizontalAlignment.Right;
            testHibBtn.Click += delegate
            {
                if (TestHibernateRequested != null) TestHibernateRequested();
            };
            hbs.Children.Add(testHibBtn);

            hibCard.Child = hbs;
            panel.Children.Add(hibCard);

            return panel;
        }

        private UIElement CreateInlineNumberRow(string label, out TextBox txt)
        {
            Grid row = new Grid { Margin = new Thickness(0, 5, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(CreateFieldLabel(label));
            txt = CreateDarkTextBox();
            txt.Width = 58;
            txt.TextAlignment = TextAlignment.Center;
            txt.Padding = new Thickness(5, 3, 5, 3);
            Grid.SetColumn(txt, 1);
            row.Children.Add(txt);
            return row;
        }

        private UIElement CreateAlertTimingRow(string label, out CheckBox chk, out TextBox txt)
        {
            Grid row = new Grid { Margin = new Thickness(0, 5, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            chk = CreateDarkCheckBox(label);
            chk.Margin = new Thickness(0);
            chk.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(chk, 0);
            row.Children.Add(chk);
            txt = CreateDarkTextBox();
            txt.Width = 58;
            txt.TextAlignment = TextAlignment.Center;
            txt.Padding = new Thickness(5, 3, 5, 3);
            Grid.SetColumn(txt, 1);
            row.Children.Add(txt);
            return row;
        }

        private UIElement CreateSliderRow(string label, double min, double max, double step, out Slider slider, out TextBlock valLabel)
        {
            StackPanel wrap = new StackPanel { Margin = new Thickness(0, 0, 0, 7) };
            Grid top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.Children.Add(CreateFieldLabel(label));
            valLabel = new TextBlock { FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = CreateBrush("#34D399") };
            Grid.SetColumn(valLabel, 1);
            top.Children.Add(valLabel);
            slider = new Slider { Minimum = min, Maximum = max, SmallChange = step, LargeChange = step * 2, IsSnapToTickEnabled = true, TickFrequency = step, Margin = new Thickness(0, 3, 0, 0), FlowDirection = FlowDirection.LeftToRight };
            wrap.Children.Add(top);
            wrap.Children.Add(slider);
            return wrap;
        }

        private void SwitchSettingsTab(int index)
        {
            _tabAppearancePanel.Visibility = (index == 0) ? Visibility.Visible : Visibility.Collapsed;
            _tabGeneralPanel.Visibility = (index == 1) ? Visibility.Visible : Visibility.Collapsed;
            _tabBargheManPanel.Visibility = (index == 2) ? Visibility.Visible : Visibility.Collapsed;
            _tabAboutPanel.Visibility = (index == 3) ? Visibility.Visible : Visibility.Collapsed;

            StyleTabButton(_tabBtnAppearance, index == 0);
            StyleTabButton(_tabBtnGeneral, index == 1);
            StyleTabButton(_tabBtnBargheMan, index == 2);
            StyleTabButton(_tabBtnAbout, index == 3);

            _settingsScroll.ScrollToTop();
            UIElement active = (index == 0) ? (UIElement)_tabAppearancePanel
                : (index == 1 ? (UIElement)_tabGeneralPanel
                : (index == 2 ? (UIElement)_tabBargheManPanel : (UIElement)_tabAboutPanel));
            active.Opacity = 0;
            active.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(180)));
        }

        private void StyleTabButton(Button btn, bool active)
        {
            btn.Background = active ? CreateBrush("#28FFFFFF") : Brushes.Transparent;
            btn.Foreground = active ? CreateBrush("#FFFFFF") : CreateBrush("#94A3B8");
            btn.FontWeight = active ? FontWeights.SemiBold : FontWeights.Normal;
        }

        private void UpdateSwatchHighlights()
        {
            foreach (KeyValuePair<string, Border> kv in _themeSwatchBorders)
            {
                bool selected = string.Equals(kv.Key, _settings.ThemeId, StringComparison.OrdinalIgnoreCase);
                kv.Value.BorderBrush = selected ? CreateBrush("#FFFFFF") : Brushes.Transparent;
            }
        }

        private void SaveAndCloseSettings()
        {
            _settings.ShowMonthlyCalendar = (_chkShowCalendar.IsChecked == true);
            _settings.ShowWeatherAqi = (_chkShowWeather.IsChecked == true);
            _settings.ShowHolidayPlanner = (_chkShowHoliday.IsChecked == true);
            _settings.ShowUsdtPrice = (_chkShowUsdt.IsChecked == true);
            _settings.ShowBargheMan = (_chkShowBargheMan.IsChecked == true);
            _settings.HijriAdjustment = (_cmbHijriOffset.SelectedIndex >= 0) ? (_cmbHijriOffset.SelectedIndex - 1) : 0;

            _settings.WeatherCity = (_cmbCity.SelectedIndex <= 0) ? "AUTO" : _cmbCity.SelectedItem.ToString();

            int hDays;
            if (int.TryParse((_txtHolidayDays.Text ?? string.Empty).Trim(), out hDays) && hDays >= 7 && hDays <= 60) _settings.HolidayLookaheadDays = hDays;
            _settings.ThursdayIsWeekend = (_chkThursdayOff.IsChecked == true);
            _settings.MaxBridgeLeaveDays = Math.Max(0, _cmbMaxBridge.SelectedIndex);

            _settings.ProxyEnabled = (_chkProxyEnabled.IsChecked == true);
            _settings.ProxyHost = string.IsNullOrWhiteSpace(_txtProxyHost.Text) ? "127.0.0.1" : _txtProxyHost.Text.Trim();
            int pPort;
            if (int.TryParse((_txtProxyPort.Text ?? string.Empty).Trim(), out pPort) && pPort >= 1 && pPort <= 65535) _settings.ProxyPort = pPort;
            _settings.RouteWeather = IndexToRouteString(_cmbRouteWeather.SelectedIndex);
            _settings.RouteUsdt = IndexToRouteString(_cmbRouteUsdt.SelectedIndex);
            _settings.RouteTimeIr = IndexToRouteString(_cmbRouteTimeIr.SelectedIndex);
            _settings.RouteBargheMan = IndexToRouteString(_cmbRouteBargheMan.SelectedIndex);

            _settings.BargheManBillId = (_txtBillId.Text ?? string.Empty).Trim();
            _settings.BargheManMobile = (_txtMobile.Text ?? string.Empty).Trim();
            _settings.BargheManAutoOtp = (_chkAutoOtp.IsChecked == true);
            _settings.BargheManToken = (_txtToken.Text ?? string.Empty).Trim();

            _settings.OutageAlertsEnabled = (_chkAlertsEnabled.IsChecked == true);
            _settings.OutageSoundEnabled = (_chkAlertSound.IsChecked == true);
            _settings.Alert1Enabled = (_chkAlert1.IsChecked == true);
            _settings.Alert2Enabled = (_chkAlert2.IsChecked == true);

            int n;
            if (int.TryParse((_txtAlert1Mins.Text ?? string.Empty).Trim(), out n) && n >= 1 && n <= 1440) _settings.Alert1Minutes = n;
            if (int.TryParse((_txtAlert2Mins.Text ?? string.Empty).Trim(), out n) && n >= 1 && n <= 1440) _settings.Alert2Minutes = n;

            _settings.AutoHibernateEnabled = (_chkAutoHibernate.IsChecked == true);
            if (int.TryParse((_txtHiberBeforeMins.Text ?? string.Empty).Trim(), out n) && n >= 1 && n <= 30) _settings.AutoHibernateBeforeMinutes = n;
            if (int.TryParse((_txtHiberCountdownSec.Text ?? string.Empty).Trim(), out n) && n >= 20 && n <= 300) _settings.AutoHibernateCountdownSeconds = n;
            _settings.SkipHibernateOnHealthyBattery = (_chkSkipHealthyBattery.IsChecked == true);
            _settings.AutoHibernateAction = (_cmbHiberAction.SelectedIndex == 1) ? "Sleep" : (_cmbHiberAction.SelectedIndex == 2 ? "Shutdown" : "Hibernate");

            _settings.Save();

            ApplyAppearanceLive();
            ApplyVisibilityFromSettings();
            RefreshClockAndDates();
            RefreshHolidayPlanner();
            if (_settings.ShowMonthlyCalendar) RebuildMonthGrid();
            SetSettingsMode(false);

            if (SettingsSaved != null) SettingsSaved(_settings);
        }

        private void RenderOccasions(TimeIrSnapshot snapshot)
        {
            _occasionsPanel.Children.Clear();
            if (snapshot == null || snapshot.TodayEvents == null || snapshot.TodayEvents.Count == 0)
            {
                _occasionsBorder.Visibility = Visibility.Collapsed;
                return;
            }

            _occasionsBorder.Visibility = Visibility.Visible;
            _occasionsBorder.Background = snapshot.IsTodayHoliday ? CreateBrush("#18F87171") : CreateBrush("#1438BDF8");
            _occasionsBorder.BorderBrush = snapshot.IsTodayHoliday ? CreateBrush("#36F87171") : CreateBrush("#2838BDF8");

            for (int i = 0; i < snapshot.TodayEvents.Count; i++)
            {
                TimeIrEvent ev = snapshot.TodayEvents[i];
                StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, (i == 0) ? 0 : 4, 0, 0) };
                row.Children.Add(new Ellipse { Width = 5, Height = 5, Fill = ev.IsHoliday ? CreateBrush("#F87171") : CreateBrush("#38BDF8"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 1, 7, 0) });
                row.Children.Add(new TextBlock
                {
                    Text = ev.IsHoliday ? (ev.Title + " (تعطیل رسمی)") : ev.Title,
                    FontSize = 11.2,
                    Foreground = ev.IsHoliday ? CreateBrush(_theme.IsLight ? "#991B1B" : "#FECACA") : CreateBrush(_theme.TextPrimaryHex),
                    TextWrapping = TextWrapping.Wrap,
                    MaxWidth = 315
                });
                _occasionsPanel.Children.Add(row);
            }
        }

        private void RefreshClockAndDates()
        {
            DateTime iranNow = _timeIrService.GetCurrentIranTime();
            _clockMainText.Text = CalendarEngine.ToPersianDigits(iranNow.ToString("HH:mm"));
            _clockSecText.Text = ":" + CalendarEngine.ToPersianDigits(iranNow.ToString("ss"));

            CalendarDateInfo displayInfo = CalendarEngine.FromGregorian(_selectedDate, iranNow, _settings.HijriAdjustment);
            TimeIrSnapshot snap = _timeIrService.Latest;
            bool useLiveStrings = (displayInfo.IsToday && snap != null && snap.IsLive);

            _shamsiMainText.Text = (useLiveStrings && !string.IsNullOrEmpty(snap.LiveShamsiDate)) ? snap.LiveShamsiDate : displayInfo.ShamsiFullText;
            _shamsiNumericPill.Text = displayInfo.ShamsiNumeric;
            _qamariMainText.Text = (useLiveStrings && !string.IsNullOrEmpty(snap.LiveQamariDate)) ? snap.LiveQamariDate : displayInfo.QamariFullText;
            _miladiMainText.Text = (useLiveStrings && !string.IsNullOrEmpty(snap.LiveMiladiDate)) ? snap.LiveMiladiDate : displayInfo.MiladiFullText;
        }

        private void RebuildMonthGrid()
        {
            DateTime iranNow = _timeIrService.GetCurrentIranTime();
            _monthTitleText.Text = string.Format("{0} {1}", CalendarEngine.ShamsiMonths[_viewShamsiMonth - 1], CalendarEngine.ToPersianDigits(_viewShamsiYear));
            _monthSpanText.Text = CalendarEngine.GetMonthSpanCaption(_viewShamsiYear, _viewShamsiMonth, _settings.HijriAdjustment);

            List<MonthDayCell> cells = CalendarEngine.BuildShamsiMonthGrid(_viewShamsiYear, _viewShamsiMonth, iranNow, _selectedDate, _settings.HijriAdjustment);
            _daysGrid.Children.Clear();
            for (int i = 0; i < cells.Count; i++) _daysGrid.Children.Add(CreateDayCellElement(cells[i]));
        }

        private UIElement CreateDayCellElement(MonthDayCell cell)
        {
            Border cellBorder = new Border { CornerRadius = new CornerRadius(9), Margin = new Thickness(2), Padding = new Thickness(2, 5, 2, 5), Cursor = Cursors.Hand, Background = Brushes.Transparent, BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent };
            if (cell.IsToday) { cellBorder.Background = CreateBrush(_theme.AccentSoftHex); cellBorder.BorderBrush = CreateBrush(_theme.AccentHex); }
            else if (cell.IsSelected) { cellBorder.Background = CreateBrush("#2438BDF8"); cellBorder.BorderBrush = CreateBrush("#38BDF8"); }

            Brush fg = !cell.IsCurrentMonth ? CreateBrush(_theme.TextMutedHex) : (cell.IsToday ? CreateBrush(_theme.AccentHex) : (cell.IsFriday ? CreateBrush("#F87171") : CreateBrush(_theme.TextPrimaryHex)));
            cellBorder.Child = new TextBlock { Text = CalendarEngine.ToPersianDigits(cell.DateInfo.ShamsiDay), FontSize = 12, FontWeight = (cell.IsToday || cell.IsSelected) ? FontWeights.Bold : FontWeights.Normal, Foreground = fg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

            Brush restBg = cellBorder.Background;
            cellBorder.MouseEnter += delegate { if (!cell.IsToday && !cell.IsSelected) cellBorder.Background = CreateBrush(_theme.ButtonHoverHex); };
            cellBorder.MouseLeave += delegate { cellBorder.Background = restBg; };

            DateTime clickedDate = cell.DateInfo.GregorianDate;
            int clickedYear = cell.DateInfo.ShamsiYear;
            int clickedMonth = cell.DateInfo.ShamsiMonth;
            cellBorder.MouseLeftButtonDown += delegate { _selectedDate = clickedDate; _viewShamsiYear = clickedYear; _viewShamsiMonth = clickedMonth; RefreshClockAndDates(); RebuildMonthGrid(); };
            return cellBorder;
        }

        private void ChangeMonth(int delta)
        {
            _viewShamsiMonth += delta;
            if (_viewShamsiMonth > 12) { _viewShamsiMonth = 1; _viewShamsiYear++; }
            else if (_viewShamsiMonth < 1) { _viewShamsiMonth = 12; _viewShamsiYear--; }
            RebuildMonthGrid();
        }

        private void JumpToToday()
        {
            DateTime iranNow = _timeIrService.GetCurrentIranTime();
            CalendarDateInfo todayInfo = CalendarEngine.FromGregorian(iranNow, iranNow, _settings.HijriAdjustment);
            _selectedDate = iranNow.Date;
            _viewShamsiYear = todayInfo.ShamsiYear;
            _viewShamsiMonth = todayInfo.ShamsiMonth;
            RefreshClockAndDates();
            RebuildMonthGrid();
        }

        private static Border CreateSettingsCard()
        {
            return new Border { CornerRadius = new CornerRadius(12), Background = CreateBrush("#12FFFFFF"), BorderBrush = CreateBrush("#1EFFFFFF"), BorderThickness = new Thickness(1), Padding = new Thickness(12, 10, 12, 10), Margin = new Thickness(0, 0, 0, 9) };
        }

        private static TextBlock CreateFieldLabel(string text)
        {
            return new TextBlock { Text = text, FontSize = 11, Foreground = CreateBrush("#CBD5E1"), VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Justify };
        }

        private static Button CreateTabButton(string text)
        {
            Button btn = new Button { Content = text, FontSize = 11, Foreground = CreateBrush("#94A3B8"), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(4, 6, 4, 6), Cursor = Cursors.Hand };
            btn.Template = CreateRoundedButtonTemplate(8, "#22FFFFFF");
            return btn;
        }

        private static Button CreateSmallPillButton(string text)
        {
            Button btn = new Button { Content = text, FontSize = 10.8, Foreground = CreateBrush("#CBD5E1"), Background = CreateBrush("#16FFFFFF"), BorderBrush = CreateBrush("#24FFFFFF"), BorderThickness = new Thickness(1), Padding = new Thickness(9, 4, 9, 4), Cursor = Cursors.Hand };
            btn.Template = CreateRoundedButtonTemplate(8, "#2CFFFFFF");
            return btn;
        }

        private static Button CreateLinkButton(string text)
        {
            Button btn = new Button { Content = text, FontSize = 10.8, Foreground = CreateBrush("#38BDF8"), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Right, Cursor = Cursors.Hand };
            btn.Template = CreateRoundedButtonTemplate(4, "#1438BDF8");
            return btn;
        }

        private static CheckBox CreateDarkCheckBox(string label)
        {
            return new CheckBox { Content = new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Justify }, Foreground = CreateBrush("#E2E8F0"), FontSize = 11.2, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 3.5, 0, 3.5), Cursor = Cursors.Hand };
        }

        private static TextBox CreateDarkTextBox()
        {
            return new TextBox { FontSize = 11.2, Foreground = CreateBrush("#F8FAFC"), CaretBrush = CreateBrush("#34D399"), Background = CreateBrush("#16FFFFFF"), BorderBrush = CreateBrush("#2CFFFFFF"), BorderThickness = new Thickness(1), Padding = new Thickness(8, 5, 8, 5), FlowDirection = FlowDirection.LeftToRight };
        }

        private static ToolTip CreateStyledTooltip(string text)
        {
            return new ToolTip { Content = text, FlowDirection = FlowDirection.RightToLeft, Background = CreateBrush("#F20F172A"), Foreground = CreateBrush("#E2E8F0"), BorderBrush = CreateBrush("#33FFFFFF"), BorderThickness = new Thickness(1), Padding = new Thickness(10, 7, 10, 7), FontSize = 11.2 };
        }

        private static ControlTemplate CreateRoundedButtonTemplate(double radius, string hoverHex)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, CreateBrush(hoverHex), "bd"));
            tpl.Triggers.Add(hover);
            return tpl;
        }

        private static SolidColorBrush CreateBrush(string hex)
        {
            SolidColorBrush brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }
    }
}
