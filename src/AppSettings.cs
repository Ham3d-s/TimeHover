using System;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace TimeHover
{
    public class AppSettings
    {
        private const string DpapiPrefix = "DPAPI:";

        // General modules
        public bool ShowMonthlyCalendar { get; set; }
        public bool ShowUsdtPrice { get; set; }
        public bool ShowBargheMan { get; set; }
        public bool ShowWeatherAqi { get; set; }
        public bool ShowHolidayPlanner { get; set; }
        public int HijriAdjustment { get; set; }

        // Weather & AQI
        public string WeatherCity { get; set; }

        // Holiday & Long-Weekend Planner
        public int HolidayLookaheadDays { get; set; }
        public bool ThursdayIsWeekend { get; set; }
        public int MaxBridgeLeaveDays { get; set; }
        public int MinTripDays { get; set; }

        // BargheMan credentials & OTP (token encrypted locally via Windows DPAPI)
        public string BargheManBillId { get; set; }
        public string BargheManToken { get; set; }
        public string BargheManMobile { get; set; }
        public bool BargheManAutoOtp { get; set; }
        public string BargheManCustomFeedUrl { get; set; }

        // Appearance personalization
        public string ThemeId { get; set; }
        public string FontFamilyName { get; set; }
        public double UiScale { get; set; }
        public double BackgroundOpacity { get; set; }
        public bool EnableAcrylic { get; set; }
        public double CornerRadius { get; set; }

        // Outage audio & visual alerts
        public bool OutageAlertsEnabled { get; set; }
        public bool OutageSoundEnabled { get; set; }
        public bool Alert1Enabled { get; set; }
        public int Alert1Minutes { get; set; }
        public bool Alert2Enabled { get; set; }
        public int Alert2Minutes { get; set; }

        // Smart Pre-Outage Auto-Hibernate
        public bool AutoHibernateEnabled { get; set; }
        public int AutoHibernateBeforeMinutes { get; set; }
        public int AutoHibernateCountdownSeconds { get; set; }
        public string AutoHibernateAction { get; set; }
        public bool SkipHibernateOnHealthyBattery { get; set; }

        // Per-Module Proxy / v2rayN Routing
        public bool ProxyEnabled { get; set; }
        public string ProxyHost { get; set; }
        public int ProxyPort { get; set; }
        public string RouteWeather { get; set; }
        public string RouteUsdt { get; set; }
        public string RouteTimeIr { get; set; }
        public string RouteBargheMan { get; set; }

        // v2.0.0 — Ambient Clipboard Lens
        public bool ClipboardLensEnabled { get; set; }
        public bool ClipboardLensCurrency { get; set; }
        public bool ClipboardLensDates { get; set; }

        // v2.0.0 — Live Connection & Tunnel Pulse
        public bool ShowConnectionPulse { get; set; }
        public int PulseIntervalSeconds { get; set; }

        // v2.0.0 — Live Telemetry Tray
        public bool TrayTelemetryEnabled { get; set; }
        public string TrayTelemetryMetric { get; set; } // "AQI", "Pulse", "Off"
        public bool TrayOutageDotEnabled { get; set; }

        // v2.0.0 — Keyboard Rescue (Farsi <-> English)
        public bool KeyboardRescueEnabled { get; set; }
        public bool KeyboardRescueAutoWatch { get; set; }
        public string KeyboardRescueHotkey { get; set; } // "Ctrl+Shift+Q", "Ctrl+Shift+L", "Alt+Shift+Q", "Pause"
        public string KeyboardRescueDirection { get; set; } // "Auto", "EnToFa", "FaToEn"
        public string KeyboardRescueLayout { get; set; } // "Standard", "Legacy"
        public bool KeyboardRescueSwitchLayout { get; set; }
        public string KeyboardRescueOutputMode { get; set; } // "Both", "InPlace", "AppCard"
        public bool KeyboardRescueShowToast { get; set; }

        // v2.0.0 — Multi-Asset Market Switcher (Default: USDT, BTC, GRAM)
        public string MarketEnabledAssets { get; set; } // CSV e.g. "USDT,BTC,GRAM"
        public string MarketDefaultAsset { get; set; } // "USDT"
        public string MarketDisplayUnit { get; set; } // "Both", "Toman", "Usd"
        public bool MarketShowSparkline { get; set; }
        public bool MarketShowChange24h { get; set; }
        public int MarketAutoRotateSeconds { get; set; } // 0 = off
        public int MarketLiveTickSeconds { get; set; } // 0 = off, 1..60 = live anti-ban chart tick

        // v2.0.0 — Complete Granular Visibility Toggles (Every button & section can be toggled!)
        public bool ShowHijriDate { get; set; }
        public bool ShowGregorianDate { get; set; }
        public bool ShowOccasions { get; set; }
        public bool ShowHeaderRefreshBtn { get; set; }
        public bool ShowHeaderKbRescueBtn { get; set; }
        public bool ShowHeaderPortalBtn { get; set; }
        public bool ShowHeaderWormholeBtn { get; set; }

        // v2.0.0 — Live DWM Portal & Ephemeral LAN Wormhole
        public bool PortalEnabled { get; set; }
        public string PortalHotkey { get; set; }
        public bool WormholeEnabled { get; set; }
        public int WormholeTimeoutMinutes { get; set; }
        public int WormholePort { get; set; }
        public bool WormholeAllowFiles { get; set; }
        public bool WormholeAllowRemote { get; set; }
        public bool WormholeAllowMirror { get; set; }
        public bool WormholeAllowBurnVault { get; set; }
        public string WormholeMirrorQuality { get; set; }
        public string WormholeReceiveDir { get; set; }
        public string WormholeConnectMode { get; set; }
        public string WormholeTunnelRoute { get; set; }
        public string WormholeProxyProtocol { get; set; }
        public bool WormholeIncludeMeshVpn { get; set; }
        public bool WormholeUseWebSocket { get; set; }
        public string WormholeCustomTunnelCmd { get; set; }

        // v2.0.0 — Per-Module Customizable Refresh Intervals (minutes)
        public int RefreshIntervalMarketMinutes { get; set; }
        public int RefreshIntervalWeatherMinutes { get; set; }
        public int RefreshIntervalBargheManMinutes { get; set; }
        public int RefreshIntervalTimeIrMinutes { get; set; }

        public AppSettings()
        {
            ShowMonthlyCalendar = false;
            ShowUsdtPrice = true;
            ShowBargheMan = true;
            ShowWeatherAqi = true;
            ShowHolidayPlanner = true;
            HijriAdjustment = 0;

            WeatherCity = "AUTO";

            HolidayLookaheadDays = 20;
            ThursdayIsWeekend = false;
            MaxBridgeLeaveDays = 1;
            MinTripDays = 3;

            BargheManBillId = string.Empty;
            BargheManToken = string.Empty;
            BargheManMobile = string.Empty;
            BargheManAutoOtp = true;
            BargheManCustomFeedUrl = string.Empty;

            ThemeId = "emerald";
            FontFamilyName = "Vazirmatn";
            UiScale = 1.0;
            BackgroundOpacity = 0.93;
            EnableAcrylic = true;
            CornerRadius = 20.0;

            OutageAlertsEnabled = true;
            OutageSoundEnabled = true;
            Alert1Enabled = true;
            Alert1Minutes = 180;
            Alert2Enabled = true;
            Alert2Minutes = 30;

            AutoHibernateEnabled = true;
            AutoHibernateBeforeMinutes = 5;
            AutoHibernateCountdownSeconds = 90;
            AutoHibernateAction = "Hibernate";
            SkipHibernateOnHealthyBattery = true;

            ProxyEnabled = true;
            ProxyHost = "127.0.0.1";
            ProxyPort = 10808;
            RouteWeather = "System";
            RouteUsdt = "System";
            RouteTimeIr = "System";
            RouteBargheMan = "System";

            ClipboardLensEnabled = true;
            ClipboardLensCurrency = true;
            ClipboardLensDates = true;

            ShowConnectionPulse = true;
            PulseIntervalSeconds = 60;

            TrayTelemetryEnabled = true;
            TrayTelemetryMetric = "AQI";
            TrayOutageDotEnabled = true;

            KeyboardRescueEnabled = true;
            KeyboardRescueAutoWatch = true;
            KeyboardRescueHotkey = "Alt+Q";
            KeyboardRescueDirection = "Auto";
            KeyboardRescueLayout = "Standard";
            KeyboardRescueSwitchLayout = true;
            KeyboardRescueOutputMode = "Both";
            KeyboardRescueShowToast = true;

            MarketEnabledAssets = "USDT,BTC,GRAM";
            MarketDefaultAsset = "USDT";
            MarketDisplayUnit = "Both";
            MarketShowSparkline = true;
            MarketShowChange24h = true;
            MarketAutoRotateSeconds = 0;
            MarketLiveTickSeconds = 0;

            ShowHijriDate = true;
            ShowGregorianDate = true;
            ShowOccasions = true;
            ShowHeaderRefreshBtn = true;
            ShowHeaderKbRescueBtn = true;
            ShowHeaderPortalBtn = true;
            ShowHeaderWormholeBtn = true;

            PortalEnabled = true;
            PortalHotkey = "Alt+P";
            WormholeEnabled = true;
            WormholeTimeoutMinutes = 5;
            WormholePort = 54888;
            WormholeAllowFiles = true;
            WormholeAllowRemote = true;
            WormholeAllowMirror = true;
            WormholeAllowBurnVault = true;
            WormholeMirrorQuality = "Balanced";
            WormholeReceiveDir = string.Empty;
            WormholeConnectMode = "Auto";
            WormholeTunnelRoute = "Auto";
            WormholeProxyProtocol = "Auto";
            WormholeIncludeMeshVpn = true;
            WormholeUseWebSocket = true;
            WormholeCustomTunnelCmd = string.Empty;

            RefreshIntervalMarketMinutes = 2;
            RefreshIntervalWeatherMinutes = 30;
            RefreshIntervalBargheManMinutes = 30;
            RefreshIntervalTimeIrMinutes = 30;
        }

        private static string GetSettingsPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = Path.Combine(appData, "TimeHover");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "settings.conf");
        }

        private static string ProtectSecret(string plainText)
        {
            if (string.IsNullOrWhiteSpace(plainText)) return string.Empty;
            try
            {
                byte[] raw = Encoding.UTF8.GetBytes(plainText.Trim());
                byte[] enc = ProtectedData.Protect(raw, null, DataProtectionScope.CurrentUser);
                return DpapiPrefix + Convert.ToBase64String(enc);
            }
            catch
            {
                return plainText.Trim();
            }
        }

        private static string UnprotectSecret(string stored)
        {
            if (string.IsNullOrWhiteSpace(stored)) return string.Empty;
            string s = stored.Trim();
            if (!s.StartsWith(DpapiPrefix, StringComparison.Ordinal))
            {
                return s;
            }
            try
            {
                byte[] enc = Convert.FromBase64String(s.Substring(DpapiPrefix.Length));
                byte[] raw = ProtectedData.Unprotect(enc, null, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(raw);
            }
            catch
            {
                return string.Empty;
            }
        }

        public static AppSettings Load()
        {
            AppSettings s = new AppSettings();
            try
            {
                string path = GetSettingsPath();
                string bakPath = path + ".bak";
                string sourcePath = path;
                if (!File.Exists(sourcePath) || new FileInfo(sourcePath).Length == 0)
                {
                    if (File.Exists(bakPath) && new FileInfo(bakPath).Length > 0) sourcePath = bakPath;
                    else return s;
                }

                string[] lines = File.ReadAllLines(sourcePath, Encoding.UTF8);
                if (lines.Length == 0 && File.Exists(bakPath)) lines = File.ReadAllLines(bakPath, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    int idx = line.IndexOf('=');
                    if (idx <= 0) continue;

                    string key = line.Substring(0, idx).Trim();
                    string val = line.Substring(idx + 1).Trim();

                    bool b = false;
                    int n = 0;
                    double d = 0;

                    if (key == "ShowMonthlyCalendar" && bool.TryParse(val, out b)) s.ShowMonthlyCalendar = b;
                    else if (key == "ShowUsdtPrice" && bool.TryParse(val, out b)) s.ShowUsdtPrice = b;
                    else if (key == "ShowBargheMan" && bool.TryParse(val, out b)) s.ShowBargheMan = b;
                    else if (key == "ShowWeatherAqi" && bool.TryParse(val, out b)) s.ShowWeatherAqi = b;
                    else if (key == "ShowHolidayPlanner" && bool.TryParse(val, out b)) s.ShowHolidayPlanner = b;
                    else if (key == "HijriAdjustment" && int.TryParse(val, out n) && n >= -2 && n <= 2) s.HijriAdjustment = n;
                    else if (key == "WeatherCity" && !string.IsNullOrEmpty(val)) s.WeatherCity = val;
                    else if (key == "HolidayLookaheadDays" && int.TryParse(val, out n) && n >= 7 && n <= 60) s.HolidayLookaheadDays = n;
                    else if (key == "ThursdayIsWeekend" && bool.TryParse(val, out b)) s.ThursdayIsWeekend = b;
                    else if (key == "MaxBridgeLeaveDays" && int.TryParse(val, out n) && n >= 0 && n <= 2) s.MaxBridgeLeaveDays = n;
                    else if (key == "MinTripDays" && int.TryParse(val, out n) && n >= 2 && n <= 6) s.MinTripDays = n;
                    else if (key == "BargheManBillId") s.BargheManBillId = val;
                    else if (key == "BargheManToken") s.BargheManToken = UnprotectSecret(val);
                    else if (key == "BargheManMobile") s.BargheManMobile = val;
                    else if (key == "BargheManAutoOtp" && bool.TryParse(val, out b)) s.BargheManAutoOtp = b;
                    else if (key == "BargheManCustomFeedUrl") s.BargheManCustomFeedUrl = UnprotectSecret(val);
                    else if (key == "ThemeId" && !string.IsNullOrEmpty(val)) s.ThemeId = val;
                    else if (key == "FontFamilyName" && !string.IsNullOrEmpty(val)) s.FontFamilyName = val;
                    else if (key == "UiScale" && double.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out d) && d >= 0.8 && d <= 1.35) s.UiScale = d;
                    else if (key == "BackgroundOpacity" && double.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out d) && d >= 0.55 && d <= 1.0) s.BackgroundOpacity = d;
                    else if (key == "EnableAcrylic" && bool.TryParse(val, out b)) s.EnableAcrylic = b;
                    else if (key == "CornerRadius" && double.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out d) && d >= 6 && d <= 28) s.CornerRadius = d;
                    else if (key == "OutageAlertsEnabled" && bool.TryParse(val, out b)) s.OutageAlertsEnabled = b;
                    else if (key == "OutageSoundEnabled" && bool.TryParse(val, out b)) s.OutageSoundEnabled = b;
                    else if (key == "Alert1Enabled" && bool.TryParse(val, out b)) s.Alert1Enabled = b;
                    else if (key == "Alert1Minutes" && int.TryParse(val, out n) && n >= 1 && n <= 1440) s.Alert1Minutes = n;
                    else if (key == "Alert2Enabled" && bool.TryParse(val, out b)) s.Alert2Enabled = b;
                    else if (key == "Alert2Minutes" && int.TryParse(val, out n) && n >= 1 && n <= 1440) s.Alert2Minutes = n;
                    else if (key == "AutoHibernateEnabled" && bool.TryParse(val, out b)) s.AutoHibernateEnabled = b;
                    else if (key == "AutoHibernateBeforeMinutes" && int.TryParse(val, out n) && n >= 1 && n <= 30) s.AutoHibernateBeforeMinutes = n;
                    else if (key == "AutoHibernateCountdownSeconds" && int.TryParse(val, out n) && n >= 20 && n <= 300) s.AutoHibernateCountdownSeconds = n;
                    else if (key == "AutoHibernateAction" && !string.IsNullOrEmpty(val)) s.AutoHibernateAction = val;
                    else if (key == "SkipHibernateOnHealthyBattery" && bool.TryParse(val, out b)) s.SkipHibernateOnHealthyBattery = b;
                    else if (key == "ProxyEnabled" && bool.TryParse(val, out b)) s.ProxyEnabled = b;
                    else if (key == "ProxyHost" && !string.IsNullOrEmpty(val)) s.ProxyHost = val;
                    else if (key == "ProxyPort" && int.TryParse(val, out n) && n >= 1 && n <= 65535) s.ProxyPort = n;
                    else if (key == "RouteWeather" && !string.IsNullOrEmpty(val)) s.RouteWeather = val;
                    else if (key == "RouteUsdt" && !string.IsNullOrEmpty(val)) s.RouteUsdt = val;
                    else if (key == "RouteTimeIr" && !string.IsNullOrEmpty(val)) s.RouteTimeIr = val;
                    else if (key == "RouteBargheMan" && !string.IsNullOrEmpty(val)) s.RouteBargheMan = val;
                    else if (key == "ClipboardLensEnabled" && bool.TryParse(val, out b)) s.ClipboardLensEnabled = b;
                    else if (key == "ClipboardLensCurrency" && bool.TryParse(val, out b)) s.ClipboardLensCurrency = b;
                    else if (key == "ClipboardLensDates" && bool.TryParse(val, out b)) s.ClipboardLensDates = b;
                    else if (key == "ShowConnectionPulse" && bool.TryParse(val, out b)) s.ShowConnectionPulse = b;
                    else if (key == "PulseIntervalSeconds" && int.TryParse(val, out n) && n >= 15 && n <= 600) s.PulseIntervalSeconds = n;
                    else if (key == "TrayTelemetryEnabled" && bool.TryParse(val, out b)) s.TrayTelemetryEnabled = b;
                    else if (key == "TrayTelemetryMetric" && !string.IsNullOrEmpty(val)) s.TrayTelemetryMetric = val;
                    else if (key == "TrayOutageDotEnabled" && bool.TryParse(val, out b)) s.TrayOutageDotEnabled = b;
                    else if (key == "KeyboardRescueEnabled" && bool.TryParse(val, out b)) s.KeyboardRescueEnabled = b;
                    else if (key == "KeyboardRescueAutoWatch" && bool.TryParse(val, out b)) s.KeyboardRescueAutoWatch = b;
                    else if (key == "KeyboardRescueHotkey" && !string.IsNullOrEmpty(val)) s.KeyboardRescueHotkey = val;
                    else if (key == "KeyboardRescueDirection" && !string.IsNullOrEmpty(val)) s.KeyboardRescueDirection = val;
                    else if (key == "KeyboardRescueLayout" && !string.IsNullOrEmpty(val)) s.KeyboardRescueLayout = val;
                    else if (key == "KeyboardRescueSwitchLayout" && bool.TryParse(val, out b)) s.KeyboardRescueSwitchLayout = b;
                    else if (key == "KeyboardRescueOutputMode" && !string.IsNullOrEmpty(val)) s.KeyboardRescueOutputMode = val;
                    else if (key == "KeyboardRescueShowToast" && bool.TryParse(val, out b)) s.KeyboardRescueShowToast = b;
                    else if (key == "MarketEnabledAssets" && !string.IsNullOrEmpty(val)) s.MarketEnabledAssets = val;
                    else if (key == "MarketDefaultAsset" && !string.IsNullOrEmpty(val)) s.MarketDefaultAsset = val;
                    else if (key == "MarketDisplayUnit" && !string.IsNullOrEmpty(val)) s.MarketDisplayUnit = val;
                    else if (key == "MarketShowSparkline" && bool.TryParse(val, out b)) s.MarketShowSparkline = b;
                    else if (key == "MarketShowChange24h" && bool.TryParse(val, out b)) s.MarketShowChange24h = b;
                    else if (key == "MarketAutoRotateSeconds" && int.TryParse(val, out n) && n >= 0 && n <= 3600) s.MarketAutoRotateSeconds = n;
                    else if (key == "MarketLiveTickSeconds" && int.TryParse(val, out n) && n >= 0 && n <= 3600) s.MarketLiveTickSeconds = n;
                    else if (key == "ShowHijriDate" && bool.TryParse(val, out b)) s.ShowHijriDate = b;
                    else if (key == "ShowGregorianDate" && bool.TryParse(val, out b)) s.ShowGregorianDate = b;
                    else if (key == "ShowOccasions" && bool.TryParse(val, out b)) s.ShowOccasions = b;
                    else if (key == "ShowHeaderRefreshBtn" && bool.TryParse(val, out b)) s.ShowHeaderRefreshBtn = b;
                    else if (key == "ShowHeaderKbRescueBtn" && bool.TryParse(val, out b)) s.ShowHeaderKbRescueBtn = b;
                    else if (key == "ShowHeaderPortalBtn" && bool.TryParse(val, out b)) s.ShowHeaderPortalBtn = b;
                    else if (key == "ShowHeaderWormholeBtn" && bool.TryParse(val, out b)) s.ShowHeaderWormholeBtn = b;
                    else if (key == "PortalEnabled" && bool.TryParse(val, out b)) s.PortalEnabled = b;
                    else if (key == "PortalHotkey" && !string.IsNullOrEmpty(val)) s.PortalHotkey = val;
                    else if (key == "WormholeEnabled" && bool.TryParse(val, out b)) s.WormholeEnabled = b;
                    else if (key == "WormholeTimeoutMinutes" && int.TryParse(val, out n) && n >= 1 && n <= 60) s.WormholeTimeoutMinutes = n;
                    else if (key == "WormholePort" && int.TryParse(val, out n) && (n == 0 || (n >= 1024 && n <= 65535))) s.WormholePort = n;
                    else if (key == "WormholeAllowFiles" && bool.TryParse(val, out b)) s.WormholeAllowFiles = b;
                    else if (key == "WormholeAllowRemote" && bool.TryParse(val, out b)) s.WormholeAllowRemote = b;
                    else if (key == "WormholeAllowMirror" && bool.TryParse(val, out b)) s.WormholeAllowMirror = b;
                    else if (key == "WormholeAllowBurnVault" && bool.TryParse(val, out b)) s.WormholeAllowBurnVault = b;
                    else if (key == "WormholeMirrorQuality" && !string.IsNullOrEmpty(val)) s.WormholeMirrorQuality = val;
                    else if (key == "WormholeReceiveDir") s.WormholeReceiveDir = val;
                    else if (key == "WormholeConnectMode" && !string.IsNullOrEmpty(val)) s.WormholeConnectMode = val;
                    else if (key == "WormholeTunnelRoute" && !string.IsNullOrEmpty(val)) s.WormholeTunnelRoute = val;
                    else if (key == "WormholeProxyProtocol" && !string.IsNullOrEmpty(val)) s.WormholeProxyProtocol = val;
                    else if (key == "WormholeIncludeMeshVpn" && bool.TryParse(val, out b)) s.WormholeIncludeMeshVpn = b;
                    else if (key == "WormholeUseWebSocket" && bool.TryParse(val, out b)) s.WormholeUseWebSocket = b;
                    else if (key == "WormholeCustomTunnelCmd") s.WormholeCustomTunnelCmd = val;
                    else if (key == "RefreshIntervalMarketMinutes" && int.TryParse(val, out n) && n >= 0) s.RefreshIntervalMarketMinutes = n;
                    else if (key == "RefreshIntervalWeatherMinutes" && int.TryParse(val, out n) && n >= 0) s.RefreshIntervalWeatherMinutes = n;
                    else if (key == "RefreshIntervalBargheManMinutes" && int.TryParse(val, out n) && n >= 0) s.RefreshIntervalBargheManMinutes = n;
                    else if (key == "RefreshIntervalTimeIrMinutes" && int.TryParse(val, out n) && n >= 0) s.RefreshIntervalTimeIrMinutes = n;
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                string path = GetSettingsPath();
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("ShowMonthlyCalendar=" + ShowMonthlyCalendar);
                sb.AppendLine("ShowUsdtPrice=" + ShowUsdtPrice);
                sb.AppendLine("ShowBargheMan=" + ShowBargheMan);
                sb.AppendLine("ShowWeatherAqi=" + ShowWeatherAqi);
                sb.AppendLine("ShowHolidayPlanner=" + ShowHolidayPlanner);
                sb.AppendLine("HijriAdjustment=" + HijriAdjustment.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("WeatherCity=" + (WeatherCity ?? "AUTO"));
                sb.AppendLine("HolidayLookaheadDays=" + HolidayLookaheadDays.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("ThursdayIsWeekend=" + ThursdayIsWeekend);
                sb.AppendLine("MaxBridgeLeaveDays=" + MaxBridgeLeaveDays.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("MinTripDays=" + MinTripDays.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("BargheManBillId=" + (BargheManBillId ?? string.Empty).Trim());
                sb.AppendLine("BargheManToken=" + ProtectSecret(BargheManToken));
                sb.AppendLine("BargheManMobile=" + (BargheManMobile ?? string.Empty).Trim());
                sb.AppendLine("BargheManAutoOtp=" + BargheManAutoOtp);
                sb.AppendLine("BargheManCustomFeedUrl=" + ProtectSecret(BargheManCustomFeedUrl));
                sb.AppendLine("ThemeId=" + (ThemeId ?? "emerald"));
                sb.AppendLine("FontFamilyName=" + (FontFamilyName ?? "Vazirmatn"));
                sb.AppendLine("UiScale=" + UiScale.ToString("0.00", CultureInfo.InvariantCulture));
                sb.AppendLine("BackgroundOpacity=" + BackgroundOpacity.ToString("0.00", CultureInfo.InvariantCulture));
                sb.AppendLine("EnableAcrylic=" + EnableAcrylic);
                sb.AppendLine("CornerRadius=" + CornerRadius.ToString("0", CultureInfo.InvariantCulture));
                sb.AppendLine("OutageAlertsEnabled=" + OutageAlertsEnabled);
                sb.AppendLine("OutageSoundEnabled=" + OutageSoundEnabled);
                sb.AppendLine("Alert1Enabled=" + Alert1Enabled);
                sb.AppendLine("Alert1Minutes=" + Alert1Minutes.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Alert2Enabled=" + Alert2Enabled);
                sb.AppendLine("Alert2Minutes=" + Alert2Minutes.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("AutoHibernateEnabled=" + AutoHibernateEnabled);
                sb.AppendLine("AutoHibernateBeforeMinutes=" + AutoHibernateBeforeMinutes.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("AutoHibernateCountdownSeconds=" + AutoHibernateCountdownSeconds.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("AutoHibernateAction=" + (AutoHibernateAction ?? "Hibernate"));
                sb.AppendLine("SkipHibernateOnHealthyBattery=" + SkipHibernateOnHealthyBattery);
                sb.AppendLine("ProxyEnabled=" + ProxyEnabled);
                sb.AppendLine("ProxyHost=" + (ProxyHost ?? "127.0.0.1").Trim());
                sb.AppendLine("ProxyPort=" + ProxyPort.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("RouteWeather=" + (RouteWeather ?? "System"));
                sb.AppendLine("RouteUsdt=" + (RouteUsdt ?? "System"));
                sb.AppendLine("RouteTimeIr=" + (RouteTimeIr ?? "System"));
                sb.AppendLine("RouteBargheMan=" + (RouteBargheMan ?? "System"));

                sb.AppendLine("ClipboardLensEnabled=" + ClipboardLensEnabled);
                sb.AppendLine("ClipboardLensCurrency=" + ClipboardLensCurrency);
                sb.AppendLine("ClipboardLensDates=" + ClipboardLensDates);

                sb.AppendLine("ShowConnectionPulse=" + ShowConnectionPulse);
                sb.AppendLine("PulseIntervalSeconds=" + PulseIntervalSeconds.ToString(CultureInfo.InvariantCulture));

                sb.AppendLine("TrayTelemetryEnabled=" + TrayTelemetryEnabled);
                sb.AppendLine("TrayTelemetryMetric=" + (TrayTelemetryMetric ?? "AQI"));
                sb.AppendLine("TrayOutageDotEnabled=" + TrayOutageDotEnabled);
                sb.AppendLine("KeyboardRescueEnabled=" + KeyboardRescueEnabled);
                sb.AppendLine("KeyboardRescueAutoWatch=" + KeyboardRescueAutoWatch);
                sb.AppendLine("KeyboardRescueHotkey=" + (KeyboardRescueHotkey ?? "Alt+Q"));
                sb.AppendLine("KeyboardRescueDirection=" + (KeyboardRescueDirection ?? "Auto"));
                sb.AppendLine("KeyboardRescueLayout=" + (KeyboardRescueLayout ?? "Standard"));
                sb.AppendLine("KeyboardRescueSwitchLayout=" + KeyboardRescueSwitchLayout);
                sb.AppendLine("KeyboardRescueOutputMode=" + (KeyboardRescueOutputMode ?? "Both"));
                sb.AppendLine("KeyboardRescueShowToast=" + KeyboardRescueShowToast);
                sb.AppendLine("MarketEnabledAssets=" + (MarketEnabledAssets ?? "USDT,BTC,GRAM"));
                sb.AppendLine("MarketDefaultAsset=" + (MarketDefaultAsset ?? "USDT"));
                sb.AppendLine("MarketDisplayUnit=" + (MarketDisplayUnit ?? "Both"));
                sb.AppendLine("MarketShowSparkline=" + MarketShowSparkline);
                sb.AppendLine("MarketShowChange24h=" + MarketShowChange24h);
                sb.AppendLine("MarketAutoRotateSeconds=" + MarketAutoRotateSeconds.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("MarketLiveTickSeconds=" + MarketLiveTickSeconds.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("ShowHijriDate=" + ShowHijriDate);
                sb.AppendLine("ShowGregorianDate=" + ShowGregorianDate);
                sb.AppendLine("ShowOccasions=" + ShowOccasions);
                sb.AppendLine("ShowHeaderRefreshBtn=" + ShowHeaderRefreshBtn);
                sb.AppendLine("ShowHeaderKbRescueBtn=" + ShowHeaderKbRescueBtn);
                sb.AppendLine("ShowHeaderPortalBtn=" + ShowHeaderPortalBtn);
                sb.AppendLine("ShowHeaderWormholeBtn=" + ShowHeaderWormholeBtn);
                sb.AppendLine("PortalEnabled=" + PortalEnabled);
                sb.AppendLine("PortalHotkey=" + (PortalHotkey ?? "Alt+P"));
                sb.AppendLine("WormholeEnabled=" + WormholeEnabled);
                sb.AppendLine("WormholeTimeoutMinutes=" + WormholeTimeoutMinutes.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("WormholePort=" + WormholePort.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("WormholeAllowFiles=" + WormholeAllowFiles);
                sb.AppendLine("WormholeAllowRemote=" + WormholeAllowRemote);
                sb.AppendLine("WormholeAllowMirror=" + WormholeAllowMirror);
                sb.AppendLine("WormholeAllowBurnVault=" + WormholeAllowBurnVault);
                sb.AppendLine("WormholeMirrorQuality=" + (WormholeMirrorQuality ?? "Balanced"));
                sb.AppendLine("WormholeReceiveDir=" + (WormholeReceiveDir ?? string.Empty).Trim());
                sb.AppendLine("WormholeConnectMode=" + (WormholeConnectMode ?? "Auto"));
                sb.AppendLine("WormholeTunnelRoute=" + (WormholeTunnelRoute ?? "Auto"));
                sb.AppendLine("WormholeProxyProtocol=" + (WormholeProxyProtocol ?? "Auto"));
                sb.AppendLine("WormholeIncludeMeshVpn=" + WormholeIncludeMeshVpn);
                sb.AppendLine("WormholeUseWebSocket=" + WormholeUseWebSocket);
                sb.AppendLine("WormholeCustomTunnelCmd=" + (WormholeCustomTunnelCmd ?? string.Empty).Trim());
                sb.AppendLine("RefreshIntervalMarketMinutes=" + RefreshIntervalMarketMinutes.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("RefreshIntervalWeatherMinutes=" + RefreshIntervalWeatherMinutes.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("RefreshIntervalBargheManMinutes=" + RefreshIntervalBargheManMinutes.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("RefreshIntervalTimeIrMinutes=" + RefreshIntervalTimeIrMinutes.ToString(CultureInfo.InvariantCulture));

                // Atomic write with .bak self-healing fallback against sudden power outages
                string tmpPath = path + ".tmp";
                string bakPath = path + ".bak";
                File.WriteAllText(tmpPath, sb.ToString(), Encoding.UTF8);
                if (File.Exists(path))
                {
                    try { File.Copy(path, bakPath, true); } catch { }
                    File.Delete(path);
                }
                File.Move(tmpPath, path);
            }
            catch { }
        }
    }
}
