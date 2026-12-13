using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace TimeHover
{
    public class AssetCatalogItem
    {
        public string Symbol { get; set; }
        public string NameFa { get; set; }
        public string NameEn { get; set; }
        public string Glyph { get; set; }
        public string AccentHex { get; set; }
        public string CoinGeckoId { get; set; }
        public bool IsFiat { get; set; }
        public bool SupportsBinanceWs { get; set; }
    }

    public class AssetSourceQuote
    {
        public string SourceName { get; set; }
        public double PriceUsd { get; set; }
        public double PriceToman { get; set; }
    }

    public class MarketAssetSnapshot
    {
        public string Symbol { get; set; }
        public string NameFa { get; set; }
        public string Glyph { get; set; }
        public string AccentHex { get; set; }
        public bool HasData { get; set; }
        public bool LastFetchSucceeded { get; set; }
        public bool IsLiveStreamTick { get; set; }
        public double PriceUsd { get; set; }
        public double PriceToman { get; set; }
        public bool HasChange24h { get; set; }
        public double Change24hPct { get; set; }
        public List<AssetSourceQuote> Quotes { get; set; }
        public List<double> Sparkline { get; set; }
        public DateTime UpdatedAtUtc { get; set; }

        public MarketAssetSnapshot()
        {
            Quotes = new List<AssetSourceQuote>();
            Sparkline = new List<double>();
        }
    }

    public class MarketBundleSnapshot
    {
        public Dictionary<string, MarketAssetSnapshot> Assets { get; set; }
        public double LiveUsdtToman { get; set; }
        public DateTime UpdatedAtUtc { get; set; }

        public MarketBundleSnapshot()
        {
            Assets = new Dictionary<string, MarketAssetSnapshot>(StringComparer.OrdinalIgnoreCase);
        }

        public MarketAssetSnapshot Get(string symbol)
        {
            MarketAssetSnapshot s;
            if (Assets.TryGetValue(symbol ?? "USDT", out s)) return s;
            return null;
        }
    }

    // Zero-API-key multi-asset market engine with 45+ searchable crypto & fiat assets, custom ticker support,
    // and an anti-ban hybrid live stream (Binance Public WebSocket + rate-limited round-robin REST with circuit breaker).
    public class MarketAssetsService : IDisposable
    {
        public static readonly AssetCatalogItem[] Catalog = new AssetCatalogItem[]
        {
            // Core Crypto & Telegram Ecosystem
            new AssetCatalogItem { Symbol = "USDT", NameFa = "تتر", NameEn = "Tether", Glyph = "₮", AccentHex = "#10B981", CoinGeckoId = "tether", IsFiat = false, SupportsBinanceWs = false },
            new AssetCatalogItem { Symbol = "BTC", NameFa = "بیت‌کوین", NameEn = "Bitcoin", Glyph = "₿", AccentHex = "#F59E0B", CoinGeckoId = "bitcoin", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "ETH", NameFa = "اتریوم", NameEn = "Ethereum", Glyph = "Ξ", AccentHex = "#A78BFA", CoinGeckoId = "ethereum", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "GRAM", NameFa = "گرام (تلگرام)", NameEn = "Gram", Glyph = "◈", AccentHex = "#38BDF8", CoinGeckoId = "gram-2", IsFiat = false, SupportsBinanceWs = false },
            new AssetCatalogItem { Symbol = "TON", NameFa = "تون‌کوین", NameEn = "Toncoin", Glyph = "💎", AccentHex = "#0EA5E9", CoinGeckoId = "the-open-network", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "SOL", NameFa = "سولانا", NameEn = "Solana", Glyph = "◎", AccentHex = "#14F195", CoinGeckoId = "solana", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "BNB", NameFa = "بایننس کوین", NameEn = "BNB", Glyph = "❖", AccentHex = "#F3BA2F", CoinGeckoId = "binancecoin", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "XRP", NameFa = "ریپل", NameEn = "Ripple", Glyph = "✕", AccentHex = "#60A5FA", CoinGeckoId = "ripple", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "DOGE", NameFa = "دوج‌کوین", NameEn = "Dogecoin", Glyph = "Ð", AccentHex = "#FBBF24", CoinGeckoId = "dogecoin", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "TRX", NameFa = "ترون", NameEn = "TRON", Glyph = "▲", AccentHex = "#FB7185", CoinGeckoId = "tron", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "ADA", NameFa = "کاردانو", NameEn = "Cardano", Glyph = "₳", AccentHex = "#3B82F6", CoinGeckoId = "cardano", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "LTC", NameFa = "لایت‌کوین", NameEn = "Litecoin", Glyph = "Ł", AccentHex = "#CBD5E1", CoinGeckoId = "litecoin", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "AVAX", NameFa = "آوالانچ", NameEn = "Avalanche", Glyph = "🔺", AccentHex = "#EF4444", CoinGeckoId = "avalanche-2", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "LINK", NameFa = "چین‌لینک", NameEn = "Chainlink", Glyph = "⬡", AccentHex = "#60A5FA", CoinGeckoId = "chainlink", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "SHIB", NameFa = "شیبا اینو", NameEn = "Shiba Inu", Glyph = "🐕", AccentHex = "#FB923C", CoinGeckoId = "shiba-inu", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "DOT", NameFa = "پولکادات", NameEn = "Polkadot", Glyph = "●", AccentHex = "#EC4899", CoinGeckoId = "polkadot", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "POL", NameFa = "پالیگان", NameEn = "Polygon", Glyph = "⬣", AccentHex = "#8B5CF6", CoinGeckoId = "polygon-ecosystem-token", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "NOT", NameFa = "نات‌کوین", NameEn = "Notcoin", Glyph = "▽", AccentHex = "#E2E8F0", CoinGeckoId = "notcoin", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "DOGS", NameFa = "داگز", NameEn = "DOGS", Glyph = "🐾", AccentHex = "#94A3B8", CoinGeckoId = "dogs-2", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "HMSTR", NameFa = "همستر کامبت", NameEn = "Hamster", Glyph = "🐹", AccentHex = "#F59E0B", CoinGeckoId = "hamster-kombat", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "PEPE", NameFa = "پپه", NameEn = "Pepe", Glyph = "🐸", AccentHex = "#22C55E", CoinGeckoId = "pepe", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "SUI", NameFa = "سویی", NameEn = "Sui", Glyph = "💧", AccentHex = "#38BDF8", CoinGeckoId = "sui", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "ARB", NameFa = "آربیتروم", NameEn = "Arbitrum", Glyph = "◈", AccentHex = "#60A5FA", CoinGeckoId = "arbitrum", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "OP", NameFa = "اپتیمیزم", NameEn = "Optimism", Glyph = "◉", AccentHex = "#F43F5E", CoinGeckoId = "optimism", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "NEAR", NameFa = "نیر پروتکل", NameEn = "NEAR", Glyph = "⋈", AccentHex = "#34D399", CoinGeckoId = "near", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "ATOM", NameFa = "کازماس", NameEn = "Cosmos", Glyph = "⚛", AccentHex = "#818CF8", CoinGeckoId = "cosmos", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "UNI", NameFa = "یونی‌سواپ", NameEn = "Uniswap", Glyph = "🦄", AccentHex = "#F472B6", CoinGeckoId = "uniswap", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "XLM", NameFa = "استلار", NameEn = "Stellar", Glyph = "✦", AccentHex = "#93C5FD", CoinGeckoId = "stellar", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "XMR", NameFa = "مونرو", NameEn = "Monero", Glyph = "ɱ", AccentHex = "#F97316", CoinGeckoId = "monero", IsFiat = false, SupportsBinanceWs = false },
            new AssetCatalogItem { Symbol = "BCH", NameFa = "بیت‌کوین کش", NameEn = "Bitcoin Cash", Glyph = "Ƀ", AccentHex = "#22C55E", CoinGeckoId = "bitcoin-cash", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "ETC", NameFa = "اتریوم کلاسیک", NameEn = "Ethereum Classic", Glyph = "Ξ", AccentHex = "#34D399", CoinGeckoId = "ethereum-classic", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "FIL", NameFa = "فایل‌کوین", NameEn = "Filecoin", Glyph = "⨎", AccentHex = "#38BDF8", CoinGeckoId = "filecoin", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "APT", NameFa = "اپتوس", NameEn = "Aptos", Glyph = "◈", AccentHex = "#E2E8F0", CoinGeckoId = "aptos", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "ICP", NameFa = "اینترنت کامپیوتر", NameEn = "ICP", Glyph = "∞", AccentHex = "#A78BFA", CoinGeckoId = "internet-computer", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "RENDER", NameFa = "رندر", NameEn = "Render", Glyph = "◎", AccentHex = "#FB7185", CoinGeckoId = "render-token", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "FET", NameFa = "فچ (هوش مصنوعی)", NameEn = "Fetch.ai", Glyph = "⚡", AccentHex = "#38BDF8", CoinGeckoId = "fetch-ai", IsFiat = false, SupportsBinanceWs = true },
            new AssetCatalogItem { Symbol = "PAXG", NameFa = "طلای جهانی (انس)", NameEn = "PAX Gold", Glyph = "🪙", AccentHex = "#FBBF24", CoinGeckoId = "pax-gold", IsFiat = false, SupportsBinanceWs = true },
            // Fiat Currencies (via Open FX + USDT Toman)
            new AssetCatalogItem { Symbol = "EUR", NameFa = "یورو", NameEn = "Euro", Glyph = "€", AccentHex = "#38BDF8", CoinGeckoId = "", IsFiat = true, SupportsBinanceWs = false },
            new AssetCatalogItem { Symbol = "GBP", NameFa = "پوند انگلیس", NameEn = "British Pound", Glyph = "£", AccentHex = "#A78BFA", CoinGeckoId = "", IsFiat = true, SupportsBinanceWs = false },
            new AssetCatalogItem { Symbol = "AED", NameFa = "درهم امارات", NameEn = "UAE Dirham", Glyph = "د.إ", AccentHex = "#34D399", CoinGeckoId = "", IsFiat = true, SupportsBinanceWs = false },
            new AssetCatalogItem { Symbol = "TRY", NameFa = "لیر ترکیه", NameEn = "Turkish Lira", Glyph = "₺", AccentHex = "#FB7185", CoinGeckoId = "", IsFiat = true, SupportsBinanceWs = false },
            new AssetCatalogItem { Symbol = "CAD", NameFa = "دلار کانادا", NameEn = "Canadian Dollar", Glyph = "C$", AccentHex = "#F87171", CoinGeckoId = "", IsFiat = true, SupportsBinanceWs = false },
            new AssetCatalogItem { Symbol = "AUD", NameFa = "دلار استرالیا", NameEn = "Australian Dollar", Glyph = "A$", AccentHex = "#60A5FA", CoinGeckoId = "", IsFiat = true, SupportsBinanceWs = false },
            new AssetCatalogItem { Symbol = "CHF", NameFa = "فرانک سوئیس", NameEn = "Swiss Franc", Glyph = "₣", AccentHex = "#F43F5E", CoinGeckoId = "", IsFiat = true, SupportsBinanceWs = false },
            new AssetCatalogItem { Symbol = "CNY", NameFa = "یوان چین", NameEn = "Chinese Yuan", Glyph = "¥", AccentHex = "#F59E0B", CoinGeckoId = "", IsFiat = true, SupportsBinanceWs = false }
        };

        private static readonly Dictionary<string, AssetCatalogItem> CatalogMap = BuildCatalogMap();

        private static Dictionary<string, AssetCatalogItem> BuildCatalogMap()
        {
            Dictionary<string, AssetCatalogItem> d = new Dictionary<string, AssetCatalogItem>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Catalog.Length; i++) d[Catalog[i].Symbol] = Catalog[i];
            return d;
        }

        private readonly NetworkClientFactory _net;
        private readonly UsdtPriceService _usdtService;
        private readonly Dictionary<string, List<double>> _sparkHistory;
        private readonly Dictionary<string, double> _fiatUsdRates;
        private readonly Dictionary<string, DateTime> _sourceCooldownUntilUtc;
        private DateTime _fiatLastUpdatedUtc;
        private MarketBundleSnapshot _latest;

        // Hybrid Safe Live Stream state
        private CancellationTokenSource _liveCts;
        private string _liveSymbol;
        private int _liveIntervalSec;
        private int _rrSourceIndex;

        public MarketBundleSnapshot Latest
        {
            get { return _latest; }
        }

        public MarketAssetsService(NetworkClientFactory net, UsdtPriceService usdtService)
        {
            _net = net;
            _usdtService = usdtService;
            _sparkHistory = new Dictionary<string, List<double>>(StringComparer.OrdinalIgnoreCase);
            _fiatUsdRates = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            _sourceCooldownUntilUtc = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            _latest = new MarketBundleSnapshot();
            LoadSparklineCache();
        }

        public static AssetCatalogItem FindCatalogItem(string sym)
        {
            AssetCatalogItem item;
            if (!string.IsNullOrEmpty(sym) && CatalogMap.TryGetValue(sym.Trim(), out item)) return item;
            return null;
        }

        public static string GetNameFa(string sym)
        {
            AssetCatalogItem it = FindCatalogItem(sym);
            if (it != null) return it.NameFa;
            return (sym ?? string.Empty).ToUpperInvariant();
        }

        public static string GetGlyph(string sym)
        {
            AssetCatalogItem it = FindCatalogItem(sym);
            if (it != null) return it.Glyph;
            string s = (sym ?? string.Empty).Trim().ToUpperInvariant();
            return s.Length > 0 ? s.Substring(0, 1) : "●";
        }

        public static string GetAccentHex(string sym)
        {
            AssetCatalogItem it = FindCatalogItem(sym);
            if (it != null) return it.AccentHex;
            return "#34D399";
        }

        public static bool IsFiatSymbol(string sym)
        {
            AssetCatalogItem it = FindCatalogItem(sym);
            return it != null && it.IsFiat;
        }

        // Starts an anti-ban hybrid live stream for the currently displayed asset:
        // - Crypto with Binance WS support: uses zero-rate-limit WebSocket push (data-stream.binance.vision), throttled to intervalSec.
        // - USDT / GRAM / Fiat / Proxy fallback: uses safe single-source round-robin with per-source 15s cooldown & 60s circuit breaker.
        public void StartOrUpdateLiveStream(string symbol, int intervalSeconds, RouteMode routeMode, Action<MarketAssetSnapshot> onTick)
        {
            string sym = (symbol ?? "USDT").Trim().ToUpperInvariant();
            if (intervalSeconds <= 0)
            {
                StopLiveStream();
                return;
            }
            if (intervalSeconds < 1) intervalSeconds = 1;

            if (_liveCts != null && !_liveCts.IsCancellationRequested &&
                string.Equals(_liveSymbol, sym, StringComparison.OrdinalIgnoreCase) &&
                _liveIntervalSec == intervalSeconds)
            {
                return;
            }

            StopLiveStream();
            _liveSymbol = sym;
            _liveIntervalSec = intervalSeconds;
            _liveCts = new CancellationTokenSource();
            CancellationToken ct = _liveCts.Token;

            Task.Run(async delegate
            {
                await RunLiveStreamLoopAsync(sym, intervalSeconds, routeMode, onTick, ct).ConfigureAwait(false);
            });
        }

        public void StopLiveStream()
        {
            try
            {
                if (_liveCts != null)
                {
                    _liveCts.Cancel();
                    _liveCts.Dispose();
                    _liveCts = null;
                }
            }
            catch { }
        }

        private async Task RunLiveStreamLoopAsync(string sym, int intervalSec, RouteMode routeMode, Action<MarketAssetSnapshot> onTick, CancellationToken ct)
        {
            AssetCatalogItem cat = FindCatalogItem(sym);
            bool tryWs = (cat == null ? (sym != "USDT" && sym != "GRAM") : cat.SupportsBinanceWs) && (routeMode != RouteMode.Proxy);

            if (tryWs)
            {
                bool wsRan = await TryBinanceWebSocketStreamAsync(sym, intervalSec, onTick, ct).ConfigureAwait(false);
                if (ct.IsCancellationRequested) return;
                if (wsRan) return;
            }

            // Safe anti-ban REST fallback: enforces minimum 15s cooldown per individual source via round-robin rotation!
            int safeDelayMs = Math.Max(intervalSec * 1000, (sym == "USDT" || IsFiatSymbol(sym)) ? 6000 : 3000);
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(safeDelayMs, ct).ConfigureAwait(false);
                    if (ct.IsCancellationRequested) break;

                    MarketAssetSnapshot tickSnap = await FetchSingleSafeTickAsync(sym, routeMode).ConfigureAwait(false);
                    if (tickSnap != null && tickSnap.HasData && !ct.IsCancellationRequested && onTick != null)
                    {
                        onTick(tickSnap);
                    }
                }
                catch (OperationCanceledException) { break; }
                catch { }
            }
        }

        private async Task<bool> TryBinanceWebSocketStreamAsync(string sym, int intervalSec, Action<MarketAssetSnapshot> onTick, CancellationToken ct)
        {
            string lowerPair = sym.ToLowerInvariant() + "usdt";
            string[] wsUrls = new string[]
            {
                "wss://data-stream.binance.vision/ws/" + lowerPair + "@miniTicker",
                "wss://stream.binance.com:9443/ws/" + lowerPair + "@miniTicker"
            };

            DateTime lastEmitUtc = DateTime.MinValue;
            byte[] buf = new byte[4096];

            for (int u = 0; u < wsUrls.Length && !ct.IsCancellationRequested; u++)
            {
                try
                {
                    using (ClientWebSocket ws = new ClientWebSocket())
                    {
                        ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);
                        using (CancellationTokenSource connCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                        {
                            connCts.CancelAfter(6000);
                            await ws.ConnectAsync(new Uri(wsUrls[u]), connCts.Token).ConfigureAwait(false);
                        }

                        while (ws.State == WebSocketState.Open && !ct.IsCancellationRequested)
                        {
                            WebSocketReceiveResult res = await ws.ReceiveAsync(new ArraySegment<byte>(buf), ct).ConfigureAwait(false);
                            if (res.MessageType == WebSocketMessageType.Close) break;
                            if (res.Count <= 0) continue;

                            DateTime now = DateTime.UtcNow;
                            if ((now - lastEmitUtc).TotalMilliseconds < Math.Max(900, intervalSec * 1000 - 80)) continue;

                            string msg = Encoding.UTF8.GetString(buf, 0, res.Count);
                            double closePrice = ExtractDouble(msg, "\"c\"\\s*:\\s*\"([0-9\\.]+)\"");
                            double openPrice = ExtractDouble(msg, "\"o\"\\s*:\\s*\"([0-9\\.]+)\"");
                            if (closePrice <= 0) continue;

                            lastEmitUtc = now;
                            MarketAssetSnapshot snap = BuildLiveTickSnapshot(sym, closePrice, openPrice > 0 ? ((closePrice - openPrice) / openPrice * 100.0) : double.NaN);
                            if (snap != null && onTick != null && !ct.IsCancellationRequested)
                            {
                                onTick(snap);
                            }
                        }
                        if (ct.IsCancellationRequested) return true;
                    }
                }
                catch
                {
                    if (ct.IsCancellationRequested) return true;
                }
            }
            return false;
        }

        private MarketAssetSnapshot BuildLiveTickSnapshot(string sym, double priceUsd, double change24h)
        {
            double usdtToman = (_latest != null) ? _latest.LiveUsdtToman : 0;
            MarketAssetSnapshot existing = (_latest != null) ? _latest.Get(sym) : null;
            MarketAssetSnapshot snap = new MarketAssetSnapshot
            {
                Symbol = sym,
                NameFa = GetNameFa(sym),
                Glyph = GetGlyph(sym),
                AccentHex = GetAccentHex(sym),
                HasData = true,
                LastFetchSucceeded = true,
                IsLiveStreamTick = true,
                PriceUsd = priceUsd,
                PriceToman = (usdtToman > 1000) ? (priceUsd * usdtToman) : 0,
                HasChange24h = !double.IsNaN(change24h),
                Change24hPct = double.IsNaN(change24h) ? (existing != null ? existing.Change24hPct : 0) : change24h,
                UpdatedAtUtc = DateTime.UtcNow
            };
            if (existing != null && existing.Quotes != null)
            {
                snap.Quotes = new List<AssetSourceQuote>(existing.Quotes);
            }
            RecordSparkPoint(sym, priceUsd);
            snap.Sparkline = new List<double>(GetSparkList(sym));
            if (_latest != null) _latest.Assets[sym] = snap;
            return snap;
        }

        private bool IsSourceOnCooldown(string sourceKey)
        {
            lock (_sourceCooldownUntilUtc)
            {
                DateTime until;
                if (_sourceCooldownUntilUtc.TryGetValue(sourceKey, out until))
                {
                    return DateTime.UtcNow < until;
                }
                return false;
            }
        }

        private void MarkSourceUsed(string sourceKey, int cooldownSeconds)
        {
            lock (_sourceCooldownUntilUtc)
            {
                _sourceCooldownUntilUtc[sourceKey] = DateTime.UtcNow.AddSeconds(cooldownSeconds);
            }
        }

        // Safe single-source round-robin tick with strict per-source cooldown so NO exchange ever rate-limits or bans the user
        private async Task<MarketAssetSnapshot> FetchSingleSafeTickAsync(string sym, RouteMode routeMode)
        {
            if (sym == "USDT")
            {
                if (IsSourceOnCooldown("USDT_POLL")) return null;
                MarkSourceUsed("USDT_POLL", 15);
                UsdtPriceSnapshot usdt = await _usdtService.RefreshAsync(routeMode).ConfigureAwait(false);
                if (usdt == null || !usdt.HasData) { MarkSourceUsed("USDT_POLL", 45); return null; }
                MarketAssetSnapshot snap = BuildUsdtAsset(usdt, usdt.AverageToman);
                snap.IsLiveStreamTick = true;
                if (_latest != null)
                {
                    _latest.LiveUsdtToman = usdt.AverageToman;
                    _latest.Assets["USDT"] = snap;
                }
                return snap;
            }

            if (IsFiatSymbol(sym))
            {
                if (IsSourceOnCooldown("FIAT_FX")) return null;
                MarkSourceUsed("FIAT_FX", 60);
                return await RefreshFiatAssetAsync(sym, _latest != null ? _latest.LiveUsdtToman : 0, routeMode).ConfigureAwait(false);
            }

            // Round-robin across 5 independent public crypto endpoints (each gets >=15s cooldown -> 1 tick every ~3s with zero ban risk!)
            string[] sources = (sym == "GRAM")
                ? new string[] { "MEXC", "Bitget", "Gate.io", "STON.fi" }
                : new string[] { "Binance", "KuCoin", "OKX", "Bybit", "Gate.io" };

            for (int attempt = 0; attempt < sources.Length; attempt++)
            {
                int idx = (_rrSourceIndex++) % sources.Length;
                string src = sources[idx];
                string key = src + ":" + sym;
                if (IsSourceOnCooldown(key)) continue;

                MarkSourceUsed(key, 15);
                AssetProbe p = null;
                try
                {
                    if (src == "Binance") p = await ProbeBinanceAsync(sym + "USDT", src, routeMode).ConfigureAwait(false);
                    else if (src == "KuCoin") p = await ProbeKuCoinAsync(sym + "-USDT", src, routeMode).ConfigureAwait(false);
                    else if (src == "OKX") p = await ProbeOkxAsync(sym + "-USDT", src, routeMode).ConfigureAwait(false);
                    else if (src == "Bybit") p = await ProbeBybitAsync(sym + "USDT", src, routeMode).ConfigureAwait(false);
                    else if (src == "Gate.io") p = await ProbeGateIoAsync(sym + "_USDT", src, routeMode).ConfigureAwait(false);
                    else if (src == "MEXC") p = await ProbeMexcAsync(sym + "USDT", src, routeMode).ConfigureAwait(false);
                    else if (src == "Bitget") p = await ProbeBitgetAsync(sym + "USDT", src, routeMode).ConfigureAwait(false);
                    else if (src == "STON.fi") p = await ProbeStonFiGramAsync(src, routeMode).ConfigureAwait(false);
                }
                catch { }

                if (p != null && p.PriceUsd > 0)
                {
                    return BuildLiveTickSnapshot(sym, p.PriceUsd, p.HasChange ? p.Change24h : double.NaN);
                }
                else
                {
                    // Circuit breaker: cool down failing/rate-limited source for 60s
                    MarkSourceUsed(key, 60);
                }
            }
            return null;
        }

        public async Task<MarketBundleSnapshot> RefreshAllAsync(List<string> enabledSymbols, RouteMode routeMode)
        {
            MarketBundleSnapshot bundle = new MarketBundleSnapshot { UpdatedAtUtc = DateTime.UtcNow };

            // 1. Always refresh 5-exchange USDT first (provides the Toman bridge rate for all global crypto & fiat assets)
            UsdtPriceSnapshot usdtSnap = await _usdtService.RefreshAsync(routeMode).ConfigureAwait(false);
            double usdtToman = (usdtSnap != null && usdtSnap.HasData) ? usdtSnap.AverageToman : _latest.LiveUsdtToman;
            bundle.LiveUsdtToman = usdtToman;

            MarketAssetSnapshot usdtAsset = BuildUsdtAsset(usdtSnap, usdtToman);
            bundle.Assets["USDT"] = usdtAsset;

            // 2. Fetch fiat cross-rates once if any fiat currency is enabled
            bool needFiat = false;
            for (int i = 0; i < enabledSymbols.Count; i++)
            {
                if (IsFiatSymbol(enabledSymbols[i])) { needFiat = true; break; }
            }
            if (needFiat)
            {
                await EnsureFiatRatesAsync(routeMode).ConfigureAwait(false);
            }

            // 3. Fetch all other enabled assets concurrently
            List<Task<MarketAssetSnapshot>> tasks = new List<Task<MarketAssetSnapshot>>();
            for (int i = 0; i < enabledSymbols.Count; i++)
            {
                string sym = (enabledSymbols[i] ?? string.Empty).Trim().ToUpperInvariant();
                if (string.IsNullOrEmpty(sym) || sym == "USDT") continue;
                if (IsFiatSymbol(sym))
                {
                    tasks.Add(RefreshFiatAssetAsync(sym, usdtToman, routeMode));
                }
                else
                {
                    tasks.Add(RefreshCryptoAssetAsync(sym, usdtToman, routeMode));
                }
            }

            if (tasks.Count > 0)
            {
                MarketAssetSnapshot[] results = await Task.WhenAll(tasks).ConfigureAwait(false);
                for (int i = 0; i < results.Length; i++)
                {
                    if (results[i] != null) bundle.Assets[results[i].Symbol] = results[i];
                }
            }

            SaveSparklineCache();
            _latest = bundle;
            return bundle;
        }

        private async Task EnsureFiatRatesAsync(RouteMode routeMode)
        {
            if (_fiatUsdRates.Count > 0 && (DateTime.UtcNow - _fiatLastUpdatedUtc).TotalMinutes < 15) return;
            string[] urls = new string[]
            {
                "https://open.er-api.com/v6/latest/USD",
                "https://api.exchangerate-api.com/v4/latest/USD"
            };
            for (int i = 0; i < urls.Length; i++)
            {
                string body = await _net.GetStringWithRoutingAsync(urls[i], routeMode, 7, null).ConfigureAwait(false);
                if (string.IsNullOrEmpty(body) || body.IndexOf("\"EUR\"") < 0) continue;
                MatchCollection matches = Regex.Matches(body, "\"([A-Z]{3})\"\\s*:\\s*([0-9\\.]+)");
                if (matches.Count > 10)
                {
                    lock (_fiatUsdRates)
                    {
                        foreach (Match m in matches)
                        {
                            double rate;
                            if (double.TryParse(m.Groups[2].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out rate) && rate > 0)
                            {
                                _fiatUsdRates[m.Groups[1].Value] = rate;
                            }
                        }
                        _fiatLastUpdatedUtc = DateTime.UtcNow;
                    }
                    return;
                }
            }
        }

        private async Task<MarketAssetSnapshot> RefreshFiatAssetAsync(string sym, double usdtToman, RouteMode routeMode)
        {
            await EnsureFiatRatesAsync(routeMode).ConfigureAwait(false);
            MarketAssetSnapshot asset = new MarketAssetSnapshot
            {
                Symbol = sym,
                NameFa = GetNameFa(sym),
                Glyph = GetGlyph(sym),
                AccentHex = GetAccentHex(sym),
                UpdatedAtUtc = DateTime.UtcNow
            };

            double unitsPerUsd = 0;
            lock (_fiatUsdRates)
            {
                _fiatUsdRates.TryGetValue(sym, out unitsPerUsd);
            }

            if (unitsPerUsd > 0)
            {
                double usdPerUnit = 1.0 / unitsPerUsd;
                asset.PriceUsd = usdPerUnit;
                asset.PriceToman = (usdtToman > 1000) ? (usdPerUnit * usdtToman) : 0;
                asset.HasData = true;
                asset.LastFetchSucceeded = true;
                asset.Quotes.Add(new AssetSourceQuote
                {
                    SourceName = "OpenFX / USDT",
                    PriceUsd = usdPerUnit,
                    PriceToman = asset.PriceToman
                });
                RecordSparkPoint(sym, asset.PriceToman > 0 ? asset.PriceToman : asset.PriceUsd);
                List<double> hist = GetSparkList(sym);
                asset.Sparkline = new List<double>(hist);
                if (hist.Count >= 2 && hist[0] > 0)
                {
                    asset.HasChange24h = true;
                    asset.Change24hPct = (((asset.PriceToman > 0 ? asset.PriceToman : asset.PriceUsd) - hist[0]) / hist[0]) * 100.0;
                }
                return asset;
            }

            MarketAssetSnapshot prev = _latest.Get(sym);
            if (prev != null && prev.HasData) { prev.LastFetchSucceeded = false; return prev; }
            return asset;
        }

        private MarketAssetSnapshot BuildUsdtAsset(UsdtPriceSnapshot usdtSnap, double usdtToman)
        {
            MarketAssetSnapshot asset = new MarketAssetSnapshot
            {
                Symbol = "USDT",
                NameFa = "تتر",
                Glyph = "₮",
                AccentHex = "#10B981",
                PriceUsd = 1.0,
                PriceToman = usdtToman,
                HasData = (usdtToman > 1000),
                LastFetchSucceeded = (usdtSnap != null && usdtSnap.LastFetchSucceeded),
                UpdatedAtUtc = DateTime.UtcNow
            };

            if (usdtSnap != null && usdtSnap.Quotes != null)
            {
                for (int i = 0; i < usdtSnap.Quotes.Count; i++)
                {
                    asset.Quotes.Add(new AssetSourceQuote
                    {
                        SourceName = usdtSnap.Quotes[i].SourceName,
                        PriceUsd = 1.0,
                        PriceToman = usdtSnap.Quotes[i].PriceToman
                    });
                }
            }

            if (asset.HasData)
            {
                RecordSparkPoint("USDT", asset.PriceToman);
                List<double> hist = GetSparkList("USDT");
                asset.Sparkline = new List<double>(hist);
                if (hist.Count >= 2 && hist[0] > 0)
                {
                    asset.HasChange24h = true;
                    asset.Change24hPct = ((asset.PriceToman - hist[0]) / hist[0]) * 100.0;
                }
            }
            return asset;
        }

        private async Task<MarketAssetSnapshot> RefreshCryptoAssetAsync(string sym, double usdtToman, RouteMode routeMode)
        {
            MarketAssetSnapshot asset = new MarketAssetSnapshot
            {
                Symbol = sym,
                NameFa = GetNameFa(sym),
                Glyph = GetGlyph(sym),
                AccentHex = GetAccentHex(sym),
                UpdatedAtUtc = DateTime.UtcNow
            };

            List<Task<AssetProbe>> probes = new List<Task<AssetProbe>>();
            if (sym == "GRAM")
            {
                probes.Add(ProbeCoinGeckoAsync("gram-2", "CoinGecko", routeMode));
                probes.Add(ProbeMexcAsync("GRAMUSDT", "MEXC", routeMode));
                probes.Add(ProbeBitgetAsync("GRAMUSDT", "Bitget", routeMode));
                probes.Add(ProbeGateIoAsync("GRAM_USDT", "Gate.io", routeMode));
                probes.Add(ProbeStonFiGramAsync("STON.fi DEX", routeMode));
                probes.Add(ProbeGeckoTerminalGramAsync("GeckoTerminal", routeMode));
            }
            else
            {
                AssetCatalogItem cat = FindCatalogItem(sym);
                string cgId = (cat != null && !string.IsNullOrEmpty(cat.CoinGeckoId)) ? cat.CoinGeckoId : sym.ToLowerInvariant();
                string pair = sym + "USDT";
                string dashPair = sym + "-USDT";

                probes.Add(ProbeBinanceAsync(pair, "Binance", routeMode));
                probes.Add(ProbeKuCoinAsync(dashPair, "KuCoin", routeMode));
                probes.Add(ProbeOkxAsync(dashPair, "OKX", routeMode));
                probes.Add(ProbeBybitAsync(pair, "Bybit", routeMode));
                probes.Add(ProbeGateIoAsync(sym + "_USDT", "Gate.io", routeMode));
                probes.Add(ProbeMexcAsync(pair, "MEXC", routeMode));
                if (!string.IsNullOrEmpty(cgId))
                {
                    probes.Add(ProbeCoinGeckoAsync(cgId, "CoinGecko", routeMode));
                }
                if (sym == "BTC" || sym == "ETH" || sym == "SOL")
                {
                    probes.Add(ProbeCoinbaseAsync(sym + "-USD", "Coinbase", routeMode));
                    probes.Add(ProbeKrakenAsync(sym == "BTC" ? "XBTUSD" : (sym + "USD"), "Kraken", routeMode));
                }
            }

            AssetProbe[] raw = await Task.WhenAll(probes).ConfigureAwait(false);
            List<AssetProbe> valid = new List<AssetProbe>();
            List<double> changes = new List<double>();
            for (int i = 0; i < raw.Length; i++)
            {
                if (raw[i] != null && raw[i].PriceUsd > 0)
                {
                    valid.Add(raw[i]);
                    if (raw[i].HasChange) changes.Add(raw[i].Change24h);
                }
            }

            if (valid.Count > 0)
            {
                List<double> prices = new List<double>();
                for (int i = 0; i < valid.Count; i++) prices.Add(valid[i].PriceUsd);
                prices.Sort();
                double median = prices[prices.Count / 2];

                double sum = 0;
                int kept = 0;
                for (int i = 0; i < valid.Count; i++)
                {
                    if (median > 0 && Math.Abs(valid[i].PriceUsd - median) / median <= 0.15)
                    {
                        sum += valid[i].PriceUsd;
                        kept++;
                        asset.Quotes.Add(new AssetSourceQuote
                        {
                            SourceName = valid[i].SourceName,
                            PriceUsd = valid[i].PriceUsd,
                            PriceToman = (usdtToman > 1000) ? (valid[i].PriceUsd * usdtToman) : 0
                        });
                    }
                }

                if (kept > 0)
                {
                    asset.PriceUsd = sum / kept;
                    asset.PriceToman = (usdtToman > 1000) ? (asset.PriceUsd * usdtToman) : 0;
                    asset.HasData = true;
                    asset.LastFetchSucceeded = true;
                    if (changes.Count > 0)
                    {
                        changes.Sort();
                        asset.HasChange24h = true;
                        asset.Change24hPct = changes[changes.Count / 2];
                    }
                    RecordSparkPoint(sym, asset.PriceUsd);
                    asset.Sparkline = new List<double>(GetSparkList(sym));
                    return asset;
                }
            }

            MarketAssetSnapshot prev = _latest.Get(sym);
            if (prev != null && prev.HasData)
            {
                prev.LastFetchSucceeded = false;
                return prev;
            }
            return asset;
        }

        private class AssetProbe
        {
            public string SourceName;
            public double PriceUsd;
            public bool HasChange;
            public double Change24h;
        }

        private async Task<AssetProbe> ProbeBinanceAsync(string pair, string name, RouteMode mode)
        {
            string body = await _net.GetStringWithRoutingAsync("https://api.binance.com/api/v3/ticker/24hr?symbol=" + pair, mode, 6, null).ConfigureAwait(false);
            double p = ExtractDouble(body, "\"lastPrice\"\\s*:\\s*\"([0-9\\.]+)\"");
            double ch = ExtractDouble(body, "\"priceChangePercent\"\\s*:\\s*\"([+-]?[0-9\\.]+)\"");
            if (p > 0) return new AssetProbe { SourceName = name, PriceUsd = p, HasChange = !double.IsNaN(ch), Change24h = double.IsNaN(ch) ? 0 : ch };
            return null;
        }

        private async Task<AssetProbe> ProbeCoinGeckoAsync(string id, string name, RouteMode mode)
        {
            string body = await _net.GetStringWithRoutingAsync("https://api.coingecko.com/api/v3/simple/price?ids=" + id + "&vs_currencies=usd&include_24hr_change=true", mode, 7, null).ConfigureAwait(false);
            double p = ExtractDouble(body, "\"usd\"\\s*:\\s*([0-9\\.eE+-]+)");
            double ch = ExtractDouble(body, "\"usd_24h_change\"\\s*:\\s*([+-]?[0-9\\.]+)");
            if (p > 0) return new AssetProbe { SourceName = name, PriceUsd = p, HasChange = !double.IsNaN(ch), Change24h = double.IsNaN(ch) ? 0 : ch };
            return null;
        }

        private async Task<AssetProbe> ProbeKuCoinAsync(string dashPair, string name, RouteMode mode)
        {
            string body = await _net.GetStringWithRoutingAsync("https://api.kucoin.com/api/v1/market/stats?symbol=" + dashPair, mode, 6, null).ConfigureAwait(false);
            double p = ExtractDouble(body, "\"last\"\\s*:\\s*\"([0-9\\.]+)\"");
            double ch = ExtractDouble(body, "\"changeRate\"\\s*:\\s*\"([+-]?[0-9\\.]+)\"");
            if (p > 0) return new AssetProbe { SourceName = name, PriceUsd = p, HasChange = !double.IsNaN(ch), Change24h = double.IsNaN(ch) ? 0 : (ch * 100.0) };
            return null;
        }

        private async Task<AssetProbe> ProbeOkxAsync(string dashPair, string name, RouteMode mode)
        {
            string body = await _net.GetStringWithRoutingAsync("https://www.okx.com/api/v5/market/ticker?instId=" + dashPair, mode, 6, null).ConfigureAwait(false);
            double p = ExtractDouble(body, "\"last\"\\s*:\\s*\"([0-9\\.]+)\"");
            double open24 = ExtractDouble(body, "\"open24h\"\\s*:\\s*\"([0-9\\.]+)\"");
            if (p > 0)
            {
                bool hasCh = (open24 > 0);
                return new AssetProbe { SourceName = name, PriceUsd = p, HasChange = hasCh, Change24h = hasCh ? ((p - open24) / open24 * 100.0) : 0 };
            }
            return null;
        }

        private async Task<AssetProbe> ProbeBybitAsync(string pair, string name, RouteMode mode)
        {
            string body = await _net.GetStringWithRoutingAsync("https://api.bybit.com/v5/market/tickers?category=spot&symbol=" + pair, mode, 6, null).ConfigureAwait(false);
            double p = ExtractDouble(body, "\"lastPrice\"\\s*:\\s*\"([0-9\\.]+)\"");
            double ch = ExtractDouble(body, "\"price24hPcnt\"\\s*:\\s*\"([+-]?[0-9\\.]+)\"");
            if (p > 0) return new AssetProbe { SourceName = name, PriceUsd = p, HasChange = !double.IsNaN(ch), Change24h = double.IsNaN(ch) ? 0 : (ch * 100.0) };
            return null;
        }

        private async Task<AssetProbe> ProbeGateIoAsync(string underPair, string name, RouteMode mode)
        {
            string body = await _net.GetStringWithRoutingAsync("https://api.gateio.ws/api/v4/spot/tickers?currency_pair=" + underPair, mode, 6, null).ConfigureAwait(false);
            double p = ExtractDouble(body, "\"last\"\\s*:\\s*\"([0-9\\.]+)\"");
            double ch = ExtractDouble(body, "\"change_percentage\"\\s*:\\s*\"([+-]?[0-9\\.]+)\"");
            if (p > 0) return new AssetProbe { SourceName = name, PriceUsd = p, HasChange = !double.IsNaN(ch), Change24h = double.IsNaN(ch) ? 0 : ch };
            return null;
        }

        private async Task<AssetProbe> ProbeMexcAsync(string pair, string name, RouteMode mode)
        {
            string body = await _net.GetStringWithRoutingAsync("https://api.mexc.com/api/v3/ticker/24hr?symbol=" + pair, mode, 6, null).ConfigureAwait(false);
            double p = ExtractDouble(body, "\"lastPrice\"\\s*:\\s*\"([0-9\\.]+)\"");
            double ch = ExtractDouble(body, "\"priceChangePercent\"\\s*:\\s*\"([+-]?[0-9\\.]+)\"");
            if (p > 0) return new AssetProbe { SourceName = name, PriceUsd = p, HasChange = !double.IsNaN(ch), Change24h = double.IsNaN(ch) ? 0 : (ch * 100.0) };
            return null;
        }

        private async Task<AssetProbe> ProbeBitgetAsync(string pair, string name, RouteMode mode)
        {
            string body = await _net.GetStringWithRoutingAsync("https://api.bitget.com/api/v2/spot/market/tickers?symbol=" + pair, mode, 6, null).ConfigureAwait(false);
            double p = ExtractDouble(body, "\"lastPr\"\\s*:\\s*\"([0-9\\.]+)\"");
            double ch = ExtractDouble(body, "\"change24h\"\\s*:\\s*\"([+-]?[0-9\\.]+)\"");
            if (p > 0) return new AssetProbe { SourceName = name, PriceUsd = p, HasChange = !double.IsNaN(ch), Change24h = double.IsNaN(ch) ? 0 : (ch * 100.0) };
            return null;
        }

        private async Task<AssetProbe> ProbeCoinbaseAsync(string usdPair, string name, RouteMode mode)
        {
            string body = await _net.GetStringWithRoutingAsync("https://api.coinbase.com/v2/prices/" + usdPair + "/spot", mode, 6, null).ConfigureAwait(false);
            double p = ExtractDouble(body, "\"amount\"\\s*:\\s*\"([0-9\\.]+)\"");
            if (p > 0) return new AssetProbe { SourceName = name, PriceUsd = p, HasChange = false };
            return null;
        }

        private async Task<AssetProbe> ProbeKrakenAsync(string pair, string name, RouteMode mode)
        {
            string body = await _net.GetStringWithRoutingAsync("https://api.kraken.com/0/public/Ticker?pair=" + pair, mode, 6, null).ConfigureAwait(false);
            double p = ExtractDouble(body, "\"c\"\\s*:\\s*\\[\"([0-9\\.]+)\"");
            if (p > 0) return new AssetProbe { SourceName = name, PriceUsd = p, HasChange = false };
            return null;
        }

        private async Task<AssetProbe> ProbeStonFiGramAsync(string name, RouteMode mode)
        {
            string body = await _net.GetStringWithRoutingAsync("https://api.ston.fi/v1/assets/EQC47093oX5Xhb0xuk2lCr2RhS8rj-vul61u4W2UH5ORmG_O", mode, 7, null).ConfigureAwait(false);
            double p = ExtractDouble(body, "\"dex_price_usd\"\\s*:\\s*\"([0-9\\.]+)\"");
            if (p > 0) return new AssetProbe { SourceName = name, PriceUsd = p, HasChange = false };
            return null;
        }

        private async Task<AssetProbe> ProbeGeckoTerminalGramAsync(string name, RouteMode mode)
        {
            string body = await _net.GetStringWithRoutingAsync("https://api.geckoterminal.com/api/v2/networks/ton/tokens/EQC47093oX5Xhb0xuk2lCr2RhS8rj-vul61u4W2UH5ORmG_O", mode, 7, null).ConfigureAwait(false);
            double p = ExtractDouble(body, "\"price_usd\"\\s*:\\s*\"([0-9\\.]+)\"");
            if (p > 0) return new AssetProbe { SourceName = name, PriceUsd = p, HasChange = false };
            return null;
        }

        private static double ExtractDouble(string body, string pattern)
        {
            if (string.IsNullOrEmpty(body)) return double.NaN;
            Match m = Regex.Match(body, pattern, RegexOptions.IgnoreCase);
            double v;
            if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out v)) return v;
            return double.NaN;
        }

        public static string FormatUsdSmart(double usd)
        {
            if (usd <= 0) return "---";
            if (usd >= 1000) return "$" + usd.ToString("N0", CultureInfo.InvariantCulture);
            if (usd >= 1.0) return "$" + usd.ToString("N2", CultureInfo.InvariantCulture);
            if (usd >= 0.01) return "$" + usd.ToString("0.0000", CultureInfo.InvariantCulture);
            return "$" + usd.ToString("0.000000", CultureInfo.InvariantCulture);
        }

        private void RecordSparkPoint(string sym, double val)
        {
            if (val <= 0) return;
            lock (_sparkHistory)
            {
                List<double> list;
                if (!_sparkHistory.TryGetValue(sym, out list))
                {
                    list = new List<double>();
                    _sparkHistory[sym] = list;
                }
                list.Add(val);
                if (list.Count > 36) list.RemoveAt(0);
            }
        }

        private List<double> GetSparkList(string sym)
        {
            lock (_sparkHistory)
            {
                List<double> list;
                if (_sparkHistory.TryGetValue(sym, out list)) return new List<double>(list);
                return new List<double>();
            }
        }

        private static string GetSparkCachePath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TimeHover");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "market_sparkline.csv");
        }

        private void LoadSparklineCache()
        {
            try
            {
                string path = GetSparkCachePath();
                if (!File.Exists(path)) return;
                string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                for (int i = 0; i < lines.Length; i++)
                {
                    string[] parts = lines[i].Split(',');
                    if (parts.Length < 2) continue;
                    string sym = parts[0].Trim().ToUpperInvariant();
                    List<double> pts = new List<double>();
                    for (int j = 1; j < parts.Length; j++)
                    {
                        double v;
                        if (double.TryParse(parts[j], NumberStyles.Any, CultureInfo.InvariantCulture, out v) && v > 0) pts.Add(v);
                    }
                    if (pts.Count > 0) _sparkHistory[sym] = pts;
                }
            }
            catch { }
        }

        private void SaveSparklineCache()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                lock (_sparkHistory)
                {
                    foreach (KeyValuePair<string, List<double>> kv in _sparkHistory)
                    {
                        sb.Append(kv.Key);
                        for (int i = 0; i < kv.Value.Count; i++)
                        {
                            sb.Append(',');
                            sb.Append(kv.Value[i].ToString("G", CultureInfo.InvariantCulture));
                        }
                        sb.AppendLine();
                    }
                }
                File.WriteAllText(GetSparkCachePath(), sb.ToString(), Encoding.UTF8);
            }
            catch { }
        }

        public void Dispose()
        {
            StopLiveStream();
        }
    }
}
