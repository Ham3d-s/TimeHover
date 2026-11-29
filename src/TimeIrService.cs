using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TimeHover
{
    public class TimeIrEvent
    {
        public string Title { get; set; }
        public bool IsHoliday { get; set; }
    }

    public class TimeIrSnapshot
    {
        public bool IsLive { get; set; }
        public DateTime LastSyncedUtc { get; set; }
        public TimeSpan ServerUtcOffset { get; set; }

        public string LiveShamsiDate { get; set; }
        public string LiveQamariDate { get; set; }
        public string LiveMiladiDate { get; set; }

        public bool IsTodayHoliday { get; set; }
        public List<TimeIrEvent> TodayEvents { get; set; }
        public string StatusMessage { get; set; }

        public TimeIrSnapshot()
        {
            TodayEvents = new List<TimeIrEvent>();
            ServerUtcOffset = TimeSpan.Zero;
        }
    }

    public class TimeIrService
    {
        private const string TimeIrUrl = "https://www.time.ir/";
        private readonly NetworkClientFactory _net;
        private TimeIrSnapshot _latest;

        public TimeIrSnapshot Latest
        {
            get { return _latest; }
        }

        public TimeIrService(NetworkClientFactory net)
        {
            _net = net;
            _latest = new TimeIrSnapshot { IsLive = false, StatusMessage = "حالت آفلاین" };
        }

        public DateTime GetCurrentIranTime()
        {
            DateTime syncedUtc = DateTime.UtcNow + (_latest != null ? _latest.ServerUtcOffset : TimeSpan.Zero);
            return syncedUtc.AddHours(3).AddMinutes(30);
        }

        public async Task<TimeIrSnapshot> RefreshAsync(RouteMode routeMode)
        {
            TimeIrSnapshot snapshot = new TimeIrSnapshot();
            bool ok = await TryFetchAsync(routeMode, snapshot).ConfigureAwait(false);
            if (!ok && routeMode != RouteMode.System)
            {
                ok = await TryFetchAsync(RouteMode.System, snapshot).ConfigureAwait(false);
            }
            if (!ok && routeMode != RouteMode.Direct)
            {
                ok = await TryFetchAsync(RouteMode.Direct, snapshot).ConfigureAwait(false);
            }

            if (!ok)
            {
                snapshot.IsLive = false;
                snapshot.ServerUtcOffset = (_latest != null) ? _latest.ServerUtcOffset : TimeSpan.Zero;
                snapshot.StatusMessage = "حالت آفلاین";
            }

            _latest = snapshot;
            return snapshot;
        }

        private async Task<bool> TryFetchAsync(RouteMode mode, TimeIrSnapshot snapshot)
        {
            try
            {
                using (HttpClient http = _net.CreateClient(mode, 9))
                {
                    http.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "fa-IR,fa;q=0.9,en-US;q=0.8,en;q=0.7");
                    using (HttpResponseMessage response = await http.GetAsync(TimeIrUrl).ConfigureAwait(false))
                    {
                        if (!response.IsSuccessStatusCode) return false;

                        if (response.Headers.Date.HasValue)
                        {
                            snapshot.ServerUtcOffset = response.Headers.Date.Value.UtcDateTime - DateTime.UtcNow;
                        }

                        string html = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        ParseTimeIrPayload(html, snapshot);

                        snapshot.IsLive = true;
                        snapshot.LastSyncedUtc = DateTime.UtcNow;
                        snapshot.StatusMessage = "متصل به time.ir";
                        return true;
                    }
                }
            }
            catch
            {
                return false;
            }
        }

        private static void ParseTimeIrPayload(string html, TimeIrSnapshot snapshot)
        {
            if (string.IsNullOrEmpty(html)) return;

            string unescaped = html
                .Replace("\\\"", "\"")
                .Replace("\\u002F", "/")
                .Replace("\\u200c", "\u200c");

            Match shamsiMatch = Regex.Match(
                unescaped,
                @"(شنبه|یکشنبه|یک‌شنبه|دوشنبه|سه‌شنبه|سه شنبه|چهارشنبه|پنجشنبه|پنج‌شنبه|جمعه)\s+[۰-۹0-9]{1,2}\s+(فروردین|اردیبهشت|خرداد|تیر|مرداد|شهریور|مهر|آبان|آذر|دی|بهمن|اسفند)\s+[۰-۹0-9]{4}");
            if (shamsiMatch.Success) snapshot.LiveShamsiDate = CleanText(shamsiMatch.Value);

            Match qamariMatch = Regex.Match(
                unescaped,
                @"[۰-۹0-9]{1,2}\s+(محرم|صفر|ربیع\s*[‌]?الاول|ربیع\s*[‌]?الثانی|جمادی\s*[‌]?الاول|جمادی\s*[‌]?الثانی|رجب|شعبان|رمضان|شوال|ذی\s*[‌]?القعده|ذی\s*[‌]?الحجه)\s+[۰-۹0-9]{4}");
            if (qamariMatch.Success) snapshot.LiveQamariDate = CleanText(qamariMatch.Value);

            Match miladiMatch = Regex.Match(
                unescaped,
                @"\b(January|February|March|April|May|June|July|August|September|October|November|December)\s+[0-9]{1,2},?\s+[0-9]{4}\b|\b[0-9]{1,2}\s+(January|February|March|April|May|June|July|August|September|October|November|December)\s+[0-9]{4}\b",
                RegexOptions.IgnoreCase);
            if (miladiMatch.Success) snapshot.LiveMiladiDate = CleanText(miladiMatch.Value);

            HashSet<string> seen = new HashSet<string>();
            MatchCollection jsonEvents = Regex.Matches(
                unescaped,
                "\"(?:title|eventTitle|name)\"\\s*:\\s*\"([^\"]{4,140})\"[^\\}]{0,120}\"(?:isHoliday|is_holiday|holiday)\"\\s*:\\s*(true|false)",
                RegexOptions.IgnoreCase);

            foreach (Match m in jsonEvents)
            {
                string title = DecodeJsonUnicode(CleanText(m.Groups[1].Value));
                bool isHoliday = string.Equals(m.Groups[2].Value, "true", StringComparison.OrdinalIgnoreCase);
                if (IsValidEventTitle(title) && seen.Add(title))
                {
                    snapshot.TodayEvents.Add(new TimeIrEvent { Title = title, IsHoliday = isHoliday });
                    if (isHoliday) snapshot.IsTodayHoliday = true;
                    if (snapshot.TodayEvents.Count >= 5) break;
                }
            }
        }

        private static bool IsValidEventTitle(string title)
        {
            if (string.IsNullOrWhiteSpace(title) || title.Length < 4 || title.Length > 130) return false;
            if (title.IndexOf("http", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (title.IndexOf("{") >= 0 || title.IndexOf("}") >= 0) return false;
            for (int i = 0; i < title.Length; i++)
            {
                if (title[i] >= '\u0600' && title[i] <= '\u06FF') return true;
            }
            return false;
        }

        private static string DecodeJsonUnicode(string input)
        {
            if (string.IsNullOrEmpty(input) || input.IndexOf("\\u") < 0) return input;
            return Regex.Replace(input, @"\\u([0-9a-fA-F]{4})", delegate (Match m)
            {
                int code = int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                return ((char)code).ToString();
            });
        }

        private static string CleanText(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            return Regex.Replace(input, @"\s+", " ").Trim();
        }
    }
}
