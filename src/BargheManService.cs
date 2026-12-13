using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TimeHover
{
    public class BargheManBillInfo
    {
        public string BillId { get; set; }
        public string OwnerName { get; set; }
        public string Address { get; set; }

        public string DisplayLabel
        {
            get
            {
                string idFa = CalendarEngine.ToPersianDigits(BillId ?? string.Empty);
                if (!string.IsNullOrEmpty(OwnerName)) return string.Format("{0} — {1}", OwnerName, idFa);
                if (!string.IsNullOrEmpty(Address))
                {
                    string shortAddr = Address.Length > 28 ? Address.Substring(0, 28) + "…" : Address;
                    return string.Format("{0} ({1})", idFa, shortAddr);
                }
                return idFa;
            }
        }
    }

    public class SmartConnectPreview
    {
        public bool Success { get; set; }
        public bool HasValidToken { get; set; }
        public bool NeedsBrowserLogin { get; set; }
        public bool NeedsVerifyUser { get; set; }
        public bool NeedsBillIdSelection { get; set; }
        public string ExtractedToken { get; set; }
        public string ExtractedBillId { get; set; }
        public List<BargheManBillInfo> DiscoveredBills { get; set; }
        public JwtTokenInfo JwtInfo { get; set; }
        public BargheManSnapshot Snapshot { get; set; }
        public string SummaryFa { get; set; }
        public string ActionHintFa { get; set; }

        public SmartConnectPreview()
        {
            DiscoveredBills = new List<BargheManBillInfo>();
        }
    }

    public class OutageItem
    {
        public string OutageDate { get; set; }
        public string StartTime { get; set; }
        public string StopTime { get; set; }
        public string Reason { get; set; }
        public string Address { get; set; }

        public string PersianWeekday { get; set; }
        public DateTime? StartDateTimeIran { get; set; }
        public DateTime? EndDateTimeIran { get; set; }

        public bool IsHappeningNow(DateTime iranNow)
        {
            if (!StartDateTimeIran.HasValue) return false;
            DateTime end = EndDateTimeIran.HasValue ? EndDateTimeIran.Value : StartDateTimeIran.Value.AddHours(2);
            return iranNow >= StartDateTimeIran.Value && iranNow <= end;
        }

        public bool HasAlreadyEnded(DateTime iranNow)
        {
            if (!StartDateTimeIran.HasValue) return false;
            DateTime end = EndDateTimeIran.HasValue ? EndDateTimeIran.Value : StartDateTimeIran.Value.AddHours(2);
            return iranNow > end.AddMinutes(10);
        }

        public string GetLiveCountdownFa(DateTime iranNow)
        {
            if (!StartDateTimeIran.HasValue) return string.Empty;
            DateTime end = EndDateTimeIran.HasValue ? EndDateTimeIran.Value : StartDateTimeIran.Value.AddHours(2);

            if (iranNow >= StartDateTimeIran.Value && iranNow <= end)
            {
                int remMins = Math.Max(1, (int)Math.Ceiling((end - iranNow).TotalMinutes));
                return string.Format("🔴 در حال خاموشی • حدود {0} دقیقه تا پایان", CalendarEngine.ToPersianDigits(remMins));
            }

            TimeSpan diff = StartDateTimeIran.Value - iranNow;
            if (diff.TotalSeconds <= 0) return string.Empty;

            if (diff.TotalMinutes < 60)
            {
                return string.Format("⏳ {0} دقیقه دیگر", CalendarEngine.ToPersianDigits(Math.Max(1, (int)Math.Ceiling(diff.TotalMinutes))));
            }
            if (diff.TotalHours < 24)
            {
                int h = (int)diff.TotalHours;
                int m = diff.Minutes;
                if (m > 0)
                {
                    return string.Format("⏳ {0} ساعت و {1} دقیقه دیگر", CalendarEngine.ToPersianDigits(h), CalendarEngine.ToPersianDigits(m));
                }
                return string.Format("⏳ {0} ساعت دیگر", CalendarEngine.ToPersianDigits(h));
            }
            int days = (int)Math.Floor(diff.TotalDays);
            return string.Format("📅 {0} روز دیگر", CalendarEngine.ToPersianDigits(days));
        }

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
                else if (diffDays == 2) dayLabel = "پس‌فردا (" + PersianWeekday + ")";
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
        public string DiagnosticNote { get; set; }
    }

    public class JwtTokenInfo
    {
        public bool IsValidFormat { get; set; }
        public bool HasExpiry { get; set; }
        public bool IsExpired { get; set; }
        public bool ExpiringSoon { get; set; }
        public DateTime ExpiresAtUtc { get; set; }
        public string SummaryFa { get; set; }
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
        public bool IsFromOfflineCache { get; set; }
        public bool NeedsVerifyUser { get; set; }
        public bool TokenExpiringSoon { get; set; }
        public string TokenLifeSummaryFa { get; set; }
        public string DiagnosticDetail { get; set; }
        public DateTime LastUpdatedUtc { get; set; }

        public BargheManSnapshot()
        {
            Outages = new List<OutageItem>();
        }
    }

    // Ultra-resilient & Smart One-Click BargheMan Engine:
    // - One-Click Smart Auto-Connect pipeline (auto-extracts JWT & 13-digit Bill ID from clipboard/cURL/JSON,
    //   auto-discovers user's registered bills from BargheMan API, verifies live connection, ready for 1-click confirm & save)
    // - Self-healing Direct-first routing with sticky fast-path memory of last working endpoint & route
    // - Transient 5xx / timeout retry with short backoff + accurate 403 WAF vs Verify-User diagnosis
    // - Schema-resilient JSON parser (snake_case & camelCase, deduplication, chronological sort, past-outage pruning)
    // - Offline JWT expiry + <24h early-warning inspector + Bill-scoped offline schedule cache with sync timestamp
    public class BargheManService
    {
        private static readonly string[] OutageEndpoints = new string[]
        {
            "https://uiapi2.saapa.ir/api/ebills/PlannedBlackoutsReport",
            "https://uiapi.saapa.ir/api/ebills/PlannedBlackoutsReport"
        };

        private static readonly string[] UserBillsEndpoints = new string[]
        {
            "https://uiapi2.saapa.ir/api/ebills/GetBills",
            "https://uiapi2.saapa.ir/api/ebills/List",
            "https://uiapi2.saapa.ir/api/ebills/GetUserBills",
            "https://uiapi.saapa.ir/api/ebills/GetBills"
        };

        private static readonly string[] SendOtpUrls = new string[]
        {
            "https://uiapi2.saapa.ir/api/otp/sendCode",
            "https://uiapi2.saapa.ir/api/auth/sendOtp",
            "https://uiapi.saapa.ir/api/otp/sendCode",
            "https://uiapi2.saapa.ir/api/Account/SendOtp"
        };

        private static readonly string[] VerifyOtpUrls = new string[]
        {
            "https://uiapi2.saapa.ir/api/otp/verifyCode",
            "https://uiapi2.saapa.ir/api/otp/checkCode",
            "https://uiapi2.saapa.ir/api/otp/login",
            "https://uiapi2.saapa.ir/api/auth/verifyOtp",
            "https://uiapi.saapa.ir/api/otp/verifyCode"
        };

        private readonly NetworkClientFactory _net;
        private BargheManSnapshot _latest;
        private string _lastWorkingEndpoint;
        private RouteMode? _lastWorkingRoute;

        public BargheManSnapshot Latest
        {
            get { return _latest; }
        }

        public BargheManService(NetworkClientFactory net)
        {
            _net = net;
            _latest = new BargheManSnapshot { State = BargheManState.NotConfigured, Message = "تنظیم نشده" };
        }

        // One-line DevTools console snippet that finds the BargheMan JWT in localStorage/sessionStorage/cookies and copies it cleanly
        public static string BuildBrowserExtractorScript()
        {
            return "(()=>{const f=s=>{for(let i=0;i<s.length;i++){const v=String(s.getItem(s.key(i))||'');const m=v.match(/eyJ[A-Za-z0-9_\\-]{8,}\\.[A-Za-z0-9_\\-]{8,}\\.[A-Za-z0-9_\\-]{8,}/);if(m)return m[0];}return '';};const t=f(localStorage)||f(sessionStorage)||(document.cookie.match(/eyJ[A-Za-z0-9_\\-]{8,}\\.[A-Za-z0-9_\\-]{8,}\\.[A-Za-z0-9_\\-]{8,}/)||[''])[0];if(t){copy(t);console.log('%cTimeHover: Token copied! Return to TimeHover & Save.','color:#10b981;font-weight:bold');}else{console.warn('TimeHover: Please login to bargheman.com first.');}})();";
        }

        // Smartly extracts a clean JWT Bearer token from ANY pasted input (raw JWT, "Bearer ...", JSON, full cURL, fetch, HAR)
        public static string ExtractSmartToken(string rawInput)
        {
            if (string.IsNullOrWhiteSpace(rawInput)) return string.Empty;
            string s = rawInput.Trim();

            // 1. Look for standard 3-part JWT anywhere in the text (even inside a huge cURL command!)
            Match jwt = Regex.Match(s, "eyJ[A-Za-z0-9_\\-]{8,}\\.[A-Za-z0-9_\\-]{8,}\\.[A-Za-z0-9_\\-]{8,}");
            if (jwt.Success) return jwt.Value.Trim();

            // 2. Strip Authorization / Bearer / quotes / newlines
            s = Regex.Replace(s, "(?i)^authorization\\s*:\\s*", string.Empty).Trim();
            s = Regex.Replace(s, "(?i)^bearer\\s+", string.Empty).Trim();
            s = s.Trim('"', '\'', ';', ',', ' ', '\r', '\n', '\t');
            return s;
        }

        // Smartly extracts a 13-digit Iranian electricity Bill ID from raw text, JSON, cURL, or SMS
        public static string ExtractSmartBillId(string rawInput)
        {
            if (string.IsNullOrWhiteSpace(rawInput)) return string.Empty;
            string ascii = ToAsciiDigits(rawInput);

            // Prefer explicit bill_id / billId JSON field first
            Match explicitBill = Regex.Match(ascii, "\"(?:bill_id|billId|BillId|billNumber)\"\\s*:\\s*\"?(\\d{11,13})\"?", RegexOptions.IgnoreCase);
            if (explicitBill.Success) return explicitBill.Groups[1].Value;

            // Otherwise find standalone 13-digit number (standard Iranian electricity bill ID)
            Match m13 = Regex.Match(ascii, "(?<!\\d)(\\d{13})(?!\\d)");
            if (m13.Success) return m13.Groups[1].Value;

            return string.Empty;
        }

        // Offline JWT exp claim inspector so user sees exact remaining token life + <24h early warning
        public static JwtTokenInfo InspectJwtToken(string rawToken)
        {
            JwtTokenInfo info = new JwtTokenInfo { IsValidFormat = false, SummaryFa = "توکنی وارد نشده است" };
            string tok = ExtractSmartToken(rawToken);
            if (string.IsNullOrEmpty(tok)) return info;

            string[] parts = tok.Split('.');
            if (parts.Length != 3)
            {
                info.SummaryFa = "فرمت توکن استاندارد نیست (باید با eyJ شروع شود)";
                return info;
            }
            info.IsValidFormat = true;

            try
            {
                string payloadB64 = parts[1].Replace('-', '+').Replace('_', '/');
                int mod = payloadB64.Length % 4;
                if (mod == 2) payloadB64 += "==";
                else if (mod == 3) payloadB64 += "=";

                byte[] bytes = Convert.FromBase64String(payloadB64);
                string json = Encoding.UTF8.GetString(bytes);
                Match expM = Regex.Match(json, "\"exp\"\\s*:\\s*(\\d{9,12})");
                long expSec;
                if (expM.Success && long.TryParse(expM.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out expSec))
                {
                    DateTime expUtc = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(expSec);
                    info.HasExpiry = true;
                    info.ExpiresAtUtc = expUtc;
                    TimeSpan rem = expUtc - DateTime.UtcNow;
                    if (rem.TotalSeconds <= 0)
                    {
                        info.IsExpired = true;
                        info.SummaryFa = "توکن منقضی شده است (نیاز به ورود مجدد)";
                    }
                    else
                    {
                        info.IsExpired = false;
                        info.ExpiringSoon = (rem.TotalHours <= 24.0);
                        int days = (int)rem.TotalDays;
                        int hrs = rem.Hours;
                        if (days > 0)
                        {
                            info.SummaryFa = string.Format("توکن معتبر است ({0} روز و {1} ساعت باقی‌مانده)",
                                CalendarEngine.ToPersianDigits(days), CalendarEngine.ToPersianDigits(hrs));
                        }
                        else
                        {
                            info.SummaryFa = string.Format("توکن معتبر است ({0} ساعت و {1} دقیقه باقی‌مانده)",
                                CalendarEngine.ToPersianDigits(Math.Max(0, hrs)), CalendarEngine.ToPersianDigits(Math.Max(1, rem.Minutes)));
                        }
                    }
                    return info;
                }
            }
            catch { }

            info.SummaryFa = "فرمت توکن JWT معتبر است";
            return info;
        }

        // Automatically discovers registered electricity bills from the user's BargheMan account!
        public async Task<List<BargheManBillInfo>> FetchUserBillsAsync(string bearerToken, RouteMode mode)
        {
            List<BargheManBillInfo> bills = new List<BargheManBillInfo>();
            string cleanToken = ExtractSmartToken(bearerToken);
            if (string.IsNullOrEmpty(cleanToken)) return bills;

            RouteMode[] attempts = BuildDirectFirstAttempts(mode);
            for (int a = 0; a < attempts.Length; a++)
            {
                for (int e = 0; e < UserBillsEndpoints.Length; e++)
                {
                    try
                    {
                        using (HttpClient http = _net.CreateClient(attempts[a], 8))
                        {
                            // Try GET first, then POST with empty JSON body if 405
                            HttpMethod[] methods = new HttpMethod[] { HttpMethod.Get, HttpMethod.Post };
                            for (int m = 0; m < methods.Length; m++)
                            {
                                using (HttpRequestMessage req = new HttpRequestMessage(methods[m], UserBillsEndpoints[e]))
                                {
                                    ApplyBargheManHeaders(req);
                                    req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", cleanToken);
                                    if (methods[m] == HttpMethod.Post)
                                    {
                                        req.Content = new StringContent("{}", Encoding.UTF8, "application/json");
                                    }

                                    using (HttpResponseMessage resp = await http.SendAsync(req).ConfigureAwait(false))
                                    {
                                        if (resp.StatusCode == HttpStatusCode.MethodNotAllowed) continue;
                                        if (!resp.IsSuccessStatusCode) break;

                                        string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                                        ParseBillsList(body, bills);
                                        if (bills.Count > 0) return bills;
                                        break;
                                    }
                                }
                            }
                        }
                    }
                    catch { }
                }
            }
            return bills;
        }

        // One-Click Smart Auto-Connect Pipeline:
        // Extracts token & bill ID from clipboard or current inputs, discovers user's bills via API,
        // verifies live outage query, and returns a ready-to-confirm preview!
        public async Task<SmartConnectPreview> RunSmartAutoConnectAsync(
            string currentBillId, string currentToken, string clipboardText, DateTime iranToday, RouteMode mode)
        {
            SmartConnectPreview preview = new SmartConnectPreview();

            // 1. Smartly extract token (prefer valid non-expired token from clipboard if available, else current)
            string clipToken = ExtractSmartToken(clipboardText);
            string curToken = ExtractSmartToken(currentToken);

            JwtTokenInfo clipJwt = InspectJwtToken(clipToken);
            JwtTokenInfo curJwt = InspectJwtToken(curToken);

            string chosenToken = string.Empty;
            JwtTokenInfo chosenJwt = null;

            if (clipJwt.IsValidFormat && !clipJwt.IsExpired)
            {
                chosenToken = clipToken;
                chosenJwt = clipJwt;
            }
            else if (curJwt.IsValidFormat && !curJwt.IsExpired)
            {
                chosenToken = curToken;
                chosenJwt = curJwt;
            }
            else if (clipJwt.IsValidFormat)
            {
                chosenToken = clipToken;
                chosenJwt = clipJwt;
            }
            else if (curJwt.IsValidFormat)
            {
                chosenToken = curToken;
                chosenJwt = curJwt;
            }

            preview.ExtractedToken = chosenToken;
            preview.JwtInfo = chosenJwt ?? new JwtTokenInfo { IsValidFormat = false, SummaryFa = "توکن معتبری یافت نشد" };

            // 2. Smartly extract 13-digit Bill ID (from current input or clipboard)
            string chosenBill = ToAsciiDigits((currentBillId ?? string.Empty).Trim());
            if (chosenBill.Length < 10)
            {
                string fromClip = ExtractSmartBillId(clipboardText);
                if (!string.IsNullOrEmpty(fromClip)) chosenBill = fromClip;
            }
            preview.ExtractedBillId = chosenBill;

            // 3. If no valid/active token yet, guide user cleanly to 1-click browser login + live clipboard sniffer
            if (string.IsNullOrEmpty(chosenToken) || !preview.JwtInfo.IsValidFormat || preview.JwtInfo.IsExpired)
            {
                preview.Success = false;
                preview.HasValidToken = false;
                preview.NeedsBrowserLogin = true;
                preview.SummaryFa = preview.JwtInfo.IsExpired
                    ? "توکن فعلی منقضی شده است."
                    : "هنوز توکن برق من دریافت نشده است.";
                preview.ActionHintFa = "سایت برق من باز می‌شود؛ پس از ورود، به محض کپی کردن توکن یا cURL، سیستم به‌صورت خودکار آن را تشخیص داده، شناسه قبض شما را پیدا می‌کند و آماده تایید و ذخیره می‌شود.";
                return preview;
            }

            preview.HasValidToken = true;

            // 4. Auto-discover user's saved bills directly from BargheMan API!
            List<BargheManBillInfo> discovered = await FetchUserBillsAsync(chosenToken, mode).ConfigureAwait(false);
            preview.DiscoveredBills = discovered;
            if (string.IsNullOrEmpty(chosenBill) && discovered.Count > 0)
            {
                chosenBill = discovered[0].BillId;
                preview.ExtractedBillId = chosenBill;
            }

            if (string.IsNullOrEmpty(chosenBill) || chosenBill.Length < 10)
            {
                preview.Success = false;
                preview.NeedsBillIdSelection = true;
                preview.SummaryFa = "توکن معتبر شناسایی شد (" + preview.JwtInfo.SummaryFa + ")، اما شناسه قبض ۱۳ رقمی لازم است.";
                preview.ActionHintFa = "شناسه قبض ۱۳ رقمی خود را وارد کنید (یا کپی کنید تا خودکار شناسایی شود) و سپس روی «تایید و ذخیره» بزنید.";
                return preview;
            }

            // 5. Run live verification query immediately so user sees real output before clicking Confirm & Save!
            BargheManSnapshot snap = await RefreshAsync(chosenBill, chosenToken, iranToday, mode).ConfigureAwait(false);
            preview.Snapshot = snap;
            preview.NeedsVerifyUser = snap.NeedsVerifyUser;

            if (snap.State == BargheManState.Loaded)
            {
                preview.Success = true;
                string billPart = CalendarEngine.ToPersianDigits(chosenBill);
                preview.SummaryFa = string.Format("✓ اتصال تایید شد! قبض {0} • {1} • {2}",
                    billPart, snap.Message, preview.JwtInfo.SummaryFa);
                preview.ActionHintFa = "همه چیز آماده است؛ فقط روی «✓ تایید و ذخیره» کلیک کنید تا برنامه خاموشی در پنجره اصلی نمایش داده شود.";
                return preview;
            }

            preview.Success = false;
            if (snap.State == BargheManState.AuthError)
            {
                preview.NeedsBrowserLogin = true;
                preview.SummaryFa = "توکن توسط سامانه برق من رد شد (نیاز به ورود جدید).";
                preview.ActionHintFa = "در مرورگر وارد برق من شوید و توکن جدید را کپی کنید تا به‌صورت خودکار جایگزین شود.";
            }
            else if (snap.NeedsVerifyUser)
            {
                preview.SummaryFa = "توکن معتبر است اما سامانه برق من خطای ۴۰۳ می‌دهد.";
                preview.ActionHintFa = "احتمالاً احراز هویت کد ملی/تاریخ تولد در bargheman.com/profile/verify-user تکمیل نشده یا فیلترشکن روشن است.";
            }
            else
            {
                preview.SummaryFa = snap.Message;
                preview.ActionHintFa = "اتصال اینترنت مستقیم را بررسی کنید و دوباره روی اتصال هوشمند بزنید.";
            }
            return preview;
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

            string[] payloads = new string[]
            {
                string.Format("{{\"mobile\":\"{0}\"}}", EscapeJson(cleanMobile)),
                string.Format("{{\"mobileNumber\":\"{0}\"}}", EscapeJson(cleanMobile))
            };

            RouteMode[] attempts = BuildDirectFirstAttempts(mode);
            int lastHttp = 0;

            for (int a = 0; a < attempts.Length; a++)
            {
                for (int u = 0; u < SendOtpUrls.Length; u++)
                {
                    for (int p = 0; p < payloads.Length; p++)
                    {
                        try
                        {
                            using (HttpClient http = _net.CreateClient(attempts[a], 10))
                            using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, SendOtpUrls[u]))
                            {
                                ApplyBargheManHeaders(req);
                                req.Content = new StringContent(payloads[p], Encoding.UTF8, "application/json");
                                using (HttpResponseMessage resp = await http.SendAsync(req).ConfigureAwait(false))
                                {
                                    lastHttp = (int)resp.StatusCode;
                                    string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                                    if (resp.IsSuccessStatusCode && !IsJsonErrorResponse(body))
                                    {
                                        res.Success = true;
                                        res.Message = "کد تایید پیامکی ارسال شد. کد ۶ رقمی را وارد کنید.";
                                        res.DiagnosticNote = string.Format("HTTP {0} ({1})", lastHttp, attempts[a]);
                                        return res;
                                    }
                                }
                            }
                        }
                        catch { }
                    }
                }
            }

            res.Success = false;
            res.Message = (lastHttp == 403 || lastHttp == 429)
                ? "سامانه برق من درخواست OTP مستقیم را محدود کرده است؛ از دکمه «⚡ اتصال هوشمند تک‌کلیک» استفاده کنید."
                : "ارسال پیامک از سرور برق من ناموفق بود؛ از دکمه «⚡ اتصال هوشمند تک‌کلیک» استفاده کنید.";
            res.DiagnosticNote = "Last HTTP: " + lastHttp;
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

            string[] payloads = new string[]
            {
                string.Format("{{\"mobile\":\"{0}\",\"code\":\"{1}\"}}", EscapeJson(cleanMobile), EscapeJson(cleanCode)),
                string.Format("{{\"mobileNumber\":\"{0}\",\"otp\":\"{1}\"}}", EscapeJson(cleanMobile), EscapeJson(cleanCode)),
                string.Format("{{\"mobile\":\"{0}\",\"verifyCode\":\"{1}\"}}", EscapeJson(cleanMobile), EscapeJson(cleanCode))
            };

            RouteMode[] attempts = BuildDirectFirstAttempts(mode);
            int lastHttp = 0;

            for (int a = 0; a < attempts.Length; a++)
            {
                for (int u = 0; u < VerifyOtpUrls.Length; u++)
                {
                    for (int p = 0; p < payloads.Length; p++)
                    {
                        try
                        {
                            using (HttpClient http = _net.CreateClient(attempts[a], 10))
                            using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, VerifyOtpUrls[u]))
                            {
                                ApplyBargheManHeaders(req);
                                req.Content = new StringContent(payloads[p], Encoding.UTF8, "application/json");
                                using (HttpResponseMessage resp = await http.SendAsync(req).ConfigureAwait(false))
                                {
                                    lastHttp = (int)resp.StatusCode;
                                    string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                                    string token = ExtractTokenFromHttpResponse(resp, body);
                                    if (!string.IsNullOrEmpty(token))
                                    {
                                        res.Success = true;
                                        res.Token = token;
                                        JwtTokenInfo info = InspectJwtToken(token);
                                        res.Message = "ورود موفق! توکن جدید دریافت و ذخیره شد. " + info.SummaryFa;
                                        return res;
                                    }
                                }
                            }
                        }
                        catch { }
                    }
                }
            }

            res.Success = false;
            res.Message = (lastHttp == 403 || lastHttp == 404)
                ? "سامانه برق من تایید OTP مستقیم را بسته است؛ روی «⚡ اتصال هوشمند تک‌کلیک» بزنید."
                : "کد نامعتبر یا منقضی شده است؛ می‌توانید از «⚡ اتصال هوشمند تک‌کلیک» استفاده کنید.";
            return res;
        }

        public Task<BargheManSnapshot> RefreshAsync(string billId, string bearerToken, DateTime iranToday, RouteMode mode)
        {
            return RefreshAsync(billId, bearerToken, iranToday, mode, string.Empty);
        }

        public async Task<BargheManSnapshot> RefreshAsync(string billId, string bearerToken, DateTime iranToday, RouteMode mode, string customFeedUrl)
        {
            BargheManSnapshot snap = new BargheManSnapshot();

            string cleanBill = ToAsciiDigits((billId ?? string.Empty).Trim());
            string cleanToken = ExtractSmartToken(bearerToken);

            string cleanFeed = (customFeedUrl ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(cleanBill) || string.IsNullOrEmpty(cleanToken))
            {
                // Layer 2: If Custom ICS / JSON Bridge Feed URL is set, fetch directly without BargheMan JWT!
                if (!string.IsNullOrEmpty(cleanFeed))
                {
                    BargheManSnapshot feedSnap = await TryFetchCustomFeedAsync(cleanFeed, cleanBill, iranToday, mode).ConfigureAwait(false);
                    if (feedSnap != null)
                    {
                        MergeImportedOutages(feedSnap.Outages, iranToday);
                        _latest = feedSnap;
                        return feedSnap;
                    }
                }
                // Layer 3: Check if user imported outages from SMS / regional website table
                List<OutageItem> imported = LoadManualImportedOutages(iranToday);
                if (imported.Count > 0)
                {
                    snap.State = BargheManState.Loaded;
                    snap.Outages.AddRange(imported);
                    snap.LastUpdatedUtc = DateTime.UtcNow;
                    snap.Message = string.Format("{0} نوبت خاموشی (واردشده از پیامک/جدول)", CalendarEngine.ToPersianDigits(imported.Count));
                    _latest = snap;
                    return snap;
                }
                snap.State = BargheManState.NotConfigured;
                snap.Message = "تنظیم نشده";
                _latest = snap;
                return snap;
            }

            // Pre-check JWT expiry locally so we can distinguish real expiry from VPN 403 blocks!
            JwtTokenInfo jwtInfo = InspectJwtToken(cleanToken);
            snap.TokenExpiringSoon = jwtInfo.ExpiringSoon;
            snap.TokenLifeSummaryFa = jwtInfo.SummaryFa;

            if (jwtInfo.HasExpiry && jwtInfo.IsExpired)
            {
                snap.State = BargheManState.AuthError;
                snap.Message = "توکن منقضی شده است (تمدید هوشمند تک‌کلیک)";
                snap.DiagnosticDetail = jwtInfo.SummaryFa;
                TryLoadOfflineCache(snap, cleanBill, iranToday);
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

            // Build ordered routes & endpoints putting the last known working pair FIRST for zero-waste fast path!
            List<RouteMode> attempts = new List<RouteMode>();
            if (_lastWorkingRoute.HasValue) attempts.Add(_lastWorkingRoute.Value);
            RouteMode[] baseAttempts = BuildDirectFirstAttempts(mode);
            for (int i = 0; i < baseAttempts.Length; i++)
            {
                if (!attempts.Contains(baseAttempts[i])) attempts.Add(baseAttempts[i]);
            }

            List<string> endpoints = new List<string>();
            if (!string.IsNullOrEmpty(_lastWorkingEndpoint)) endpoints.Add(_lastWorkingEndpoint);
            for (int i = 0; i < OutageEndpoints.Length; i++)
            {
                if (!endpoints.Contains(OutageEndpoints[i])) endpoints.Add(OutageEndpoints[i]);
            }

            bool sawUnauthorizedOnDirect = false;
            bool sawForbiddenOnDirect = false;
            int lastStatus = 0;

            for (int a = 0; a < attempts.Count; a++)
            {
                for (int e = 0; e < endpoints.Count; e++)
                {
                    // Up to 2 attempts per endpoint if transient 5xx / timeout occurs
                    for (int retry = 0; retry < 2; retry++)
                    {
                        bool transientError = false;
                        try
                        {
                            using (HttpClient http = _net.CreateClient(attempts[a], retry == 0 ? 9 : 13))
                            using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, endpoints[e]))
                            {
                                ApplyBargheManHeaders(req);
                                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", cleanToken);
                                req.Content = new StringContent(payload, Encoding.UTF8, "application/json");

                                using (HttpResponseMessage resp = await http.SendAsync(req).ConfigureAwait(false))
                                {
                                    lastStatus = (int)resp.StatusCode;
                                    if (resp.StatusCode == HttpStatusCode.Unauthorized)
                                    {
                                        if (attempts[a] == RouteMode.Direct) sawUnauthorizedOnDirect = true;
                                        break;
                                    }
                                    if (resp.StatusCode == HttpStatusCode.Forbidden)
                                    {
                                        if (attempts[a] == RouteMode.Direct) sawForbiddenOnDirect = true;
                                        break;
                                    }
                                    if ((int)resp.StatusCode >= 500)
                                    {
                                        if (retry == 0) { await Task.Delay(350).ConfigureAwait(false); continue; }
                                        break;
                                    }
                                    if (!resp.IsSuccessStatusCode) break;

                                    string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                                    if (Regex.IsMatch(body, "\"status\"\\s*:\\s*401"))
                                    {
                                        sawUnauthorizedOnDirect = true;
                                        break;
                                    }

                                    _lastWorkingRoute = attempts[a];
                                    _lastWorkingEndpoint = endpoints[e];

                                    ParseOutages(body, snap.Outages, iranToday);
                                    MergeImportedOutages(snap.Outages, iranToday);
                                    snap.State = BargheManState.Loaded;
                                    snap.LastUpdatedUtc = DateTime.UtcNow;
                                    snap.DiagnosticDetail = string.Format("متصل ({0}) • {1}", attempts[a], jwtInfo.SummaryFa);
                                    snap.Message = (snap.Outages.Count == 0)
                                        ? "بدون خاموشی برنامه‌ریزی‌شده تا ۵ روز آینده"
                                        : string.Format("{0} نوبت خاموشی پیش‌رو", CalendarEngine.ToPersianDigits(snap.Outages.Count));
                                    SaveOfflineCache(cleanBill, snap.Outages, snap.LastUpdatedUtc);
                                    _latest = snap;
                                    return snap;
                                }
                            }
                        }
                        catch
                        {
                            transientError = true;
                        }
                        if (transientError && retry == 0)
                        {
                            await Task.Delay(250).ConfigureAwait(false);
                            continue;
                        }
                    }
                }
            }

            if (sawUnauthorizedOnDirect)
            {
                snap.State = BargheManState.AuthError;
                snap.Message = "توکن برق من منقضی یا رد شده است.";
                snap.DiagnosticDetail = "HTTP 401 در اتصال مستقیم";
            }
            else
            {
                snap.State = BargheManState.NetworkError;
                if (lastStatus == 403 || sawForbiddenOnDirect)
                {
                    snap.NeedsVerifyUser = true;
                    snap.Message = "خطای ۴۰۳: احراز هویت برق من ناقص است یا فیلترشکن روشن است";
                    snap.DiagnosticDetail = "HTTP 403 — اگر توکن معتبر است، احراز هویت (profile/verify-user) را در bargheman.com تکمیل کنید";
                }
                else
                {
                    snap.Message = "خطا در ارتباط با سامانه برق من";
                    snap.DiagnosticDetail = "Last HTTP: " + lastStatus;
                }
            }

            // Layer 2 Automatic Fallback: If primary BargheMan API failed/403/401, try Custom ICS/Bridge Feed URL!
            if (!string.IsNullOrEmpty(cleanFeed))
            {
                BargheManSnapshot feedSnap = await TryFetchCustomFeedAsync(cleanFeed, cleanBill, iranToday, mode).ConfigureAwait(false);
                if (feedSnap != null)
                {
                    MergeImportedOutages(feedSnap.Outages, iranToday);
                    _latest = feedSnap;
                    return feedSnap;
                }
            }

            // Preserve last valid offline schedule + any manual SMS/table imported outages
            TryLoadOfflineCache(snap, cleanBill, iranToday);
            MergeImportedOutages(snap.Outages, iranToday);
            if (snap.Outages.Count > 0 && !snap.IsFromOfflineCache)
            {
                snap.State = BargheManState.Loaded;
                snap.Message = string.Format("{0} نوبت خاموشی (واردشده از پیامک/جدول)", CalendarEngine.ToPersianDigits(snap.Outages.Count));
            }
            _latest = snap;
            return snap;
        }

        // Layer 2: Fetches custom ICS calendar feed (e.g. reloadlife/bargheman) or JSON proxy relay
        private async Task<BargheManSnapshot> TryFetchCustomFeedAsync(string feedUrl, string billId, DateTime iranNow, RouteMode mode)
        {
            try
            {
                string url = feedUrl.Replace("{bill_id}", Uri.EscapeDataString(billId ?? string.Empty));
                string body = await _net.GetStringWithRoutingAsync(url, mode, 10, null).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(body)) return null;

                BargheManSnapshot snap = new BargheManSnapshot { State = BargheManState.Loaded, LastUpdatedUtc = DateTime.UtcNow };
                if (body.IndexOf("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    ParseIcsOutages(body, snap.Outages, iranNow);
                    snap.DiagnosticDetail = "متصل از فید تقویم جایگزین (ICS)";
                }
                else
                {
                    ParseOutages(body, snap.Outages, iranNow);
                    snap.DiagnosticDetail = "متصل از سرویس واسط/پروکسی جایگزین (JSON)";
                }
                snap.Message = (snap.Outages.Count == 0)
                    ? "بدون خاموشی ثبت‌شده در فید جایگزین"
                    : string.Format("{0} نوبت خاموشی پیش‌رو (فید جایگزین)", CalendarEngine.ToPersianDigits(snap.Outages.Count));
                SaveOfflineCache(billId, snap.Outages, snap.LastUpdatedUtc);
                return snap;
            }
            catch { return null; }
        }

        private static void ParseIcsOutages(string ics, List<OutageItem> target, DateTime iranNow)
        {
            if (string.IsNullOrEmpty(ics)) return;
            PersianCalendar pc = new PersianCalendar();
            MatchCollection events = Regex.Matches(ics, "BEGIN:VEVENT([\\s\\S]*?)END:VEVENT", RegexOptions.IgnoreCase);
            List<OutageItem> parsed = new List<OutageItem>();
            foreach (Match ev in events)
            {
                string blk = ev.Groups[1].Value;
                DateTime? startIran = ParseIcsDateTimeToIran(ExtractIcsField(blk, "DTSTART"));
                DateTime? endIran = ParseIcsDateTimeToIran(ExtractIcsField(blk, "DTEND"));
                if (!startIran.HasValue) continue;
                DateTime s = startIran.Value;
                DateTime e = endIran.HasValue ? endIran.Value : s.AddHours(2);
                string summary = ExtractIcsField(blk, "SUMMARY");
                string desc = ExtractIcsField(blk, "DESCRIPTION");
                OutageItem it = new OutageItem
                {
                    OutageDate = string.Format(CultureInfo.InvariantCulture, "{0:0000}/{1:00}/{2:00}", pc.GetYear(s), pc.GetMonth(s), pc.GetDayOfMonth(s)),
                    StartTime = s.ToString("HH:mm", CultureInfo.InvariantCulture),
                    StopTime = e.ToString("HH:mm", CultureInfo.InvariantCulture),
                    Reason = string.IsNullOrEmpty(summary) ? "خاموشی برنامه‌ریزی‌شده" : summary,
                    Address = desc,
                    StartDateTimeIran = s,
                    EndDateTimeIran = e,
                    PersianWeekday = CalendarEngine.GetPersianWeekday(s.DayOfWeek)
                };
                if (!it.HasAlreadyEnded(iranNow)) parsed.Add(it);
            }
            parsed.Sort(delegate (OutageItem a, OutageItem b)
            {
                DateTime da = a.StartDateTimeIran.HasValue ? a.StartDateTimeIran.Value : DateTime.MaxValue;
                DateTime db = b.StartDateTimeIran.HasValue ? b.StartDateTimeIran.Value : DateTime.MaxValue;
                return da.CompareTo(db);
            });
            for (int i = 0; i < parsed.Count && i < 8; i++) target.Add(parsed[i]);
        }

        private static string ExtractIcsField(string block, string key)
        {
            Match m = Regex.Match(block, "^" + key + "(?:;[^:]*)?:(.*)$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.Trim().Replace("\\n", " ").Replace("\\,", ",") : string.Empty;
        }

        private static DateTime? ParseIcsDateTimeToIran(string val)
        {
            if (string.IsNullOrEmpty(val)) return null;
            Match m = Regex.Match(val, "(\\d{4})(\\d{2})(\\d{2})T(\\d{2})(\\d{2})(\\d{2})(Z)?");
            if (!m.Success) return null;
            try
            {
                DateTime dt = new DateTime(
                    int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture),
                    int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
                    int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture),
                    int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture),
                    int.Parse(m.Groups[5].Value, CultureInfo.InvariantCulture),
                    int.Parse(m.Groups[6].Value, CultureInfo.InvariantCulture));
                if (m.Groups[7].Success) dt = dt.AddHours(3.5);
                return dt;
            }
            catch { return null; }
        }

        // Layer 3: Zero-Auth Persian NLP Importer for Tavanir/Bale SMS or regional EDC website tables!
        public static List<OutageItem> ParseSmartOutageText(string rawText, DateTime iranNow)
        {
            List<OutageItem> found = new List<OutageItem>();
            if (string.IsNullOrWhiteSpace(rawText)) return found;
            string text = ToAsciiDigits(rawText);
            PersianCalendar pc = new PersianCalendar();
            string[] lines = text.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            string activeDate = string.Format(CultureInfo.InvariantCulture, "{0:0000}/{1:00}/{2:00}",
                pc.GetYear(iranNow), pc.GetMonth(iranNow), pc.GetDayOfMonth(iranNow));

            string[] faMonths = new string[] { "فروردین", "اردیبهشت", "خرداد", "تیر", "مرداد", "شهریور", "مهر", "آبان", "آذر", "دی", "بهمن", "اسفند" };

            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length < 4) continue;

                // Detect Jalali date in line (1405/09/10 or 09/10)
                Match dm = Regex.Match(line, "(1[34]\\d{2})[/\\-](\\d{1,2})[/\\-](\\d{1,2})");
                if (dm.Success)
                {
                    activeDate = string.Format(CultureInfo.InvariantCulture, "{0:0000}/{1:00}/{2:00}",
                        int.Parse(dm.Groups[1].Value, CultureInfo.InvariantCulture),
                        int.Parse(dm.Groups[2].Value, CultureInfo.InvariantCulture),
                        int.Parse(dm.Groups[3].Value, CultureInfo.InvariantCulture));
                }
                else if (line.IndexOf("پس‌فردا") >= 0 || line.IndexOf("پس فردا") >= 0)
                {
                    DateTime d2 = iranNow.AddDays(2);
                    activeDate = string.Format(CultureInfo.InvariantCulture, "{0:0000}/{1:00}/{2:00}", pc.GetYear(d2), pc.GetMonth(d2), pc.GetDayOfMonth(d2));
                }
                else if (line.IndexOf("فردا") >= 0)
                {
                    DateTime d1 = iranNow.AddDays(1);
                    activeDate = string.Format(CultureInfo.InvariantCulture, "{0:0000}/{1:00}/{2:00}", pc.GetYear(d1), pc.GetMonth(d1), pc.GetDayOfMonth(d1));
                }
                else if (line.IndexOf("امروز") >= 0)
                {
                    activeDate = string.Format(CultureInfo.InvariantCulture, "{0:0000}/{1:00}/{2:00}", pc.GetYear(iranNow), pc.GetMonth(iranNow), pc.GetDayOfMonth(iranNow));
                }
                else
                {
                    for (int mIdx = 0; mIdx < faMonths.Length; mIdx++)
                    {
                        Match fm = Regex.Match(line, "(\\d{1,2})\\s*" + faMonths[mIdx]);
                        if (fm.Success)
                        {
                            int dayNum = int.Parse(fm.Groups[1].Value, CultureInfo.InvariantCulture);
                            activeDate = string.Format(CultureInfo.InvariantCulture, "{0:0000}/{1:00}/{2:00}", pc.GetYear(iranNow), mIdx + 1, dayNum);
                            break;
                        }
                    }
                }

                // Detect time range: "10:00 تا 12:00", "9 تا 11", "09:30 - 11:30", "از 14 الی 16"
                MatchCollection trs = Regex.Matches(line, "(\\d{1,2})(?::(\\d{2}))?\\s*(?:تا|الی|-|–|to)\\s*(\\d{1,2})(?::(\\d{2}))?", RegexOptions.IgnoreCase);
                foreach (Match tr in trs)
                {
                    int sh = int.Parse(tr.Groups[1].Value, CultureInfo.InvariantCulture);
                    int sm = tr.Groups[2].Success ? int.Parse(tr.Groups[2].Value, CultureInfo.InvariantCulture) : 0;
                    int eh = int.Parse(tr.Groups[3].Value, CultureInfo.InvariantCulture);
                    int em = tr.Groups[4].Success ? int.Parse(tr.Groups[4].Value, CultureInfo.InvariantCulture) : 0;
                    if (sh > 23 || eh > 24 || sm > 59 || em > 59) continue;
                    if (eh == 24) eh = 23;
                    OutageItem item = new OutageItem
                    {
                        OutageDate = activeDate,
                        StartTime = string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", sh, sm),
                        StopTime = string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", eh, em),
                        Reason = "برنامه واردشده از پیامک / سامانه جایگزین"
                    };
                    EnrichWeekdayAndDateTime(item, pc);
                    if (!item.HasAlreadyEnded(iranNow)) found.Add(item);
                }
            }
            return found;
        }

        private static string GetManualImportPath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TimeHover");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "bargheman_imported.txt");
        }

        public static int ImportOutagesFromText(string rawText, DateTime iranNow)
        {
            List<OutageItem> parsed = ParseSmartOutageText(rawText, iranNow);
            if (parsed.Count == 0) return 0;
            try
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < parsed.Count; i++)
                {
                    OutageItem it = parsed[i];
                    sb.AppendFormat("{0}|{1}|{2}|{3}|{4}",
                        (it.OutageDate ?? string.Empty).Replace("|", ""),
                        (it.StartTime ?? string.Empty).Replace("|", ""),
                        (it.StopTime ?? string.Empty).Replace("|", ""),
                        (it.Reason ?? string.Empty).Replace("|", ""),
                        (it.Address ?? string.Empty).Replace("|", ""));
                    sb.AppendLine();
                }
                File.WriteAllText(GetManualImportPath(), sb.ToString(), Encoding.UTF8);
            }
            catch { }
            return parsed.Count;
        }

        private static List<OutageItem> LoadManualImportedOutages(DateTime iranNow)
        {
            List<OutageItem> list = new List<OutageItem>();
            try
            {
                string path = GetManualImportPath();
                if (!File.Exists(path)) return list;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                PersianCalendar pc = new PersianCalendar();
                for (int i = 0; i < lines.Length; i++)
                {
                    string[] p = lines[i].Split('|');
                    if (p.Length < 3) continue;
                    OutageItem it = new OutageItem
                    {
                        OutageDate = p[0],
                        StartTime = p[1],
                        StopTime = p[2],
                        Reason = (p.Length > 3) ? p[3] : string.Empty,
                        Address = (p.Length > 4) ? p[4] : string.Empty
                    };
                    EnrichWeekdayAndDateTime(it, pc);
                    if (!it.HasAlreadyEnded(iranNow)) list.Add(it);
                }
            }
            catch { }
            return list;
        }

        private static void MergeImportedOutages(List<OutageItem> target, DateTime iranNow)
        {
            List<OutageItem> imported = LoadManualImportedOutages(iranNow);
            if (imported.Count == 0) return;
            HashSet<string> existing = new HashSet<string>();
            for (int i = 0; i < target.Count; i++)
            {
                existing.Add(ToAsciiDigits(target[i].OutageDate) + "|" + ToAsciiDigits(target[i].StartTime));
            }
            for (int i = 0; i < imported.Count; i++)
            {
                string k = ToAsciiDigits(imported[i].OutageDate) + "|" + ToAsciiDigits(imported[i].StartTime);
                if (!existing.Contains(k))
                {
                    existing.Add(k);
                    target.Add(imported[i]);
                }
            }
            target.Sort(delegate (OutageItem a, OutageItem b)
            {
                DateTime da = a.StartDateTimeIran.HasValue ? a.StartDateTimeIran.Value : DateTime.MaxValue;
                DateTime db = b.StartDateTimeIran.HasValue ? b.StartDateTimeIran.Value : DateTime.MaxValue;
                return da.CompareTo(db);
            });
        }

        public async Task<string> RunDiagnosticsAsync(string billId, string bearerToken, DateTime iranToday, RouteMode mode)
        {
            StringBuilder sb = new StringBuilder();
            string cleanBill = ToAsciiDigits((billId ?? string.Empty).Trim());
            string cleanTok = ExtractSmartToken(bearerToken);
            sb.AppendLine("شناسه قبض: " + (cleanBill.Length >= 10 ? "معتبر ✓" : "ناقص ✗"));
            JwtTokenInfo info = InspectJwtToken(cleanTok);
            sb.AppendLine("وضعیت توکن: " + info.SummaryFa);

            BargheManSnapshot snap = await RefreshAsync(cleanBill, cleanTok, iranToday, mode).ConfigureAwait(false);
            sb.AppendLine("نتیجه استعلام زنده: " + snap.Message);
            if (!string.IsNullOrEmpty(snap.DiagnosticDetail)) sb.AppendLine("جزئیات فنی: " + snap.DiagnosticDetail);
            return sb.ToString().TrimEnd();
        }

        private static void ApplyBargheManHeaders(HttpRequestMessage req)
        {
            req.Headers.TryAddWithoutValidation("Accept", "application/json, text/plain, */*");
            req.Headers.TryAddWithoutValidation("Accept-Language", "fa-IR,fa;q=0.9,en-US;q=0.8,en;q=0.7");
            req.Headers.TryAddWithoutValidation("Origin", "https://bargheman.com");
            req.Headers.TryAddWithoutValidation("Referer", "https://bargheman.com/");
        }

        private static RouteMode[] BuildDirectFirstAttempts(RouteMode preferred)
        {
            // Direct MUST come first for Iranian saapa.ir servers so v2rayN doesn't cause 403 WAF rejections
            if (preferred == RouteMode.Proxy) return new RouteMode[] { RouteMode.Proxy, RouteMode.Direct, RouteMode.System };
            return new RouteMode[] { RouteMode.Direct, RouteMode.System, RouteMode.Proxy };
        }

        private static bool IsJsonErrorResponse(string body)
        {
            if (string.IsNullOrEmpty(body)) return false;
            return Regex.IsMatch(body, "\"(?:isSuccess|success|ok)\"\\s*:\\s*false", RegexOptions.IgnoreCase) ||
                   Regex.IsMatch(body, "\"status\"\\s*:\\s*(?:400|401|403|429|500)");
        }

        private static string ExtractTokenFromHttpResponse(HttpResponseMessage resp, string body)
        {
            string tok = ExtractTokenFromResponse(body);
            if (!string.IsNullOrEmpty(tok)) return tok;

            try
            {
                IEnumerable<string> vals;
                if (resp.Headers.TryGetValues("Authorization", out vals))
                {
                    foreach (string v in vals)
                    {
                        string t = ExtractSmartToken(v);
                        if (t.Length > 20) return t;
                    }
                }
                if (resp.Headers.TryGetValues("Set-Cookie", out vals))
                {
                    foreach (string v in vals)
                    {
                        string t = ExtractSmartToken(v);
                        if (t.StartsWith("eyJ", StringComparison.Ordinal)) return t;
                    }
                }
            }
            catch { }

            return string.Empty;
        }

        private static string ExtractTokenFromResponse(string json)
        {
            if (string.IsNullOrEmpty(json)) return string.Empty;
            string[] keys = new string[] { "access_token", "accessToken", "token", "jwt", "Token", "AccessToken", "id_token" };
            for (int i = 0; i < keys.Length; i++)
            {
                Match m = Regex.Match(json, "\"" + keys[i] + "\"\\s*:\\s*\"([^\"]{20,})\"");
                if (m.Success) return ExtractSmartToken(m.Groups[1].Value);
            }
            Match jwt = Regex.Match(json, "eyJ[A-Za-z0-9_\\-]{8,}\\.[A-Za-z0-9_\\-]{8,}\\.[A-Za-z0-9_\\-]{8,}");
            return jwt.Success ? jwt.Value : string.Empty;
        }

        private static string GetCachePath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TimeHover");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "bargheman_cache.txt");
        }

        private static void SaveOfflineCache(string billId, List<OutageItem> items, DateTime savedUtc)
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendFormat("#META|{0}|{1}", (billId ?? string.Empty).Replace("|", ""), savedUtc.Ticks.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine();
                for (int i = 0; i < items.Count; i++)
                {
                    OutageItem it = items[i];
                    sb.AppendFormat("{0}|{1}|{2}|{3}|{4}",
                        (it.OutageDate ?? string.Empty).Replace("|", ""),
                        (it.StartTime ?? string.Empty).Replace("|", ""),
                        (it.StopTime ?? string.Empty).Replace("|", ""),
                        (it.Reason ?? string.Empty).Replace("|", ""),
                        (it.Address ?? string.Empty).Replace("|", ""));
                    sb.AppendLine();
                }
                File.WriteAllText(GetCachePath(), sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        private static void TryLoadOfflineCache(BargheManSnapshot snap, string expectedBillId, DateTime iranNow)
        {
            try
            {
                string path = GetCachePath();
                if (!File.Exists(path)) return;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                PersianCalendar pc = new PersianCalendar();
                int startIdx = 0;

                if (lines.Length > 0 && lines[0].StartsWith("#META|", StringComparison.Ordinal))
                {
                    string[] meta = lines[0].Split('|');
                    if (meta.Length >= 2 && !string.IsNullOrEmpty(expectedBillId) &&
                        !string.Equals(meta[1], expectedBillId, StringComparison.Ordinal))
                    {
                        // Cache belongs to a different Bill ID — ignore to prevent wrong outages
                        return;
                    }
                    long ticks;
                    if (meta.Length >= 3 && long.TryParse(meta[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out ticks))
                    {
                        snap.LastUpdatedUtc = new DateTime(ticks, DateTimeKind.Utc);
                    }
                    startIdx = 1;
                }

                for (int i = startIdx; i < lines.Length; i++)
                {
                    string[] p = lines[i].Split('|');
                    if (p.Length < 3) continue;
                    OutageItem it = new OutageItem
                    {
                        OutageDate = p[0],
                        StartTime = p[1],
                        StopTime = p[2],
                        Reason = (p.Length > 3) ? p[3] : string.Empty,
                        Address = (p.Length > 4) ? p[4] : string.Empty
                    };
                    EnrichWeekdayAndDateTime(it, pc);
                    if (!it.HasAlreadyEnded(iranNow))
                    {
                        snap.Outages.Add(it);
                    }
                }
                if (snap.Outages.Count > 0) snap.IsFromOfflineCache = true;
            }
            catch { }
        }

        private static void ParseBillsList(string json, List<BargheManBillInfo> target)
        {
            if (string.IsNullOrEmpty(json)) return;
            HashSet<string> seen = new HashSet<string>();
            MatchCollection objects = Regex.Matches(json, "\\{([^\\{\\}]*)\\}", RegexOptions.Singleline);
            foreach (Match obj in objects)
            {
                string chunk = obj.Groups[1].Value;
                string billId = ExtractAnyJsonField(chunk, "bill_id", "billId", "BillId", "billNumber", "bill_identifier");
                billId = ToAsciiDigits(billId);
                if (billId.Length < 10 || seen.Contains(billId)) continue;
                seen.Add(billId);

                string owner = DecodeUnicode(ExtractAnyJsonField(chunk, "fullname", "full_name", "owner_name", "ownerName", "subscriber_name", "title", "name"));
                string addr = DecodeUnicode(ExtractAnyJsonField(chunk, "address", "bill_address", "outage_address"));
                target.Add(new BargheManBillInfo { BillId = billId, OwnerName = owner, Address = addr });
            }
        }

        private static void ParseOutages(string json, List<OutageItem> target, DateTime iranNow)
        {
            if (string.IsNullOrEmpty(json)) return;
            Match dataMatch = Regex.Match(json, "\"(?:data|result|items|outages)\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            string scope = dataMatch.Success ? dataMatch.Groups[1].Value : json;

            MatchCollection objects = Regex.Matches(scope, "\\{([^\\{\\}]*)\\}", RegexOptions.Singleline);
            PersianCalendar pc = new PersianCalendar();
            HashSet<string> dedup = new HashSet<string>();
            List<OutageItem> parsed = new List<OutageItem>();

            foreach (Match obj in objects)
            {
                string chunk = obj.Groups[1].Value;
                string date = DecodeUnicode(ExtractAnyJsonField(chunk, "outage_date", "outageDate", "date", "reg_date"));
                string start = DecodeUnicode(ExtractAnyJsonField(chunk, "outage_start_time", "outageStartTime", "start_time", "startTime", "from_time"));
                string stop = DecodeUnicode(ExtractAnyJsonField(chunk, "outage_stop_time", "outageStopTime", "stop_time", "end_time", "endTime", "to_time"));
                string reason = DecodeUnicode(ExtractAnyJsonField(chunk, "reason_outage", "reasonOutage", "reason", "description"));
                string address = DecodeUnicode(ExtractAnyJsonField(chunk, "outage_address", "outageAddress", "address"));

                if (!string.IsNullOrEmpty(start) || !string.IsNullOrEmpty(date))
                {
                    string key = ToAsciiDigits(date) + "|" + ToAsciiDigits(start) + "|" + ToAsciiDigits(stop);
                    if (dedup.Contains(key)) continue;
                    dedup.Add(key);

                    OutageItem item = new OutageItem { OutageDate = date, StartTime = start, StopTime = stop, Reason = reason, Address = address };
                    EnrichWeekdayAndDateTime(item, pc);
                    if (!item.HasAlreadyEnded(iranNow))
                    {
                        parsed.Add(item);
                    }
                }
            }

            // Sort chronologically so the nearest upcoming outage is always first
            parsed.Sort(delegate (OutageItem a, OutageItem b)
            {
                DateTime da = a.StartDateTimeIran.HasValue ? a.StartDateTimeIran.Value : DateTime.MaxValue;
                DateTime db = b.StartDateTimeIran.HasValue ? b.StartDateTimeIran.Value : DateTime.MaxValue;
                return da.CompareTo(db);
            });

            for (int i = 0; i < parsed.Count && i < 8; i++)
            {
                target.Add(parsed[i]);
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

                int startH = 0, startM = 0;
                Match tm = Regex.Match(ToAsciiDigits(item.StartTime), @"(\d{1,2}):(\d{1,2})");
                if (tm.Success)
                {
                    startH = int.Parse(tm.Groups[1].Value, CultureInfo.InvariantCulture);
                    startM = int.Parse(tm.Groups[2].Value, CultureInfo.InvariantCulture);
                }

                DateTime startDt = pc.ToDateTime(y, m, d, startH, startM, 0, 0);
                item.StartDateTimeIran = startDt;
                item.PersianWeekday = CalendarEngine.GetPersianWeekday(startDt.DayOfWeek);

                Match em = Regex.Match(ToAsciiDigits(item.StopTime), @"(\d{1,2}):(\d{1,2})");
                if (em.Success)
                {
                    int endH = int.Parse(em.Groups[1].Value, CultureInfo.InvariantCulture);
                    int endM = int.Parse(em.Groups[2].Value, CultureInfo.InvariantCulture);
                    DateTime endDt = pc.ToDateTime(y, m, d, endH, endM, 0, 0);
                    if (endDt <= startDt) endDt = endDt.AddDays(1);
                    item.EndDateTimeIran = endDt;
                }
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

        private static string ExtractAnyJsonField(string chunk, params string[] fieldNames)
        {
            for (int i = 0; i < fieldNames.Length; i++)
            {
                string val = ExtractJsonField(chunk, fieldNames[i]);
                if (!string.IsNullOrEmpty(val)) return val;
            }
            return string.Empty;
        }

        private static string ExtractJsonField(string chunk, string fieldName)
        {
            Match m = Regex.Match(chunk, "\"" + fieldName + "\"\\s*:\\s*\"([^\"]*)\"", RegexOptions.IgnoreCase);
            if (m.Success) return m.Groups[1].Value.Trim();
            Match mNum = Regex.Match(chunk, "\"" + fieldName + "\"\\s*:\\s*(\\d+)", RegexOptions.IgnoreCase);
            return mNum.Success ? mNum.Groups[1].Value.Trim() : string.Empty;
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
