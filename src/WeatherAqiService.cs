using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TimeHover
{
    public class CityCoord
    {
        public string NameFa { get; set; }
        public double Lat { get; set; }
        public double Lon { get; set; }
    }

    public class WeatherAqiSnapshot
    {
        public bool HasData { get; set; }
        public bool LastFetchSucceeded { get; set; }
        public bool Attempted { get; set; }
        public string SourceName { get; set; }
        public string ErrorHint { get; set; }

        public string CityName { get; set; }
        public int CurrentTempC { get; set; }
        public int MinTempC { get; set; }
        public int MaxTempC { get; set; }
        public string WeatherGlyph { get; set; }
        public string WeatherLabel { get; set; }

        public bool HasAqi { get; set; }
        public int UsAqi { get; set; }
        public string AqiLabel { get; set; }
        public string AqiColorHex { get; set; }
        public string AqiBgHex { get; set; }
    }

    public class WeatherAqiService
    {
        public static readonly CityCoord[] IranCities = new CityCoord[]
        {
            new CityCoord { NameFa = "تهران", Lat = 35.6892, Lon = 51.3890 },
            new CityCoord { NameFa = "مشهد", Lat = 36.2972, Lon = 59.6067 },
            new CityCoord { NameFa = "اصفهان", Lat = 32.6546, Lon = 51.6680 },
            new CityCoord { NameFa = "کرج", Lat = 35.8400, Lon = 50.9391 },
            new CityCoord { NameFa = "شیراز", Lat = 29.5918, Lon = 52.5837 },
            new CityCoord { NameFa = "تبریز", Lat = 38.0962, Lon = 46.2738 },
            new CityCoord { NameFa = "اهواز", Lat = 31.3183, Lon = 48.6706 },
            new CityCoord { NameFa = "قم", Lat = 34.6416, Lon = 50.8746 },
            new CityCoord { NameFa = "کرمانشاه", Lat = 34.3142, Lon = 47.0650 },
            new CityCoord { NameFa = "ارومیه", Lat = 37.5527, Lon = 45.0761 },
            new CityCoord { NameFa = "رشت", Lat = 37.2808, Lon = 49.5832 },
            new CityCoord { NameFa = "یزد", Lat = 31.8974, Lon = 54.3569 },
            new CityCoord { NameFa = "کرمان", Lat = 30.2839, Lon = 57.0834 },
            new CityCoord { NameFa = "زاهدان", Lat = 29.4963, Lon = 60.8629 },
            new CityCoord { NameFa = "همدان", Lat = 34.7992, Lon = 48.5146 },
            new CityCoord { NameFa = "اراک", Lat = 34.0917, Lon = 49.6892 },
            new CityCoord { NameFa = "ساری", Lat = 36.5633, Lon = 53.0601 },
            new CityCoord { NameFa = "بندرعباس", Lat = 27.1865, Lon = 56.2808 },
            new CityCoord { NameFa = "قزوین", Lat = 36.2688, Lon = 50.0041 },
            new CityCoord { NameFa = "اردبیل", Lat = 38.2498, Lon = 48.2933 },
            new CityCoord { NameFa = "بوشهر", Lat = 28.9234, Lon = 50.8203 },
            new CityCoord { NameFa = "سنندج", Lat = 35.3219, Lon = 46.9862 },
            new CityCoord { NameFa = "گرگان", Lat = 36.8427, Lon = 54.4439 },
            new CityCoord { NameFa = "زنجان", Lat = 36.6736, Lon = 48.4787 },
            new CityCoord { NameFa = "کیش", Lat = 26.5325, Lon = 53.9868 }
        };

        private readonly NetworkClientFactory _net;
        private WeatherAqiSnapshot _latest;

        public WeatherAqiSnapshot Latest
        {
            get { return _latest; }
        }

        public WeatherAqiService(NetworkClientFactory net)
        {
            _net = net;
            _latest = new WeatherAqiSnapshot { Attempted = false };
        }

        public async Task<WeatherAqiSnapshot> RefreshAsync(string configuredCity, RouteMode routeMode)
        {
            WeatherAqiSnapshot snap = new WeatherAqiSnapshot { Attempted = true };

            try
            {
                CityCoord coord = await ResolveCityAsync(configuredCity).ConfigureAwait(false);
                snap.CityName = coord.NameFa;

                string latStr = coord.Lat.ToString("0.0000", CultureInfo.InvariantCulture);
                string lonStr = coord.Lon.ToString("0.0000", CultureInfo.InvariantCulture);

                // Run AQI in parallel with Weather failover chain
                Task<bool> aqiTask = FetchAqiAsync(latStr, lonStr, routeMode, snap);

                // Failover Chain: 1) Open-Meteo -> 2) wttr.in -> 3) MET Norway (Yr.no)
                bool ok = await TryOpenMeteoWeatherAsync(latStr, lonStr, routeMode, snap).ConfigureAwait(false);
                if (!ok) ok = await TryWttrInWeatherAsync(latStr, lonStr, routeMode, snap).ConfigureAwait(false);
                if (!ok) ok = await TryMetNorwayWeatherAsync(latStr, lonStr, routeMode, snap).ConfigureAwait(false);

                await aqiTask.ConfigureAwait(false);

                if (ok)
                {
                    snap.HasData = true;
                    snap.LastFetchSucceeded = true;
                    _latest = snap;
                    return _latest;
                }

                snap.ErrorHint = "عدم دریافت از Open-Meteo، wttr.in و Yr.no (تنظیم پروکسی یا شهر را بررسی کنید)";
            }
            catch
            {
                snap.ErrorHint = "خطا در ارتباط با سرویس‌های آب‌وهوا";
            }

            if (_latest != null && _latest.HasData) { _latest.LastFetchSucceeded = false; return _latest; }
            _latest = snap;
            return _latest;
        }

        // Source 1: Open-Meteo (fast, accurate, free)
        private async Task<bool> TryOpenMeteoWeatherAsync(string lat, string lon, RouteMode mode, WeatherAqiSnapshot snap)
        {
            string url = string.Format(
                "https://api.open-meteo.com/v1/forecast?latitude={0}&longitude={1}&current=temperature_2m,weather_code&daily=temperature_2m_max,temperature_2m_min&timezone=auto&forecast_days=1",
                lat, lon);

            string json = await _net.GetStringWithRoutingAsync(url, mode, 7, null).ConfigureAwait(false);
            if (string.IsNullOrEmpty(json)) return false;

            // Anchor strictly to "current":{ so we NEVER match "current_units"
            Match curBlock = Regex.Match(json, "\"current\"\\s*:\\s*\\{([^\\}]+)\\}", RegexOptions.Singleline);
            if (!curBlock.Success) return false;

            double curT, wCode, minT, maxT;
            if (!TryExtractNumber(curBlock.Groups[1].Value, "temperature_2m", out curT)) return false;
            TryExtractNumber(curBlock.Groups[1].Value, "weather_code", out wCode);

            bool hasMin = TryExtractArrayFirstNumber(json, "temperature_2m_min", out minT);
            bool hasMax = TryExtractArrayFirstNumber(json, "temperature_2m_max", out maxT);

            snap.CurrentTempC = (int)Math.Round(curT);
            snap.MinTempC = hasMin ? (int)Math.Round(minT) : snap.CurrentTempC;
            snap.MaxTempC = hasMax ? (int)Math.Round(maxT) : snap.CurrentTempC;
            MapWmoWeatherCode((int)Math.Round(wCode), snap);
            snap.SourceName = "Open-Meteo";
            return true;
        }

        // Source 2: wttr.in JSON API (free, no key)
        private async Task<bool> TryWttrInWeatherAsync(string lat, string lon, RouteMode mode, WeatherAqiSnapshot snap)
        {
            string url = string.Format("https://wttr.in/{0},{1}?format=j1", lat, lon);
            string json = await _net.GetStringWithRoutingAsync(url, mode, 8, "curl/8.0").ConfigureAwait(false);
            if (string.IsNullOrEmpty(json)) return false;

            double curT, minT, maxT, wCode;
            if (!TryExtractQuotedOrRawNumber(json, "temp_C", out curT)) return false;
            bool hasMin = TryExtractQuotedOrRawNumber(json, "mintempC", out minT);
            bool hasMax = TryExtractQuotedOrRawNumber(json, "maxtempC", out maxT);
            TryExtractQuotedOrRawNumber(json, "weatherCode", out wCode);

            snap.CurrentTempC = (int)Math.Round(curT);
            snap.MinTempC = hasMin ? (int)Math.Round(minT) : snap.CurrentTempC;
            snap.MaxTempC = hasMax ? (int)Math.Round(maxT) : snap.CurrentTempC;
            MapWttrCode((int)Math.Round(wCode), snap);
            snap.SourceName = "wttr.in";
            return true;
        }

        // Source 3: MET Norway / Yr.no Locationforecast 2.0 (free, reliable)
        private async Task<bool> TryMetNorwayWeatherAsync(string lat, string lon, RouteMode mode, WeatherAqiSnapshot snap)
        {
            string url = string.Format("https://api.met.no/weatherapi/locationforecast/2.0/compact?lat={0}&lon={1}", lat, lon);
            string json = await _net.GetStringWithRoutingAsync(url, mode, 8, "TimeHover/4.1 github.com/Ham3d-s").ConfigureAwait(false);
            if (string.IsNullOrEmpty(json)) return false;

            MatchCollection temps = Regex.Matches(json, "\"air_temperature\"\\s*:\\s*(-?[0-9]+(?:\\.[0-9]+)?)");
            if (temps.Count == 0) return false;

            double firstT;
            if (!double.TryParse(temps[0].Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out firstT)) return false;

            double minT = firstT;
            double maxT = firstT;
            int limit = Math.Min(temps.Count, 24);
            for (int i = 1; i < limit; i++)
            {
                double v;
                if (double.TryParse(temps[i].Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out v))
                {
                    if (v < minT) minT = v;
                    if (v > maxT) maxT = v;
                }
            }

            snap.CurrentTempC = (int)Math.Round(firstT);
            snap.MinTempC = (int)Math.Round(minT);
            snap.MaxTempC = (int)Math.Round(maxT);
            snap.WeatherGlyph = "⛅";
            snap.WeatherLabel = "Yr.no";
            snap.SourceName = "MET Norway";
            return true;
        }

        private async Task<bool> FetchAqiAsync(string lat, string lon, RouteMode mode, WeatherAqiSnapshot snap)
        {
            string aqiUrl = string.Format(
                "https://air-quality-api.open-meteo.com/v1/air-quality?latitude={0}&longitude={1}&current=us_aqi",
                lat, lon);

            string aJson = await _net.GetStringWithRoutingAsync(aqiUrl, mode, 7, null).ConfigureAwait(false);
            if (string.IsNullOrEmpty(aJson)) return false;

            Match curBlock = Regex.Match(aJson, "\"current\"\\s*:\\s*\\{([^\\}]+)\\}", RegexOptions.Singleline);
            string target = curBlock.Success ? curBlock.Groups[1].Value : aJson;

            double aqiVal;
            if (TryExtractNumber(target, "us_aqi", out aqiVal) && aqiVal >= 0)
            {
                snap.UsAqi = (int)Math.Round(aqiVal);
                MapAqiStatus(snap.UsAqi, snap);
                snap.HasAqi = true;
                return true;
            }
            return false;
        }

        // Always run IP geolocation DIRECT (bypassing v2rayN) so we detect the user's real Iranian city, not VPN server!
        private async Task<CityCoord> ResolveCityAsync(string configuredCity)
        {
            if (!string.IsNullOrEmpty(configuredCity) && !string.Equals(configuredCity, "AUTO", StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < IranCities.Length; i++)
                {
                    if (IranCities[i].NameFa == configuredCity) return IranCities[i];
                }
            }

            // Try Direct IP geolocation first
            string json = await _net.GetStringWithRoutingAsync("http://ip-api.com/json/?fields=status,city,lat,lon", RouteMode.Direct, 4, null).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(json) && json.IndexOf("success", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                double lat, lon;
                if (TryExtractNumber(json, "lat", out lat) && TryExtractNumber(json, "lon", out lon))
                {
                    Match cm = Regex.Match(json, "\"city\"\\s*:\\s*\"([^\"]+)\"");
                    string cityName = cm.Success ? TranslateKnownCity(cm.Groups[1].Value) : "تهران";
                    return new CityCoord { NameFa = cityName, Lat = lat, Lon = lon };
                }
            }

            return IranCities[0]; // Clean fallback: Tehran
        }

        private static string TranslateKnownCity(string enCity)
        {
            if (string.IsNullOrEmpty(enCity)) return "تهران";
            string lower = enCity.ToLowerInvariant();
            if (lower.Contains("tehran")) return "تهران";
            if (lower.Contains("mashhad")) return "مشهد";
            if (lower.Contains("isfahan") || lower.Contains("esfahan")) return "اصفهان";
            if (lower.Contains("karaj")) return "کرج";
            if (lower.Contains("shiraz")) return "شیراز";
            if (lower.Contains("tabriz")) return "تبریز";
            if (lower.Contains("ahvaz") || lower.Contains("ahwaz")) return "اهواز";
            if (lower.Contains("qom")) return "قم";
            if (lower.Contains("rasht")) return "رشت";
            if (lower.Contains("yazd")) return "یزد";
            if (lower.Contains("kerman")) return "کرمان";
            return enCity;
        }

        private static bool TryExtractArrayFirstNumber(string json, string field, out double val)
        {
            val = 0;
            Match m = Regex.Match(json, "\"" + field + "\"\\s*:\\s*\\[\\s*(-?[0-9]+(?:\\.[0-9]+)?)", RegexOptions.IgnoreCase);
            return m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out val);
        }

        private static bool TryExtractNumber(string json, string field, out double val)
        {
            val = 0;
            Match m = Regex.Match(json, "\"" + field + "\"\\s*:\\s*(-?[0-9]+(?:\\.[0-9]+)?)", RegexOptions.IgnoreCase);
            return m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out val);
        }

        private static bool TryExtractQuotedOrRawNumber(string json, string field, out double val)
        {
            val = 0;
            Match m = Regex.Match(json, "\"" + field + "\"\\s*:\\s*\"?(-?[0-9]+(?:\\.[0-9]+)?)\"?", RegexOptions.IgnoreCase);
            return m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out val);
        }

        private static void MapWmoWeatherCode(int code, WeatherAqiSnapshot snap)
        {
            if (code == 0) { snap.WeatherGlyph = "☀"; snap.WeatherLabel = "آفتابی"; }
            else if (code <= 3) { snap.WeatherGlyph = "⛅"; snap.WeatherLabel = "نیمه‌ابری"; }
            else if (code == 45 || code == 48) { snap.WeatherGlyph = "🌫"; snap.WeatherLabel = "مه‌آلود"; }
            else if (code >= 51 && code <= 67) { snap.WeatherGlyph = "🌧"; snap.WeatherLabel = "بارانی"; }
            else if (code >= 71 && code <= 77) { snap.WeatherGlyph = "❄"; snap.WeatherLabel = "برفی"; }
            else if (code >= 80 && code <= 82) { snap.WeatherGlyph = "🌦"; snap.WeatherLabel = "رگبار"; }
            else if (code >= 95) { snap.WeatherGlyph = "⛈"; snap.WeatherLabel = "طوفانی"; }
            else { snap.WeatherGlyph = "☁"; snap.WeatherLabel = "ابری"; }
        }

        private static void MapWttrCode(int code, WeatherAqiSnapshot snap)
        {
            if (code == 113) { snap.WeatherGlyph = "☀"; snap.WeatherLabel = "آفتابی"; }
            else if (code == 116) { snap.WeatherGlyph = "⛅"; snap.WeatherLabel = "نیمه‌ابری"; }
            else if (code == 143 || code == 248) { snap.WeatherGlyph = "🌫"; snap.WeatherLabel = "مه‌آلود"; }
            else if (code >= 293 && code <= 359) { snap.WeatherGlyph = "🌧"; snap.WeatherLabel = "بارانی"; }
            else if (code >= 323 && code <= 377) { snap.WeatherGlyph = "❄"; snap.WeatherLabel = "برفی"; }
            else if (code >= 386) { snap.WeatherGlyph = "⛈"; snap.WeatherLabel = "طوفانی"; }
            else { snap.WeatherGlyph = "☁"; snap.WeatherLabel = "ابری"; }
        }

        private static void MapAqiStatus(int aqi, WeatherAqiSnapshot snap)
        {
            if (aqi <= 50) { snap.AqiLabel = "پاک"; snap.AqiColorHex = "#34D399"; snap.AqiBgHex = "#1E10B981"; }
            else if (aqi <= 100) { snap.AqiLabel = "سالم"; snap.AqiColorHex = "#A3E635"; snap.AqiBgHex = "#1E84CC16"; }
            else if (aqi <= 150) { snap.AqiLabel = "ناسالم (حساس)"; snap.AqiColorHex = "#FBBF24"; snap.AqiBgHex = "#22F59E0B"; }
            else if (aqi <= 200) { snap.AqiLabel = "آلوده"; snap.AqiColorHex = "#FB923C"; snap.AqiBgHex = "#24F97316"; }
            else if (aqi <= 300) { snap.AqiLabel = "بسیار آلوده"; snap.AqiColorHex = "#F87171"; snap.AqiBgHex = "#24EF4444"; }
            else { snap.AqiLabel = "خطرناک"; snap.AqiColorHex = "#C084FC"; snap.AqiBgHex = "#28A855F7"; }
        }
    }
}
