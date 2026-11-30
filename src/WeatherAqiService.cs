using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TimeHover
{
    public class CityCoord
    {
        public string NameFa { get; set; }
        public string NameEn { get; set; }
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
        public bool HasPm25 { get; set; }
        public double Pm25 { get; set; }
        public string AqiSourceNote { get; set; }
    }

    internal class AqiCandidate
    {
        public bool Success { get; set; }
        public int UsAqi { get; set; }
        public bool HasPm25 { get; set; }
        public double Pm25 { get; set; }
        public string SourceNote { get; set; }
    }

    public class WeatherAqiService
    {
        public static readonly CityCoord[] IranCities = new CityCoord[]
        {
            new CityCoord { NameFa = "تهران", NameEn = "tehran", Lat = 35.6892, Lon = 51.3890 },
            new CityCoord { NameFa = "مشهد", NameEn = "mashhad", Lat = 36.2972, Lon = 59.6067 },
            new CityCoord { NameFa = "اصفهان", NameEn = "isfahan", Lat = 32.6546, Lon = 51.6680 },
            new CityCoord { NameFa = "کرج", NameEn = "karaj", Lat = 35.8400, Lon = 50.9391 },
            new CityCoord { NameFa = "شیراز", NameEn = "shiraz", Lat = 29.5918, Lon = 52.5837 },
            new CityCoord { NameFa = "تبریز", NameEn = "tabriz", Lat = 38.0962, Lon = 46.2738 },
            new CityCoord { NameFa = "اهواز", NameEn = "ahvaz", Lat = 31.3183, Lon = 48.6706 },
            new CityCoord { NameFa = "قم", NameEn = "qom", Lat = 34.6416, Lon = 50.8746 },
            new CityCoord { NameFa = "کرمانشاه", NameEn = "kermanshah", Lat = 34.3142, Lon = 47.0650 },
            new CityCoord { NameFa = "ارومیه", NameEn = "urmia", Lat = 37.5527, Lon = 45.0761 },
            new CityCoord { NameFa = "رشت", NameEn = "rasht", Lat = 37.2808, Lon = 49.5832 },
            new CityCoord { NameFa = "یزد", NameEn = "yazd", Lat = 31.8974, Lon = 54.3569 },
            new CityCoord { NameFa = "کرمان", NameEn = "kerman", Lat = 30.2839, Lon = 57.0834 },
            new CityCoord { NameFa = "زاهدان", NameEn = "zahedan", Lat = 29.4963, Lon = 60.8629 },
            new CityCoord { NameFa = "همدان", NameEn = "hamadan", Lat = 34.7992, Lon = 48.5146 },
            new CityCoord { NameFa = "اراک", NameEn = "arak", Lat = 34.0917, Lon = 49.6892 },
            new CityCoord { NameFa = "ساری", NameEn = "sari", Lat = 36.5633, Lon = 53.0601 },
            new CityCoord { NameFa = "بندرعباس", NameEn = "bandar-abbas", Lat = 27.1865, Lon = 56.2808 },
            new CityCoord { NameFa = "قزوین", NameEn = "qazvin", Lat = 36.2688, Lon = 50.0041 },
            new CityCoord { NameFa = "اردبیل", NameEn = "ardabil", Lat = 38.2498, Lon = 48.2933 },
            new CityCoord { NameFa = "بوشهر", NameEn = "bushehr", Lat = 28.9234, Lon = 50.8203 },
            new CityCoord { NameFa = "سنندج", NameEn = "sanandaj", Lat = 35.3219, Lon = 46.9862 },
            new CityCoord { NameFa = "گرگان", NameEn = "gorgan", Lat = 36.8427, Lon = 54.4439 },
            new CityCoord { NameFa = "زنجان", NameEn = "zanjan", Lat = 36.6736, Lon = 48.4787 },
            new CityCoord { NameFa = "کیش", NameEn = "kish", Lat = 26.5325, Lon = 53.9868 }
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

                // Run Multi-Source Iranian + International AQI in parallel with Weather failover chain
                Task<bool> aqiTask = FetchAqiMultiSourceAsync(coord, latStr, lonStr, routeMode, snap);

                // Weather Failover Chain: 1) Open-Meteo -> 2) wttr.in -> 3) MET Norway (Yr.no)
                bool ok = await TryOpenMeteoWeatherAsync(latStr, lonStr, routeMode, snap).ConfigureAwait(false);
                if (!ok) ok = await TryWttrInWeatherAsync(latStr, lonStr, routeMode, snap).ConfigureAwait(false);
                if (!ok) ok = await TryMetNorwayWeatherAsync(latStr, lonStr, routeMode, snap).ConfigureAwait(false);

                await aqiTask.ConfigureAwait(false);

                // If AQI transiently failed during refresh for the same city, keep last valid AQI
                if (!snap.HasAqi && _latest != null && _latest.HasAqi &&
                    string.Equals(_latest.CityName, snap.CityName, StringComparison.Ordinal))
                {
                    snap.HasAqi = true;
                    snap.UsAqi = _latest.UsAqi;
                    snap.AqiLabel = _latest.AqiLabel;
                    snap.AqiColorHex = _latest.AqiColorHex;
                    snap.AqiBgHex = _latest.AqiBgHex;
                    snap.HasPm25 = _latest.HasPm25;
                    snap.Pm25 = _latest.Pm25;
                    snap.AqiSourceNote = _latest.AqiSourceNote;
                }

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

            double curT = 0, wCode = 0, minT = 0, maxT = 0;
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

            double curT = 0, minT = 0, maxT = 0, wCode = 0;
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
            string json = await _net.GetStringWithRoutingAsync(url, mode, 8, "TimeHover/1.0 github.com/Ham3d-s").ConfigureAwait(false);
            if (string.IsNullOrEmpty(json)) return false;

            MatchCollection temps = Regex.Matches(json, "\"air_temperature\"\\s*:\\s*(-?[0-9]+(?:\\.[0-9]+)?)");
            if (temps.Count == 0) return false;

            double firstT = 0;
            if (!double.TryParse(temps[0].Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out firstT)) return false;

            double minT = firstT;
            double maxT = firstT;
            int limit = Math.Min(temps.Count, 24);
            for (int i = 1; i < limit; i++)
            {
                double v = 0;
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

        // =========================================================================
        // Multi-Source Parallel Iranian + International AQI Engine
        // Sources run concurrently so we get fast, accurate, live AQI with or without VPN:
        //   1) airnow.tehran.ir (Tehran official ground stations - Direct Iran route)
        //   2) aqms.doe.ir      (Iran DOE national ground stations - Direct Iran route)
        //   3) Open-Meteo AQI   (Global CAMS current + hourly + PM2.5/PM10 EPA)
        //   4) AQICN / WAQI     (Global real-time city station feed)
        //   5) Open-Meteo CAMS Global fallback
        // =========================================================================
        private async Task<bool> FetchAqiMultiSourceAsync(CityCoord coord, string lat, string lon, RouteMode mode, WeatherAqiSnapshot snap)
        {
            bool isTehran = string.Equals(coord.NameFa, "تهران", StringComparison.Ordinal) ||
                            string.Equals(coord.NameEn, "tehran", StringComparison.OrdinalIgnoreCase);

            Task<AqiCandidate> tAirNow = isTehran
                ? TryAirNowTehranAsync()
                : Task.FromResult(new AqiCandidate());

            Task<AqiCandidate> tAqms = TryAqmsDoeIranAsync(coord);
            Task<AqiCandidate> tOpenMeteo = TryOpenMeteoAqiAsync(lat, lon, mode, false);
            Task<AqiCandidate> tAqicn = TryAqicnCityAsync(coord, mode);

            await Task.WhenAll(tAirNow, tAqms, tOpenMeteo, tAqicn).ConfigureAwait(false);

            AqiCandidate best = null;
            if (tAirNow.Result != null && tAirNow.Result.Success) best = tAirNow.Result;
            else if (tAqms.Result != null && tAqms.Result.Success) best = tAqms.Result;
            else if (tOpenMeteo.Result != null && tOpenMeteo.Result.Success) best = tOpenMeteo.Result;
            else if (tAqicn.Result != null && tAqicn.Result.Success) best = tAqicn.Result;

            // Final fallback: Open-Meteo explicit CAMS Global domain
            if (best == null)
            {
                AqiCandidate camsGlobal = await TryOpenMeteoAqiAsync(lat, lon, mode, true).ConfigureAwait(false);
                if (camsGlobal != null && camsGlobal.Success) best = camsGlobal;
            }

            if (best != null && best.Success)
            {
                // Enrich PM2.5 from Open-Meteo if primary source was an Iranian station without PM2.5
                if (!best.HasPm25 && tOpenMeteo.Result != null && tOpenMeteo.Result.HasPm25)
                {
                    best.HasPm25 = true;
                    best.Pm25 = tOpenMeteo.Result.Pm25;
                }
                ApplyAqiCandidate(best, snap);
                return true;
            }

            return false;
        }

        // Iranian Source 1: Tehran Air Quality Control Company (airnow.tehran.ir)
        private async Task<AqiCandidate> TryAirNowTehranAsync()
        {
            AqiCandidate res = new AqiCandidate();
            string[] urls = new string[]
            {
                "https://airnow.tehran.ir/",
                "http://airnow.tehran.ir/"
            };

            for (int u = 0; u < urls.Length; u++)
            {
                string html = await _net.GetStringWithRoutingAsync(urls[u], RouteMode.Direct, 6, null).ConfigureAwait(false);
                if (string.IsNullOrEmpty(html)) continue;

                string norm = NormalizeDigitsToAscii(html);
                string[] patterns = new string[]
                {
                    "id\\s*=\\s*[\"'][^\"']*lblAqi3h[^\"']*[\"'][^>]*>\\s*([0-9]{1,3})",
                    "id\\s*=\\s*[\"'][^\"']*lblAqi24h[^\"']*[\"'][^>]*>\\s*([0-9]{1,3})",
                    "id\\s*=\\s*[\"'][^\"']*lblAqi[^\"']*[\"'][^>]*>\\s*([0-9]{1,3})",
                    "class\\s*=\\s*[\"'][^\"']*aqi[^\"']*[\"'][^>]*>\\s*([0-9]{1,3})\\s*<"
                };

                for (int p = 0; p < patterns.Length; p++)
                {
                    Match m = Regex.Match(norm, patterns[p], RegexOptions.IgnoreCase | RegexOptions.Singleline);
                    int val = 0;
                    if (m.Success && int.TryParse(m.Groups[1].Value, out val) && val >= 5 && val <= 500)
                    {
                        res.Success = true;
                        res.UsAqi = val;
                        res.SourceNote = "شرکت کنترل کیفیت هوای تهران (airnow.tehran.ir)";
                        return res;
                    }
                }
            }

            return res;
        }

        // Iranian Source 2: Iran National DOE Air Quality Monitoring System (aqms.doe.ir)
        private async Task<AqiCandidate> TryAqmsDoeIranAsync(CityCoord coord)
        {
            AqiCandidate res = new AqiCandidate();
            string[] urls = new string[]
            {
                "https://aqms.doe.ir/Home/LoadAQIMap?type=2",
                "http://aqms.doe.ir/Home/LoadAQIMap?type=2"
            };

            string json = string.Empty;
            for (int u = 0; u < urls.Length; u++)
            {
                json = await _net.GetStringWithRoutingAsync(urls[u], RouteMode.Direct, 7, null).ConfigureAwait(false);
                if (!string.IsNullOrEmpty(json) && json.IndexOf("AQI", StringComparison.OrdinalIgnoreCase) >= 0) break;
            }

            if (string.IsNullOrEmpty(json)) return res;

            string norm = NormalizeDigitsToAscii(json);
            MatchCollection objects = Regex.Matches(norm, "\\{[^\\{\\}]+\\}", RegexOptions.Singleline);
            if (objects.Count == 0) return res;

            List<int> nameMatched = new List<int>();
            List<int> geoMatched = new List<int>();

            for (int i = 0; i < objects.Count; i++)
            {
                string obj = objects[i].Value;
                double aqiD = 0;
                if (!TryExtractQuotedOrRawNumber(obj, "AQI", out aqiD)) continue;
                int aqi = (int)Math.Round(aqiD);
                if (aqi < 5 || aqi > 500) continue;

                bool matchedByName = !string.IsNullOrEmpty(coord.NameFa) &&
                                     obj.IndexOf(coord.NameFa, StringComparison.Ordinal) >= 0;
                if (matchedByName)
                {
                    nameMatched.Add(aqi);
                    continue;
                }

                double sLat = 0, sLon = 0;
                bool hasLat = TryExtractQuotedOrRawNumber(obj, "Latitude", out sLat) || TryExtractQuotedOrRawNumber(obj, "Lat", out sLat);
                bool hasLon = TryExtractQuotedOrRawNumber(obj, "Longitude", out sLon) || TryExtractQuotedOrRawNumber(obj, "Lon", out sLon);
                if (hasLat && hasLon)
                {
                    if (Math.Abs(sLat - coord.Lat) <= 0.45 && Math.Abs(sLon - coord.Lon) <= 0.45)
                    {
                        geoMatched.Add(aqi);
                    }
                }
            }

            List<int> chosen = (nameMatched.Count > 0) ? nameMatched : geoMatched;
            if (chosen.Count > 0)
            {
                chosen.Sort();
                res.Success = true;
                res.UsAqi = chosen[chosen.Count / 2];
                res.SourceNote = "سامانه پایش کیفی هوای کشور (aqms.doe.ir)";
            }

            return res;
        }

        // International Source 3: Open-Meteo Air Quality API (Current + Hourly + PM2.5/PM10 EPA)
        private async Task<AqiCandidate> TryOpenMeteoAqiAsync(string lat, string lon, RouteMode mode, bool forceGlobalDomain)
        {
            AqiCandidate res = new AqiCandidate();
            string url = string.Format(
                "https://air-quality-api.open-meteo.com/v1/air-quality?latitude={0}&longitude={1}&current=us_aqi,european_aqi,pm2_5,pm10&hourly=us_aqi,european_aqi,pm2_5,pm10&timezone=auto&forecast_days=1",
                lat, lon);
            if (forceGlobalDomain) url += "&domains=cams_global";

            string aJson = await _net.GetStringWithRoutingAsync(url, mode, 8, null).ConfigureAwait(false);
            if (string.IsNullOrEmpty(aJson)) return res;

            Match curBlock = Regex.Match(aJson, "\"current\"\\s*:\\s*\\{([^\\}]+)\\}", RegexOptions.Singleline);
            string curStr = curBlock.Success ? curBlock.Groups[1].Value : string.Empty;

            Match hourlyBlock = Regex.Match(aJson, "\"hourly\"\\s*:\\s*\\{([^\\}]+)\\}", RegexOptions.Singleline);
            string hourlyStr = hourlyBlock.Success ? hourlyBlock.Groups[1].Value : string.Empty;

            int targetHour = ExtractHourFromCurrentBlock(curStr);

            // Capture PM2.5 if available (for tooltip & fallback AQI calculation)
            double pm25Val = 0;
            bool hasPm25 = !string.IsNullOrEmpty(curStr) && TryExtractNumber(curStr, "pm2_5", out pm25Val) && pm25Val >= 0;
            if (!hasPm25 && !string.IsNullOrEmpty(hourlyStr))
            {
                hasPm25 = TryExtractHourlyNearestNumber(hourlyStr, "pm2_5", targetHour, out pm25Val) && pm25Val >= 0;
            }
            if (hasPm25)
            {
                res.HasPm25 = true;
                res.Pm25 = pm25Val;
            }

            // Priority 1: Direct current.us_aqi
            double aqiVal = 0;
            if (!string.IsNullOrEmpty(curStr) && TryExtractNumber(curStr, "us_aqi", out aqiVal) && aqiVal >= 0)
            {
                res.Success = true;
                res.UsAqi = (int)Math.Round(aqiVal);
                res.SourceNote = forceGlobalDomain ? "Open-Meteo (CAMS Global)" : "Open-Meteo (US AQI)";
                return res;
            }

            // Priority 2: Compute US EPA AQI from current pm2_5 / pm10
            double pm10Val = 0;
            bool hasCurPm10 = !string.IsNullOrEmpty(curStr) && TryExtractNumber(curStr, "pm10", out pm10Val) && pm10Val >= 0;
            if (hasPm25 || hasCurPm10)
            {
                int calcAqi = 0;
                if (hasPm25) calcAqi = Math.Max(calcAqi, ComputeUsAqiFromPm25(pm25Val));
                if (hasCurPm10) calcAqi = Math.Max(calcAqi, ComputeUsAqiFromPm10(pm10Val));
                res.Success = true;
                res.UsAqi = calcAqi;
                res.SourceNote = "Open-Meteo (PM2.5/PM10)";
                return res;
            }

            // Priority 3: Nearest non-null hourly.us_aqi
            if (!string.IsNullOrEmpty(hourlyStr) && TryExtractHourlyNearestNumber(hourlyStr, "us_aqi", targetHour, out aqiVal) && aqiVal >= 0)
            {
                res.Success = true;
                res.UsAqi = (int)Math.Round(aqiVal);
                res.SourceNote = "Open-Meteo (ساعتی)";
                return res;
            }

            // Priority 4: Nearest non-null hourly.pm10 -> US EPA AQI
            if (!string.IsNullOrEmpty(hourlyStr) && TryExtractHourlyNearestNumber(hourlyStr, "pm10", targetHour, out pm10Val) && pm10Val >= 0)
            {
                res.Success = true;
                res.UsAqi = ComputeUsAqiFromPm10(pm10Val);
                res.SourceNote = "Open-Meteo (PM10)";
                return res;
            }

            // Priority 5: European AQI mapped to US AQI scale
            double euAqi = 0;
            if ((!string.IsNullOrEmpty(curStr) && TryExtractNumber(curStr, "european_aqi", out euAqi) && euAqi >= 0) ||
                (!string.IsNullOrEmpty(hourlyStr) && TryExtractHourlyNearestNumber(hourlyStr, "european_aqi", targetHour, out euAqi) && euAqi >= 0))
            {
                res.Success = true;
                res.UsAqi = MapEuAqiToUsAqi(euAqi);
                res.SourceNote = "Open-Meteo (EU AQI)";
                return res;
            }

            return res;
        }

        // International Source 4: AQICN / WAQI Public Real-Time City Page
        private async Task<AqiCandidate> TryAqicnCityAsync(CityCoord coord, RouteMode mode)
        {
            AqiCandidate res = new AqiCandidate();
            string slug = string.IsNullOrEmpty(coord.NameEn) ? "tehran" : coord.NameEn.Trim().ToLowerInvariant().Replace(' ', '-');

            string[] urls = new string[]
            {
                string.Format("https://aqicn.org/city/iran/{0}/", slug),
                string.Format("https://aqicn.org/city/{0}/", slug)
            };

            for (int u = 0; u < urls.Length; u++)
            {
                string html = await _net.GetStringWithRoutingAsync(urls[u], mode, 7, null).ConfigureAwait(false);
                if (string.IsNullOrEmpty(html)) continue;

                string[] patterns = new string[]
                {
                    "overall air quality index is\\s+([0-9]{1,3})",
                    "id\\s*=\\s*[\"']aqiwgtvalue[\"'][^>]*>\\s*([0-9]{1,3})",
                    "PM2\\.5\\s*\\([^\\)]*\\)\\s*AQI\\s*is\\s*([0-9]{1,3})",
                    "\"aqi\"\\s*:\\s*([0-9]{1,3})\\b"
                };

                for (int p = 0; p < patterns.Length; p++)
                {
                    Match m = Regex.Match(html, patterns[p], RegexOptions.IgnoreCase | RegexOptions.Singleline);
                    int val = 0;
                    if (m.Success && int.TryParse(m.Groups[1].Value, out val) && val >= 5 && val <= 500)
                    {
                        res.Success = true;
                        res.UsAqi = val;
                        res.SourceNote = "WAQI / AQICN";
                        return res;
                    }
                }
            }

            return res;
        }

        private static void ApplyAqiCandidate(AqiCandidate best, WeatherAqiSnapshot snap)
        {
            int usAqi = best.UsAqi;
            if (usAqi < 0) usAqi = 0;
            if (usAqi > 500) usAqi = 500;
            snap.UsAqi = usAqi;
            snap.AqiSourceNote = best.SourceNote;
            snap.HasPm25 = best.HasPm25;
            snap.Pm25 = best.Pm25;
            MapAqiStatus(snap.UsAqi, snap);
            snap.HasAqi = true;
        }

        private static string NormalizeDigitsToAscii(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            StringBuilder sb = new StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                char ch = input[i];
                if (ch >= '\u06F0' && ch <= '\u06F9') sb.Append((char)('0' + (ch - '\u06F0')));
                else if (ch >= '\u0660' && ch <= '\u0669') sb.Append((char)('0' + (ch - '\u0660')));
                else sb.Append(ch);
            }
            return sb.ToString();
        }

        private static int ExtractHourFromCurrentBlock(string curStr)
        {
            if (!string.IsNullOrEmpty(curStr))
            {
                Match m = Regex.Match(curStr, "\"time\"\\s*:\\s*\"[^\"]*T([0-9]{2}):");
                int h = 0;
                if (m.Success && int.TryParse(m.Groups[1].Value, out h) && h >= 0 && h <= 23)
                {
                    return h;
                }
            }
            return DateTime.Now.Hour;
        }

        private static bool TryExtractHourlyNearestNumber(string hourlyStr, string field, int targetHour, out double val)
        {
            val = 0;
            Match m = Regex.Match(hourlyStr, "\"" + field + "\"\\s*:\\s*\\[([^\\]]+)\\]", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (!m.Success) return false;

            string[] tokens = m.Groups[1].Value.Split(',');
            if (tokens.Length == 0) return false;

            if (targetHour < 0) targetHour = 0;
            if (targetHour >= tokens.Length) targetHour = tokens.Length - 1;

            int bestIdx = -1;
            int bestDist = int.MaxValue;
            double bestVal = 0;

            for (int i = 0; i < tokens.Length; i++)
            {
                string t = tokens[i].Trim();
                if (string.IsNullOrEmpty(t) || string.Equals(t, "null", StringComparison.OrdinalIgnoreCase)) continue;

                double parsed = 0;
                if (double.TryParse(t, NumberStyles.Any, CultureInfo.InvariantCulture, out parsed) && parsed >= 0)
                {
                    int dist = Math.Abs(i - targetHour);
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestIdx = i;
                        bestVal = parsed;
                    }
                }
            }

            if (bestIdx >= 0)
            {
                val = bestVal;
                return true;
            }
            return false;
        }

        // Official US EPA 2024 PM2.5 (ug/m3) breakpoints -> US AQI (0-500)
        private static int ComputeUsAqiFromPm25(double pm25)
        {
            double c = Math.Floor(Math.Max(0.0, pm25) * 10.0) / 10.0;
            if (c <= 9.0) return LinearAqi(c, 0.0, 9.0, 0, 50);
            if (c <= 35.4) return LinearAqi(c, 9.1, 35.4, 51, 100);
            if (c <= 55.4) return LinearAqi(c, 35.5, 55.4, 101, 150);
            if (c <= 125.4) return LinearAqi(c, 55.5, 125.4, 151, 200);
            if (c <= 225.4) return LinearAqi(c, 125.5, 225.4, 201, 300);
            if (c <= 325.4) return LinearAqi(c, 225.5, 325.4, 301, 500);
            return 500;
        }

        // Official US EPA PM10 (ug/m3) breakpoints -> US AQI (0-500)
        private static int ComputeUsAqiFromPm10(double pm10)
        {
            double c = Math.Floor(Math.Max(0.0, pm10));
            if (c <= 54.0) return LinearAqi(c, 0.0, 54.0, 0, 50);
            if (c <= 154.0) return LinearAqi(c, 55.0, 154.0, 51, 100);
            if (c <= 254.0) return LinearAqi(c, 155.0, 254.0, 101, 150);
            if (c <= 354.0) return LinearAqi(c, 255.0, 354.0, 151, 200);
            if (c <= 424.0) return LinearAqi(c, 355.0, 424.0, 201, 300);
            if (c <= 604.0) return LinearAqi(c, 425.0, 604.0, 301, 500);
            return 500;
        }

        private static int LinearAqi(double c, double cLo, double cHi, int iLo, int iHi)
        {
            if (cHi <= cLo) return iLo;
            double v = ((iHi - iLo) / (cHi - cLo)) * (c - cLo) + iLo;
            return (int)Math.Round(v);
        }

        private static int MapEuAqiToUsAqi(double eu)
        {
            if (eu <= 20.0) return LinearAqi(eu, 0.0, 20.0, 0, 50);
            if (eu <= 40.0) return LinearAqi(eu, 20.0, 40.0, 51, 100);
            if (eu <= 60.0) return LinearAqi(eu, 40.0, 60.0, 101, 150);
            if (eu <= 80.0) return LinearAqi(eu, 60.0, 80.0, 151, 200);
            if (eu <= 100.0) return LinearAqi(eu, 80.0, 100.0, 201, 300);
            return 350;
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
                double lat = 0, lon = 0;
                if (TryExtractNumber(json, "lat", out lat) && TryExtractNumber(json, "lon", out lon))
                {
                    Match cm = Regex.Match(json, "\"city\"\\s*:\\s*\"([^\"]+)\"");
                    string enName = cm.Success ? cm.Groups[1].Value : "Tehran";
                    string cityName = TranslateKnownCity(enName);
                    return new CityCoord { NameFa = cityName, NameEn = enName.ToLowerInvariant(), Lat = lat, Lon = lon };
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
