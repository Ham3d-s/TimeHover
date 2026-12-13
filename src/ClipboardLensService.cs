using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TimeHover
{
    public enum ClipboardLensKind
    {
        None,
        Currency,
        Date,
        DateTimeZone,
        UnixTimestamp
    }

    public class ClipboardLensResult
    {
        public ClipboardLensKind Kind { get; set; }
        public string SourceRaw { get; set; }
        public string Glyph { get; set; }
        public string BadgeLabel { get; set; }
        public string PrimaryText { get; set; }
        public string SecondaryText { get; set; }
        public string CopyText { get; set; }
        public string AccentHex { get; set; }
    }

    public class ClipboardLensService
    {
        private readonly NetworkClientFactory _net;
        private readonly Dictionary<string, double> _usdRates;
        private DateTime _lastFxRefreshUtc;
        private string _dismissedRaw;

        private static readonly Dictionary<string, int> PersianMonthMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "فروردین", 1 }, { "اردیبهشت", 2 }, { "خرداد", 3 }, { "تیر", 4 },
            { "مرداد", 5 }, { "شهریور", 6 }, { "مهر", 7 }, { "آبان", 8 },
            { "آذر", 9 }, { "دی", 10 }, { "بهمن", 11 }, { "اسفند", 12 }
        };

        private static readonly Dictionary<string, int> EnglishMonthMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "jan", 1 }, { "january", 1 }, { "feb", 2 }, { "february", 2 },
            { "mar", 3 }, { "march", 3 }, { "apr", 4 }, { "april", 4 },
            { "may", 5 }, { "jun", 6 }, { "june", 6 }, { "jul", 7 }, { "july", 7 },
            { "aug", 8 }, { "august", 8 }, { "sep", 9 }, { "sept", 9 }, { "september", 9 },
            { "oct", 10 }, { "october", 10 }, { "nov", 11 }, { "november", 11 },
            { "dec", 12 }, { "december", 12 }
        };

        // Offset from UTC in minutes for common global timezones
        private static readonly Dictionary<string, int> TimeZoneOffsetMinutes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { "UTC", 0 }, { "GMT", 0 }, { "Z", 0 },
            { "EST", -300 }, { "EDT", -240 }, { "ET", -300 },
            { "CST", -360 }, { "CDT", -300 }, { "CT", -360 },
            { "MST", -420 }, { "MDT", -360 }, { "MT", -420 },
            { "PST", -480 }, { "PDT", -420 }, { "PT", -480 },
            { "BST", 60 }, { "WET", 0 }, { "WEST", 60 },
            { "CET", 60 }, { "CEST", 120 }, { "EET", 120 }, { "EEST", 180 },
            { "TRT", 180 }, { "MSK", 180 }, { "AST", 180 },
            { "IRST", 210 }, { "IRDT", 210 },
            { "GST", 240 }, { "IST", 330 }, { "PKT", 300 },
            { "SGT", 480 }, { "HKT", 480 }, { "JST", 540 }, { "KST", 540 },
            { "AEST", 600 }, { "AEDT", 660 }, { "NZST", 720 }
        };

        public ClipboardLensService(NetworkClientFactory net)
        {
            _net = net;
            _lastFxRefreshUtc = DateTime.MinValue;
            _dismissedRaw = string.Empty;

            // Default fallback cross-rates (value of 1 unit of currency in USD)
            _usdRates = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase)
            {
                { "USD", 1.0 },
                { "USDT", 1.0 },
                { "EUR", 1.08 },
                { "GBP", 1.27 },
                { "AED", 0.2723 },
                { "TRY", 0.0290 },
                { "CAD", 0.725 },
                { "AUD", 0.655 },
                { "CHF", 1.13 },
                { "JPY", 0.0065 },
                { "CNY", 0.138 },
                { "SAR", 0.2666 },
                { "QAR", 0.2747 }
            };
        }

        public void DismissCurrent(string raw)
        {
            _dismissedRaw = raw ?? string.Empty;
        }

        public async Task RefreshCrossRatesAsync(RouteMode routeMode)
        {
            if (_net == null) return;
            if ((DateTime.UtcNow - _lastFxRefreshUtc).TotalHours < 6) return;

            try
            {
                string json = await _net.GetStringWithRoutingAsync(
                    "https://open.er-api.com/v6/latest/USD", routeMode, 6, null).ConfigureAwait(false);
                if (string.IsNullOrEmpty(json)) return;

                string[] codes = new string[] { "EUR", "GBP", "AED", "TRY", "CAD", "AUD", "CHF", "JPY", "CNY", "SAR", "QAR" };
                for (int i = 0; i < codes.Length; i++)
                {
                    string c = codes[i];
                    Match m = Regex.Match(json, "\"" + c + "\"\\s*:\\s*([0-9]+(?:\\.[0-9]+)?)", RegexOptions.IgnoreCase);
                    double perUsd;
                    if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out perUsd) && perUsd > 0.0001)
                    {
                        lock (_usdRates)
                        {
                            _usdRates[c] = 1.0 / perUsd;
                        }
                    }
                }
                _lastFxRefreshUtc = DateTime.UtcNow;
            }
            catch { }
        }

        public ClipboardLensResult Analyze(string rawText, DateTime iranNow, int hijriAdj, long liveUsdtToman, bool enableCurrency, bool enableDates)
        {
            if (string.IsNullOrWhiteSpace(rawText)) return null;
            string cleaned = rawText.Trim();
            if (cleaned.Length < 2 || cleaned.Length > 120) return null;
            if (cleaned.IndexOf('\n') >= 0 || cleaned.IndexOf('\r') >= 0) return null;
            if (string.Equals(cleaned, _dismissedRaw, StringComparison.Ordinal)) return null;

            string norm = NormalizeDigits(cleaned);

            // 1. Unix Timestamp (10 digits seconds or 13 digits milliseconds)
            if (enableDates)
            {
                ClipboardLensResult unixRes = TryParseUnixTimestamp(norm, cleaned, iranNow, hijriAdj);
                if (unixRes != null) return unixRes;
            }

            // 2. ISO 8601 DateTime or Date+Time with Timezone or Time+Timezone
            if (enableDates)
            {
                ClipboardLensResult tzRes = TryParseDateTimeWithZone(norm, cleaned, iranNow, hijriAdj);
                if (tzRes != null) return tzRes;
            }

            // 3. Currency / Crypto conversion
            if (enableCurrency)
            {
                ClipboardLensResult curRes = TryParseCurrency(norm, cleaned, liveUsdtToman);
                if (curRes != null) return curRes;
            }

            // 4. Jalali (Shamsi) or Gregorian Date
            if (enableDates)
            {
                ClipboardLensResult dateRes = TryParseDateOnly(norm, cleaned, iranNow, hijriAdj);
                if (dateRes != null) return dateRes;
            }

            return null;
        }

        private ClipboardLensResult TryParseUnixTimestamp(string norm, string raw, DateTime iranNow, int hijriAdj)
        {
            if (!Regex.IsMatch(norm, "^\\d{10}(\\d{3})?$")) return null;
            long val;
            if (!long.TryParse(norm, NumberStyles.Integer, CultureInfo.InvariantCulture, out val)) return null;

            bool isMs = (norm.Length == 13);
            long seconds = isMs ? (val / 1000L) : val;
            // Reasonable range: year 2000 to year 2100
            if (seconds < 946684800L || seconds > 4102444800L) return null;

            DateTime epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            DateTime utcDt = epoch.AddSeconds(seconds);
            DateTime iranDt = utcDt.AddMinutes(210);
            CalendarDateInfo info = CalendarEngine.FromGregorian(iranDt, iranNow, hijriAdj);
            string rel = FormatRelativeTime(iranDt, iranNow);

            string primary = string.Format("{0}  •  ساعت {1}",
                info.ShamsiFullText,
                CalendarEngine.ToPersianDigits(iranDt.ToString("HH:mm:ss")));
            string secondary = string.Format("میلادی: {0} UTC  •  {1}",
                utcDt.ToString("yyyy-MM-dd HH:mm"), rel);

            return new ClipboardLensResult
            {
                Kind = ClipboardLensKind.UnixTimestamp,
                SourceRaw = raw,
                Glyph = "⏱",
                BadgeLabel = isMs ? "Unix (ms)" : "Unix",
                PrimaryText = primary,
                SecondaryText = secondary,
                CopyText = string.Format("{0} {1}", info.ShamsiNumeric, iranDt.ToString("HH:mm:ss")),
                AccentHex = "#38BDF8"
            };
        }

        private ClipboardLensResult TryParseDateTimeWithZone(string norm, string raw, DateTime iranNow, int hijriAdj)
        {
            // A) ISO 8601: 2026-12-18T14:30:00Z or 2026-12-18 14:30+02:00 or 2026-12-18 14:30 UTC
            Match iso = Regex.Match(norm,
                "^(\\d{4})[-/](\\d{1,2})[-/](\\d{1,2})[T\\s](\\d{1,2}):(\\d{2})(?::(\\d{2}))?(?:\\.\\d+)?\\s*(Z|[+-]\\d{2}:?\\d{2}|[A-Za-z]{2,5})?$",
                RegexOptions.IgnoreCase);
            if (iso.Success)
            {
                int y, mo, d, hh, mm;
                if (int.TryParse(iso.Groups[1].Value, out y) && int.TryParse(iso.Groups[2].Value, out mo) &&
                    int.TryParse(iso.Groups[3].Value, out d) && int.TryParse(iso.Groups[4].Value, out hh) &&
                    int.TryParse(iso.Groups[5].Value, out mm))
                {
                    if (y >= 1900 && y <= 2150 && mo >= 1 && mo <= 12 && d >= 1 && d <= 31 && hh >= 0 && hh <= 23 && mm >= 0 && mm <= 59)
                    {
                        try
                        {
                            string tzTok = iso.Groups[7].Success ? iso.Groups[7].Value.Trim() : "UTC";
                            int offsetMin;
                            if (!TryResolveTzOffset(tzTok, out offsetMin)) offsetMin = 0;

                            DateTime src = new DateTime(y, mo, d, hh, mm, 0, DateTimeKind.Unspecified);
                            DateTime utc = src.AddMinutes(-offsetMin);
                            DateTime iranDt = utc.AddMinutes(210);
                            return BuildDateTimeResult(raw, iranDt, iranNow, hijriAdj, tzTok.ToUpperInvariant());
                        }
                        catch { }
                    }
                }
            }

            // B) Named Month + Date + Time + optional TZ: "Dec 18, 2026 3:00 PM EST" or "18 Dec 2026 14:30 UTC"
            Match namedDt = Regex.Match(norm,
                "^(?:([A-Za-z]{3,9})\\s+(\\d{1,2})(?:st|nd|rd|th)?,?\\s+(\\d{4})|(\\d{1,2})(?:st|nd|rd|th)?\\s+([A-Za-z]{3,9}),?\\s+(\\d{4}))\\s+(?:at\\s+)?(\\d{1,2})(?::(\\d{2}))?\\s*(am|pm)?\\s*(Z|[+-]\\d{2}:?\\d{2}|[A-Za-z]{2,5})?$",
                RegexOptions.IgnoreCase);
            if (namedDt.Success)
            {
                string mName = namedDt.Groups[1].Success ? namedDt.Groups[1].Value : namedDt.Groups[5].Value;
                int dayVal = int.Parse(namedDt.Groups[2].Success ? namedDt.Groups[2].Value : namedDt.Groups[4].Value, CultureInfo.InvariantCulture);
                int yearVal = int.Parse(namedDt.Groups[3].Success ? namedDt.Groups[3].Value : namedDt.Groups[6].Value, CultureInfo.InvariantCulture);
                int moVal;
                if (EnglishMonthMap.TryGetValue(mName, out moVal) && yearVal >= 1900 && yearVal <= 2150 && dayVal >= 1 && dayVal <= 31)
                {
                    int hh = int.Parse(namedDt.Groups[7].Value, CultureInfo.InvariantCulture);
                    int mm = namedDt.Groups[8].Success ? int.Parse(namedDt.Groups[8].Value, CultureInfo.InvariantCulture) : 0;
                    string ampm = namedDt.Groups[9].Success ? namedDt.Groups[9].Value.ToLowerInvariant() : string.Empty;
                    if (ampm == "pm" && hh < 12) hh += 12;
                    else if (ampm == "am" && hh == 12) hh = 0;

                    if (hh >= 0 && hh <= 23 && mm >= 0 && mm <= 59)
                    {
                        try
                        {
                            string tzTok = namedDt.Groups[10].Success ? namedDt.Groups[10].Value.Trim() : "UTC";
                            int offsetMin;
                            if (!TryResolveTzOffset(tzTok, out offsetMin)) offsetMin = 0;
                            DateTime src = new DateTime(yearVal, moVal, dayVal, hh, mm, 0, DateTimeKind.Unspecified);
                            DateTime iranDt = src.AddMinutes(-offsetMin + 210);
                            return BuildDateTimeResult(raw, iranDt, iranNow, hijriAdj, tzTok.ToUpperInvariant());
                        }
                        catch { }
                    }
                }
            }

            // C) Time + explicit Timezone only: "3:00 PM EST", "14:30 UTC", "7pm PST", "18:00 CET", "14:00+02:00"
            Match timeTz = Regex.Match(norm,
                "^(\\d{1,2})(?::(\\d{2}))?\\s*(am|pm)?\\s*(UTC|GMT|EST|EDT|ET|CST|CDT|CT|MST|MDT|MT|PST|PDT|PT|BST|CET|CEST|EET|EEST|TRT|MSK|GST|IST|PKT|SGT|HKT|JST|KST|AEST|AEDT|NZST|[+-]\\d{2}:?\\d{2})$",
                RegexOptions.IgnoreCase);
            if (timeTz.Success)
            {
                int hh = int.Parse(timeTz.Groups[1].Value, CultureInfo.InvariantCulture);
                int mm = timeTz.Groups[2].Success ? int.Parse(timeTz.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
                string ampm = timeTz.Groups[3].Success ? timeTz.Groups[3].Value.ToLowerInvariant() : string.Empty;
                string tzTok = timeTz.Groups[4].Value.Trim();

                if (ampm == "pm" && hh >= 1 && hh <= 11) hh += 12;
                else if (ampm == "am" && hh == 12) hh = 0;

                int offsetMin;
                if (hh >= 0 && hh <= 23 && mm >= 0 && mm <= 59 && TryResolveTzOffset(tzTok, out offsetMin))
                {
                    DateTime utcToday = iranNow.AddMinutes(-210).Date;
                    DateTime srcUtc = new DateTime(utcToday.Year, utcToday.Month, utcToday.Day, hh, mm, 0, DateTimeKind.Utc).AddMinutes(-offsetMin);
                    DateTime iranDt = srcUtc.AddMinutes(210);

                    string dayNote = (iranDt.Date == iranNow.Date) ? "امروز"
                        : (iranDt.Date > iranNow.Date ? "فردا" : "دیروز");
                    string primary = string.Format("ساعت {0} به وقت ایران ({1})",
                        CalendarEngine.ToPersianDigits(iranDt.ToString("HH:mm")), dayNote);
                    string secondary = string.Format("تبدیل از {0}  •  {1}",
                        raw, FormatRelativeTime(iranDt, iranNow));

                    return new ClipboardLensResult
                    {
                        Kind = ClipboardLensKind.DateTimeZone,
                        SourceRaw = raw,
                        Glyph = "🌐",
                        BadgeLabel = "تبدیل ساعت (" + tzTok.ToUpperInvariant() + ")",
                        PrimaryText = primary,
                        SecondaryText = secondary,
                        CopyText = iranDt.ToString("HH:mm") + " IRST",
                        AccentHex = "#A78BFA"
                    };
                }
            }

            return null;
        }

        private ClipboardLensResult BuildDateTimeResult(string raw, DateTime iranDt, DateTime iranNow, int hijriAdj, string tzLabel)
        {
            CalendarDateInfo info = CalendarEngine.FromGregorian(iranDt, iranNow, hijriAdj);
            string rel = FormatRelativeTime(iranDt, iranNow);
            string primary = string.Format("{0}  •  {1} ایران",
                info.ShamsiFullText,
                CalendarEngine.ToPersianDigits(iranDt.ToString("HH:mm")));
            string secondary = string.Format("{0}  •  {1}", info.ShamsiNumeric, rel);

            return new ClipboardLensResult
            {
                Kind = ClipboardLensKind.DateTimeZone,
                SourceRaw = raw,
                Glyph = "🌐",
                BadgeLabel = "تاریخ و زمان (" + tzLabel + ")",
                PrimaryText = primary,
                SecondaryText = secondary,
                CopyText = string.Format("{0} {1}", info.ShamsiNumeric, iranDt.ToString("HH:mm")),
                AccentHex = "#A78BFA"
            };
        }

        private ClipboardLensResult TryParseCurrency(string norm, string raw, long liveUsdtToman)
        {
            // Fallback reference rate if USDT hasn't loaded yet
            long effectiveUsdt = (liveUsdtToman > 1000) ? liveUsdtToman : 0;

            string code = null;
            double amount = 0;

            // Prefix symbol: $49.99, €80, £50, ₺500, $2.5k
            Match prefixSym = Regex.Match(norm,
                "^(\\$|€|£|₺|¥|USD|USDT|EUR|GBP|AED|TRY|TL|CAD|AUD|CHF|JPY|CNY|SAR|QAR|IRT|IRR)\\s*([0-9]{1,3}(?:[,\\s][0-9]{3})*(?:\\.[0-9]+)?|[0-9]+(?:\\.[0-9]+)?)\\s*(k|m|میلیون|هزار)?(?:\\s*/\\s*(?:mo|month|yr|year|ماه|سال))?$",
                RegexOptions.IgnoreCase);

            // Suffix symbol/code/Persian name: 49.99$, 250 USDT, 50 دلار, 5,000,000 تومان, 50 میلیون تومان
            Match suffixSym = Regex.Match(norm,
                "^([0-9]{1,3}(?:[,\\s][0-9]{3})*(?:\\.[0-9]+)?|[0-9]+(?:\\.[0-9]+)?)\\s*(k|m|میلیون|هزار)?\\s*(\\$|€|£|₺|¥|USD|USDT|EUR|GBP|AED|TRY|TL|CAD|AUD|CHF|JPY|CNY|SAR|QAR|IRT|IRR|دلار|تتر|یورو|پوند|درهم|لیر|تومان|تومن|ریال)(?:\\s*/\\s*(?:mo|month|yr|year|ماه|سال))?$",
                RegexOptions.IgnoreCase);

            string multTok = string.Empty;
            if (prefixSym.Success)
            {
                code = CanonicalCurrencyCode(prefixSym.Groups[1].Value);
                amount = ParseNumber(prefixSym.Groups[2].Value);
                multTok = prefixSym.Groups[3].Success ? prefixSym.Groups[3].Value.ToLowerInvariant() : string.Empty;
            }
            else if (suffixSym.Success)
            {
                amount = ParseNumber(suffixSym.Groups[1].Value);
                multTok = suffixSym.Groups[2].Success ? suffixSym.Groups[2].Value.ToLowerInvariant() : string.Empty;
                code = CanonicalCurrencyCode(suffixSym.Groups[3].Value);
            }
            else
            {
                return null;
            }

            if (string.IsNullOrEmpty(code) || amount <= 0) return null;

            if (multTok == "k" || multTok == "هزار") amount *= 1000.0;
            else if (multTok == "m" || multTok == "میلیون") amount *= 1000000.0;

            if (effectiveUsdt <= 0)
            {
                return new ClipboardLensResult
                {
                    Kind = ClipboardLensKind.Currency,
                    SourceRaw = raw,
                    Glyph = "💱",
                    BadgeLabel = "تبدیل ارز",
                    PrimaryText = "در انتظار دریافت نرخ زنده تتر...",
                    SecondaryText = raw,
                    CopyText = raw,
                    AccentHex = "#10B981"
                };
            }

            // Reverse conversion: Toman / Rial -> USD / USDT
            if (code == "IRT" || code == "IRR")
            {
                double toman = (code == "IRR") ? (amount / 10.0) : amount;
                double usdVal = toman / (double)effectiveUsdt;
                string usdFmt = (usdVal >= 100) ? usdVal.ToString("N1", CultureInfo.InvariantCulture) : usdVal.ToString("N2", CultureInfo.InvariantCulture);
                string primary = string.Format("≈ {0} دلار / تتر", CalendarEngine.ToPersianDigits(usdFmt));
                string secondary = string.Format("{0} تومان  •  با تتر {1}",
                    CalendarEngine.ToPersianDigits(((long)Math.Round(toman)).ToString("N0", CultureInfo.InvariantCulture)),
                    CalendarEngine.ToPersianDigits(effectiveUsdt.ToString("N0", CultureInfo.InvariantCulture)));

                return new ClipboardLensResult
                {
                    Kind = ClipboardLensKind.Currency,
                    SourceRaw = raw,
                    Glyph = "💱",
                    BadgeLabel = "تبدیل به دلار",
                    PrimaryText = primary,
                    SecondaryText = secondary,
                    CopyText = "$" + usdFmt,
                    AccentHex = "#10B981"
                };
            }

            // Foreign currency -> Toman
            double rateToUsd = 1.0;
            lock (_usdRates)
            {
                if (!_usdRates.TryGetValue(code, out rateToUsd)) rateToUsd = 1.0;
            }
            double totalToman = amount * rateToUsd * (double)effectiveUsdt;
            long roundedToman = (long)Math.Round(totalToman);

            string tomanFmt = CalendarEngine.ToPersianDigits(roundedToman.ToString("N0", CultureInfo.InvariantCulture));
            string amountFmt = (Math.Abs(amount - Math.Round(amount)) < 0.001)
                ? CalendarEngine.ToPersianDigits(((long)Math.Round(amount)).ToString("N0", CultureInfo.InvariantCulture))
                : CalendarEngine.ToPersianDigits(amount.ToString("N2", CultureInfo.InvariantCulture));

            string curFa = CurrencyPersianName(code);
            string primaryText = string.Format("{0} {1} ≈ {2} تومان", amountFmt, curFa, tomanFmt);
            string secondaryText = string.Format("نرخ مبنا: تتر {0} تومان{1}",
                CalendarEngine.ToPersianDigits(effectiveUsdt.ToString("N0", CultureInfo.InvariantCulture)),
                (code != "USD" && code != "USDT") ? string.Format("  •  برابری {0}/USD: {1}", code, rateToUsd.ToString("0.###", CultureInfo.InvariantCulture)) : string.Empty);

            return new ClipboardLensResult
            {
                Kind = ClipboardLensKind.Currency,
                SourceRaw = raw,
                Glyph = "💱",
                BadgeLabel = "تبدیل " + curFa,
                PrimaryText = primaryText,
                SecondaryText = secondaryText,
                CopyText = roundedToman.ToString("N0", CultureInfo.InvariantCulture) + " تومان",
                AccentHex = "#10B981"
            };
        }

        private ClipboardLensResult TryParseDateOnly(string norm, string raw, DateTime iranNow, int hijriAdj)
        {
            // A) Persian text date: "27 آذر 1405" or "27 آذر"
            Match faText = Regex.Match(norm, "^(\\d{1,2})\\s+(فروردین|اردیبهشت|خرداد|تیر|مرداد|شهریور|مهر|آبان|آذر|دی|بهمن|اسفند)(?:\\s+(\\d{4}))?$");
            if (faText.Success)
            {
                int jd = int.Parse(faText.Groups[1].Value, CultureInfo.InvariantCulture);
                int jm = PersianMonthMap[faText.Groups[2].Value];
                CalendarDateInfo nowInfo = CalendarEngine.FromGregorian(iranNow, iranNow, hijriAdj);
                int jy = faText.Groups[3].Success ? int.Parse(faText.Groups[3].Value, CultureInfo.InvariantCulture) : nowInfo.ShamsiYear;
                return BuildShamsiToGregorianResult(raw, jy, jm, jd, iranNow, hijriAdj);
            }

            // B) Numeric YYYY/MM/DD or YYYY-MM-DD or YYYY.MM.DD (auto-detect Shamsi 1300..1500 vs Gregorian 1900..2150)
            Match ymd = Regex.Match(norm, "^(\\d{4})[/\\-.](\\d{1,2})[/\\-.](\\d{1,2})$");
            if (ymd.Success)
            {
                int y = int.Parse(ymd.Groups[1].Value, CultureInfo.InvariantCulture);
                int m = int.Parse(ymd.Groups[2].Value, CultureInfo.InvariantCulture);
                int d = int.Parse(ymd.Groups[3].Value, CultureInfo.InvariantCulture);
                if (y >= 1300 && y <= 1500)
                {
                    return BuildShamsiToGregorianResult(raw, y, m, d, iranNow, hijriAdj);
                }
                if (y >= 1900 && y <= 2150)
                {
                    return BuildGregorianToShamsiResult(raw, y, m, d, iranNow, hijriAdj);
                }
            }

            // C) Numeric DD/MM/YYYY or MM/DD/YYYY or DD.MM.YYYY
            Match dmy = Regex.Match(norm, "^(\\d{1,2})[/\\-.](\\d{1,2})[/\\-.](\\d{4})$");
            if (dmy.Success)
            {
                int p1 = int.Parse(dmy.Groups[1].Value, CultureInfo.InvariantCulture);
                int p2 = int.Parse(dmy.Groups[2].Value, CultureInfo.InvariantCulture);
                int y = int.Parse(dmy.Groups[3].Value, CultureInfo.InvariantCulture);

                if (y >= 1300 && y <= 1500)
                {
                    return BuildShamsiToGregorianResult(raw, y, p2, p1, iranNow, hijriAdj);
                }
                if (y >= 1900 && y <= 2150)
                {
                    int mo, day;
                    if (p1 > 12 && p2 <= 12) { day = p1; mo = p2; }
                    else if (p2 > 12 && p1 <= 12) { mo = p1; day = p2; }
                    else { day = p1; mo = p2; } // Prefer DD/MM/YYYY
                    return BuildGregorianToShamsiResult(raw, y, mo, day, iranNow, hijriAdj);
                }
            }

            // D) English named month: "Dec 18, 2026", "December 18 2026", "18 Dec 2026", "18 December 2026"
            Match en1 = Regex.Match(norm, "^([A-Za-z]{3,9})\\s+(\\d{1,2})(?:st|nd|rd|th)?(?:,?\\s+(\\d{4}))?$", RegexOptions.IgnoreCase);
            if (en1.Success)
            {
                int mo;
                if (EnglishMonthMap.TryGetValue(en1.Groups[1].Value, out mo))
                {
                    int day = int.Parse(en1.Groups[2].Value, CultureInfo.InvariantCulture);
                    int year = en1.Groups[3].Success ? int.Parse(en1.Groups[3].Value, CultureInfo.InvariantCulture) : iranNow.Year;
                    return BuildGregorianToShamsiResult(raw, year, mo, day, iranNow, hijriAdj);
                }
            }

            Match en2 = Regex.Match(norm, "^(\\d{1,2})(?:st|nd|rd|th)?\\s+([A-Za-z]{3,9})(?:,?\\s+(\\d{4}))?$", RegexOptions.IgnoreCase);
            if (en2.Success)
            {
                int mo;
                if (EnglishMonthMap.TryGetValue(en2.Groups[2].Value, out mo))
                {
                    int day = int.Parse(en2.Groups[1].Value, CultureInfo.InvariantCulture);
                    int year = en2.Groups[3].Success ? int.Parse(en2.Groups[3].Value, CultureInfo.InvariantCulture) : iranNow.Year;
                    return BuildGregorianToShamsiResult(raw, year, mo, day, iranNow, hijriAdj);
                }
            }

            return null;
        }

        private ClipboardLensResult BuildShamsiToGregorianResult(string raw, int jy, int jm, int jd, DateTime iranNow, int hijriAdj)
        {
            if (jm < 1 || jm > 12 || jd < 1 || jd > 31) return null;
            try
            {
                PersianCalendar pc = new PersianCalendar();
                int maxD = pc.GetDaysInMonth(jy, jm);
                if (jd > maxD) return null;
                DateTime g = pc.ToDateTime(jy, jm, jd, 12, 0, 0, 0);
                CalendarDateInfo info = CalendarEngine.FromGregorian(g, iranNow, hijriAdj);
                string delta = FormatRelativeDays(g.Date, iranNow.Date);

                return new ClipboardLensResult
                {
                    Kind = ClipboardLensKind.Date,
                    SourceRaw = raw,
                    Glyph = "📅",
                    BadgeLabel = "شمسی ← میلادی",
                    PrimaryText = string.Format("{0}  ({1})", info.MiladiFullText, info.MiladiNumeric),
                    SecondaryText = string.Format("{0}  •  {1}", info.ShamsiWeekdayName, delta),
                    CopyText = info.MiladiNumeric,
                    AccentHex = "#38BDF8"
                };
            }
            catch
            {
                return null;
            }
        }

        private ClipboardLensResult BuildGregorianToShamsiResult(string raw, int gy, int gm, int gd, DateTime iranNow, int hijriAdj)
        {
            if (gm < 1 || gm > 12 || gd < 1 || gd > 31) return null;
            try
            {
                DateTime g = new DateTime(gy, gm, gd, 12, 0, 0);
                CalendarDateInfo info = CalendarEngine.FromGregorian(g, iranNow, hijriAdj);
                string delta = FormatRelativeDays(g.Date, iranNow.Date);

                return new ClipboardLensResult
                {
                    Kind = ClipboardLensKind.Date,
                    SourceRaw = raw,
                    Glyph = "📅",
                    BadgeLabel = "میلادی ← شمسی",
                    PrimaryText = string.Format("{0}  ({1})", info.ShamsiFullText, info.ShamsiNumeric),
                    SecondaryText = string.Format("قمری: {0}  •  {1}", info.QamariFullText, delta),
                    CopyText = info.ShamsiNumeric,
                    AccentHex = "#38BDF8"
                };
            }
            catch
            {
                return null;
            }
        }

        private static bool TryResolveTzOffset(string token, out int offsetMinutes)
        {
            offsetMinutes = 0;
            if (string.IsNullOrWhiteSpace(token)) return false;
            string t = token.Trim().ToUpperInvariant();
            if (TimeZoneOffsetMinutes.TryGetValue(t, out offsetMinutes)) return true;

            Match m = Regex.Match(t, "^([+-])(\\d{2}):?(\\d{2})$");
            if (m.Success)
            {
                int sign = (m.Groups[1].Value == "-") ? -1 : 1;
                int h = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                int min = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                if (h <= 14 && min < 60)
                {
                    offsetMinutes = sign * (h * 60 + min);
                    return true;
                }
            }
            return false;
        }

        private static string CanonicalCurrencyCode(string raw)
        {
            string s = (raw ?? string.Empty).Trim().ToUpperInvariant();
            if (s == "$" || s == "USD" || s == "دلار") return "USD";
            if (s == "USDT" || s == "تتر") return "USDT";
            if (s == "€" || s == "EUR" || s == "یورو") return "EUR";
            if (s == "£" || s == "GBP" || s == "پوند") return "GBP";
            if (s == "AED" || s == "درهم") return "AED";
            if (s == "₺" || s == "TRY" || s == "TL" || s == "لیر") return "TRY";
            if (s == "¥" || s == "JPY") return "JPY";
            if (s == "CAD") return "CAD";
            if (s == "AUD") return "AUD";
            if (s == "CHF") return "CHF";
            if (s == "CNY") return "CNY";
            if (s == "SAR") return "SAR";
            if (s == "QAR") return "QAR";
            if (s == "IRT" || s == "تومان" || s == "تومن") return "IRT";
            if (s == "IRR" || s == "ریال") return "IRR";
            return string.Empty;
        }

        private static string CurrencyPersianName(string code)
        {
            if (code == "USD") return "دلار";
            if (code == "USDT") return "تتر";
            if (code == "EUR") return "یورو";
            if (code == "GBP") return "پوند";
            if (code == "AED") return "درهم";
            if (code == "TRY") return "لیر";
            if (code == "CAD") return "دلار کانادا";
            if (code == "AUD") return "دلار استرالیا";
            if (code == "CHF") return "فرانک";
            if (code == "JPY") return "ین";
            if (code == "CNY") return "یوان";
            if (code == "SAR") return "ریال سعودی";
            if (code == "QAR") return "ریال قطر";
            return code;
        }

        private static double ParseNumber(string s)
        {
            string clean = (s ?? string.Empty).Replace(",", string.Empty).Replace(" ", string.Empty);
            double v;
            if (double.TryParse(clean, NumberStyles.Any, CultureInfo.InvariantCulture, out v)) return v;
            return 0;
        }

        private static string FormatRelativeDays(DateTime targetDate, DateTime today)
        {
            int diff = (int)(targetDate - today).TotalDays;
            if (diff == 0) return "امروز";
            if (diff == 1) return "فردا";
            if (diff == -1) return "دیروز";
            if (diff > 1) return CalendarEngine.ToPersianDigits(diff) + " روز دیگر";
            return CalendarEngine.ToPersianDigits(Math.Abs(diff)) + " روز پیش";
        }

        private static string FormatRelativeTime(DateTime target, DateTime now)
        {
            TimeSpan diff = target - now;
            double absMin = Math.Abs(diff.TotalMinutes);
            if (absMin < 2) return "هم‌اکنون";
            bool future = (diff.TotalMinutes >= 0);
            string suffix = future ? "دیگر" : "پیش";

            if (absMin < 60)
            {
                return string.Format("{0} دقیقه {1}", CalendarEngine.ToPersianDigits((int)Math.Round(absMin)), suffix);
            }
            if (absMin < 1440)
            {
                int h = (int)(absMin / 60);
                int m = (int)(absMin % 60);
                if (m == 0) return string.Format("{0} ساعت {1}", CalendarEngine.ToPersianDigits(h), suffix);
                return string.Format("{0} ساعت و {1} دقیقه {2}", CalendarEngine.ToPersianDigits(h), CalendarEngine.ToPersianDigits(m), suffix);
            }
            int days = (int)Math.Round(absMin / 1440.0);
            return string.Format("{0} روز {1}", CalendarEngine.ToPersianDigits(days), suffix);
        }

        public static string NormalizeDigits(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            StringBuilder sb = new StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                char ch = input[i];
                if (ch >= '\u06F0' && ch <= '\u06F9') sb.Append((char)('0' + (ch - '\u06F0')));
                else if (ch >= '\u0660' && ch <= '\u0669') sb.Append((char)('0' + (ch - '\u0660')));
                else if (ch == '،' || ch == '٬') sb.Append(',');
                else if (ch == '٫') sb.Append('.');
                else sb.Append(ch);
            }
            return sb.ToString();
        }
    }
}
