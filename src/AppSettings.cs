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
                // Backward compatibility with older plaintext settings.conf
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
                if (!File.Exists(path)) return s;

                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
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
                File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }
    }
}
