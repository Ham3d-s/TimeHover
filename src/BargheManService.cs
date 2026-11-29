using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TimeHover
{
    public class OutageItem
    {
        public string OutageDate { get; set; }
        public string StartTime { get; set; }
        public string StopTime { get; set; }
        public string Reason { get; set; }
        public string Address { get; set; }

        public string PersianWeekday { get; set; }
        public DateTime? StartDateTimeIran { get; set; }

        public string GetFriendlyScheduleLine(DateTime iranToday)
        {
            string timeRange = CalendarEngine.ToPersianDigits(string.Format("ساعت {0} تا {1}", StartTime, StopTime));
            string dateFa = CalendarEngine.ToPersianDigits(OutageDate);

            string dayLabel = PersianWeekday;
            if (StartDateTimeIran.HasValue)
            {
                int diffDays = (StartDateTimeIran.Value.Date - iranToday.Date).Days;
                if (diffDays == 0) dayLabel = "امروز (" + PersianWeekday + ")";
                else if (diffDays == 1) dayLabel = "فردا (" + PersianWeekday + ")";
            }

            if (!string.IsNullOrEmpty(dayLabel))
            {
                return string.Format("{0}، {1}  •  {2}", dayLabel, timeRange, dateFa);
            }
            return string.Format("{0}  •  {1}", timeRange, dateFa);
        }
    }

    public class OtpResult
    {
        public bool Success { get; set; }
        public string Token { get; set; }
        public string Message { get; set; }
    }

    public enum BargheManState
    {
        NotConfigured,
        Loading,
        Loaded,
        AuthError,
        NetworkError
    }

    public class BargheManSnapshot
    {
        public BargheManState State { get; set; }
        public List<OutageItem> Outages { get; set; }
        public string Message { get; set; }
        public DateTime LastUpdatedUtc { get; set; }

        public BargheManSnapshot()
        {
            Outages = new List<OutageItem>();
        }
    }

    public class BargheManService
    {
        private const string SaapaUrl = "https://uiapi2.saapa.ir/api/ebills/PlannedBlackoutsReport";
        private const string SendOtpUrl = "https://uiapi2.saapa.ir/api/otp/sendCode";
        private static readonly string[] VerifyOtpUrls = new string[]
        {
            "https://uiapi2.saapa.ir/api/otp/verifyCode",
            "https://uiapi2.saapa.ir/api/otp/checkCode",
            "https://uiapi2.saapa.ir/api/otp/login"
        };

        private readonly NetworkClientFactory _net;
        private BargheManSnapshot _latest;

        public BargheManSnapshot Latest
        {
            get { return _latest; }
        }

        public BargheManService(NetworkClientFactory net)
        {
            _net = net;
            _latest = new BargheManSnapshot { State = BargheManState.NotConfigured, Message = "تنظیم نشده" };
        }

        public async Task<OtpResult> SendOtpAsync(string mobile, RouteMode mode)
        {
            OtpResult res = new OtpResult();
            string cleanMobile = NormalizeIranMobile(mobile);
            if (cleanMobile.Length < 10)
            {
                res.Success = false;
                res.Message = "شماره موبایل معتبر وارد کنید (مثلاً 09123456789).";
                return res;
            }

            string payload = string.Format("{{\"mobile\":\"{0}\"}}", EscapeJson(cleanMobile));
            RouteMode[] attempts = BuildAttempts(mode);
            for (int a = 0; a < attempts.Length; a++)
            {
                try
                {
                    using (HttpClient http = _net.CreateClient(attempts[a], 10))
                    using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, SendOtpUrl))
                    {
                        req.Headers.TryAddWithoutValidation("Accept", "application/json");
                        req.Content = new StringContent(payload, Encoding.UTF8, "application/json");
                        using (HttpResponseMessage resp = await http.SendAsync(req).ConfigureAwait(false))
                        {
                            if (resp.IsSuccessStatusCode)
                            {
                                res.Success = true;
                                res.Message = "کد تایید پیامکی به شماره شما ارسال شد.";
                                return res;
                            }
                        }
                    }
                }
                catch { }
            }

            res.Success = false;
            res.Message = "ارسال پیامک ناموفق بود؛ اتصال اینترنت یا توکن دستی را بررسی کنید.";
            return res;
        }

        public async Task<OtpResult> VerifyOtpAsync(string mobile, string code, RouteMode mode)
        {
            OtpResult res = new OtpResult();
            string cleanMobile = NormalizeIranMobile(mobile);
            string cleanCode = ToAsciiDigits((code ?? string.Empty).Trim());

            if (cleanMobile.Length < 10 || cleanCode.Length < 4)
            {
                res.Success = false;
                res.Message = "شماره موبایل و کد پیامکی را کامل وارد کنید.";
                return res;
            }

            string payload = string.Format("{{\"mobile\":\"{0}\",\"code\":\"{1}\"}}", EscapeJson(cleanMobile), EscapeJson(cleanCode));
            RouteMode[] attempts = BuildAttempts(mode);

            for (int a = 0; a < attempts.Length; a++)
            {
                for (int i = 0; i < VerifyOtpUrls.Length; i++)
                {
                    try
                    {
                        using (HttpClient http = _net.CreateClient(attempts[a], 10))
                        using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, VerifyOtpUrls[i]))
                        {
                            req.Headers.TryAddWithoutValidation("Accept", "application/json");
                            req.Content = new StringContent(payload, Encoding.UTF8, "application/json");
                            using (HttpResponseMessage resp = await http.SendAsync(req).ConfigureAwait(false))
                            {
                                if (!resp.IsSuccessStatusCode) continue;
                                string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                                string token = ExtractTokenFromResponse(body);
                                if (!string.IsNullOrEmpty(token))
                                {
                                    res.Success = true;
                                    res.Token = token;
                                    res.Message = "ورود موفق! توکن جدید ذخیره شد.";
                                    return res;
                                }
                            }
                        }
                    }
                    catch { }
                }
            }

            res.Success = false;
            res.Message = "کد نامعتبر است؛ می‌توانید توکن را دستی وارد کنید.";
            return res;
        }

        public async Task<BargheManSnapshot> RefreshAsync(string billId, string bearerToken, DateTime iranToday, RouteMode mode)
        {
            BargheManSnapshot snap = new BargheManSnapshot();

            string cleanBill = ToAsciiDigits((billId ?? string.Empty).Trim());
            string cleanToken = (bearerToken ?? string.Empty).Trim();
            if (cleanToken.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            {
                cleanToken = cleanToken.Substring(7).Trim();
            }

            if (string.IsNullOrEmpty(cleanBill) || string.IsNullOrEmpty(cleanToken))
            {
                snap.State = BargheManState.NotConfigured;
                snap.Message = "تنظیم نشده";
                _latest = snap;
                return snap;
            }

            PersianCalendar pc = new PersianCalendar();
            DateTime endDay = iranToday.AddDays(5);

            string fromDate = string.Format(CultureInfo.InvariantCulture, "{0:0000}/{1:00}/{2:00}",
                pc.GetYear(iranToday), pc.GetMonth(iranToday), pc.GetDayOfMonth(iranToday));
            string toDate = string.Format(CultureInfo.InvariantCulture, "{0:0000}/{1:00}/{2:00}",
                pc.GetYear(endDay), pc.GetMonth(endDay), pc.GetDayOfMonth(endDay));

            string payload = string.Format(
                "{{\"bill_id\":\"{0}\",\"from_date\":\"{1}\",\"to_date\":\"{2}\"}}",
                EscapeJson(cleanBill), fromDate, toDate);

            // Try preferred mode, then System, then Direct automatically so BargheMan NEVER fails due to proxy mismatch
            RouteMode[] attempts = BuildAttempts(mode);
            for (int a = 0; a < attempts.Length; a++)
            {
                try
                {
                    using (HttpClient http = _net.CreateClient(attempts[a], 10))
                    using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, SaapaUrl))
                    {
                        req.Headers.TryAddWithoutValidation("Accept", "application/json");
                        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", cleanToken);
                        req.Content = new StringContent(payload, Encoding.UTF8, "application/json");

                        using (HttpResponseMessage resp = await http.SendAsync(req).ConfigureAwait(false))
                        {
                            if (resp.StatusCode == HttpStatusCode.Unauthorized || resp.StatusCode == HttpStatusCode.Forbidden)
                            {
                                snap.State = BargheManState.AuthError;
                                snap.Message = "توکن برق من منقضی شده است.";
                                _latest = snap;
                                return snap;
                            }

                            if (!resp.IsSuccessStatusCode) continue;

                            string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                            ParseOutages(body, snap.Outages);

                            snap.State = BargheManState.Loaded;
                            snap.LastUpdatedUtc = DateTime.UtcNow;
                            snap.Message = (snap.Outages.Count == 0)
                                ? "خاموشی برنامه‌ریزی‌شده‌ای ثبت نشده"
                                : string.Format("{0} نوبت خاموشی پیش‌رو", CalendarEngine.ToPersianDigits(snap.Outages.Count));
                            _latest = snap;
                            return snap;
                        }
                    }
                }
                catch { }
            }

            snap.State = BargheManState.NetworkError;
            snap.Message = "خطا در ارتباط با سامانه";
            _latest = snap;
            return snap;
        }

        private static RouteMode[] BuildAttempts(RouteMode preferred)
        {
            if (preferred == RouteMode.System) return new RouteMode[] { RouteMode.System, RouteMode.Direct };
            if (preferred == RouteMode.Direct) return new RouteMode[] { RouteMode.Direct, RouteMode.System };
            return new RouteMode[] { RouteMode.Proxy, RouteMode.System, RouteMode.Direct };
        }

        private static string ExtractTokenFromResponse(string json)
        {
            if (string.IsNullOrEmpty(json)) return string.Empty;
            string[] keys = new string[] { "access_token", "token", "jwt", "Token", "AccessToken" };
            for (int i = 0; i < keys.Length; i++)
            {
                Match m = Regex.Match(json, "\"" + keys[i] + "\"\\s*:\\s*\"([^\"]{20,})\"");
                if (m.Success) return m.Groups[1].Value.Trim();
            }
            Match jwt = Regex.Match(json, "eyJ[A-Za-z0-9_\\-]+\\.[A-Za-z0-9_\\-]+\\.[A-Za-z0-9_\\-]+");
            return jwt.Success ? jwt.Value : string.Empty;
        }

        private static void ParseOutages(string json, List<OutageItem> target)
        {
            if (string.IsNullOrEmpty(json)) return;
            Match dataMatch = Regex.Match(json, "\"data\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline);
            if (!dataMatch.Success) return;

            MatchCollection objects = Regex.Matches(dataMatch.Groups[1].Value, "\\{([^\\{\\}]*)\\}", RegexOptions.Singleline);
            PersianCalendar pc = new PersianCalendar();

            foreach (Match obj in objects)
            {
                string chunk = obj.Groups[1].Value;
                string date = DecodeUnicode(ExtractJsonField(chunk, "outage_date"));
                string start = DecodeUnicode(ExtractJsonField(chunk, "outage_start_time"));
                string stop = DecodeUnicode(ExtractJsonField(chunk, "outage_stop_time"));
                string reason = DecodeUnicode(ExtractJsonField(chunk, "reason_outage"));
                string address = DecodeUnicode(ExtractJsonField(chunk, "outage_address"));

                if (!string.IsNullOrEmpty(start) || !string.IsNullOrEmpty(date))
                {
                    OutageItem item = new OutageItem { OutageDate = date, StartTime = start, StopTime = stop, Reason = reason, Address = address };
                    EnrichWeekdayAndDateTime(item, pc);
                    target.Add(item);
                    if (target.Count >= 4) break;
                }
            }
        }

        private static void EnrichWeekdayAndDateTime(OutageItem item, PersianCalendar pc)
        {
            try
            {
                Match dm = Regex.Match(ToAsciiDigits(item.OutageDate), @"(\d{4})[\/\-](\d{1,2})[\/\-](\d{1,2})");
                if (!dm.Success) return;

                int y = int.Parse(dm.Groups[1].Value, CultureInfo.InvariantCulture);
                int m = int.Parse(dm.Groups[2].Value, CultureInfo.InvariantCulture);
                int d = int.Parse(dm.Groups[3].Value, CultureInfo.InvariantCulture);

                int hour = 0, minute = 0;
                Match tm = Regex.Match(ToAsciiDigits(item.StartTime), @"(\d{1,2}):(\d{1,2})");
                if (tm.Success)
                {
                    hour = int.Parse(tm.Groups[1].Value, CultureInfo.InvariantCulture);
                    minute = int.Parse(tm.Groups[2].Value, CultureInfo.InvariantCulture);
                }

                DateTime dt = pc.ToDateTime(y, m, d, hour, minute, 0, 0);
                item.StartDateTimeIran = dt;
                item.PersianWeekday = CalendarEngine.GetPersianWeekday(dt.DayOfWeek);
            }
            catch { }
        }

        private static string NormalizeIranMobile(string input)
        {
            string digits = Regex.Replace(ToAsciiDigits(input ?? string.Empty), "[^0-9]", "");
            if (digits.StartsWith("98") && digits.Length == 12) digits = "0" + digits.Substring(2);
            else if (digits.StartsWith("9") && digits.Length == 10) digits = "0" + digits;
            return digits;
        }

        private static string ToAsciiDigits(string input)
        {
            if (string.IsNullOrEmpty(input)) return string.Empty;
            StringBuilder sb = new StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (c >= '\u06F0' && c <= '\u06F9') sb.Append((char)('0' + (c - '\u06F0')));
                else if (c >= '\u0660' && c <= '\u0669') sb.Append((char)('0' + (c - '\u0660')));
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private static string ExtractJsonField(string chunk, string fieldName)
        {
            Match m = Regex.Match(chunk, "\"" + fieldName + "\"\\s*:\\s*\"([^\"]*)\"", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Trim() : string.Empty;
        }

        private static string DecodeUnicode(string input)
        {
            if (string.IsNullOrEmpty(input) || input.IndexOf("\\u") < 0) return input;
            return Regex.Replace(input, @"\\u([0-9a-fA-F]{4})", delegate (Match m)
            {
                int code = int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                return ((char)code).ToString();
            });
        }

        private static string EscapeJson(string input)
        {
            return (input ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
