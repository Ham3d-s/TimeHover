using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TimeHover
{
    public class ExchangeQuote
    {
        public string SourceName { get; set; }
        public double PriceToman { get; set; }
    }

    public class UsdtPriceSnapshot
    {
        public bool HasData { get; set; }
        public bool LastFetchSucceeded { get; set; }
        public double AverageToman { get; set; }
        public List<ExchangeQuote> Quotes { get; set; }
        public DateTime UpdatedAtUtc { get; set; }

        public UsdtPriceSnapshot()
        {
            Quotes = new List<ExchangeQuote>();
        }
    }

    public class UsdtPriceService
    {
        private readonly NetworkClientFactory _net;
        private UsdtPriceSnapshot _latest;

        public UsdtPriceSnapshot Latest
        {
            get { return _latest; }
        }

        public UsdtPriceService(NetworkClientFactory net)
        {
            _net = net;
            _latest = new UsdtPriceSnapshot();
        }

        public async Task<UsdtPriceSnapshot> RefreshAsync(RouteMode mode)
        {
            Task<ExchangeQuote> t1 = FetchNobitexAsync(mode);
            Task<ExchangeQuote> t2 = FetchWallexAsync(mode);
            Task<ExchangeQuote> t3 = FetchTabdealAsync(mode);
            Task<ExchangeQuote> t4 = FetchRamzinexAsync(mode);
            Task<ExchangeQuote> t5 = FetchBitpinAsync(mode);

            ExchangeQuote[] results = await Task.WhenAll(t1, t2, t3, t4, t5).ConfigureAwait(false);

            List<ExchangeQuote> valid = new List<ExchangeQuote>();
            for (int i = 0; i < results.Length; i++)
            {
                if (results[i] != null && results[i].PriceToman > 10000 && results[i].PriceToman < 5000000)
                {
                    valid.Add(results[i]);
                }
            }

            if (valid.Count >= 3)
            {
                List<double> sorted = new List<double>();
                for (int i = 0; i < valid.Count; i++) sorted.Add(valid[i].PriceToman);
                sorted.Sort();
                double median = sorted[sorted.Count / 2];

                List<ExchangeQuote> filtered = new List<ExchangeQuote>();
                for (int i = 0; i < valid.Count; i++)
                {
                    if (Math.Abs(valid[i].PriceToman - median) / median <= 0.15) filtered.Add(valid[i]);
                }
                if (filtered.Count > 0) valid = filtered;
            }

            UsdtPriceSnapshot snap = new UsdtPriceSnapshot { Quotes = valid };
            if (valid.Count > 0)
            {
                double sum = 0;
                for (int i = 0; i < valid.Count; i++) sum += valid[i].PriceToman;
                snap.AverageToman = Math.Round(sum / valid.Count, 0);
                snap.HasData = true;
                snap.LastFetchSucceeded = true;
                snap.UpdatedAtUtc = DateTime.UtcNow;
                _latest = snap;
            }
            else if (_latest != null)
            {
                _latest.LastFetchSucceeded = false;
            }

            return _latest;
        }

        private async Task<ExchangeQuote> FetchNobitexAsync(RouteMode mode)
        {
            string[] urls = new string[]
            {
                "https://apiv2.nobitex.ir/market/stats?srcCurrency=usdt&dstCurrency=rls",
                "https://api.nobitex.ir/market/stats?srcCurrency=usdt&dstCurrency=rls"
            };
            for (int i = 0; i < urls.Length; i++)
            {
                string json = await _net.GetStringWithRoutingAsync(urls[i], mode, 7, null).ConfigureAwait(false);
                if (string.IsNullOrEmpty(json)) continue;
                Match m = Regex.Match(json, "\"usdt-rls\"[\\s\\S]{0,400}?\"latest\"\\s*:\\s*\"?([0-9\\.]+)\"?", RegexOptions.IgnoreCase);
                double rial;
                if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out rial) && rial > 0)
                {
                    return new ExchangeQuote { SourceName = "نوبیتکس", PriceToman = Math.Round(rial / 10.0, 0) };
                }
            }
            return null;
        }

        private async Task<ExchangeQuote> FetchWallexAsync(RouteMode mode)
        {
            string json = await _net.GetStringWithRoutingAsync("https://api.wallex.ir/v1/markets", mode, 7, null).ConfigureAwait(false);
            if (string.IsNullOrEmpty(json)) return null;
            Match m = Regex.Match(json, "\"USDTTMN\"[\\s\\S]{0,900}?\"lastPrice\"\\s*:\\s*\"?([0-9\\.]+)\"?", RegexOptions.IgnoreCase);
            double toman;
            if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out toman) && toman > 0)
            {
                return new ExchangeQuote { SourceName = "والکس", PriceToman = Math.Round(toman, 0) };
            }
            return null;
        }

        private async Task<ExchangeQuote> FetchTabdealAsync(RouteMode mode)
        {
            string json = await _net.GetStringWithRoutingAsync("https://api.tabdeal.org/r/api/v1/trades?symbol=USDTIRT&limit=1", mode, 7, null).ConfigureAwait(false);
            if (string.IsNullOrEmpty(json)) return null;
            Match m = Regex.Match(json, "\"price\"\\s*:\\s*\"?([0-9\\.]+)\"?", RegexOptions.IgnoreCase);
            double toman;
            if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out toman) && toman > 0)
            {
                return new ExchangeQuote { SourceName = "تبدیل", PriceToman = Math.Round(toman, 0) };
            }
            return null;
        }

        private async Task<ExchangeQuote> FetchRamzinexAsync(RouteMode mode)
        {
            string json = await _net.GetStringWithRoutingAsync("https://publicapi.ramzinex.com/exchange/api/v1.0/exchange/pairs/11", mode, 7, null).ConfigureAwait(false);
            if (string.IsNullOrEmpty(json)) return null;
            Match m = Regex.Match(json, "\"buy\"\\s*:\\s*\"?([0-9\\.]+)\"?", RegexOptions.IgnoreCase);
            if (!m.Success) m = Regex.Match(json, "\"last_price\"\\s*:\\s*\"?([0-9\\.]+)\"?", RegexOptions.IgnoreCase);
            double rial;
            if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out rial) && rial > 0)
            {
                double toman = (rial > 500000) ? (rial / 10.0) : rial;
                return new ExchangeQuote { SourceName = "رمزینکس", PriceToman = Math.Round(toman, 0) };
            }
            return null;
        }

        private async Task<ExchangeQuote> FetchBitpinAsync(RouteMode mode)
        {
            string[] urls = new string[] { "https://api.bitpin.ir/v1/mkt/markets/", "https://api.bitpin.org/api/v1/mkt/tickers/" };
            for (int i = 0; i < urls.Length; i++)
            {
                string json = await _net.GetStringWithRoutingAsync(urls[i], mode, 7, null).ConfigureAwait(false);
                if (string.IsNullOrEmpty(json)) continue;
                Match m = Regex.Match(json, "\"USDT_IRT\"[\\s\\S]{0,600}?\"price\"\\s*:\\s*\"?([0-9\\.]+)\"?", RegexOptions.IgnoreCase);
                double toman;
                if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out toman) && toman > 0)
                {
                    return new ExchangeQuote { SourceName = "بیت‌پین", PriceToman = Math.Round(toman, 0) };
                }
            }
            return null;
        }

        public static string FormatToman(double amount)
        {
            string formatted = string.Format(CultureInfo.InvariantCulture, "{0:N0}", amount).Replace(",", "٬");
            return CalendarEngine.ToPersianDigits(formatted);
        }
    }
}
