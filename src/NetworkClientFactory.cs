using System;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading.Tasks;

namespace TimeHover
{
    public enum RouteMode
    {
        System, // Default Windows system proxy (respects v2rayN split-routing rules automatically!)
        Proxy,  // Explicitly force local v2rayN proxy (e.g. 127.0.0.1:10808)
        Direct  // Explicitly bypass all proxies
    }

    public class NetworkClientFactory
    {
        private AppSettings _settings;

        public NetworkClientFactory(AppSettings settings)
        {
            _settings = settings;
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
        }

        public void UpdateSettings(AppSettings settings)
        {
            _settings = settings;
        }

        public bool IsLocalProxyListening()
        {
            if (_settings == null) return false;
            string host = string.IsNullOrWhiteSpace(_settings.ProxyHost) ? "127.0.0.1" : _settings.ProxyHost.Trim();
            int port = (_settings.ProxyPort > 0 && _settings.ProxyPort <= 65535) ? _settings.ProxyPort : 10808;

            try
            {
                using (TcpClient tcp = new TcpClient())
                {
                    IAsyncResult ar = tcp.BeginConnect(host, port, null, null);
                    bool ok = ar.AsyncWaitHandle.WaitOne(TimeSpan.FromMilliseconds(160), false);
                    if (!ok) return false;
                    tcp.EndConnect(ar);
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public HttpClient CreateClient(RouteMode mode, int timeoutSeconds)
        {
            HttpClientHandler handler = new HttpClientHandler();
            handler.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;

            if (mode == RouteMode.Direct)
            {
                handler.UseProxy = false;
                handler.Proxy = null;
            }
            else if (mode == RouteMode.Proxy && _settings != null && _settings.ProxyEnabled)
            {
                string host = string.IsNullOrWhiteSpace(_settings.ProxyHost) ? "127.0.0.1" : _settings.ProxyHost.Trim();
                int port = (_settings.ProxyPort > 0 && _settings.ProxyPort <= 65535) ? _settings.ProxyPort : 10808;
                handler.UseProxy = true;
                handler.Proxy = new WebProxy(string.Format("http://{0}:{1}", host, port));
            }
            else
            {
                // RouteMode.System: exact default .NET behavior (uses Windows system proxy / v2rayN rules)
                handler.UseProxy = true;
            }

            HttpClient client = new HttpClient(handler);
            client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
            client.DefaultRequestHeaders.TryAddWithoutValidation(
                "User-Agent",
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/128.0.0.0 Safari/537.36");
            return client;
        }

        // Smart GET with automatic failover so nothing breaks if one network path fails
        public async Task<string> GetStringWithRoutingAsync(string url, RouteMode preferred, int timeoutSeconds, string extraUserAgent)
        {
            string res = await TryGetStringAsync(url, preferred, timeoutSeconds, extraUserAgent).ConfigureAwait(false);
            if (!string.IsNullOrEmpty(res)) return res;

            // Failover 1: try System proxy if preferred wasn't System
            if (preferred != RouteMode.System)
            {
                res = await TryGetStringAsync(url, RouteMode.System, timeoutSeconds, extraUserAgent).ConfigureAwait(false);
                if (!string.IsNullOrEmpty(res)) return res;
            }

            // Failover 2: try explicit v2rayN proxy if active and not yet tried
            if (preferred != RouteMode.Proxy && _settings != null && _settings.ProxyEnabled && IsLocalProxyListening())
            {
                res = await TryGetStringAsync(url, RouteMode.Proxy, timeoutSeconds, extraUserAgent).ConfigureAwait(false);
                if (!string.IsNullOrEmpty(res)) return res;
            }

            // Failover 3: try Direct if not yet tried
            if (preferred != RouteMode.Direct)
            {
                res = await TryGetStringAsync(url, RouteMode.Direct, timeoutSeconds, extraUserAgent).ConfigureAwait(false);
                if (!string.IsNullOrEmpty(res)) return res;
            }

            return string.Empty;
        }

        private async Task<string> TryGetStringAsync(string url, RouteMode mode, int timeoutSeconds, string extraUserAgent)
        {
            try
            {
                using (HttpClient client = CreateClient(mode, timeoutSeconds))
                {
                    if (!string.IsNullOrEmpty(extraUserAgent))
                    {
                        client.DefaultRequestHeaders.Remove("User-Agent");
                        client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", extraUserAgent);
                    }
                    using (HttpResponseMessage resp = await client.GetAsync(url).ConfigureAwait(false))
                    {
                        if (!resp.IsSuccessStatusCode) return string.Empty;
                        return await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    }
                }
            }
            catch
            {
                return string.Empty;
            }
        }

        public static RouteMode ParseMode(string value, RouteMode fallback)
        {
            if (string.Equals(value, "System", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "Auto", StringComparison.OrdinalIgnoreCase)) return RouteMode.System;
            if (string.Equals(value, "Proxy", StringComparison.OrdinalIgnoreCase)) return RouteMode.Proxy;
            if (string.Equals(value, "Direct", StringComparison.OrdinalIgnoreCase)) return RouteMode.Direct;
            return fallback;
        }
    }
}
