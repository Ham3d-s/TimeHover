using System;
using System.Diagnostics;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace TimeHover
{
    public enum PulseHealth
    {
        Unknown,
        BothHealthy,
        IranOnlyTunnelDown,
        TunnelOnlyIranDown,
        Offline
    }

    public class ConnectionPulseSnapshot
    {
        public PulseHealth Health { get; set; }
        public bool DirectIranOk { get; set; }
        public int DirectIranMs { get; set; }
        public bool ProxyPortOpen { get; set; }
        public bool TunnelOk { get; set; }
        public int TunnelMs { get; set; }
        public string ExitCountryCode { get; set; }
        public string ExitIp { get; set; }
        public bool CheckedViaProxy { get; set; }
        public DateTime CheckedAt { get; set; }

        public string StatusLabelFa
        {
            get
            {
                switch (Health)
                {
                    case PulseHealth.BothHealthy:
                        return CheckedViaProxy ? "اینترنت و تونل سالم" : "اینترنت سالم";
                    case PulseHealth.IranOnlyTunnelDown:
                        return CheckedViaProxy ? "فقط داخلی — تونل قطع" : "فقط شبکه داخلی";
                    case PulseHealth.TunnelOnlyIranDown:
                        return "فقط تونل متصل";
                    case PulseHealth.Offline:
                        return "اینترنت قطع";
                    default:
                        return "در حال بررسی اتصال...";
                }
            }
        }

        public string StatusColorHex
        {
            get
            {
                switch (Health)
                {
                    case PulseHealth.BothHealthy: return "#10B981";
                    case PulseHealth.IranOnlyTunnelDown: return "#F59E0B";
                    case PulseHealth.TunnelOnlyIranDown: return "#38BDF8";
                    case PulseHealth.Offline: return "#EF4444";
                    default: return "#94A3B8";
                }
            }
        }
    }

    public class ConnectionPulseService
    {
        private readonly NetworkClientFactory _net;
        private ConnectionPulseSnapshot _latest;

        public ConnectionPulseSnapshot Latest
        {
            get { return _latest; }
        }

        public ConnectionPulseService(NetworkClientFactory net)
        {
            _net = net;
            _latest = new ConnectionPulseSnapshot { Health = PulseHealth.Unknown };
        }

        public async Task<ConnectionPulseSnapshot> ProbeAsync(AppSettings settings)
        {
            ConnectionPulseSnapshot snap = new ConnectionPulseSnapshot();
            snap.CheckedAt = DateTime.Now;
            bool proxyEnabled = (settings != null && settings.ProxyEnabled);
            bool portOpen = proxyEnabled && _net.IsLocalProxyListening();
            snap.ProxyPortOpen = portOpen;
            snap.CheckedViaProxy = proxyEnabled;

            // Run Direct Iran probe and Tunnel/Global probe concurrently
            Task<int> tIran = ProbeDirectIranAsync();
            Task<TunnelProbeResult> tTunnel = ProbeTunnelOrGlobalAsync(proxyEnabled, portOpen);

            await Task.WhenAll(tIran, tTunnel).ConfigureAwait(false);

            int iranMs = tIran.Result;
            TunnelProbeResult tun = tTunnel.Result;

            snap.DirectIranOk = (iranMs >= 0);
            snap.DirectIranMs = Math.Max(0, iranMs);
            snap.TunnelOk = tun.Ok;
            snap.TunnelMs = Math.Max(0, tun.Ms);
            snap.ExitCountryCode = tun.CountryCode ?? string.Empty;
            snap.ExitIp = tun.Ip ?? string.Empty;

            if (snap.DirectIranOk && snap.TunnelOk) snap.Health = PulseHealth.BothHealthy;
            else if (snap.DirectIranOk && !snap.TunnelOk) snap.Health = PulseHealth.IranOnlyTunnelDown;
            else if (!snap.DirectIranOk && snap.TunnelOk) snap.Health = PulseHealth.TunnelOnlyIranDown;
            else snap.Health = PulseHealth.Offline;

            _latest = snap;
            return snap;
        }

        private async Task<int> ProbeDirectIranAsync()
        {
            string[] urls = new string[]
            {
                "https://www.time.ir/",
                "https://www.aparat.com/"
            };

            for (int i = 0; i < urls.Length; i++)
            {
                try
                {
                    Stopwatch sw = Stopwatch.StartNew();
                    using (HttpClient client = _net.CreateClient(RouteMode.Direct, 4))
                    using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Head, urls[i]))
                    using (HttpResponseMessage resp = await client.SendAsync(req, HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                    {
                        sw.Stop();
                        if ((int)resp.StatusCode >= 200 && (int)resp.StatusCode < 500)
                        {
                            return (int)sw.ElapsedMilliseconds;
                        }
                    }
                }
                catch { }
            }
            return -1;
        }

        private class TunnelProbeResult
        {
            public bool Ok;
            public int Ms;
            public string CountryCode;
            public string Ip;
        }

        private async Task<TunnelProbeResult> ProbeTunnelOrGlobalAsync(bool proxyEnabled, bool portOpen)
        {
            TunnelProbeResult res = new TunnelProbeResult { Ok = false, Ms = -1, CountryCode = string.Empty, Ip = string.Empty };

            if (proxyEnabled && !portOpen)
            {
                return res;
            }

            RouteMode mode = proxyEnabled ? RouteMode.Proxy : RouteMode.System;

            // Primary: Cloudflare trace gives both RTT and exit country/IP in one lightweight request
            try
            {
                Stopwatch sw = Stopwatch.StartNew();
                using (HttpClient client = _net.CreateClient(mode, 5))
                using (HttpResponseMessage resp = await client.GetAsync("https://1.1.1.1/cdn-cgi/trace").ConfigureAwait(false))
                {
                    sw.Stop();
                    if (resp.IsSuccessStatusCode)
                    {
                        string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        res.Ok = true;
                        res.Ms = (int)sw.ElapsedMilliseconds;
                        Match locM = Regex.Match(body, "loc=([A-Z]{2})");
                        if (locM.Success) res.CountryCode = locM.Groups[1].Value;
                        Match ipM = Regex.Match(body, "ip=([0-9a-fA-F\\.:]+)");
                        if (ipM.Success) res.Ip = ipM.Groups[1].Value;
                        return res;
                    }
                }
            }
            catch { }

            // Fallback: Google generate_204
            try
            {
                Stopwatch sw = Stopwatch.StartNew();
                using (HttpClient client = _net.CreateClient(mode, 5))
                using (HttpResponseMessage resp = await client.GetAsync("https://www.gstatic.com/generate_204").ConfigureAwait(false))
                {
                    sw.Stop();
                    if ((int)resp.StatusCode == 204 || resp.IsSuccessStatusCode)
                    {
                        res.Ok = true;
                        res.Ms = (int)sw.ElapsedMilliseconds;
                        return res;
                    }
                }
            }
            catch { }

            return res;
        }
    }
}
