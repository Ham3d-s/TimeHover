using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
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
        private Button _kbRescueBtn;
        private Button _portalBtn;
        private Button _wormholeBtn;
        private Border _quickToolsDock;
        private int _activePortalsCount;
        private bool _kbRescueActive;
        private string _kbRescueHotkeyLabel;
        private Border _pulsePill;
        private Ellipse _pulseDot;
        private TextBlock _pulseText;
        private ConnectionPulseSnapshot _lastPulseSnap;

        // v2.0.0 Ambient Clipboard Lens
        private Border _clipboardLensCard;
        private TextBlock _clipGlyphText;
        private TextBlock _clipBadgeText;
        private TextBlock _clipPrimaryText;
        private TextBlock _clipSecondaryText;
        private Button _clipCopyBtn;
        private Button _clipDismissBtn;
        private ClipboardLensResult _lastClipResult;


        // v2.0.0 Multi-Asset Market Capsule
        private StackPanel _marketTabsPanel;
        private Grid _marketBodyGrid;
        private TranslateTransform _marketSlide;
        private TextBlock _marketUsdText;
        private Border _marketChangeBadge;
        private TextBlock _marketChangeText;
        private Canvas _marketChartCanvas;
        private Line _marketChartBaseline;
        private Polygon _marketChartArea;
        private Polyline _marketSparkLine;
        private Ellipse _marketChartDotHalo;
        private Ellipse _marketChartDot;
        private MarketBundleSnapshot _lastMarketBundle;
        private string _activeMarketSymbol;
        private DispatcherTimer _marketRotateTimer;
        public string ActiveMarketSymbol { get { return string.IsNullOrEmpty(_activeMarketSymbol) ? "USDT" : _activeMarketSymbol; } }

        // v2.0.0 BargheMan JWT inspector & Settings controls
        private TextBlock _lblJwtStatus;
        private CheckBox _chkKbRescueEnabled;
        private CheckBox _chkKbRescueAutoWatch;
        private ComboBox _cmbKbHotkey;
        private ComboBox _cmbKbDirection;
        private ComboBox _cmbKbLayout;
        private CheckBox _chkKbSwitchLang;
        private ComboBox _cmbKbOutputMode;
        private CheckBox _chkKbShowToast;
        private bool _hasPendingKbRescue;
        private Border _bmSmartConfirmCard;
        private TextBlock _bmSmartSummaryText;
        private TextBlock _bmSmartHintText;
        private Button _bmQuickConfirmBtn;
        private WrapPanel _bmDiscoveredBillsPanel;
        private SmartConnectPreview _lastSmartPreview;
        private DispatcherTimer _bmClipboardSnifferTimer;
        private string _bmLastSniffedClip;
        private DateTime _bmSnifferExpiresUtc;
        public bool HasPendingKeyboardRescue { get { return _hasPendingKbRescue; } }
        private TextBox _txtMktSearch;
        private TextBlock _lblMktPickedCount;
        private StackPanel _mktCatalogPanel;
        private HashSet<string> _selectedMarketSymbols;
        private ComboBox _cmbMktDefault;
        private ComboBox _cmbMktUnit;
        private ComboBox _cmbMktLiveTick;
        private CheckBox _chkMktSparkline;
        private CheckBox _chkMktChange24;
        private TextBox _txtMktRotateSec;
        private TextBox _txtBmCustomFeedUrl;

        // v2.0.0 — Granular visibility & per-module refresh interval controls
        private StackPanel _qamariStack;
        private StackPanel _miladiStack;
        private CheckBox _chkShowHijriDate;
        private CheckBox _chkShowGregDate;
        private CheckBox _chkShowOccasions;
        private CheckBox _chkShowHdrRefresh;
        private CheckBox _chkShowHdrKb;
        private CheckBox _chkShowHdrPortal;
        private CheckBox _chkShowHdrWormhole;
        private CheckBox _chkPortalEnabled;
        private ComboBox _cmbPortalHotkey;
        private CheckBox _chkWormholeEnabled;
        private TextBox _txtWormholeTimeout;
        private TextBox _txtWormholePort;
        private CheckBox _chkWhAllowFiles;
        private CheckBox _chkWhAllowRemote;
        private CheckBox _chkWhAllowMirror;
        private CheckBox _chkWhAllowBurn;
        private ComboBox _cmbWhMirrorQuality;
        private TextBox _txtWhReceiveDir;
        private ComboBox _cmbWhConnectMode;
        private ComboBox _cmbWhTunnelRoute;
        private ComboBox _cmbWhProxyProto;
        private CheckBox _chkWhMeshVpn;
        private CheckBox _chkWhWebSocket;
        private TextBox _txtWhCustomTunnel;
        private TextBox _txtRefMarketMins;
        private TextBox _txtRefWeatherMins;
        private TextBox _txtRefBmMins;
        private TextBox _txtRefTimeIrMins;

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
        private CheckBox _chkClipLensEnabled;
        private CheckBox _chkClipLensCurrency;
        private CheckBox _chkClipLensDates;
        private CheckBox _chkShowPulse;
        private TextBox _txtPulseInterval;
        private CheckBox _chkTrayTelemetry;
        private ComboBox _cmbTrayMetric;
        private CheckBox _chkTrayOutageDot;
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
        public event Action<string> ClipboardLensDismissed;
        public event Action PulseRefreshRequested;
        public event Action KeyboardRescueToggled;
        public event Action PortalCaptureRequested;
        public event Action PortalCloseAllRequested;
        public event Action<string[]> WormholeRequested;
        public event Action<string, string> BargheManDiagnosticsRequested;
        public event Action<string, string, string> BargheManSmartConnectRequested;
        public event Action<string, string, BargheManSnapshot> BargheManQuickConfirmRequested;
        public event Action BargheManRetryRequested;
        public event Action ActiveMarketSymbolChanged;

        public CalendarPopupWindow(TimeIrService timeIrService, NetworkClientFactory net, AppSettings settings)
        {
            _timeIrService = timeIrService;
            _net = net;
            _settings = settings;
            _theme = ThemePalette.GetById(_settings.ThemeId);
            _themeSwatchBorders = new Dictionary<string, Border>();
            _activeMarketSymbol = string.IsNullOrEmpty(_settings.MarketDefaultAsset) ? "USDT" : _settings.MarketDefaultAsset;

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

            AllowDrop = true;
            Drop += delegate (object s, DragEventArgs e)
            {
                if (!_settings.WormholeEnabled) return;
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (dropped != null && dropped.Length > 0 && WormholeRequested != null)
                    {
                        WormholeRequested(dropped);
                    }
                }
            };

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
                _usdtSubText.Text = "در حال دریافت...";
                _usdtSubText.Visibility = Visibility.Visible;
                _usdtCard.ToolTip = null;
                return;
            }

            _usdtPriceText.Text = UsdtPriceService.FormatToman(snapshot.AverageToman);
            _usdtSubText.Text = string.Empty;
            _usdtSubText.Visibility = Visibility.Collapsed;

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

        public void SetActivePortalsCount(int count)
        {
            _activePortalsCount = count;
            if (_portalBtn != null)
            {
                bool active = count > 0;
                _portalBtn.Content = active
                    ? string.Format("⧉ پرتال ({0})", CalendarEngine.ToPersianDigits(count))
                    : "⧉ پرتال زنده";
                _portalBtn.Foreground = active ? CreateBrush("#34D399") : CreateBrush(_theme.TextSecondaryHex);
                _portalBtn.BorderBrush = active ? CreateBrush("#6634D399") : CreateBrush(_theme.CardBorderHex);
                _portalBtn.Background = active ? CreateBrush("#2210B981") : CreateBrush(_theme.ButtonBgHex);
                string tip = active
                    ? string.Format("پرتال زنده ({0} فعال) • کلیک چپ: پرتال جدید ({1}) | کلیک راست: بستن همه", CalendarEngine.ToPersianDigits(count), _settings.PortalHotkey ?? "Alt+P")
                    : string.Format("برش ۶۰fps از هر تکه یا کل پنجره ({0})", _settings.PortalHotkey ?? "Alt+P");
                _portalBtn.ToolTip = CreateStyledTooltip(tip);
            }
        }

        public void SetKeyboardRescueState(bool autoWatchActive, string hotkeyLabel)
        {
            _kbRescueActive = autoWatchActive;
            _kbRescueHotkeyLabel = string.IsNullOrEmpty(hotkeyLabel) ? "Alt+Q" : hotkeyLabel;
            UpdateKeyboardRescueButtonVisual();
        }

        private void UpdateKeyboardRescueButtonVisual()
        {
            if (_kbRescueBtn == null) return;
            if (_hasPendingKbRescue)
            {
                _kbRescueBtn.Content = "⌨•";
                _kbRescueBtn.Foreground = CreateBrush("#67E8F9");
                _kbRescueBtn.BorderBrush = CreateBrush("#CC22D3EE");
                _kbRescueBtn.Background = CreateBrush("#3822D3EE");
                _kbRescueBtn.ToolTip = CreateStyledTooltip("✨ متن اصلاح‌شده جدید در کادر برنامه آماده مشاهده و کپی است!");
                return;
            }
            _kbRescueBtn.Content = "⌨";
            _kbRescueBtn.Foreground = _kbRescueActive ? CreateBrush("#22D3EE") : CreateBrush(_theme.TextMutedHex);
            _kbRescueBtn.BorderBrush = _kbRescueActive ? CreateBrush("#6622D3EE") : CreateBrush(_theme.CardBorderHex);
            _kbRescueBtn.Background = _kbRescueActive ? CreateBrush("#2022D3EE") : CreateBrush(_theme.ButtonBgHex);
            string tip = _kbRescueActive
                ? string.Format("نجات‌دهنده هوشمند کیبورد فعال است ⌨\nکلید میانبر اصلاح فوری: {0}\nبرای خاموش کردن مراقبت خودکار کلیک کنید", _kbRescueHotkeyLabel)
                : string.Format("نجات‌دهنده کیبورد (غیرفعال)\nکلید میانبر: {0}\nبرای فعال‌سازی مراقبت خودکار کلیک کنید", _kbRescueHotkeyLabel);
            _kbRescueBtn.ToolTip = CreateStyledTooltip(tip);
        }

        public void ShowKeyboardRescueResult(KeyboardRescueResult res)
        {
            if (res == null || !res.Changed || _clipboardLensCard == null) return;
            _hasPendingKbRescue = true;
            ClipboardLensResult lensFromKb = new ClipboardLensResult
            {
                Kind = ClipboardLensKind.Date,
                SourceRaw = res.OriginalText,
                Glyph = "⌨",
                BadgeLabel = res.ReplacedInPlace ? (res.DirectionLabel + " • جایگزین شد ✓") : res.DirectionLabel,
                PrimaryText = res.FixedText,
                SecondaryText = res.ReplacedInPlace
                    ? "در کادر مبدا جایگزین شد و اینجا هم برای کپی یا بررسی آماده است"
                    : "متن صحیح آماده است — با یک کلیک کپی کنید",
                CopyText = res.FixedText,
                AccentHex = "#22D3EE"
            };
            ApplyClipboardLensResult(lensFromKb, true);
            UpdateKeyboardRescueButtonVisual();
            if (IsVisible)
            {
                HighlightKeyboardRescueCard();
            }
        }

        public void HighlightKeyboardRescueCard()
        {
            if (_clipboardLensCard != null && _clipboardLensCard.Visibility == Visibility.Visible)
            {
                PulseElement(_clipboardLensCard);
            }
            if (_hasPendingKbRescue)
            {
                _hasPendingKbRescue = false;
                UpdateKeyboardRescueButtonVisual();
            }
        }

        public void ClearPendingKeyboardRescue()
        {
            _hasPendingKbRescue = false;
            UpdateKeyboardRescueButtonVisual();
        }

        public void ApplyMarketBundleSnapshot(MarketBundleSnapshot bundle)
        {
            _lastMarketBundle = bundle;
            RebuildMarketTabs();
            RenderActiveMarketAsset(false);
        }

        public void ApplyLiveMarketTick(MarketAssetSnapshot liveSnap)
        {
            if (liveSnap == null || !liveSnap.HasData) return;
            if (_lastMarketBundle == null) _lastMarketBundle = new MarketBundleSnapshot();
            _lastMarketBundle.Assets[liveSnap.Symbol] = liveSnap;
            if (string.Equals(liveSnap.Symbol, ActiveMarketSymbol, StringComparison.OrdinalIgnoreCase))
            {
                RenderActiveMarketAsset(false);
                if (_marketChartDotHalo != null)
                {
                    DoubleAnimation pulse = new DoubleAnimation(0.95, 0.28, TimeSpan.FromMilliseconds(550));
                    _marketChartDotHalo.BeginAnimation(OpacityProperty, pulse);
                }
            }
        }

        private List<string> GetConfiguredMarketSymbols()
        {
            List<string> list = new List<string>();
            string raw = string.IsNullOrWhiteSpace(_settings.MarketEnabledAssets) ? "USDT,BTC,GRAM" : _settings.MarketEnabledAssets;
            string[] parts = raw.Split(new char[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string sym = parts[i].Trim().ToUpperInvariant();
                if (!string.IsNullOrEmpty(sym) && !list.Contains(sym)) list.Add(sym);
            }
            if (list.Count == 0) { list.Add("USDT"); list.Add("BTC"); list.Add("GRAM"); }
            return list;
        }

        private void RebuildMarketTabs()
        {
            if (_marketTabsPanel == null) return;
            _marketTabsPanel.Children.Clear();
            List<string> syms = GetConfiguredMarketSymbols();
            if (!syms.Contains(_activeMarketSymbol)) _activeMarketSymbol = syms[0];

            for (int i = 0; i < syms.Count; i++)
            {
                string sym = syms[i];
                bool isSelected = string.Equals(sym, _activeMarketSymbol, StringComparison.OrdinalIgnoreCase);
                string accent = MarketAssetsService.GetAccentHex(sym);

                Border pill = new Border
                {
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(7, 2.5, 7, 2.5),
                    Margin = new Thickness(0, 0, 5, 0),
                    Cursor = Cursors.Hand,
                    BorderThickness = new Thickness(1),
                    Background = isSelected ? CreateBrush("#24" + accent.TrimStart('#')) : CreateBrush("#0DFFFFFF"),
                    BorderBrush = isSelected ? CreateBrush("#77" + accent.TrimStart('#')) : CreateBrush("#18FFFFFF")
                };
                pill.Child = new TextBlock
                {
                    Text = MarketAssetsService.GetGlyph(sym) + " " + MarketAssetsService.GetNameFa(sym),
                    FontSize = 9.8,
                    FontWeight = isSelected ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = isSelected ? CreateBrush(accent) : CreateBrush(_theme.TextMutedHex)
                };
                string captured = sym;
                pill.MouseLeftButtonDown += delegate
                {
                    if (!string.Equals(_activeMarketSymbol, captured, StringComparison.OrdinalIgnoreCase))
                    {
                        _activeMarketSymbol = captured;
                        RebuildMarketTabs();
                        RenderActiveMarketAsset(true);
                        if (ActiveMarketSymbolChanged != null) ActiveMarketSymbolChanged();
                    }
                };
                _marketTabsPanel.Children.Add(pill);
            }
        }

        private void CycleMarketAsset(int step)
        {
            List<string> syms = GetConfiguredMarketSymbols();
            if (syms.Count <= 1) return;
            int idx = syms.IndexOf(_activeMarketSymbol);
            if (idx < 0) idx = 0;
            idx = (idx + step + syms.Count) % syms.Count;
            _activeMarketSymbol = syms[idx];
            RebuildMarketTabs();
            RenderActiveMarketAsset(true);
        }

        private void RenderActiveMarketAsset(bool animate)
        {
            if (_usdtPriceText == null) return;
            string sym = string.IsNullOrEmpty(_activeMarketSymbol) ? "USDT" : _activeMarketSymbol;
            string accent = MarketAssetsService.GetAccentHex(sym);

            _usdtIconGlyph.Text = MarketAssetsService.GetGlyph(sym);
            _usdtIconGlyph.Foreground = CreateBrush(accent);
            _usdtIconBadge.Background = CreateBrush("#22" + accent.TrimStart('#'));
            _usdtTitleText.Text = "قیمت لحظه‌ای " + MarketAssetsService.GetNameFa(sym);

            if (animate && _marketBodyGrid != null && _marketSlide != null)
            {
                CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
                _marketBodyGrid.Opacity = 0.25;
                _marketSlide.X = -14;
                _marketBodyGrid.BeginAnimation(OpacityProperty, new DoubleAnimation(1.0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
                _marketSlide.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(0.0, TimeSpan.FromMilliseconds(220)) { EasingFunction = ease });
            }

            MarketAssetSnapshot snap = (_lastMarketBundle != null) ? _lastMarketBundle.Get(sym) : null;
            if (snap == null || !snap.HasData)
            {
                _usdtPriceText.Text = "---";
                _usdtUnitText.Text = "تومان";
                _usdtSubText.Text = "در حال دریافت...";
                _usdtSubText.Visibility = Visibility.Visible;
                if (_marketUsdText != null) _marketUsdText.Visibility = Visibility.Collapsed;
                if (_marketChangeBadge != null) _marketChangeBadge.Visibility = Visibility.Collapsed;
                if (_marketChartCanvas != null) _marketChartCanvas.Visibility = Visibility.Collapsed;
                return;
            }

            string unitMode = _settings.MarketDisplayUnit ?? "Both";
            bool showUsdOnly = string.Equals(unitMode, "Usd", StringComparison.OrdinalIgnoreCase) && sym != "USDT";
            bool showTomanOnly = string.Equals(unitMode, "Toman", StringComparison.OrdinalIgnoreCase);

            _usdtPriceText.Foreground = CreateBrush(accent);
            if (showUsdOnly || snap.PriceToman <= 0)
            {
                _usdtPriceText.Text = MarketAssetsService.FormatUsdSmart(snap.PriceUsd);
                _usdtUnitText.Text = "دلار";
                if (_marketUsdText != null) _marketUsdText.Visibility = Visibility.Collapsed;
            }
            else
            {
                _usdtPriceText.Text = UsdtPriceService.FormatToman(snap.PriceToman);
                _usdtUnitText.Text = "تومان";
                if (_marketUsdText != null)
                {
                    if (!showTomanOnly && sym != "USDT" && snap.PriceUsd > 0)
                    {
                        _marketUsdText.Text = MarketAssetsService.FormatUsdSmart(snap.PriceUsd);
                        _marketUsdText.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        _marketUsdText.Visibility = Visibility.Collapsed;
                    }
                }
            }

            _usdtSubText.Text = string.Empty;
            _usdtSubText.Visibility = Visibility.Collapsed;

            if (_marketChangeBadge != null && _marketChangeText != null)
            {
                if (_settings.MarketShowChange24h && snap.HasChange24h)
                {
                    bool up = (snap.Change24hPct >= 0);
                    string arrow = up ? "▲" : "▼";
                    string pct = CalendarEngine.ToPersianDigits(Math.Abs(snap.Change24hPct).ToString("0.00", CultureInfo.InvariantCulture));
                    _marketChangeText.Text = string.Format("{0}{1}٪ {2}", up ? "+" : "-", pct, arrow);
                    _marketChangeText.Foreground = CreateBrush(up ? "#34D399" : "#FB7185");
                    _marketChangeBadge.Background = CreateBrush(up ? "#1E10B981" : "#1EF43F5E");
                    _marketChangeBadge.Visibility = Visibility.Visible;
                }
                else
                {
                    _marketChangeBadge.Visibility = Visibility.Collapsed;
                }
            }

            if (_marketChartCanvas != null && _marketSparkLine != null)
            {
                if (_settings.MarketShowSparkline && snap.Sparkline != null && snap.Sparkline.Count >= 2)
                {
                    PointCollection linePts = new PointCollection();
                    PointCollection areaPts = new PointCollection();
                    double minV = snap.Sparkline[0], maxV = snap.Sparkline[0];
                    for (int i = 1; i < snap.Sparkline.Count; i++)
                    {
                        if (snap.Sparkline[i] < minV) minV = snap.Sparkline[i];
                        if (snap.Sparkline[i] > maxV) maxV = snap.Sparkline[i];
                    }
                    double span = maxV - minV;
                    bool flat = (span < 0.0000001);
                    if (flat) span = 1.0;
                    double w = 104.0, h = 30.0;
                    double padTop = 4.0, padBot = 4.0, usableH = h - padTop - padBot;
                    double lastX = 0, lastY = h / 2.0;
                    areaPts.Add(new Point(0, h));
                    for (int i = 0; i < snap.Sparkline.Count; i++)
                    {
                        double x = (snap.Sparkline.Count == 1) ? 0 : (w * i / (snap.Sparkline.Count - 1));
                        double y = flat ? (h / 2.0) : (padTop + usableH - ((snap.Sparkline[i] - minV) / span) * usableH);
                        linePts.Add(new Point(x, y));
                        areaPts.Add(new Point(x, y));
                        lastX = x; lastY = y;
                    }
                    areaPts.Add(new Point(lastX, h));

                    string strokeHex = accent;
                    if (snap.HasChange24h)
                    {
                        strokeHex = (snap.Change24hPct >= 0) ? "#34D399" : "#FB7185";
                    }
                    string bareHex = strokeHex.TrimStart('#');

                    if (_marketChartBaseline != null)
                    {
                        double firstY = linePts[0].Y;
                        _marketChartBaseline.Y1 = firstY;
                        _marketChartBaseline.Y2 = firstY;
                        _marketChartBaseline.Stroke = CreateBrush("#33" + bareHex);
                    }
                    if (_marketChartArea != null)
                    {
                        _marketChartArea.Points = areaPts;
                        LinearGradientBrush grad = new LinearGradientBrush();
                        grad.StartPoint = new Point(0, 0);
                        grad.EndPoint = new Point(0, 1);
                        grad.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#4A" + bareHex), 0.0));
                        grad.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#00" + bareHex), 1.0));
                        _marketChartArea.Fill = grad;
                    }
                    _marketSparkLine.Points = linePts;
                    _marketSparkLine.Stroke = CreateBrush(strokeHex);
                    if (_marketChartDotHalo != null && _marketChartDot != null)
                    {
                        _marketChartDotHalo.Fill = CreateBrush("#55" + bareHex);
                        _marketChartDot.Fill = CreateBrush(strokeHex);
                        Canvas.SetLeft(_marketChartDotHalo, lastX - 5.0);
                        Canvas.SetTop(_marketChartDotHalo, lastY - 5.0);
                        Canvas.SetLeft(_marketChartDot, lastX - 2.5);
                        Canvas.SetTop(_marketChartDot, lastY - 2.5);
                    }
                    _marketChartCanvas.Visibility = Visibility.Visible;
                }
                else
                {
                    _marketChartCanvas.Visibility = Visibility.Collapsed;
                }
            }

            StringBuilder tip = new StringBuilder();
            tip.AppendFormat("جزئیات منابع لحظه‌ای {0}:", snap.NameFa);
            tip.AppendLine();
            for (int i = 0; i < snap.Quotes.Count; i++)
            {
                AssetSourceQuote q = snap.Quotes[i];
                if (sym == "USDT")
                {
                    tip.AppendFormat("• {0}: {1} تومان", q.SourceName, UsdtPriceService.FormatToman(q.PriceToman));
                }
                else
                {
                    tip.AppendFormat("• {0}: {1}", q.SourceName, MarketAssetsService.FormatUsdSmart(q.PriceUsd));
                    if (q.PriceToman > 0) tip.AppendFormat(" ({0} ت)", UsdtPriceService.FormatToman(q.PriceToman));
                }
                if (i < snap.Quotes.Count - 1) tip.AppendLine();
            }
            _usdtCard.ToolTip = CreateStyledTooltip(tip.ToString());
        }

        public void ApplyClipboardLensResult(ClipboardLensResult res)
        {
            ApplyClipboardLensResult(res, false);
        }

        public void ApplyClipboardLensResult(ClipboardLensResult res, bool forceShowForKbRescue)
        {
            _lastClipResult = res;
            if (_clipboardLensCard == null) return;
            if (res == null || (!forceShowForKbRescue && !_settings.ClipboardLensEnabled))
            {
                _clipboardLensCard.Visibility = Visibility.Collapsed;
                return;
            }

            _clipGlyphText.Text = res.Glyph ?? "✨";
            _clipBadgeText.Text = res.BadgeLabel ?? "لنز کلیپ‌بورد";
            _clipPrimaryText.Text = res.PrimaryText ?? string.Empty;
            _clipSecondaryText.Text = res.SecondaryText ?? string.Empty;
            _clipCopyBtn.Content = "کپی";
            _clipboardLensCard.BorderBrush = CreateBrush(string.IsNullOrEmpty(res.AccentHex) ? _theme.AccentHex : res.AccentHex);
            _clipboardLensCard.Visibility = Visibility.Visible;
        }

        public void ApplyConnectionPulseSnapshot(ConnectionPulseSnapshot snap)
        {
            _lastPulseSnap = snap;
            if (_pulsePill == null) return;
            if (!_settings.ShowConnectionPulse)
            {
                _pulsePill.Visibility = Visibility.Collapsed;
                return;
            }
            _pulsePill.Visibility = Visibility.Visible;

            if (snap == null || snap.Health == PulseHealth.Unknown)
            {
                _pulseDot.Fill = CreateBrush("#94A3B8");
                _pulseText.Text = "...";
                _pulsePill.ToolTip = CreateStyledTooltip("در حال بررسی سلامت اتصال داخلی و تونل v2rayN...");
                return;
            }

            _pulseDot.Fill = CreateBrush(snap.StatusColorHex);
            if (snap.Health == PulseHealth.BothHealthy)
            {
                string country = string.IsNullOrEmpty(snap.ExitCountryCode) ? string.Empty : (snap.ExitCountryCode + " ");
                _pulseText.Text = string.Format("{0}ms", CalendarEngine.ToPersianDigits(snap.TunnelMs > 0 ? snap.TunnelMs : snap.DirectIranMs));
                if (!string.IsNullOrEmpty(country)) _pulseText.Text = country + _pulseText.Text;
            }
            else if (snap.Health == PulseHealth.IranOnlyTunnelDown)
            {
                _pulseText.Text = "تونل ✗";
            }
            else if (snap.Health == PulseHealth.TunnelOnlyIranDown)
            {
                _pulseText.Text = "تونل ✓";
            }
            else
            {
                _pulseText.Text = "آفلاین";
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("رادار سلامت اتصال: " + snap.StatusLabelFa);
            sb.AppendFormat("• شبکه داخلی (مستقیم): {0}", snap.DirectIranOk ? (CalendarEngine.ToPersianDigits(snap.DirectIranMs) + " ms ✓") : "عدم پاسخ ✗");
            sb.AppendLine();
            string tunName = snap.CheckedViaProxy ? "تونل v2rayN" : "اینترنت جهانی";
            if (snap.CheckedViaProxy && !snap.ProxyPortOpen)
            {
                sb.AppendFormat("• {0}: پورت محلی بسته است ✗", tunName);
            }
            else
            {
                sb.AppendFormat("• {0}: {1}", tunName, snap.TunnelOk ? (CalendarEngine.ToPersianDigits(snap.TunnelMs) + " ms ✓") : "عدم پاسخ ✗");
            }
            if (!string.IsNullOrEmpty(snap.ExitCountryCode))
            {
                sb.AppendLine();
                sb.AppendFormat("• موقعیت خروجی: {0}{1}", snap.ExitCountryCode, string.IsNullOrEmpty(snap.ExitIp) ? string.Empty : (" (" + snap.ExitIp + ")"));
            }
            sb.AppendLine();
            sb.Append("برای تست مجدد کلیک کنید");
            _pulsePill.ToolTip = CreateStyledTooltip(sb.ToString());
        }

        public void ApplyBargheManSnapshot(BargheManSnapshot snapshot)
        {
            _lastBargheManSnap = snapshot;
            _bargheManBodyPanel.Children.Clear();

            if (snapshot == null || snapshot.State == BargheManState.NotConfigured)
            {
                _bargheManStatusText.Text = "تنظیم نشده";
                _bargheManStatusText.Foreground = CreateBrush(_theme.TextMutedHex);
                Button setupBtn = CreateLinkButton("⚡ اتصال هوشمند تک‌کلیک برق من  ←");
                setupBtn.Click += delegate
                {
                    SetSettingsMode(true);
                    SwitchSettingsTab(2);
                    TriggerBargheManSmartConnect(false);
                };
                _bargheManBodyPanel.Children.Add(setupBtn);
                return;
            }

            DateTime iranNow = _timeIrService.GetCurrentIranTime();

            if (snapshot.State == BargheManState.AuthError)
            {
                _bargheManStatusText.Text = "توکن منقضی شده";
                _bargheManStatusText.Foreground = CreateBrush("#F87171");
                Button fixBtn = CreateLinkButton("⚡ تمدید هوشمند تک‌کلیک برق من  ←");
                fixBtn.Click += delegate
                {
                    SetSettingsMode(true);
                    SwitchSettingsTab(2);
                    TriggerBargheManSmartConnect(true);
                };
                _bargheManBodyPanel.Children.Add(fixBtn);
                if (snapshot.IsFromOfflineCache && snapshot.Outages != null && snapshot.Outages.Count > 0)
                {
                    RenderBargheManOutageList(snapshot, iranNow, true);
                }
                return;
            }

            if (snapshot.State == BargheManState.NetworkError)
            {
                _bargheManStatusText.Text = string.IsNullOrEmpty(snapshot.Message) ? "خطا در ارتباط با سامانه" : snapshot.Message;
                _bargheManStatusText.Foreground = CreateBrush("#F59E0B");

                StackPanel actionRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 2) };
                Button retryBtn = CreateSmallPillButton("🔄 تلاش مجدد");
                retryBtn.Click += delegate { if (BargheManRetryRequested != null) BargheManRetryRequested(); };
                actionRow.Children.Add(retryBtn);

                if (snapshot.NeedsVerifyUser)
                {
                    Button verifyBtn = CreateSmallPillButton("تکمیل احراز هویت ↗");
                    verifyBtn.Margin = new Thickness(6, 0, 0, 0);
                    verifyBtn.Click += delegate
                    {
                        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://bargheman.com/profile/verify-user") { UseShellExecute = true }); }
                        catch { }
                    };
                    actionRow.Children.Add(verifyBtn);
                }
                _bargheManBodyPanel.Children.Add(actionRow);

                if (snapshot.IsFromOfflineCache && snapshot.Outages != null && snapshot.Outages.Count > 0)
                {
                    RenderBargheManOutageList(snapshot, iranNow, true);
                }
                return;
            }

            if (snapshot.Outages == null || snapshot.Outages.Count == 0)
            {
                string syncNote = (snapshot.LastUpdatedUtc > DateTime.MinValue)
                    ? string.Format("  •  بروزرسانی {0}", CalendarEngine.ToPersianDigits(snapshot.LastUpdatedUtc.AddHours(3.5).ToString("HH:mm", CultureInfo.InvariantCulture)))
                    : string.Empty;
                _bargheManStatusText.Text = "✓ بدون خاموشی برنامه‌ریزی‌شده تا ۵ روز آینده" + syncNote;
                _bargheManStatusText.Foreground = CreateBrush(_theme.AccentHex);
                if (snapshot.TokenExpiringSoon)
                {
                    Button soonBtn = CreateLinkButton("⏳ اعتبار توکن کمتر از ۲۴ ساعت — تمدید هوشمند  ←");
                    soonBtn.Click += delegate { SetSettingsMode(true); SwitchSettingsTab(2); TriggerBargheManSmartConnect(true); };
                    _bargheManBodyPanel.Children.Add(soonBtn);
                }
                return;
            }

            bool anyActiveNow = false;
            for (int i = 0; i < snapshot.Outages.Count; i++)
            {
                if (snapshot.Outages[i].IsHappeningNow(iranNow)) { anyActiveNow = true; break; }
            }

            _bargheManStatusText.Text = anyActiveNow
                ? "🔴 خاموشی در حال انجام است!"
                : string.Format("{0} نوبت خاموشی پیش‌رو", CalendarEngine.ToPersianDigits(snapshot.Outages.Count));
            _bargheManStatusText.Foreground = CreateBrush(anyActiveNow ? "#F87171" : "#F59E0B");

            RenderBargheManOutageList(snapshot, iranNow, false);

            if (snapshot.TokenExpiringSoon)
            {
                Button soonBtn = CreateLinkButton("⏳ اعتبار توکن کمتر از ۲۴ ساعت — تمدید هوشمند  ←");
                soonBtn.Click += delegate { SetSettingsMode(true); SwitchSettingsTab(2); TriggerBargheManSmartConnect(true); };
                _bargheManBodyPanel.Children.Add(soonBtn);
            }
        }

        private void RenderBargheManOutageList(BargheManSnapshot snapshot, DateTime iranNow, bool isOffline)
        {
            if (isOffline)
            {
                string ts = (snapshot.LastUpdatedUtc > DateTime.MinValue)
                    ? CalendarEngine.ToPersianDigits(snapshot.LastUpdatedUtc.AddHours(3.5).ToString("HH:mm", CultureInfo.InvariantCulture))
                    : "نامشخص";
                _bargheManBodyPanel.Children.Add(new TextBlock
                {
                    Text = string.Format("📦 نمایش آخرین برنامه ذخیره‌شده (آفلاین • ساعت {0}):", ts),
                    FontSize = 9.8,
                    Foreground = CreateBrush(_theme.TextMutedHex),
                    Margin = new Thickness(0, 4, 0, 0)
                });
            }

            int maxShow = Math.Min(snapshot.Outages.Count, 5);
            for (int i = 0; i < maxShow; i++)
            {
                OutageItem item = snapshot.Outages[i];
                bool activeNow = item.IsHappeningNow(iranNow);
                Border pill = new Border
                {
                    CornerRadius = new CornerRadius(10),
                    Background = CreateBrush(activeNow ? "#26EF4444" : (_theme.IsLight ? "#18F59E0B" : "#1AF59E0B")),
                    BorderBrush = CreateBrush(activeNow ? "#66EF4444" : "#38F59E0B"),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(11, 7, 11, 7),
                    Margin = new Thickness(0, 7, 0, 0)
                };

                StackPanel sp = new StackPanel();
                string countdown = item.GetLiveCountdownFa(iranNow);
                if (!string.IsNullOrEmpty(countdown) && i == 0)
                {
                    sp.Children.Add(new TextBlock
                    {
                        Text = countdown,
                        FontSize = 10.2,
                        FontWeight = FontWeights.Bold,
                        Foreground = CreateBrush(activeNow ? "#FCA5A5" : "#38BDF8"),
                        Margin = new Thickness(0, 0, 0, 2)
                    });
                }

                sp.Children.Add(new TextBlock
                {
                    Text = item.GetFriendlyScheduleLine(iranNow),
                    FontSize = 11.3,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = CreateBrush(activeNow ? "#FEE2E2" : (_theme.IsLight ? "#92400E" : "#FDE68A")),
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

                if (!string.IsNullOrEmpty(item.Address))
                {
                    pill.ToolTip = CreateStyledTooltip("آدرس: " + item.Address);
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

            BeginAnimation(OpacityProperty, null);
            if (!IsVisible)
            {
                Opacity = 0;
                _rootSlide.Y = 12;
                _rootScale.ScaleX = 0.96;
                _rootScale.ScaleY = 0.96;
                Topmost = false;
                Topmost = true;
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
            if (_txtBmCustomFeedUrl != null) _txtBmCustomFeedUrl.Text = _settings.BargheManCustomFeedUrl ?? string.Empty;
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

            _chkClipLensEnabled.IsChecked = _settings.ClipboardLensEnabled;
            _chkClipLensCurrency.IsChecked = _settings.ClipboardLensCurrency;
            _chkClipLensDates.IsChecked = _settings.ClipboardLensDates;
            _chkShowPulse.IsChecked = _settings.ShowConnectionPulse;
            _txtPulseInterval.Text = _settings.PulseIntervalSeconds.ToString(CultureInfo.InvariantCulture);


            _chkTrayTelemetry.IsChecked = _settings.TrayTelemetryEnabled;
            if (string.Equals(_settings.TrayTelemetryMetric, "Pulse", StringComparison.OrdinalIgnoreCase)) _cmbTrayMetric.SelectedIndex = 1;
            else if (string.Equals(_settings.TrayTelemetryMetric, "Off", StringComparison.OrdinalIgnoreCase)) _cmbTrayMetric.SelectedIndex = 2;
            else _cmbTrayMetric.SelectedIndex = 0;
            _chkTrayOutageDot.IsChecked = _settings.TrayOutageDotEnabled;
            UpdateJwtStatusBadge();

            _chkKbRescueEnabled.IsChecked = _settings.KeyboardRescueEnabled;
            _chkKbRescueAutoWatch.IsChecked = _settings.KeyboardRescueAutoWatch;
            _chkKbSwitchLang.IsChecked = _settings.KeyboardRescueSwitchLayout;
            for (int i = 0; i < _cmbKbHotkey.Items.Count; i++)
                if (string.Equals(_cmbKbHotkey.Items[i].ToString(), _settings.KeyboardRescueHotkey, StringComparison.OrdinalIgnoreCase)) { _cmbKbHotkey.SelectedIndex = i; break; }
            if (_cmbKbHotkey.SelectedIndex < 0) _cmbKbHotkey.SelectedIndex = 0;
            _cmbKbDirection.SelectedIndex = string.Equals(_settings.KeyboardRescueDirection, "EnToFa", StringComparison.OrdinalIgnoreCase) ? 1 : (string.Equals(_settings.KeyboardRescueDirection, "FaToEn", StringComparison.OrdinalIgnoreCase) ? 2 : 0);
            _cmbKbLayout.SelectedIndex = string.Equals(_settings.KeyboardRescueLayout, "Legacy", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            string kbMode = KeyboardRescueService.NormalizeOutputMode(_settings.KeyboardRescueOutputMode);
            _cmbKbOutputMode.SelectedIndex = (kbMode == "InPlace") ? 1 : (kbMode == "AppCard" ? 2 : 0);
            _chkKbShowToast.IsChecked = _settings.KeyboardRescueShowToast;

            List<string> enabledSyms = GetConfiguredMarketSymbols();
            _selectedMarketSymbols = new HashSet<string>(enabledSyms, StringComparer.OrdinalIgnoreCase);
            if (_txtMktSearch != null) _txtMktSearch.Text = string.Empty;
            RebuildMarketCatalogChecklist(string.Empty);
            RebuildMarketDefaultCombo(_settings.MarketDefaultAsset);
            _cmbMktUnit.SelectedIndex = string.Equals(_settings.MarketDisplayUnit, "Toman", StringComparison.OrdinalIgnoreCase) ? 1 : (string.Equals(_settings.MarketDisplayUnit, "Usd", StringComparison.OrdinalIgnoreCase) ? 2 : 0);
            if (_cmbMktLiveTick != null)
            {
                int lt = _settings.MarketLiveTickSeconds;
                _cmbMktLiveTick.SelectedIndex = (lt == 1) ? 1 : (lt == 3 ? 2 : (lt == 5 ? 3 : (lt == 10 ? 4 : (lt >= 15 ? 5 : 0))));
            }
            _chkMktSparkline.IsChecked = _settings.MarketShowSparkline;
            _chkMktChange24.IsChecked = _settings.MarketShowChange24h;
            _txtMktRotateSec.Text = _settings.MarketAutoRotateSeconds.ToString(CultureInfo.InvariantCulture);
            _chkShowHijriDate.IsChecked = _settings.ShowHijriDate;
            _chkShowGregDate.IsChecked = _settings.ShowGregorianDate;
            _chkShowOccasions.IsChecked = _settings.ShowOccasions;
            _chkShowHdrRefresh.IsChecked = _settings.ShowHeaderRefreshBtn;
            _chkShowHdrKb.IsChecked = _settings.ShowHeaderKbRescueBtn;
            _chkShowHdrPortal.IsChecked = _settings.ShowHeaderPortalBtn;
            _chkShowHdrWormhole.IsChecked = _settings.ShowHeaderWormholeBtn;
            _chkPortalEnabled.IsChecked = _settings.PortalEnabled;
            for (int i = 0; i < _cmbPortalHotkey.Items.Count; i++)
            {
                if (string.Equals(_cmbPortalHotkey.Items[i].ToString(), _settings.PortalHotkey, StringComparison.OrdinalIgnoreCase)) { _cmbPortalHotkey.SelectedIndex = i; break; }
            }
            if (_cmbPortalHotkey.SelectedIndex < 0) _cmbPortalHotkey.SelectedIndex = 0;
            _chkWormholeEnabled.IsChecked = _settings.WormholeEnabled;
            _txtWormholeTimeout.Text = _settings.WormholeTimeoutMinutes.ToString(CultureInfo.InvariantCulture);
            _txtWormholePort.Text = _settings.WormholePort.ToString(CultureInfo.InvariantCulture);
            _chkWhAllowFiles.IsChecked = _settings.WormholeAllowFiles;
            _chkWhAllowRemote.IsChecked = _settings.WormholeAllowRemote;
            _chkWhAllowMirror.IsChecked = _settings.WormholeAllowMirror;
            _chkWhAllowBurn.IsChecked = _settings.WormholeAllowBurnVault;
            if (string.Equals(_settings.WormholeMirrorQuality, "Fast", StringComparison.OrdinalIgnoreCase)) _cmbWhMirrorQuality.SelectedIndex = 0;
            else if (string.Equals(_settings.WormholeMirrorQuality, "High", StringComparison.OrdinalIgnoreCase)) _cmbWhMirrorQuality.SelectedIndex = 2;
            else if (string.Equals(_settings.WormholeMirrorQuality, "Ultra", StringComparison.OrdinalIgnoreCase)) _cmbWhMirrorQuality.SelectedIndex = 3;
            else _cmbWhMirrorQuality.SelectedIndex = 1;
            _txtWhReceiveDir.Text = _settings.WormholeReceiveDir ?? string.Empty;

            string cm = (_settings.WormholeConnectMode ?? "Auto").Trim();
            if (string.Equals(cm, "LanDirect", StringComparison.OrdinalIgnoreCase)) _cmbWhConnectMode.SelectedIndex = 1;
            else if (string.Equals(cm, "Pinggy", StringComparison.OrdinalIgnoreCase)) _cmbWhConnectMode.SelectedIndex = 2;
            else if (string.Equals(cm, "LocalhostRun", StringComparison.OrdinalIgnoreCase)) _cmbWhConnectMode.SelectedIndex = 3;
            else if (string.Equals(cm, "Cloudflared", StringComparison.OrdinalIgnoreCase)) _cmbWhConnectMode.SelectedIndex = 4;
            else if (string.Equals(cm, "Custom", StringComparison.OrdinalIgnoreCase)) _cmbWhConnectMode.SelectedIndex = 5;
            else _cmbWhConnectMode.SelectedIndex = 0;

            string tr = (_settings.WormholeTunnelRoute ?? "Auto").Trim();
            if (string.Equals(tr, "ProxyOnly", StringComparison.OrdinalIgnoreCase)) _cmbWhTunnelRoute.SelectedIndex = 1;
            else if (string.Equals(tr, "DirectOnly", StringComparison.OrdinalIgnoreCase)) _cmbWhTunnelRoute.SelectedIndex = 2;
            else _cmbWhTunnelRoute.SelectedIndex = 0;

            string pp = (_settings.WormholeProxyProtocol ?? "Auto").Trim();
            if (string.Equals(pp, "Socks5", StringComparison.OrdinalIgnoreCase)) _cmbWhProxyProto.SelectedIndex = 1;
            else if (string.Equals(pp, "HttpConnect", StringComparison.OrdinalIgnoreCase)) _cmbWhProxyProto.SelectedIndex = 2;
            else _cmbWhProxyProto.SelectedIndex = 0;

            _chkWhMeshVpn.IsChecked = _settings.WormholeIncludeMeshVpn;
            _chkWhWebSocket.IsChecked = _settings.WormholeUseWebSocket;
            _txtWhCustomTunnel.Text = _settings.WormholeCustomTunnelCmd ?? string.Empty;
            _txtRefMarketMins.Text = _settings.RefreshIntervalMarketMinutes.ToString(CultureInfo.InvariantCulture);
            _txtRefWeatherMins.Text = _settings.RefreshIntervalWeatherMinutes.ToString(CultureInfo.InvariantCulture);
            _txtRefBmMins.Text = _settings.RefreshIntervalBargheManMinutes.ToString(CultureInfo.InvariantCulture);
            _txtRefTimeIrMins.Text = _settings.RefreshIntervalTimeIrMinutes.ToString(CultureInfo.InvariantCulture);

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
            ApplyAppearanceWithOverride(_settings.ThemeId, _settings.BackgroundOpacity);
        }

        private void ApplyAppearanceWithOverride(string themeId, double opacity)
        {
            _theme = ThemePalette.GetById(themeId);
            FontFamily = new FontFamily((string.IsNullOrEmpty(_settings.FontFamilyName) ? "Vazirmatn" : _settings.FontFamilyName) + ", Segoe UI, Tahoma");

            _uiZoomTransform.ScaleX = _settings.UiScale;
            _uiZoomTransform.ScaleY = _settings.UiScale;

            _rootCard.CornerRadius = new CornerRadius(_settings.CornerRadius);
            _rootCard.Background = new LinearGradientBrush(
                ThemePalette.WithOpacity(_theme.BgTopHex, opacity),
                ThemePalette.WithOpacity(_theme.BgBottomHex, Math.Min(1.0, opacity + 0.03)),
                new Point(0, 0),
                new Point(1, 1));
            _rootCard.BorderBrush = CreateBrush(_theme.RootBorderHex);

            WindowBlurHelper.SetAcrylicBlur(this, _settings.EnableAcrylic, _theme.GetAcrylicAbgr(opacity));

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

            if (_quickToolsDock != null) StyleGlassCard(_quickToolsDock);
            if (_kbRescueBtn != null) StyleQuickToolPillButton(_kbRescueBtn);
            if (_portalBtn != null) { StyleQuickToolPillButton(_portalBtn); SetActivePortalsCount(_activePortalsCount); }
            if (_wormholeBtn != null) StyleQuickToolPillButton(_wormholeBtn);
            if (_pulsePill != null)
            {
                _pulsePill.Background = CreateBrush(_theme.ButtonBgHex);
                _pulsePill.BorderBrush = CreateBrush(_theme.CardBorderHex);
                _pulseText.Foreground = CreateBrush(_theme.TextSecondaryHex);
            }
            if (_clipboardLensCard != null)
            {
                _clipboardLensCard.Background = CreateBrush(_theme.CardBgHex);
                _clipPrimaryText.Foreground = CreateBrush(_theme.TextPrimaryHex);
                _clipSecondaryText.Foreground = CreateBrush(_theme.TextMutedHex);
            }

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
            if (_pulsePill != null) _pulsePill.Visibility = _settings.ShowConnectionPulse ? Visibility.Visible : Visibility.Collapsed;
            if (_clipboardLensCard != null && !_settings.ClipboardLensEnabled) _clipboardLensCard.Visibility = Visibility.Collapsed;
            if (_refreshBtn != null) _refreshBtn.Visibility = _settings.ShowHeaderRefreshBtn ? Visibility.Visible : Visibility.Collapsed;
            bool showKb = _settings.KeyboardRescueEnabled && _settings.ShowHeaderKbRescueBtn;
            bool showPortal = _settings.PortalEnabled && _settings.ShowHeaderPortalBtn;
            bool showWormhole = _settings.WormholeEnabled && _settings.ShowHeaderWormholeBtn;
            if (_kbRescueBtn != null) _kbRescueBtn.Visibility = showKb ? Visibility.Visible : Visibility.Collapsed;
            if (_portalBtn != null) _portalBtn.Visibility = showPortal ? Visibility.Visible : Visibility.Collapsed;
            if (_wormholeBtn != null) _wormholeBtn.Visibility = showWormhole ? Visibility.Visible : Visibility.Collapsed;
            if (_quickToolsDock != null) _quickToolsDock.Visibility = (showKb || showPortal || showWormhole) ? Visibility.Visible : Visibility.Collapsed;
            if (_qamariStack != null) _qamariStack.Visibility = _settings.ShowHijriDate ? Visibility.Visible : Visibility.Collapsed;
            if (_miladiStack != null) _miladiStack.Visibility = _settings.ShowGregorianDate ? Visibility.Visible : Visibility.Collapsed;
            if (_heroVDivider != null) _heroVDivider.Visibility = (_settings.ShowHijriDate && _settings.ShowGregorianDate) ? Visibility.Visible : Visibility.Collapsed;
            if (_heroDivider != null) _heroDivider.Visibility = (_settings.ShowHijriDate || _settings.ShowGregorianDate) ? Visibility.Visible : Visibility.Collapsed;
            if (_occasionsBorder != null && !_settings.ShowOccasions) _occasionsBorder.Visibility = Visibility.Collapsed;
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
            stack.Children.Add(BuildQuickToolsDock());
            stack.Children.Add(BuildHeroDateCard());
            stack.Children.Add(BuildClipboardLensCard());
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

            _pulsePill = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 4, 8, 4),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                ToolTip = CreateStyledTooltip("رادار سلامت اتصال و تونل v2rayN")
            };
            StackPanel pulseStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _pulseDot = new Ellipse { Width = 7, Height = 7, Fill = CreateBrush("#94A3B8"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0) };
            _pulseText = new TextBlock { Text = "...", FontSize = 10.2, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            pulseStack.Children.Add(_pulseDot);
            pulseStack.Children.Add(_pulseText);
            _pulsePill.Child = pulseStack;
            _pulsePill.MouseLeftButtonDown += delegate { if (PulseRefreshRequested != null) PulseRefreshRequested(); };

            leftActions.Children.Add(_settingsBtn);
            leftActions.Children.Add(_refreshBtn);
            leftActions.Children.Add(_pulsePill);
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

        private void StyleQuickToolPillButton(Button btn)
        {
            btn.Background = CreateBrush(_theme.ButtonBgHex);
            btn.BorderBrush = CreateBrush(_theme.CardBorderHex);
            btn.Foreground = CreateBrush(_theme.TextSecondaryHex);
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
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
            hover.Setters.Add(new Setter(Border.BackgroundProperty, CreateBrush(_theme.ButtonHoverHex), "bd"));
            tpl.Triggers.Add(hover);
            btn.Template = tpl;
        }

        private UIElement BuildQuickToolsDock()
        {
            _quickToolsDock = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(5),
                Margin = new Thickness(0, 0, 0, 9)
            };

            UniformGrid grid = new UniformGrid { Rows = 1 };

            _portalBtn = new Button
            {
                Content = "⧉ پرتال زنده",
                FontSize = 10.4,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 5, 6, 5),
                Margin = new Thickness(2, 0, 2, 0),
                Cursor = Cursors.Hand,
                ToolTip = CreateStyledTooltip("برش زنده ۶۰fps از هر تکه یا کل پنجره (Alt+P)")
            };
            _portalBtn.Click += delegate { if (PortalCaptureRequested != null) PortalCaptureRequested(); };
            _portalBtn.MouseRightButtonUp += delegate { if (_activePortalsCount > 0 && PortalCloseAllRequested != null) PortalCloseAllRequested(); };

            _wormholeBtn = new Button
            {
                Content = "⚡ کرم‌چاله گوشی",
                FontSize = 10.4,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 5, 6, 5),
                Margin = new Thickness(2, 0, 2, 0),
                Cursor = Cursors.Hand,
                ToolTip = CreateStyledTooltip("انتقال دوطرفه گوشی ⇄ کامپیوتر با QR (یا فایل را روی پنجره بکشید)")
            };
            _wormholeBtn.Click += delegate { if (WormholeRequested != null) WormholeRequested(null); };

            _kbRescueBtn = new Button
            {
                Content = "⌨ نجات کیبورد",
                FontSize = 10.4,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 5, 6, 5),
                Margin = new Thickness(2, 0, 2, 0),
                Cursor = Cursors.Hand,
                ToolTip = CreateStyledTooltip("نجات‌دهنده هوشمند کیبورد فارسی ⇄ انگلیسی (Alt+Q)")
            };
            _kbRescueBtn.Click += delegate { if (KeyboardRescueToggled != null) KeyboardRescueToggled(); };

            grid.Children.Add(_portalBtn);
            grid.Children.Add(_wormholeBtn);
            grid.Children.Add(_kbRescueBtn);
            _quickToolsDock.Child = grid;
            return _quickToolsDock;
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

            _qamariStack = new StackPanel(); StackPanel qamariStack = _qamariStack;
            _qamariLabel = new TextBlock { Text = "هجری قمری", FontSize = 10 };
            _qamariMainText = new TextBlock { FontSize = 12, FontWeight = FontWeights.Medium, Margin = new Thickness(0, 3, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            qamariStack.Children.Add(_qamariLabel);
            qamariStack.Children.Add(_qamariMainText);
            Grid.SetColumn(qamariStack, 0);
            subDates.Children.Add(qamariStack);

            _heroVDivider = new Border { Width = 1, Margin = new Thickness(12, 2, 12, 2) };
            Grid.SetColumn(_heroVDivider, 1);
            subDates.Children.Add(_heroVDivider);

            _miladiStack = new StackPanel(); StackPanel miladiStack = _miladiStack;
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

        private UIElement BuildClipboardLensCard()
        {
            _clipboardLensCard = new Border
            {
                CornerRadius = new CornerRadius(13),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(0, 0, 0, 9),
                Visibility = Visibility.Collapsed
            };

            StackPanel sp = new StackPanel();
            Grid topRow = new Grid();
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel tagPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _clipGlyphText = new TextBlock { Text = "✨", FontSize = 12, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
            _clipBadgeText = new TextBlock { Text = "لنز کلیپ‌بورد", FontSize = 10.2, FontWeight = FontWeights.SemiBold, Foreground = CreateBrush("#38BDF8"), VerticalAlignment = VerticalAlignment.Center };
            tagPanel.Children.Add(_clipGlyphText);
            tagPanel.Children.Add(_clipBadgeText);
            Grid.SetColumn(tagPanel, 0);
            topRow.Children.Add(tagPanel);

            StackPanel btns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _clipCopyBtn = CreateSmallPillButton("کپی");
            _clipCopyBtn.Padding = new Thickness(8, 2, 8, 2);
            _clipCopyBtn.FontSize = 10;
            _clipCopyBtn.Margin = new Thickness(0, 0, 4, 0);
            _clipCopyBtn.Click += delegate
            {
                if (_lastClipResult != null && !string.IsNullOrEmpty(_lastClipResult.CopyText))
                {
                    try
                    {
                        Clipboard.SetText(_lastClipResult.CopyText);
                        _clipCopyBtn.Content = "✓ کپی شد";
                    }
                    catch { }
                }
            };

            _clipDismissBtn = CreateSmallPillButton("×");
            _clipDismissBtn.Padding = new Thickness(6, 1, 6, 1);
            _clipDismissBtn.FontSize = 10.5;
            _clipDismissBtn.Click += delegate
            {
                string raw = (_lastClipResult != null) ? _lastClipResult.SourceRaw : string.Empty;
                if (ClipboardLensDismissed != null) ClipboardLensDismissed(raw);
            };
            btns.Children.Add(_clipCopyBtn);
            btns.Children.Add(_clipDismissBtn);
            Grid.SetColumn(btns, 2);
            topRow.Children.Add(btns);

            sp.Children.Add(topRow);

            _clipPrimaryText = new TextBlock
            {
                FontSize = 12.2,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 4, 0, 1),
                TextWrapping = TextWrapping.Wrap
            };
            _clipSecondaryText = new TextBlock
            {
                FontSize = 10.3,
                TextWrapping = TextWrapping.Wrap
            };
            sp.Children.Add(_clipPrimaryText);
            sp.Children.Add(_clipSecondaryText);

            _clipboardLensCard.Child = sp;
            return _clipboardLensCard;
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
                Padding = new Thickness(13, 9, 13, 10),
                Margin = new Thickness(0, 0, 0, 9),
                ClipToBounds = true
            };
            // Click-only currency switching via asset icon tabs (no scroll-wheel switching)

            StackPanel wrapper = new StackPanel();

            // Sleek asset switcher pill bar (USDT | BTC | GRAM + enabled extras)
            Grid topBar = new Grid { Margin = new Thickness(0, 0, 0, 7) };
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            topBar.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _marketTabsPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_marketTabsPanel, 0);
            topBar.Children.Add(_marketTabsPanel);

            _marketChangeBadge = new Border
            {
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(6, 2, 6, 2),
                VerticalAlignment = VerticalAlignment.Center,
                Visibility = Visibility.Collapsed
            };
            _marketChangeText = new TextBlock { FontSize = 9.6, FontWeight = FontWeights.Bold, FlowDirection = FlowDirection.LeftToRight };
            _marketChangeBadge.Child = _marketChangeText;
            Grid.SetColumn(_marketChangeBadge, 1);
            topBar.Children.Add(_marketChangeBadge);
            wrapper.Children.Add(topBar);

            _marketSlide = new TranslateTransform(0, 0);
            _marketBodyGrid = new Grid { RenderTransform = _marketSlide };
            _marketBodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _marketBodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _marketBodyGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _usdtIconBadge = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(11), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            _usdtIconGlyph = new TextBlock { Text = "₮", FontSize = 16, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            _usdtIconBadge.Child = _usdtIconGlyph;
            Grid.SetColumn(_usdtIconBadge, 0);
            _marketBodyGrid.Children.Add(_usdtIconBadge);

            StackPanel titleStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _usdtTitleText = new TextBlock { Text = "قیمت لحظه‌ای تتر", FontSize = 12, FontWeight = FontWeights.SemiBold };
            _usdtSubText = new TextBlock { Text = "در حال دریافت...", FontSize = 9.8, Margin = new Thickness(0, 2, 0, 0) };
            _marketChartCanvas = new Canvas
            {
                Width = 108,
                Height = 32,
                Margin = new Thickness(0, 4, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left,
                FlowDirection = FlowDirection.LeftToRight,
                Visibility = Visibility.Collapsed
            };
            _marketChartBaseline = new Line
            {
                X1 = 0,
                X2 = 104,
                Y1 = 15,
                Y2 = 15,
                StrokeThickness = 0.8,
                StrokeDashArray = new DoubleCollection { 2.5, 2.5 }
            };
            _marketChartArea = new Polygon { IsHitTestVisible = false };
            _marketSparkLine = new Polyline
            {
                StrokeThickness = 2.0,
                StrokeLineJoin = PenLineJoin.Round,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            _marketChartDotHalo = new Ellipse { Width = 10, Height = 10, Opacity = 0.55 };
            _marketChartDot = new Ellipse { Width = 5, Height = 5 };
            _marketChartCanvas.Children.Add(_marketChartBaseline);
            _marketChartCanvas.Children.Add(_marketChartArea);
            _marketChartCanvas.Children.Add(_marketSparkLine);
            _marketChartCanvas.Children.Add(_marketChartDotHalo);
            _marketChartCanvas.Children.Add(_marketChartDot);
            titleStack.Children.Add(_usdtTitleText);
            titleStack.Children.Add(_usdtSubText);
            titleStack.Children.Add(_marketChartCanvas);
            Grid.SetColumn(titleStack, 1);
            _marketBodyGrid.Children.Add(titleStack);

            StackPanel priceStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
            _usdtPriceText = new TextBlock { Text = "---", FontSize = 15, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Left };
            StackPanel unitRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
            _usdtUnitText = new TextBlock { Text = "تومان", FontSize = 9.8 };
            _marketUsdText = new TextBlock { Text = "", FontSize = 10, FontWeight = FontWeights.SemiBold, Foreground = CreateBrush("#94A3B8"), FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(6, 0, 0, 0), Visibility = Visibility.Collapsed };
            unitRow.Children.Add(_usdtUnitText);
            unitRow.Children.Add(_marketUsdText);
            priceStack.Children.Add(_usdtPriceText);
            priceStack.Children.Add(unitRow);
            Grid.SetColumn(priceStack, 2);
            _marketBodyGrid.Children.Add(priceStack);

            wrapper.Children.Add(_marketBodyGrid);
            _usdtCard.Child = wrapper;
            RebuildMarketTabs();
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
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 4, 0)
            };
            ApplyFluentScrollBarStyle(_settingsScroll);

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
            UniformGrid swGrid = new UniformGrid { Columns = 7, Margin = new Thickness(0, 6, 0, 0) };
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

        private static ComboBox CreateThemePickerCombo()
        {
            ComboBox cmb = new ComboBox { Width = 135, FontSize = 10.8 };
            for (int i = 0; i < ThemePalette.Presets.Length; i++)
            {
                cmb.Items.Add(ThemePalette.Presets[i].DisplayName);
            }
            return cmb;
        }

        private static int ThemeIdToIndex(string id)
        {
            for (int i = 0; i < ThemePalette.Presets.Length; i++)
            {
                if (string.Equals(ThemePalette.Presets[i].Id, id, StringComparison.OrdinalIgnoreCase)) return i;
            }
            return 0;
        }

        private static string IndexToThemeId(int idx)
        {
            if (idx >= 0 && idx < ThemePalette.Presets.Length) return ThemePalette.Presets[idx].Id;
            return "emerald";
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
            _chkClipLensEnabled = CreateDarkCheckBox("لنز هوشمند کلیپ‌بورد بدون کلیک (تاریخ، زمان و ارز)");
            _chkClipLensCurrency = CreateDarkCheckBox("  ↳ تبدیل خودکار ارزها (دلار، یورو، تتر، درهم، لیر و تومان)");
            _chkClipLensDates = CreateDarkCheckBox("  ↳ تبدیل خودکار تاریخ شمسی/میلادی، Unix و مناطق زمانی");
            _chkShowPulse = CreateDarkCheckBox("رادار زنده سلامت اینترنت و تونل v2rayN در هدر");
            sp.Children.Add(_chkClipLensEnabled);
            sp.Children.Add(_chkClipLensCurrency);
            sp.Children.Add(_chkClipLensDates);
            sp.Children.Add(_chkShowPulse);
            _chkShowHijriDate = CreateDarkCheckBox("نمایش تاریخ هجری قمری در کارت تاریخ");
            _chkShowGregDate = CreateDarkCheckBox("نمایش تاریخ میلادی در کارت تاریخ");
            _chkShowOccasions = CreateDarkCheckBox("نمایش نوار مناسبت‌های روز");
            _chkShowHdrRefresh = CreateDarkCheckBox("نمایش دکمه بروزرسانی (↻) در هدر");
            _chkShowHdrKb = CreateDarkCheckBox("نمایش دکمه نجات کیبورد (⌨) در هدر");
            _chkShowHdrPortal = CreateDarkCheckBox("نمایش دکمه پرتال زنده صفحه (⧉) در هدر");
            _chkShowHdrWormhole = CreateDarkCheckBox("نمایش دکمه کرم‌چاله بی‌سیم گوشی (⚡) در هدر");
            sp.Children.Add(_chkShowHijriDate);
            sp.Children.Add(_chkShowGregDate);
            sp.Children.Add(_chkShowOccasions);
            sp.Children.Add(_chkShowHdrRefresh);
            sp.Children.Add(_chkShowHdrKb);
            sp.Children.Add(_chkShowHdrPortal);
            sp.Children.Add(_chkShowHdrWormhole);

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

            Grid pulseIntRow = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            pulseIntRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pulseIntRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pulseIntRow.Children.Add(CreateFieldLabel("بازه بررسی رادار اتصال (ثانیه):"));
            _txtPulseInterval = CreateDarkTextBox();
            _txtPulseInterval.Width = 60;
            Grid.SetColumn(_txtPulseInterval, 1);
            pulseIntRow.Children.Add(_txtPulseInterval);
            ps.Children.Add(pulseIntRow);

            proxyCard.Child = ps;
            panel.Children.Add(proxyCard);

            // v2.0.0 — Live Telemetry Tray Settings
            Border telemetryCard = CreateSettingsCard();
            StackPanel stPanel = new StackPanel();
            stPanel.Children.Add(new TextBlock
            {
                Text = "آیکون تله‌متری زنده کنار ساعت",
                FontSize = 11.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = CreateBrush("#A78BFA"),
                Margin = new Thickness(0, 0, 0, 6)
            });

            _chkTrayTelemetry = CreateDarkCheckBox("آیکون تله‌متری زنده کنار ساعت ویندوز (حلقه رنگی)");
            stPanel.Children.Add(_chkTrayTelemetry);

            Grid trayMetricRow = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            trayMetricRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            trayMetricRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            trayMetricRow.Children.Add(CreateFieldLabel("شاخص حلقه رنگی آیکون:"));
            _cmbTrayMetric = new ComboBox { Width = 145, FontSize = 10.6 };
            _cmbTrayMetric.Items.Add("آلودگی هوا (AQI)");
            _cmbTrayMetric.Items.Add("سلامت اینترنت و تونل");
            _cmbTrayMetric.Items.Add("خاموش");
            Grid.SetColumn(_cmbTrayMetric, 1);
            trayMetricRow.Children.Add(_cmbTrayMetric);
            stPanel.Children.Add(trayMetricRow);

            _chkTrayOutageDot = CreateDarkCheckBox("نمایش نقطه هشدار روی آیکون هنگام نزدیکی خاموشی برق");
            stPanel.Children.Add(_chkTrayOutageDot);

            telemetryCard.Child = stPanel;
            panel.Children.Add(telemetryCard);

            // Live DWM Portal & Ephemeral LAN Wormhole Card
            Border pwCard = CreateSettingsCard();
            StackPanel pwPanel = new StackPanel();
            pwPanel.Children.Add(new TextBlock
            {
                Text = "پرتال زنده صفحه (DWM) و کرم‌چاله بی‌سیم گوشی (QR)",
                FontSize = 11.8,
                FontWeight = FontWeights.SemiBold,
                Foreground = CreateBrush("#34D399"),
                Margin = new Thickness(0, 0, 0, 6)
            });
            _chkPortalEnabled = CreateDarkCheckBox("فعال‌سازی پرتال زنده ۶۰fps از هر برش پنجره (Picture-in-Picture)");
            pwPanel.Children.Add(_chkPortalEnabled);
            Grid pHkRow = new Grid { Margin = new Thickness(0, 4, 0, 6) };
            pHkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            pHkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pHkRow.Children.Add(CreateFieldLabel("کلید میانبر جهانی ساخت پرتال:"));
            _cmbPortalHotkey = new ComboBox { Width = 130, FontSize = 10.6 };
            _cmbPortalHotkey.Items.Add("Alt+P");
            _cmbPortalHotkey.Items.Add("Ctrl+Shift+P");
            _cmbPortalHotkey.Items.Add("Alt+Shift+P");
            _cmbPortalHotkey.Items.Add("Off");
            Grid.SetColumn(_cmbPortalHotkey, 1);
            pHkRow.Children.Add(_cmbPortalHotkey);
            pwPanel.Children.Add(pHkRow);

            _chkWormholeEnabled = CreateDarkCheckBox("فعال‌سازی کرم‌چاله و کنترلر بی‌سیم گوشی (اتصال مستقیم Wi-Fi بدون پروکسی)");
            pwPanel.Children.Add(_chkWormholeEnabled);
            _chkWhAllowFiles = CreateDarkCheckBox("نمایش تب انتقال فایل و کلیپ‌بورد (PC ⇄ گوشی)");
            _chkWhAllowRemote = CreateDarkCheckBox("نمایش تب ترک‌پد لمسی، کیبورد صوتی فارسی و کنترلر مدیا");
            _chkWhAllowMirror = CreateDarkCheckBox("نمایش تب پخش زنده صفحه کامپیوتر روی گوشی (MJPEG)");
            _chkWhAllowBurn = CreateDarkCheckBox("نمایش تب پاکت خودتخریب یک‌بارخوان در RAM");
            pwPanel.Children.Add(_chkWhAllowFiles);
            pwPanel.Children.Add(_chkWhAllowRemote);
            pwPanel.Children.Add(_chkWhAllowMirror);
            pwPanel.Children.Add(_chkWhAllowBurn);

            Grid whPortRow = new Grid { Margin = new Thickness(0, 5, 0, 4) };
            whPortRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            whPortRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            whPortRow.Children.Add(CreateFieldLabel("پورت ثابت محلی (پیش‌فرض ۵۴۸۸۸ • ۰ = تصادفی):"));
            _txtWormholePort = CreateDarkTextBox();
            _txtWormholePort.Width = 75;
            Grid.SetColumn(_txtWormholePort, 1);
            whPortRow.Children.Add(_txtWormholePort);
            pwPanel.Children.Add(whPortRow);

            Grid whRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            whRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            whRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            whRow.Children.Add(CreateFieldLabel("زمان تخریب خودکار کرم‌چاله (دقیقه):"));
            _txtWormholeTimeout = CreateDarkTextBox();
            _txtWormholeTimeout.Width = 65;
            Grid.SetColumn(_txtWormholeTimeout, 1);
            whRow.Children.Add(_txtWormholeTimeout);
            pwPanel.Children.Add(whRow);

            Grid whQualRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            whQualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            whQualRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            whQualRow.Children.Add(CreateFieldLabel("کیفیت پیش‌فرض پخش زنده صفحه روی گوشی:"));
            _cmbWhMirrorQuality = new ComboBox { Width = 125, FontSize = 10.6 };
            _cmbWhMirrorQuality.Items.Add("سریع (سبک)");
            _cmbWhMirrorQuality.Items.Add("متعادل (پیشنهادی)");
            _cmbWhMirrorQuality.Items.Add("کیفیت بالا (HD)");
            _cmbWhMirrorQuality.Items.Add("فوق‌العاده (Full HD)");
            Grid.SetColumn(_cmbWhMirrorQuality, 1);
            whQualRow.Children.Add(_cmbWhMirrorQuality);
            pwPanel.Children.Add(whQualRow);

            Grid whModeRow = new Grid { Margin = new Thickness(0, 2, 0, 4) };
            whModeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            whModeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            whModeRow.Children.Add(CreateFieldLabel("موتور اتصال پیش‌فرض کرم‌چاله:"));
            _cmbWhConnectMode = new ComboBox { Width = 155, FontSize = 10.3 };
            _cmbWhConnectMode.Items.Add("هوشمند (سریع‌ترین خودکار)");
            _cmbWhConnectMode.Items.Add("فقط شبکه محلی / Hotspot / USB");
            _cmbWhConnectMode.Items.Add("تونل Pinggy HTTPS");
            _cmbWhConnectMode.Items.Add("تونل localhost.run HTTPS");
            _cmbWhConnectMode.Items.Add("تونل Cloudflare (cloudflared)");
            _cmbWhConnectMode.Items.Add("دستور تونل سفارشی (Custom)");
            Grid.SetColumn(_cmbWhConnectMode, 1);
            whModeRow.Children.Add(_cmbWhConnectMode);
            pwPanel.Children.Add(whModeRow);

            Grid whRouteRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            whRouteRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            whRouteRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            whRouteRow.Children.Add(CreateFieldLabel("مسیر عبور تونل (پروکسی / مستقیم):"));
            _cmbWhTunnelRoute = new ComboBox { Width = 155, FontSize = 10.3 };
            _cmbWhTunnelRoute.Items.Add("خودکار (اول پروکسی بعد مستقیم)");
            _cmbWhTunnelRoute.Items.Add("فقط از طریق پروکسی (v2rayN)");
            _cmbWhTunnelRoute.Items.Add("فقط مستقیم (بدون پروکسی)");
            Grid.SetColumn(_cmbWhTunnelRoute, 1);
            whRouteRow.Children.Add(_cmbWhTunnelRoute);
            pwPanel.Children.Add(whRouteRow);

            Grid whProtoRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            whProtoRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            whProtoRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            whProtoRow.Children.Add(CreateFieldLabel("پروتکل پل پروکسی:"));
            _cmbWhProxyProto = new ComboBox { Width = 155, FontSize = 10.3 };
            _cmbWhProxyProto.Items.Add("خودکار (SOCKS5 + HTTP)");
            _cmbWhProxyProto.Items.Add("فقط SOCKS5 (DNS از راه دور)");
            _cmbWhProxyProto.Items.Add("فقط HTTP CONNECT");
            Grid.SetColumn(_cmbWhProxyProto, 1);
            whProtoRow.Children.Add(_cmbWhProxyProto);
            pwPanel.Children.Add(whProtoRow);

            _chkWhWebSocket = CreateDarkCheckBox("فعال‌سازی WebSocket کم‌تاخیر (ترک‌پد ۶۰Hz + پخش زنده سریع)");
            _chkWhMeshVpn = CreateDarkCheckBox("شناسایی خودکار Mesh VPN و لینک مستقیم (Tailscale / ZeroTier / Hotspot / USB)");
            pwPanel.Children.Add(_chkWhWebSocket);
            pwPanel.Children.Add(_chkWhMeshVpn);

            pwPanel.Children.Add(CreateFieldLabel("دستور تونل سفارشی (اختیاری — از {PORT} استفاده کنید، مثلاً: bore local {PORT} --to bore.pub):"));
            _txtWhCustomTunnel = CreateDarkTextBox();
            _txtWhCustomTunnel.FlowDirection = FlowDirection.LeftToRight;
            _txtWhCustomTunnel.Margin = new Thickness(0, 3, 0, 4);
            pwPanel.Children.Add(_txtWhCustomTunnel);

            pwPanel.Children.Add(CreateFieldLabel("پوشه ذخیره فایل‌های دریافتی از گوشی (خالی = Downloads\\TimeHover-Wormhole):"));
            _txtWhReceiveDir = CreateDarkTextBox();
            _txtWhReceiveDir.Margin = new Thickness(0, 3, 0, 4);
            pwPanel.Children.Add(_txtWhReceiveDir);
            pwCard.Child = pwPanel;
            panel.Children.Add(pwCard);

            // v2.0.0 — Keyboard Rescue Deep Customization Card
            Border kbCard = CreateSettingsCard();
            StackPanel kbP = new StackPanel();
            kbP.Children.Add(new TextBlock
            {
                Text = "نجات‌دهنده هوشمند کیبورد (فارسی ⇄ انگلیسی)",
                FontSize = 11.8, FontWeight = FontWeights.SemiBold, Foreground = CreateBrush("#22D3EE"),
                Margin = new Thickness(0, 0, 0, 6)
            });
            _chkKbRescueEnabled = CreateDarkCheckBox("فعال‌سازی نجات‌دهنده کیبورد و شورتکات جهانی");
            _chkKbRescueAutoWatch = CreateDarkCheckBox("حالت مراقبت خودکار هنگام باز شدن برنامه (آیکون ⌨ روشن)");
            _chkKbSwitchLang = CreateDarkCheckBox("تغییر خودکار زبان کیبورد ویندوز پس از اصلاح متن");
            kbP.Children.Add(_chkKbRescueEnabled);
            kbP.Children.Add(_chkKbRescueAutoWatch);
            kbP.Children.Add(_chkKbSwitchLang);

            Grid kbHkRow = new Grid { Margin = new Thickness(0, 5, 0, 5) };
            kbHkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            kbHkRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            kbHkRow.Children.Add(CreateFieldLabel("کلید میانبر جهانی اصلاح متن انتخاب‌شده:"));
            _cmbKbHotkey = new ComboBox { Width = 130, FontSize = 10.6 };
            _cmbKbHotkey.Items.Add("Alt+Q");
            _cmbKbHotkey.Items.Add("Ctrl+Shift+Q");
            _cmbKbHotkey.Items.Add("Ctrl+Shift+L");
            _cmbKbHotkey.Items.Add("Alt+Shift+Q");
            _cmbKbHotkey.Items.Add("Pause");
            Grid.SetColumn(_cmbKbHotkey, 1);
            kbHkRow.Children.Add(_cmbKbHotkey);
            kbP.Children.Add(kbHkRow);

            Grid kbDirRow = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            kbDirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            kbDirRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            kbDirRow.Children.Add(CreateFieldLabel("جهت تبدیل هوشمند:"));
            _cmbKbDirection = new ComboBox { Width = 148, FontSize = 10.6 };
            _cmbKbDirection.Items.Add("تشخیص خودکار دوطرفه");
            _cmbKbDirection.Items.Add("فقط انگلیسی ← فارسی");
            _cmbKbDirection.Items.Add("فقط فارسی ← انگلیسی");
            Grid.SetColumn(_cmbKbDirection, 1);
            kbDirRow.Children.Add(_cmbKbDirection);
            kbP.Children.Add(kbDirRow);

            Grid kbLayRow = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            kbLayRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            kbLayRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            kbLayRow.Children.Add(CreateFieldLabel("چیدمان کیبورد فارسی:"));
            _cmbKbLayout = new ComboBox { Width = 148, FontSize = 10.6 };
            _cmbKbLayout.Items.Add("استاندارد فارسی (ISIRI 9147)");
            _cmbKbLayout.Items.Add("قدیمی ویندوز (Legacy)");
            Grid.SetColumn(_cmbKbLayout, 1);
            kbLayRow.Children.Add(_cmbKbLayout);
            kbP.Children.Add(kbLayRow);

            kbP.Children.Add(CreateFieldLabel("نحوه اعمال تصحیح پس از زدن شورتکات:"));
            _cmbKbOutputMode = new ComboBox { FontSize = 10.5, Margin = new Thickness(0, 3, 0, 6) };
            _cmbKbOutputMode.Items.Add("هر دو: جایگزینی مستقیم در کادر متن + نمایش در کادر برنامه");
            _cmbKbOutputMode.Items.Add("فقط جایگزینی مستقیم در همان کادر متن");
            _cmbKbOutputMode.Items.Add("فقط نمایش در کادر برنامه (با اعلان زیبا)");
            kbP.Children.Add(_cmbKbOutputMode);

            _chkKbShowToast = CreateDarkCheckBox("نمایش اعلان شیشه‌ای زیبا هنگام آماده شدن متن در کادر برنامه");
            kbP.Children.Add(_chkKbShowToast);

            kbCard.Child = kbP;
            panel.Children.Add(kbCard);

            // v2.0.0 — Multi-Asset Market Switcher Deep Customization Card
            Border mktCard = CreateSettingsCard();
            StackPanel mkP = new StackPanel();
            mkP.Children.Add(new TextBlock
            {
                Text = "کپسول چنددارایی بازار (منابع آزاد بدون API Key)",
                FontSize = 11.8, FontWeight = FontWeights.SemiBold, Foreground = CreateBrush("#10B981"),
                Margin = new Thickness(0, 0, 0, 6)
            });
            Grid mkHdrRow = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            mkHdrRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            mkHdrRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            mkHdrRow.Children.Add(CreateFieldLabel("انتخاب و جستجو بین ۴۵+ ارز و رمزارز (یا افزودن نماد دلخواه):"));
            _lblMktPickedCount = new TextBlock { FontSize = 9.8, Foreground = CreateBrush("#34D399"), VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(_lblMktPickedCount, 1);
            mkHdrRow.Children.Add(_lblMktPickedCount);
            mkP.Children.Add(mkHdrRow);

            Grid mkSearchRow = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            mkSearchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            mkSearchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            mkSearchRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _txtMktSearch = CreateDarkTextBox();
            _txtMktSearch.FlowDirection = FlowDirection.RightToLeft;
            _txtMktSearch.ToolTip = CreateStyledTooltip("نام فارسی، انگلیسی یا نماد (مثلاً BTC، بیت‌کوین، یورو، طلا، DOGE) را تایپ کنید");
            _txtMktSearch.TextChanged += delegate { RebuildMarketCatalogChecklist(_txtMktSearch.Text); };
            Grid.SetColumn(_txtMktSearch, 0);
            mkSearchRow.Children.Add(_txtMktSearch);

            Button addCustomSymBtn = CreateSmallPillButton("+ افزودن نماد");
            addCustomSymBtn.ToolTip = CreateStyledTooltip("اگر رمزارز دلخواه در لیست نبود، نماد آن را بنویسید (مثلاً WIF یا KAS) و اینجا کلیک کنید");
            addCustomSymBtn.Click += delegate
            {
                string rawSym = (_txtMktSearch.Text ?? string.Empty).Trim().ToUpperInvariant();
                rawSym = Regex.Replace(rawSym, "[^A-Z0-9]", "");
                if (rawSym.Length >= 2 && rawSym.Length <= 10)
                {
                    if (_selectedMarketSymbols == null) _selectedMarketSymbols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    _selectedMarketSymbols.Add(rawSym);
                    _txtMktSearch.Text = string.Empty;
                    RebuildMarketCatalogChecklist(string.Empty);
                    RebuildMarketDefaultCombo(rawSym);
                }
            };
            Grid.SetColumn(addCustomSymBtn, 2);
            mkSearchRow.Children.Add(addCustomSymBtn);
            mkP.Children.Add(mkSearchRow);

            Border catalogBox = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = CreateBrush("#12000000"),
                BorderBrush = CreateBrush("#22FFFFFF"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 4, 6, 4),
                Margin = new Thickness(0, 0, 0, 7),
                MaxHeight = 148
            };
            ScrollViewer catScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _mktCatalogPanel = new StackPanel();
            catScroll.Content = _mktCatalogPanel;
            catalogBox.Child = catScroll;
            mkP.Children.Add(catalogBox);

            Grid mkDefRow = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            mkDefRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            mkDefRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            mkDefRow.Children.Add(CreateFieldLabel("دارایی پیش‌فرض هنگام باز شدن:"));
            _cmbMktDefault = new ComboBox { Width = 128, FontSize = 10.6 };
            Grid.SetColumn(_cmbMktDefault, 1);
            mkDefRow.Children.Add(_cmbMktDefault);
            mkP.Children.Add(mkDefRow);

            Grid mkLiveRow = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            mkLiveRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            mkLiveRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            mkLiveRow.Children.Add(CreateFieldLabel("ریتم زنده نمودار (ضدبن / WebSocket):"));
            _cmbMktLiveTick = new ComboBox { Width = 162, FontSize = 10.3 };
            _cmbMktLiveTick.Items.Add("خاموش (فقط بازه اصلی)");
            _cmbMktLiveTick.Items.Add("۱ ثانیه (زنده — ضدبن)");
            _cmbMktLiveTick.Items.Add("۳ ثانیه (سریع و ایمن)");
            _cmbMktLiveTick.Items.Add("۵ ثانیه (متعادل)");
            _cmbMktLiveTick.Items.Add("۱۰ ثانیه");
            _cmbMktLiveTick.Items.Add("۳۰ ثانیه");
            Grid.SetColumn(_cmbMktLiveTick, 1);
            mkLiveRow.Children.Add(_cmbMktLiveTick);
            mkP.Children.Add(mkLiveRow);

            Grid mkUnitRow = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            mkUnitRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            mkUnitRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            mkUnitRow.Children.Add(CreateFieldLabel("واحد نمایش قیمت:"));
            _cmbMktUnit = new ComboBox { Width = 148, FontSize = 10.6 };
            _cmbMktUnit.Items.Add("تومان + دلار هم‌زمان");
            _cmbMktUnit.Items.Add("فقط تومان");
            _cmbMktUnit.Items.Add("فقط دلار");
            Grid.SetColumn(_cmbMktUnit, 1);
            mkUnitRow.Children.Add(_cmbMktUnit);
            mkP.Children.Add(mkUnitRow);

            _chkMktSparkline = CreateDarkCheckBox("نمایش نمودار خطی زنده (Sparkline) درون کارت بازار");
            _chkMktChange24 = CreateDarkCheckBox("نمایش درصد تغییرات ۲۴ ساعته (▲ / ▼)");
            mkP.Children.Add(_chkMktSparkline);
            mkP.Children.Add(_chkMktChange24);

            Grid mkRotRow = new Grid { Margin = new Thickness(0, 4, 0, 0) };
            mkRotRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            mkRotRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            mkRotRow.Children.Add(CreateFieldLabel("چرخش خودکار دارایی‌ها (ثانیه، ۰ = خاموش):"));
            _txtMktRotateSec = CreateDarkTextBox(); _txtMktRotateSec.Width = 54;
            Grid.SetColumn(_txtMktRotateSec, 1);
            mkRotRow.Children.Add(_txtMktRotateSec);
            mkP.Children.Add(mkRotRow);

            mktCard.Child = mkP;
            panel.Children.Add(mktCard);

            // v2.0.0 — Per-Module Refresh Intervals Card
            Border refCard = CreateSettingsCard();
            StackPanel rfP = new StackPanel();
            rfP.Children.Add(new TextBlock
            {
                Text = "زمان‌بندی بروزرسانی خودکار هر بخش (دقیقه)",
                FontSize = 11.6, FontWeight = FontWeights.SemiBold, Foreground = CreateBrush("#38BDF8"),
                Margin = new Thickness(0, 0, 0, 6)
            });
            rfP.Children.Add(CreateIntervalRow("بازه آپدیت کپسول بازار (دقیقه — بدون سقف، ۰=دستی):", out _txtRefMarketMins));
            rfP.Children.Add(CreateIntervalRow("بازه آپدیت آب‌وهوا و آلودگی (دقیقه — بدون سقف، ۰=دستی):", out _txtRefWeatherMins));
            rfP.Children.Add(CreateIntervalRow("بازه آپدیت سامانه برق من (دقیقه — بدون سقف، ۰=دستی):", out _txtRefBmMins));
            rfP.Children.Add(CreateIntervalRow("بازه آپدیت ساعت و مناسبت‌های time.ir (دقیقه — ۰=دستی):", out _txtRefTimeIrMins));
            refCard.Child = rfP;
            panel.Children.Add(refCard);

            return panel;
        }

        private void RebuildMarketCatalogChecklist(string filter)
        {
            if (_mktCatalogPanel == null) return;
            if (_selectedMarketSymbols == null)
                _selectedMarketSymbols = new HashSet<string>(GetConfiguredMarketSymbols(), StringComparer.OrdinalIgnoreCase);

            _mktCatalogPanel.Children.Clear();
            string q = (filter ?? string.Empty).Trim();
            HashSet<string> shown = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Show selected custom symbols not in built-in catalog first
            foreach (string sel in _selectedMarketSymbols)
            {
                if (MarketAssetsService.FindCatalogItem(sel) == null)
                {
                    if (string.IsNullOrEmpty(q) || sel.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        AddMarketCatalogCheckRow(sel, "● " + sel + " (نماد دلخواه)");
                        shown.Add(sel);
                    }
                }
            }

            for (int i = 0; i < MarketAssetsService.Catalog.Length; i++)
            {
                AssetCatalogItem it = MarketAssetsService.Catalog[i];
                if (shown.Contains(it.Symbol)) continue;
                bool match = string.IsNullOrEmpty(q)
                    || it.Symbol.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                    || it.NameEn.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                    || it.NameFa.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
                if (!match) continue;
                string tag = it.IsFiat ? "ارز" : it.Symbol;
                AddMarketCatalogCheckRow(it.Symbol, string.Format("{0}  {1}  ({2})", it.Glyph, it.NameFa, tag));
            }

            if (_lblMktPickedCount != null)
            {
                _lblMktPickedCount.Text = string.Format("{0} دارایی انتخاب‌شده", CalendarEngine.ToPersianDigits(_selectedMarketSymbols.Count));
            }
        }

        private void AddMarketCatalogCheckRow(string sym, string label)
        {
            CheckBox cb = CreateDarkCheckBox(label);
            cb.Margin = new Thickness(0, 1.5, 0, 1.5);
            cb.IsChecked = _selectedMarketSymbols.Contains(sym);
            string captured = sym;
            cb.Checked += delegate
            {
                _selectedMarketSymbols.Add(captured);
                if (_lblMktPickedCount != null) _lblMktPickedCount.Text = string.Format("{0} دارایی انتخاب‌شده", CalendarEngine.ToPersianDigits(_selectedMarketSymbols.Count));
                RebuildMarketDefaultCombo(_cmbMktDefault != null && _cmbMktDefault.SelectedItem != null ? _cmbMktDefault.SelectedItem.ToString() : captured);
            };
            cb.Unchecked += delegate
            {
                _selectedMarketSymbols.Remove(captured);
                if (_lblMktPickedCount != null) _lblMktPickedCount.Text = string.Format("{0} دارایی انتخاب‌شده", CalendarEngine.ToPersianDigits(_selectedMarketSymbols.Count));
                RebuildMarketDefaultCombo(_cmbMktDefault != null && _cmbMktDefault.SelectedItem != null ? _cmbMktDefault.SelectedItem.ToString() : "USDT");
            };
            _mktCatalogPanel.Children.Add(cb);
        }

        private void RebuildMarketDefaultCombo(string preferred)
        {
            if (_cmbMktDefault == null) return;
            _cmbMktDefault.Items.Clear();
            List<string> list = new List<string>();
            if (_selectedMarketSymbols != null)
            {
                foreach (string s in _selectedMarketSymbols) list.Add(s);
            }
            if (list.Count == 0) list.Add("USDT");
            for (int i = 0; i < list.Count; i++) _cmbMktDefault.Items.Add(list[i]);
            int pick = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i], preferred, StringComparison.OrdinalIgnoreCase)) { pick = i; break; }
            }
            _cmbMktDefault.SelectedIndex = pick;
        }

        private static UIElement CreateIntervalRow(string label, out TextBox tb)
        {
            Grid row = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.Children.Add(CreateFieldLabel(label));
            tb = CreateDarkTextBox();
            tb.Width = 56;
            tb.TextAlignment = TextAlignment.Center;
            Grid.SetColumn(tb, 1);
            row.Children.Add(tb);
            return row;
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

        private void StartBargheManClipboardSniffer()
        {
            _bmSnifferExpiresUtc = DateTime.UtcNow.AddMinutes(5);
            try { _bmLastSniffedClip = Clipboard.ContainsText() ? (Clipboard.GetText() ?? string.Empty) : string.Empty; }
            catch { _bmLastSniffedClip = string.Empty; }

            if (_bmClipboardSnifferTimer == null)
            {
                _bmClipboardSnifferTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1100) };
                _bmClipboardSnifferTimer.Tick += delegate
                {
                    if (!IsSettingsOpen || DateTime.UtcNow > _bmSnifferExpiresUtc)
                    {
                        _bmClipboardSnifferTimer.Stop();
                        return;
                    }
                    try
                    {
                        if (!Clipboard.ContainsText()) return;
                        string clip = Clipboard.GetText() ?? string.Empty;
                        if (string.IsNullOrWhiteSpace(clip) || string.Equals(clip, _bmLastSniffedClip, StringComparison.Ordinal)) return;
                        _bmLastSniffedClip = clip;

                        string tok = BargheManService.ExtractSmartToken(clip);
                        string bill = BargheManService.ExtractSmartBillId(clip);
                        bool gotJwt = (!string.IsNullOrEmpty(tok) && tok.StartsWith("eyJ", StringComparison.Ordinal));
                        bool gotBill = (!string.IsNullOrEmpty(bill) && bill.Length >= 10);
                        if (gotJwt || gotBill)
                        {
                            if (gotJwt && _txtToken != null) _txtToken.Text = tok;
                            if (gotBill && _txtBillId != null && string.IsNullOrWhiteSpace(_txtBillId.Text)) _txtBillId.Text = bill;
                            TriggerBargheManSmartConnect(false);
                        }
                    }
                    catch { }
                };
            }
            _bmClipboardSnifferTimer.Start();
        }

        private void TriggerBargheManSmartConnect(bool openBrowserIfMissing)
        {
            string clip = string.Empty;
            try { if (Clipboard.ContainsText()) clip = Clipboard.GetText() ?? string.Empty; } catch { }
            if (_bmSmartConfirmCard != null)
            {
                _bmSmartConfirmCard.Visibility = Visibility.Visible;
                _bmSmartConfirmCard.BorderBrush = CreateBrush("#6638BDF8");
                _bmSmartConfirmCard.Background = CreateBrush("#1A38BDF8");
                _bmSmartSummaryText.Text = "⏳ در حال بررسی خودکار توکن، کشف شناسه قبض و استعلام زنده...";
                _bmSmartSummaryText.Foreground = CreateBrush("#BAE6FD");
                _bmSmartHintText.Text = "کمی صبر کنید — همه مراحل به‌صورت خودکار انجام می‌شود.";
                _bmQuickConfirmBtn.Visibility = Visibility.Collapsed;
            }
            if (openBrowserIfMissing)
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://bargheman.com") { UseShellExecute = true }); }
                catch { }
                StartBargheManClipboardSniffer();
            }
            if (BargheManSmartConnectRequested != null)
            {
                BargheManSmartConnectRequested(_txtBillId != null ? _txtBillId.Text : string.Empty, _txtToken != null ? _txtToken.Text : string.Empty, clip);
            }
        }

        public void ApplyBargheManSmartPreview(SmartConnectPreview preview)
        {
            _lastSmartPreview = preview;
            if (preview == null || _bmSmartConfirmCard == null) return;

            if (!string.IsNullOrEmpty(preview.ExtractedToken) && _txtToken != null)
            {
                _txtToken.Text = preview.ExtractedToken;
                UpdateJwtStatusBadge();
            }
            if (!string.IsNullOrEmpty(preview.ExtractedBillId) && _txtBillId != null)
            {
                _txtBillId.Text = preview.ExtractedBillId;
            }

            if (_bmDiscoveredBillsPanel != null)
            {
                _bmDiscoveredBillsPanel.Children.Clear();
                if (preview.DiscoveredBills != null && preview.DiscoveredBills.Count > 0)
                {
                    _bmDiscoveredBillsPanel.Visibility = Visibility.Visible;
                    for (int i = 0; i < preview.DiscoveredBills.Count; i++)
                    {
                        BargheManBillInfo b = preview.DiscoveredBills[i];
                        Button bPill = CreateSmallPillButton("⚡ " + b.DisplayLabel);
                        bPill.Margin = new Thickness(0, 3, 5, 0);
                        string capturedId = b.BillId;
                        bPill.Click += delegate
                        {
                            if (_txtBillId != null) _txtBillId.Text = capturedId;
                            TriggerBargheManSmartConnect(false);
                        };
                        _bmDiscoveredBillsPanel.Children.Add(bPill);
                    }
                }
                else
                {
                    _bmDiscoveredBillsPanel.Visibility = Visibility.Collapsed;
                }
            }

            _bmSmartConfirmCard.Visibility = Visibility.Visible;
            _bmSmartSummaryText.Text = preview.SummaryFa ?? string.Empty;
            _bmSmartHintText.Text = preview.ActionHintFa ?? string.Empty;

            if (preview.Success)
            {
                if (_bmClipboardSnifferTimer != null) _bmClipboardSnifferTimer.Stop();
                _bmSmartConfirmCard.BorderBrush = CreateBrush("#8810B981");
                _bmSmartConfirmCard.Background = CreateBrush("#2210B981");
                _bmSmartSummaryText.Foreground = CreateBrush("#6EE7B7");
                _bmQuickConfirmBtn.Visibility = Visibility.Visible;
            }
            else
            {
                _bmSmartConfirmCard.BorderBrush = CreateBrush("#66F59E0B");
                _bmSmartConfirmCard.Background = CreateBrush("#1AF59E0B");
                _bmSmartSummaryText.Foreground = CreateBrush("#FDE68A");
                _bmQuickConfirmBtn.Visibility = (preview.HasValidToken && !string.IsNullOrEmpty(preview.ExtractedBillId)) ? Visibility.Visible : Visibility.Collapsed;
                if (preview.NeedsBrowserLogin)
                {
                    StartBargheManClipboardSniffer();
                }
            }
        }

        private StackPanel BuildBargheManTab()
        {
            StackPanel panel = new StackPanel();

            // 0. Hero One-Click Smart Auto-Connect Card
            Border smartCard = CreateSettingsCard();
            smartCard.BorderBrush = CreateBrush("#6610B981");
            StackPanel smartStack = new StackPanel();
            smartStack.Children.Add(new TextBlock
            {
                Text = "⚡ اتصال هوشمند تک‌کلیک برق من (خودکار)",
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = CreateBrush("#34D399"),
                Margin = new Thickness(0, 0, 0, 4)
            });
            smartStack.Children.Add(new TextBlock
            {
                Text = "با یک کلیک، توکن و شناسه قبض به‌صورت خودکار شناسایی، استعلام زنده تست و آماده تایید و ذخیره می‌شود.",
                FontSize = 10.2,
                Foreground = CreateBrush("#CBD5E1"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 7)
            });

            Button smartConnectBtn = CreatePrimaryAccentButton("⚡ اتصال هوشمند تک‌کلیک (دریافت خودکار و تست زنده)");
            smartConnectBtn.HorizontalAlignment = HorizontalAlignment.Stretch;
            smartConnectBtn.Margin = new Thickness(0, 0, 0, 6);
            smartConnectBtn.Click += delegate
            {
                string curTok = (_txtToken != null) ? BargheManService.ExtractSmartToken(_txtToken.Text) : string.Empty;
                string clipTok = string.Empty;
                try { if (Clipboard.ContainsText()) clipTok = BargheManService.ExtractSmartToken(Clipboard.GetText()); } catch { }
                bool needBrowser = (!BargheManService.InspectJwtToken(curTok).IsValidFormat || BargheManService.InspectJwtToken(curTok).IsExpired)
                                && (!BargheManService.InspectJwtToken(clipTok).IsValidFormat || BargheManService.InspectJwtToken(clipTok).IsExpired);
                TriggerBargheManSmartConnect(needBrowser);
            };
            smartStack.Children.Add(smartConnectBtn);

            Button copyExtractorBtn = CreateSmallPillButton("📋 کپی اسکریپت استخراج ۱ خطی مرورگر (Console)");
            copyExtractorBtn.ToolTip = CreateStyledTooltip("پس از ورود به bargheman.com، کلید F12 → Console را باز کرده و این دستور را Paste کنید تا توکن خودکار به TimeHover منتقل شود");
            copyExtractorBtn.Click += delegate
            {
                try
                {
                    Clipboard.SetText(BargheManService.BuildBrowserExtractorScript());
                    StartBargheManClipboardSniffer();
                    ShowOtpFeedback("✓ اسکریپت استخراج کپی شد! در سایت bargheman.com (F12 → Console) آن را Paste و Enter کنید؛ سیستم خودکار توکن را می‌گیرد.", true, string.Empty);
                }
                catch { }
            };
            smartStack.Children.Add(copyExtractorBtn);

            // Multi-Source Zero-Auth Fallback row (SMS/Table NLP Importer + Tehran Public Map)
            Grid altSrcRow = new Grid { Margin = new Thickness(0, 5, 0, 0) };
            altSrcRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            altSrcRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            altSrcRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button importSmsBtn = CreateSmallPillButton("📋 ورود از پیامک/جدول");
            importSmsBtn.ToolTip = CreateStyledTooltip("متن پیامک خاموشی یا جدول سایت توزیع برق را کپی کنید و اینجا بزنید تا بدون نیاز به ورود در برق من ثبت شود");
            importSmsBtn.Click += delegate
            {
                try
                {
                    string clip = Clipboard.ContainsText() ? (Clipboard.GetText() ?? string.Empty) : string.Empty;
                    int count = BargheManService.ImportOutagesFromText(clip, _timeIrService.GetCurrentIranTime());
                    if (count > 0)
                    {
                        ShowOtpFeedback(string.Format("✓ {0} نوبت خاموشی به‌صورت هوشمند از متن کلیپ‌بورد استخراج و ذخیره شد!", CalendarEngine.ToPersianDigits(count)), true, string.Empty);
                        if (BargheManRetryRequested != null) BargheManRetryRequested();
                    }
                    else
                    {
                        ShowOtpFeedback("تاریخ/ساعت خاموشی معتبری در کلیپ‌بورد یافت نشد (مثال: 1405/09/10 ساعت 10 تا 12).", false, string.Empty);
                    }
                }
                catch { }
            };
            Grid.SetColumn(importSmsBtn, 0);
            altSrcRow.Children.Add(importSmsBtn);

            Button mapBtn = CreateSmallPillButton("🗺 نقشه عمومی خاموشی");
            mapBtn.ToolTip = CreateStyledTooltip("باز کردن سامانه نقشه خاموشی تهران بزرگ (shahab.tbtb.ir) بدون نیاز به ورود یا توکن");
            mapBtn.Click += delegate
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://shahab.tbtb.ir/public/map/index") { UseShellExecute = true }); }
                catch { }
            };
            Grid.SetColumn(mapBtn, 2);
            altSrcRow.Children.Add(mapBtn);
            smartStack.Children.Add(altSrcRow);

            smartStack.Children.Add(new TextBlock { Text = "فید جایگزین خاموشی (لینک ICS تقویم یا پروکسی شخصی — اختیاری):", FontSize = 10, Foreground = CreateBrush("#94A3B8"), Margin = new Thickness(0, 6, 0, 2) });
            _txtBmCustomFeedUrl = CreateDarkTextBox();
            _txtBmCustomFeedUrl.ToolTip = CreateStyledTooltip("در صورت مسدود بودن IP یا خطای ۴۰۳، می‌توانید لینک فید ICS یا سرور پروکسی شخصی خود را اینجا وارد کنید تا خودکار جایگزین شود");
            smartStack.Children.Add(_txtBmCustomFeedUrl);

            _bmDiscoveredBillsPanel = new WrapPanel { Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };
            smartStack.Children.Add(_bmDiscoveredBillsPanel);

            _bmSmartConfirmCard = new Border
            {
                CornerRadius = new CornerRadius(10),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 7, 0, 0),
                Visibility = Visibility.Collapsed
            };
            StackPanel confStack = new StackPanel();
            _bmSmartSummaryText = new TextBlock { FontSize = 10.8, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
            _bmSmartHintText = new TextBlock { FontSize = 9.9, Foreground = CreateBrush("#CBD5E1"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) };
            _bmQuickConfirmBtn = CreatePrimaryAccentButton("✓ تایید، ذخیره و نمایش خاموشی‌ها");
            _bmQuickConfirmBtn.Margin = new Thickness(0, 7, 0, 0);
            _bmQuickConfirmBtn.Visibility = Visibility.Collapsed;
            _bmQuickConfirmBtn.Click += delegate
            {
                string bill = (_txtBillId != null) ? _txtBillId.Text.Trim() : string.Empty;
                string tok = (_txtToken != null) ? _txtToken.Text.Trim() : string.Empty;
                BargheManSnapshot snap = (_lastSmartPreview != null) ? _lastSmartPreview.Snapshot : null;
                SetSettingsMode(false);
                if (BargheManQuickConfirmRequested != null) BargheManQuickConfirmRequested(bill, tok, snap);
            };
            confStack.Children.Add(_bmSmartSummaryText);
            confStack.Children.Add(_bmSmartHintText);
            confStack.Children.Add(_bmQuickConfirmBtn);
            _bmSmartConfirmCard.Child = confStack;
            smartStack.Children.Add(_bmSmartConfirmCard);

            smartCard.Child = smartStack;
            panel.Children.Add(smartCard);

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

            cs.Children.Add(CreateFieldLabel("توکن برق من (JWT / یا کل دستور cURL — خودکار استخراج می‌شود):"));
            _txtToken = CreateDarkTextBox();
            _txtToken.Margin = new Thickness(0, 3, 0, 5);
            _txtToken.TextChanged += delegate { UpdateJwtStatusBadge(); };
            cs.Children.Add(_txtToken);

            _lblJwtStatus = new TextBlock { FontSize = 10.2, Foreground = CreateBrush("#94A3B8"), Margin = new Thickness(0, 0, 0, 6), TextWrapping = TextWrapping.Wrap };
            cs.Children.Add(_lblJwtStatus);

            // Non-technical & power-user resilient helpers
            Grid bmHelpers = new Grid { Margin = new Thickness(0, 0, 0, 5) };
            bmHelpers.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            bmHelpers.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            bmHelpers.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button browserLoginBtn = CreateSmallPillButton("🌐 ورود آسان با مرورگر");
            browserLoginBtn.ToolTip = CreateStyledTooltip("باز کردن سایت برق من در مرورگر؛ پس از ورود، توکن یا cURL را کپی کنید و دکمه کنار را بزنید");
            browserLoginBtn.Click += delegate
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://bargheman.com") { UseShellExecute = true }); }
                catch { }
                ShowOtpFeedback("سایت برق من باز شد. پس از ورود با شماره موبایل، از DevTools (F12 → Network) مقدار Authorization یا Copy as cURL را کپی کرده و روی «استخراج از کلیپ‌بورد» بزنید.", true, string.Empty);
            };
            Grid.SetColumn(browserLoginBtn, 0);
            bmHelpers.Children.Add(browserLoginBtn);

            Button smartPasteBtn = CreateSmallPillButton("📋 استخراج از کلیپ‌بورد");
            smartPasteBtn.ToolTip = CreateStyledTooltip("استخراج هوشمند توکن JWT از هر متن کپی‌شده (حتی cURL کامل یا JSON)");
            smartPasteBtn.Click += delegate
            {
                try
                {
                    if (Clipboard.ContainsText())
                    {
                        string extracted = BargheManService.ExtractSmartToken(Clipboard.GetText());
                        if (!string.IsNullOrEmpty(extracted) && extracted.StartsWith("eyJ", StringComparison.Ordinal))
                        {
                            _txtToken.Text = extracted;
                            JwtTokenInfo ji = BargheManService.InspectJwtToken(extracted);
                            ShowOtpFeedback("✓ توکن با موفقیت از کلیپ‌بورد استخراج شد! " + ji.SummaryFa, !ji.IsExpired, string.Empty);
                            return;
                        }
                    }
                    ShowOtpFeedback("توکن معتبری (eyJ...) در کلیپ‌بورد یافت نشد.", false, string.Empty);
                }
                catch { }
            };
            Grid.SetColumn(smartPasteBtn, 2);
            bmHelpers.Children.Add(smartPasteBtn);
            cs.Children.Add(bmHelpers);

            Button diagBtn = CreateSmallPillButton("🩺 تست و عیب‌یابی زنده اتصال برق من");
            diagBtn.HorizontalAlignment = HorizontalAlignment.Right;
            diagBtn.Click += delegate
            {
                ShowOtpFeedback("در حال تست مستقیم اتصال و بررسی اعتبار توکن...", true, string.Empty);
                if (BargheManDiagnosticsRequested != null) BargheManDiagnosticsRequested(_txtBillId.Text, _txtToken.Text);
            };
            cs.Children.Add(diagBtn);

            Button verifyUserLink = CreateLinkButton("⚠ خطای ۴۰۳ می‌گیرید؟ تکمیل احراز هویت در bargheman.com/profile/verify-user  ←");
            verifyUserLink.Click += delegate
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("https://bargheman.com/profile/verify-user") { UseShellExecute = true }); }
                catch { }
            };
            cs.Children.Add(verifyUserLink);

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
            _settings.BargheManToken = BargheManService.ExtractSmartToken(_txtToken.Text);
            if (_txtBmCustomFeedUrl != null) _settings.BargheManCustomFeedUrl = (_txtBmCustomFeedUrl.Text ?? string.Empty).Trim();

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

            _settings.ClipboardLensEnabled = (_chkClipLensEnabled.IsChecked == true);
            _settings.ClipboardLensCurrency = (_chkClipLensCurrency.IsChecked == true);
            _settings.ClipboardLensDates = (_chkClipLensDates.IsChecked == true);
            _settings.ShowConnectionPulse = (_chkShowPulse.IsChecked == true);
            if (int.TryParse((_txtPulseInterval.Text ?? string.Empty).Trim(), out n) && n >= 15 && n <= 600) _settings.PulseIntervalSeconds = n;


            _settings.TrayTelemetryEnabled = (_chkTrayTelemetry.IsChecked == true);
            _settings.TrayTelemetryMetric = (_cmbTrayMetric.SelectedIndex == 1) ? "Pulse" : (_cmbTrayMetric.SelectedIndex == 2 ? "Off" : "AQI");
            _settings.TrayOutageDotEnabled = (_chkTrayOutageDot.IsChecked == true);

            _settings.KeyboardRescueEnabled = (_chkKbRescueEnabled.IsChecked == true);
            _settings.KeyboardRescueAutoWatch = (_chkKbRescueAutoWatch.IsChecked == true);
            _settings.KeyboardRescueSwitchLayout = (_chkKbSwitchLang.IsChecked == true);
            if (_cmbKbHotkey.SelectedItem != null) _settings.KeyboardRescueHotkey = _cmbKbHotkey.SelectedItem.ToString();
            _settings.KeyboardRescueDirection = (_cmbKbDirection.SelectedIndex == 1) ? "EnToFa" : (_cmbKbDirection.SelectedIndex == 2 ? "FaToEn" : "Auto");
            _settings.KeyboardRescueLayout = (_cmbKbLayout.SelectedIndex == 1) ? "Legacy" : "Standard";
            _settings.KeyboardRescueOutputMode = (_cmbKbOutputMode.SelectedIndex == 1) ? "InPlace" : (_cmbKbOutputMode.SelectedIndex == 2 ? "AppCard" : "Both");
            _settings.KeyboardRescueShowToast = (_chkKbShowToast.IsChecked == true);

            List<string> pickedAssets = new List<string>();
            if (_selectedMarketSymbols != null)
            {
                foreach (string s in _selectedMarketSymbols) pickedAssets.Add(s);
            }
            if (pickedAssets.Count == 0) { pickedAssets.Add("USDT"); pickedAssets.Add("BTC"); pickedAssets.Add("GRAM"); }
            _settings.MarketEnabledAssets = string.Join(",", pickedAssets.ToArray());
            if (_cmbMktDefault.SelectedItem != null) _settings.MarketDefaultAsset = _cmbMktDefault.SelectedItem.ToString();
            _activeMarketSymbol = pickedAssets.Contains(_settings.MarketDefaultAsset) ? _settings.MarketDefaultAsset : pickedAssets[0];
            _settings.MarketDisplayUnit = (_cmbMktUnit.SelectedIndex == 1) ? "Toman" : (_cmbMktUnit.SelectedIndex == 2 ? "Usd" : "Both");
            if (_cmbMktLiveTick != null)
            {
                int[] tickMap = new int[] { 0, 1, 3, 5, 10, 30 };
                int idx = _cmbMktLiveTick.SelectedIndex;
                _settings.MarketLiveTickSeconds = (idx >= 0 && idx < tickMap.Length) ? tickMap[idx] : 0;
            }
            _settings.MarketShowSparkline = (_chkMktSparkline.IsChecked == true);
            _settings.MarketShowChange24h = (_chkMktChange24.IsChecked == true);
            if (int.TryParse((_txtMktRotateSec.Text ?? string.Empty).Trim(), out n) && n >= 0 && n <= 3600) _settings.MarketAutoRotateSeconds = n;
            ConfigureMarketAutoRotate();
            RebuildMarketTabs();
            RenderActiveMarketAsset(false);

            _settings.ShowHijriDate = (_chkShowHijriDate.IsChecked == true);
            _settings.ShowGregorianDate = (_chkShowGregDate.IsChecked == true);
            _settings.ShowOccasions = (_chkShowOccasions.IsChecked == true);
            _settings.ShowHeaderRefreshBtn = (_chkShowHdrRefresh.IsChecked == true);
            _settings.ShowHeaderKbRescueBtn = (_chkShowHdrKb.IsChecked == true);
            _settings.ShowHeaderPortalBtn = (_chkShowHdrPortal.IsChecked == true);
            _settings.ShowHeaderWormholeBtn = (_chkShowHdrWormhole.IsChecked == true);
            _settings.PortalEnabled = (_chkPortalEnabled.IsChecked == true);
            if (_cmbPortalHotkey.SelectedItem != null) _settings.PortalHotkey = _cmbPortalHotkey.SelectedItem.ToString();
            _settings.WormholeEnabled = (_chkWormholeEnabled.IsChecked == true);
            if (int.TryParse((_txtWormholeTimeout.Text ?? string.Empty).Trim(), out n) && n >= 1 && n <= 60) _settings.WormholeTimeoutMinutes = n;
            if (int.TryParse((_txtWormholePort.Text ?? string.Empty).Trim(), out n) && (n == 0 || (n >= 1024 && n <= 65535))) _settings.WormholePort = n;
            _settings.WormholeAllowFiles = (_chkWhAllowFiles.IsChecked == true);
            _settings.WormholeAllowRemote = (_chkWhAllowRemote.IsChecked == true);
            _settings.WormholeAllowMirror = (_chkWhAllowMirror.IsChecked == true);
            _settings.WormholeAllowBurnVault = (_chkWhAllowBurn.IsChecked == true);
            if (_cmbWhMirrorQuality.SelectedIndex == 0) _settings.WormholeMirrorQuality = "Fast";
            else if (_cmbWhMirrorQuality.SelectedIndex == 2) _settings.WormholeMirrorQuality = "High";
            else if (_cmbWhMirrorQuality.SelectedIndex == 3) _settings.WormholeMirrorQuality = "Ultra";
            else _settings.WormholeMirrorQuality = "Balanced";
            _settings.WormholeReceiveDir = (_txtWhReceiveDir.Text ?? string.Empty).Trim();

            string[] cmVals = new string[] { "Auto", "LanDirect", "Pinggy", "LocalhostRun", "Cloudflared", "Custom" };
            _settings.WormholeConnectMode = (_cmbWhConnectMode.SelectedIndex >= 0 && _cmbWhConnectMode.SelectedIndex < cmVals.Length) ? cmVals[_cmbWhConnectMode.SelectedIndex] : "Auto";
            string[] trVals = new string[] { "Auto", "ProxyOnly", "DirectOnly" };
            _settings.WormholeTunnelRoute = (_cmbWhTunnelRoute.SelectedIndex >= 0 && _cmbWhTunnelRoute.SelectedIndex < trVals.Length) ? trVals[_cmbWhTunnelRoute.SelectedIndex] : "Auto";
            string[] ppVals = new string[] { "Auto", "Socks5", "HttpConnect" };
            _settings.WormholeProxyProtocol = (_cmbWhProxyProto.SelectedIndex >= 0 && _cmbWhProxyProto.SelectedIndex < ppVals.Length) ? ppVals[_cmbWhProxyProto.SelectedIndex] : "Auto";
            _settings.WormholeIncludeMeshVpn = (_chkWhMeshVpn.IsChecked == true);
            _settings.WormholeUseWebSocket = (_chkWhWebSocket.IsChecked == true);
            _settings.WormholeCustomTunnelCmd = (_txtWhCustomTunnel.Text ?? string.Empty).Trim();
            if (int.TryParse((_txtRefMarketMins.Text ?? string.Empty).Trim(), out n) && n >= 0) _settings.RefreshIntervalMarketMinutes = n;
            if (int.TryParse((_txtRefWeatherMins.Text ?? string.Empty).Trim(), out n) && n >= 0) _settings.RefreshIntervalWeatherMinutes = n;
            if (int.TryParse((_txtRefBmMins.Text ?? string.Empty).Trim(), out n) && n >= 0) _settings.RefreshIntervalBargheManMinutes = n;
            if (int.TryParse((_txtRefTimeIrMins.Text ?? string.Empty).Trim(), out n) && n >= 0) _settings.RefreshIntervalTimeIrMinutes = n;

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
            if (!_settings.ShowOccasions || snapshot == null || snapshot.TodayEvents == null || snapshot.TodayEvents.Count == 0)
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

        private static Button CreatePrimaryAccentButton(string text)
        {
            Button btn = new Button { Content = text, FontSize = 10.8, FontWeight = FontWeights.SemiBold, Foreground = CreateBrush("#ECFDF5"), Background = CreateBrush("#2E10B981"), BorderBrush = CreateBrush("#8810B981"), BorderThickness = new Thickness(1), Padding = new Thickness(11, 6, 11, 6), Cursor = Cursors.Hand };
            btn.Template = CreateRoundedButtonTemplate(9, "#4810B981");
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
            ToolTip tip = new ToolTip
            {
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(0),
                HasDropShadow = false,
                FlowDirection = FlowDirection.RightToLeft
            };

            Border shell = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                BorderBrush = CreateBrush("#4434D399"),
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(6),
                MaxWidth = 310,
                Background = new LinearGradientBrush(
                    (Color)ColorConverter.ConvertFromString("#F5111827"),
                    (Color)ColorConverter.ConvertFromString("#FA090D16"),
                    new Point(0, 0), new Point(1, 1)),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 18, ShadowDepth = 4, Opacity = 0.62 }
            };

            FontFamily vazir = new FontFamily("Vazirmatn, Segoe UI, Tahoma");
            StackPanel sp = new StackPanel();

            // Subtle top accent hairline
            sp.Children.Add(new Border
            {
                Height = 2,
                CornerRadius = new CornerRadius(1),
                Margin = new Thickness(0, 0, 0, 7),
                Background = new LinearGradientBrush(
                    (Color)ColorConverter.ConvertFromString("#10B981"),
                    (Color)ColorConverter.ConvertFromString("#38BDF8"),
                    new Point(0, 0), new Point(1, 0))
            });

            string safe = text ?? string.Empty;
            string[] lines = safe.Replace("\r\n", "\n").Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;
                bool isHeader = (i == 0 && lines.Length > 1);
                sp.Children.Add(new TextBlock
                {
                    Text = line,
                    FontFamily = vazir,
                    FontSize = isHeader ? 11.6 : 10.8,
                    FontWeight = isHeader ? FontWeights.Bold : FontWeights.Normal,
                    Foreground = isHeader ? CreateBrush("#6EE7B7") : CreateBrush("#E2E8F0"),
                    TextWrapping = TextWrapping.Wrap,
                    LineHeight = 18,
                    Margin = new Thickness(0, (i == 0) ? 0 : 2, 0, 0)
                });
            }

            shell.Child = sp;
            tip.Content = shell;
            return tip;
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

        private void UpdateJwtStatusBadge()
        {
            if (_lblJwtStatus == null || _txtToken == null) return;
            JwtTokenInfo info = BargheManService.InspectJwtToken(_txtToken.Text);
            _lblJwtStatus.Text = "وضعیت توکن: " + info.SummaryFa;
            _lblJwtStatus.Foreground = (!info.IsValidFormat || info.IsExpired) ? CreateBrush("#FBBF24") : CreateBrush("#34D399");
        }

        private void ConfigureMarketAutoRotate()
        {
            if (_marketRotateTimer != null) _marketRotateTimer.Stop();
            if (_settings.MarketAutoRotateSeconds >= 3)
            {
                if (_marketRotateTimer == null)
                {
                    _marketRotateTimer = new DispatcherTimer();
                    _marketRotateTimer.Tick += delegate
                    {
                        if (IsVisible && !_isSettingsOpen) CycleMarketAsset(1);
                    };
                }
                _marketRotateTimer.Interval = TimeSpan.FromSeconds(_settings.MarketAutoRotateSeconds);
                _marketRotateTimer.Start();
            }
        }

        // Custom Fluent Glass ultra-slim floating ScrollBar (replaces ugly classic Windows gray scrollbar)
        private static void ApplyFluentScrollBarStyle(ScrollViewer sv)
        {
            if (sv == null) return;
            try
            {
                string xaml =
                    "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                    "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ScrollBar}'>" +
                    "<Setter Property='Width' Value='6'/>" +
                    "<Setter Property='MinWidth' Value='6'/>" +
                    "<Setter Property='Margin' Value='2,4,2,4'/>" +
                    "<Setter Property='Background' Value='Transparent'/>" +
                    "<Setter Property='Template'>" +
                    "<Setter.Value>" +
                    "<ControlTemplate TargetType='{x:Type ScrollBar}'>" +
                    "<Grid>" +
                    "<Border CornerRadius='3' Background='#0EFFFFFF'/>" +
                    "<Track x:Name='PART_Track' IsDirectionReversed='True'>" +
                    "<Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/></Track.DecreaseRepeatButton>" +
                    "<Track.Thumb>" +
                    "<Thumb>" +
                    "<Thumb.Template>" +
                    "<ControlTemplate TargetType='{x:Type Thumb}'>" +
                    "<Border x:Name='pill' CornerRadius='3' Background='#55CBD5E1'/>" +
                    "<ControlTemplate.Triggers>" +
                    "<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='pill' Property='Background' Value='#BB34D399'/></Trigger>" +
                    "<Trigger Property='IsDragging' Value='True'><Setter TargetName='pill' Property='Background' Value='#FF10B981'/></Trigger>" +
                    "</ControlTemplate.Triggers>" +
                    "</ControlTemplate>" +
                    "</Thumb.Template>" +
                    "</Thumb>" +
                    "</Track.Thumb>" +
                    "<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/></Track.IncreaseRepeatButton>" +
                    "</Track>" +
                    "</Grid>" +
                    "</ControlTemplate>" +
                    "</Setter.Value>" +
                    "</Setter>" +
                    "</Style>";
                Style sbStyle = (Style)System.Windows.Markup.XamlReader.Parse(xaml);
                sv.Resources.Add(typeof(ScrollBar), sbStyle);
            }
            catch { }
        }

        private static SolidColorBrush CreateBrush(string hex)
        {
            SolidColorBrush brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }
    }
}
