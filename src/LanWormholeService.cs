using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace TimeHover
{
    public class LanInterfaceOption
    {
        public string Name { get; set; }
        public string Ip { get; set; }
        public bool HasGateway { get; set; }

        public override string ToString()
        {
            return string.Format("{0}  ({1})", Ip, Name);
        }
    }

    public class WormholeSharedFile
    {
        public string FullPath { get; set; }
        public string FileName { get; set; }
        public long SizeBytes { get; set; }
    }

    // Pure C# in-process TCP-to-Proxy bridge for OpenSSH (eliminates WinExe stdio/cmd.exe ProxyCommand bugs!)
    // Automatically speaks SOCKS5 (with remote DNS to bypass ISP DNS poisoning) AND HTTP CONNECT.
    internal sealed class LocalProxySshBridge : IDisposable
    {
        private readonly string _proxyHost;
        private readonly int _proxyPort;
        private readonly string _targetHost;
        private readonly int _targetPort;
        private readonly string _proxyProto;
        private readonly Action<string> _log;
        private TcpListener _listener;
        private CancellationTokenSource _cts;
        private int _localPort;
        private bool _disposed;

        public int LocalPort { get { return _localPort; } }

        public LocalProxySshBridge(string proxyHost, int proxyPort, string targetHost, int targetPort, string proxyProto, Action<string> log)
        {
            _proxyHost = proxyHost;
            _proxyPort = proxyPort;
            _targetHost = targetHost;
            _targetPort = targetPort;
            _proxyProto = string.IsNullOrWhiteSpace(proxyProto) ? "Auto" : proxyProto.Trim();
            _log = log;
        }

        public void Start()
        {
            _cts = new CancellationTokenSource();
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            _localPort = ((IPEndPoint)_listener.LocalEndpoint).Port;

            CancellationToken ct = _cts.Token;
            Task bg = Task.Run(async delegate
            {
                while (!ct.IsCancellationRequested)
                {
                    TcpClient sshClient = null;
                    try
                    {
                        sshClient = await _listener.AcceptTcpClientAsync();
                    }
                    catch
                    {
                        break;
                    }
                    if (sshClient != null)
                    {
                        TcpClient captured = sshClient;
                        Task relay = Task.Run(delegate { RelayClient(captured, ct); });
                        if (relay == null) { }
                    }
                }
            });
            if (bg == null) { }
        }

        private void Log(string msg)
        {
            if (_log != null) _log(msg);
        }

        private void RelayClient(TcpClient sshClient, CancellationToken ct)
        {
            using (sshClient)
            {
                TcpClient upstream = null;
                try
                {
                    sshClient.NoDelay = true;
                    string errSocks = "skipped";
                    string errHttp = "skipped";
                    bool allowSocks = !string.Equals(_proxyProto, "HttpConnect", StringComparison.OrdinalIgnoreCase);
                    bool allowHttp = !string.Equals(_proxyProto, "Socks5", StringComparison.OrdinalIgnoreCase);

                    if (allowSocks)
                    {
                        upstream = TryConnectViaSocks5(_proxyHost, _proxyPort, _targetHost, _targetPort, out errSocks);
                        if (upstream != null) Log("[Bridge] SOCKS5 " + _proxyHost + ":" + _proxyPort + " -> " + _targetHost + ":" + _targetPort + " OK");
                    }
                    if (upstream == null && allowHttp)
                    {
                        upstream = TryConnectViaHttpConnect(_proxyHost, _proxyPort, _targetHost, _targetPort, out errHttp);
                        if (upstream != null) Log("[Bridge] HTTP-CONNECT " + _proxyHost + ":" + _proxyPort + " -> " + _targetHost + ":" + _targetPort + " OK");
                    }
                    if (upstream == null)
                    {
                        Log("[Bridge] Proxy " + _proxyHost + ":" + _proxyPort + " failed (SOCKS5: " + errSocks + " | HTTP: " + errHttp + ")");
                        return;
                    }

                    using (upstream)
                    {
                        upstream.NoDelay = true;
                        NetworkStream sLocal = sshClient.GetStream();
                        NetworkStream sRemote = upstream.GetStream();

                        Task tUp = Task.Run(delegate
                        {
                            try
                            {
                                byte[] buf = new byte[16384];
                                int n;
                                while (!ct.IsCancellationRequested && (n = sLocal.Read(buf, 0, buf.Length)) > 0)
                                {
                                    sRemote.Write(buf, 0, n);
                                    sRemote.Flush();
                                }
                            }
                            catch { }
                        });

                        Task tDown = Task.Run(delegate
                        {
                            try
                            {
                                byte[] buf = new byte[16384];
                                int n;
                                while (!ct.IsCancellationRequested && (n = sRemote.Read(buf, 0, buf.Length)) > 0)
                                {
                                    sLocal.Write(buf, 0, n);
                                    sLocal.Flush();
                                }
                            }
                            catch { }
                        });

                        Task.WaitAny(new Task[] { tUp, tDown });
                    }
                }
                catch (Exception ex)
                {
                    Log("[Bridge] Relay error: " + ex.Message);
                }
            }
        }

        private static bool ReadExact(NetworkStream ns, byte[] buf, int offset, int count)
        {
            int got = 0;
            while (got < count)
            {
                int n = ns.Read(buf, offset + got, count - got);
                if (n <= 0) return false;
                got += n;
            }
            return true;
        }

        private static TcpClient TryConnectViaSocks5(string proxyHost, int proxyPort, string targetHost, int targetPort, out string error)
        {
            error = string.Empty;
            TcpClient c = new TcpClient();
            try
            {
                c.NoDelay = true;
                c.ReceiveTimeout = 8000;
                c.SendTimeout = 8000;
                IAsyncResult ar = c.BeginConnect(proxyHost, proxyPort, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(3500)) { error = "connect timeout"; c.Close(); return null; }
                c.EndConnect(ar);

                NetworkStream ns = c.GetStream();
                // Greeting: VER=5, NMETHODS=1, NO_AUTH=0
                ns.Write(new byte[] { 0x05, 0x01, 0x00 }, 0, 3);
                ns.Flush();

                byte[] gResp = new byte[2];
                if (!ReadExact(ns, gResp, 0, 2) || gResp[0] != 0x05 || gResp[1] != 0x00)
                {
                    error = "greeting rejected";
                    c.Close();
                    return null;
                }

                // Connect request using ATYP=0x03 (Domain Name -> remote DNS resolution on VPN server!)
                byte[] hostBytes = Encoding.ASCII.GetBytes(targetHost);
                if (hostBytes.Length > 255) { error = "host too long"; c.Close(); return null; }
                byte[] req = new byte[4 + 1 + hostBytes.Length + 2];
                req[0] = 0x05;
                req[1] = 0x01; // CONNECT
                req[2] = 0x00;
                req[3] = 0x03; // DOMAINNAME
                req[4] = (byte)hostBytes.Length;
                Array.Copy(hostBytes, 0, req, 5, hostBytes.Length);
                req[5 + hostBytes.Length] = (byte)((targetPort >> 8) & 0xFF);
                req[6 + hostBytes.Length] = (byte)(targetPort & 0xFF);
                ns.Write(req, 0, req.Length);
                ns.Flush();

                byte[] rHdr = new byte[4];
                if (!ReadExact(ns, rHdr, 0, 4) || rHdr[0] != 0x05 || rHdr[1] != 0x00)
                {
                    error = "REP=" + (rHdr.Length > 1 ? rHdr[1].ToString(CultureInfo.InvariantCulture) : "eof");
                    c.Close();
                    return null;
                }

                // Drain bound address bytes
                if (rHdr[3] == 0x01)
                {
                    byte[] skip = new byte[6];
                    if (!ReadExact(ns, skip, 0, 6)) { error = "eof v4"; c.Close(); return null; }
                }
                else if (rHdr[3] == 0x03)
                {
                    byte[] lenB = new byte[1];
                    if (!ReadExact(ns, lenB, 0, 1)) { error = "eof domlen"; c.Close(); return null; }
                    byte[] skip = new byte[lenB[0] + 2];
                    if (!ReadExact(ns, skip, 0, skip.Length)) { error = "eof dom"; c.Close(); return null; }
                }
                else if (rHdr[3] == 0x04)
                {
                    byte[] skip = new byte[18];
                    if (!ReadExact(ns, skip, 0, 18)) { error = "eof v6"; c.Close(); return null; }
                }

                c.ReceiveTimeout = 0;
                c.SendTimeout = 0;
                return c;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                try { c.Close(); } catch { }
                return null;
            }
        }

        private static TcpClient TryConnectViaHttpConnect(string proxyHost, int proxyPort, string targetHost, int targetPort, out string error)
        {
            error = string.Empty;
            TcpClient c = new TcpClient();
            try
            {
                c.NoDelay = true;
                c.ReceiveTimeout = 8000;
                c.SendTimeout = 8000;
                IAsyncResult ar = c.BeginConnect(proxyHost, proxyPort, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(3500)) { error = "connect timeout"; c.Close(); return null; }
                c.EndConnect(ar);

                NetworkStream ns = c.GetStream();
                string req = string.Format(
                    CultureInfo.InvariantCulture,
                    "CONNECT {0}:{1} HTTP/1.1\r\nHost: {0}:{1}\r\nProxy-Connection: Keep-Alive\r\n\r\n",
                    targetHost, targetPort);
                byte[] reqBytes = Encoding.ASCII.GetBytes(req);
                ns.Write(reqBytes, 0, reqBytes.Length);
                ns.Flush();

                StringBuilder hdr = new StringBuilder(256);
                byte[] one = new byte[1];
                int tail = 0;
                while (hdr.Length < 8192)
                {
                    int r = ns.Read(one, 0, 1);
                    if (r <= 0) { error = "eof"; c.Close(); return null; }
                    hdr.Append((char)one[0]);
                    if ((tail == 0 || tail == 2) && one[0] == 13) tail++;
                    else if ((tail == 1 || tail == 3) && one[0] == 10) tail++;
                    else tail = (one[0] == 13) ? 1 : 0;
                    if (tail == 4) break;
                }
                string hStr = hdr.ToString();
                int crlf = hStr.IndexOf("\r\n", StringComparison.Ordinal);
                string firstLine = crlf > 0 ? hStr.Substring(0, crlf) : hStr.Trim();
                if (firstLine.IndexOf(" 200", StringComparison.Ordinal) < 0)
                {
                    error = firstLine;
                    c.Close();
                    return null;
                }

                c.ReceiveTimeout = 0;
                c.SendTimeout = 0;
                return c;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                try { c.Close(); } catch { }
                return null;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try { if (_cts != null) _cts.Cancel(); } catch { }
            try { if (_listener != null) _listener.Stop(); } catch { }
            _listener = null;
        }
    }

    // Hardened Zero-App Ephemeral LAN Wormhole + Phone Remote Trackpad + Live Screen Mirror + Burn-After-Reading Vault
    // Note: Inbound LAN TcpListener NEVER routes through v2rayN System Proxy (direct local Wi-Fi socket only).
    public class LanWormholeServer : IDisposable
    {
        private const long MaxUploadBytes = 4L * 1024L * 1024L * 1024L;
        private readonly object _sync = new object();
        private readonly List<WormholeSharedFile> _sharedFiles = new List<WormholeSharedFile>();
        private readonly SemaphoreSlim _connGate = new SemaphoreSlim(24, 24);
        private readonly SemaphoreSlim _streamGate = new SemaphoreSlim(2, 2);
        private TcpListener _listener;
        private CancellationTokenSource _cts;
        private Process _tunnelProc;
        private LocalProxySshBridge _tunnelBridge;
        private string _publicTunnelUrl = string.Empty;
        private string _lastTunnelLog = "(not attempted yet)";
        private string _proxyHost = "127.0.0.1";
        private int _proxyPort = 10808;
        private string _token;
        private int _port;
        private int _preferredPort;
        private string _sharedClipText = string.Empty;
        private byte[] _burnSecretUtf8;
        private bool _burnConsumed;
        private string _receiveDir;
        private bool _disposed;

        public volatile bool AllowFiles = true;
        public volatile bool AllowRemoteControl = true;
        public volatile bool AllowScreenMirror = true;
        public volatile bool AllowBurnVault = true;
        public string DefaultMirrorQuality = "Balanced";
        public string ConnectMode = "Auto";
        public string TunnelRoute = "Auto";
        public string ProxyProtocol = "Auto";
        public bool IncludeMeshVpn = true;
        public bool UseWebSocket = true;
        public string CustomTunnelCmd = string.Empty;

        public event Action<string, long> FileReceivedFromPhone;
        public event Action<string> TextReceivedFromPhone;
        public event Action<string> FileDownloadedByPhone;
        public event Action BurnSecretConsumed;
        public event Action<string> PhoneConnected;
        public event Action<string, string> TunnelStateChanged;

        public bool IsRunning { get { return _listener != null; } }
        public int Port { get { return _port; } }
        public string Token { get { return _token; } }
        public string ReceiveDirectory { get { return _receiveDir; } }
        public string PublicTunnelUrl { get { return _publicTunnelUrl; } }
        public string LastTunnelLog { get { return _lastTunnelLog; } }
        public string ProxyHost { get { return _proxyHost; } }
        public int ProxyPort { get { return _proxyPort; } }

        public LanWormholeServer(AppSettings settings)
        {
            if (settings != null)
            {
                _receiveDir = string.IsNullOrWhiteSpace(settings.WormholeReceiveDir) ? GetDefaultReceiveDir() : settings.WormholeReceiveDir.Trim();
                _preferredPort = settings.WormholePort;
                AllowFiles = settings.WormholeAllowFiles;
                AllowRemoteControl = settings.WormholeAllowRemote;
                AllowScreenMirror = settings.WormholeAllowMirror;
                AllowBurnVault = settings.WormholeAllowBurnVault;
                DefaultMirrorQuality = string.IsNullOrWhiteSpace(settings.WormholeMirrorQuality) ? "Balanced" : settings.WormholeMirrorQuality;
                ConnectMode = string.IsNullOrWhiteSpace(settings.WormholeConnectMode) ? "Auto" : settings.WormholeConnectMode.Trim();
                TunnelRoute = string.IsNullOrWhiteSpace(settings.WormholeTunnelRoute) ? "Auto" : settings.WormholeTunnelRoute.Trim();
                ProxyProtocol = string.IsNullOrWhiteSpace(settings.WormholeProxyProtocol) ? "Auto" : settings.WormholeProxyProtocol.Trim();
                IncludeMeshVpn = settings.WormholeIncludeMeshVpn;
                UseWebSocket = settings.WormholeUseWebSocket;
                CustomTunnelCmd = settings.WormholeCustomTunnelCmd ?? string.Empty;
                if (!string.IsNullOrWhiteSpace(settings.ProxyHost)) _proxyHost = settings.ProxyHost.Trim();
                if (settings.ProxyPort >= 1 && settings.ProxyPort <= 65535) _proxyPort = settings.ProxyPort;
            }
            else
            {
                _receiveDir = GetDefaultReceiveDir();
                _preferredPort = 54888;
            }
        }

        public static string GetDefaultReceiveDir()
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string downloads = System.IO.Path.Combine(userProfile, "Downloads");
            string baseDir = Directory.Exists(downloads) ? downloads : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            return System.IO.Path.Combine(baseDir, "TimeHover-Wormhole");
        }

        public static bool IsV2RayTunActive()
        {
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    if (nics[i].OperationalStatus != OperationalStatus.Up) continue;
                    string d = ((nics[i].Description ?? string.Empty) + " " + (nics[i].Name ?? string.Empty)).ToLowerInvariant();
                    if (d.Contains("wintun") || d.Contains("sing-box") || d.Contains("v2ray") || d.Contains("clash") || d.Contains("xray"))
                    {
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static List<LanInterfaceOption> DetectLanInterfaces()
        {
            return DetectLanInterfaces(true);
        }

        public static List<LanInterfaceOption> DetectLanInterfaces(bool includeMeshVpn)
        {
            List<LanInterfaceOption> list = new List<LanInterfaceOption>();
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                    string desc = ((nic.Description ?? string.Empty) + " " + (nic.Name ?? string.Empty)).ToLowerInvariant();
                    bool isMesh = desc.Contains("tailscale") || desc.Contains("zerotier") || desc.Contains("wireguard");
                    bool isHotspot = desc.Contains("microsoft wi-fi direct") || desc.Contains("hosted network");
                    bool isUsb = desc.Contains("rndis") || desc.Contains("android") || desc.Contains("apple mobile") || desc.Contains("usb");

                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel && !isMesh) continue;

                    if (!isMesh && !isHotspot && !isUsb && (
                        desc.Contains("vmware") || desc.Contains("virtualbox") || desc.Contains("vethernet") ||
                        desc.Contains("hyper-v") || desc.Contains("wintun") || desc.Contains("tap-") ||
                        desc.Contains("clash") || desc.Contains("sing-box") || desc.Contains("v2ray") ||
                        desc.Contains("wsl")))
                    {
                        continue;
                    }
                    if (isMesh && !includeMeshVpn) continue;

                    IPInterfaceProperties props = nic.GetIPProperties();
                    bool hasGw = (props.GatewayAddresses != null && props.GatewayAddresses.Count > 0);

                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        byte[] b = ua.Address.GetAddressBytes();
                        if (b[0] == 127) continue;
                        if (b[0] == 169 && b[1] == 254) continue;
                        if (b[0] == 198 && b[1] == 18) continue;

                        string ipStr = ua.Address.ToString();
                        string tag = nic.Name;
                        if (ipStr.StartsWith("192.168.137.", StringComparison.Ordinal) || isHotspot) tag = "📶 Hotspot • " + nic.Name;
                        else if (isUsb) tag = "🔌 USB • " + nic.Name;
                        else if (isMesh || (b[0] == 100 && b[1] >= 64 && b[1] <= 127)) tag = "🌐 Mesh VPN • " + nic.Name;

                        list.Add(new LanInterfaceOption
                        {
                            Name = tag,
                            Ip = ipStr,
                            HasGateway = hasGw
                        });
                    }
                }
            }
            catch { }

            string primaryRouteIp = DetectPrimaryRouteIp();
            list.Sort(delegate (LanInterfaceOption a, LanInterfaceOption b)
            {
                int ra = string.Equals(a.Ip, primaryRouteIp, StringComparison.Ordinal) ? 0 : 1;
                int rb = string.Equals(b.Ip, primaryRouteIp, StringComparison.Ordinal) ? 0 : 1;
                if (ra != rb) return ra.CompareTo(rb);
                int ga = a.HasGateway ? 0 : 1;
                int gb = b.HasGateway ? 0 : 1;
                if (ga != gb) return ga.CompareTo(gb);
                int pa = a.Ip.StartsWith("192.168.") ? 0 : (a.Ip.StartsWith("10.") ? 1 : 2);
                int pb = b.Ip.StartsWith("192.168.") ? 0 : (b.Ip.StartsWith("10.") ? 1 : 2);
                return pa.CompareTo(pb);
            });

            if (list.Count == 0)
            {
                list.Add(new LanInterfaceOption { Name = "Localhost", Ip = "127.0.0.1", HasGateway = false });
            }
            return list;
        }

        private static string DetectPrimaryRouteIp()
        {
            try
            {
                using (Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect("192.168.1.1", 53);
                    IPEndPoint ep = s.LocalEndPoint as IPEndPoint;
                    if (ep != null) return ep.Address.ToString();
                }
            }
            catch { }
            try
            {
                using (Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
                {
                    s.Connect("8.8.8.8", 53);
                    IPEndPoint ep = s.LocalEndPoint as IPEndPoint;
                    if (ep != null) return ep.Address.ToString();
                }
            }
            catch { }
            return string.Empty;
        }

        public static bool IsFirewallPortRulePresent(int port)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("netsh.exe", "advfirewall firewall show rule name=\"TimeHover LAN Port " + port.ToString(CultureInfo.InvariantCulture) + "\"")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                using (Process p = Process.Start(psi))
                {
                    if (p == null) return false;
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(2500);
                    return p.ExitCode == 0 && output.IndexOf("TimeHover LAN Port", StringComparison.OrdinalIgnoreCase) >= 0;
                }
            }
            catch { return false; }
        }

        // Bulletproof elevated PowerShell firewall fixer:
        // 1. Removes ALL conflicting/blocking rules for TimeHover.exe and our port
        // 2. Creates verified Allow rules (program + TCP port) across Private, Public & Domain profiles
        // 3. Fixes "Block all incoming connections" (AllowInboundRules=False) if enabled on active profile
        // 4. Verifies actual rule creation before returning true!
        public static bool EnsureFirewallRuleElevated(int port, out string detailMsg)
        {
            detailMsg = string.Empty;
            string psPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "timehover_fw_fix.ps1");
            string resPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "timehover_fw_res.txt");
            try
            {
                if (File.Exists(resPath)) File.Delete(resPath);
                string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                string pStr = port.ToString(CultureInfo.InvariantCulture);

                StringBuilder ps = new StringBuilder();
                ps.AppendLine("$ErrorActionPreference = 'Continue'");
                ps.AppendLine("$exe = '" + exePath.Replace("'", "''") + "'");
                ps.AppendLine("$port = " + pStr);
                ps.AppendLine("$ruleApp = 'TimeHover LAN Wormhole'");
                ps.AppendLine("$rulePort = 'TimeHover LAN Port ' + $port");
                ps.AppendLine("try {");
                ps.AppendLine("  Get-NetFirewallApplicationFilter -Program $exe -ErrorAction SilentlyContinue | Get-NetFirewallRule -ErrorAction SilentlyContinue | Remove-NetFirewallRule -ErrorAction SilentlyContinue");
                ps.AppendLine("  Remove-NetFirewallRule -DisplayName $ruleApp -ErrorAction SilentlyContinue");
                ps.AppendLine("  Remove-NetFirewallRule -DisplayName $rulePort -ErrorAction SilentlyContinue");
                ps.AppendLine("  New-NetFirewallRule -DisplayName $ruleApp -Direction Inbound -Action Allow -Program $exe -Profile Any -Enabled True | Out-Null");
                ps.AppendLine("  New-NetFirewallRule -DisplayName $rulePort -Direction Inbound -Action Allow -Protocol TCP -LocalPort $port -Profile Any -Enabled True | Out-Null");
                ps.AppendLine("  Set-NetFirewallProfile -Profile Private,Public -AllowInboundRules True -ErrorAction SilentlyContinue");
                ps.AppendLine("  $okApp = @(Get-NetFirewallRule -DisplayName $ruleApp -ErrorAction SilentlyContinue | Where-Object { $_.Enabled -eq 'True' -and $_.Action -eq 'Allow' }).Count");
                ps.AppendLine("  $okPort = @(Get-NetFirewallRule -DisplayName $rulePort -ErrorAction SilentlyContinue | Where-Object { $_.Enabled -eq 'True' -and $_.Action -eq 'Allow' }).Count");
                ps.AppendLine("  \"OK|app=$okApp|port=$okPort\" | Out-File -FilePath '" + resPath.Replace("'", "''") + "' -Encoding utf8");
                ps.AppendLine("} catch {");
                ps.AppendLine("  \"ERR|\" + $_.Exception.Message | Out-File -FilePath '" + resPath.Replace("'", "''") + "' -Encoding utf8");
                ps.AppendLine("}");

                File.WriteAllText(psPath, ps.ToString(), new UTF8Encoding(false));

                ProcessStartInfo psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + psPath + "\"")
                {
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process proc = Process.Start(psi);
                if (proc != null)
                {
                    proc.WaitForExit(15000);
                    if (File.Exists(resPath))
                    {
                        string res = File.ReadAllText(resPath, Encoding.UTF8).Trim();
                        detailMsg = res;
                        if (res.StartsWith("OK|", StringComparison.Ordinal) && res.IndexOf("port=0", StringComparison.Ordinal) < 0)
                        {
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                detailMsg = ex.Message;
            }
            finally
            {
                try { if (File.Exists(psPath)) File.Delete(psPath); } catch { }
                try { if (File.Exists(resPath)) File.Delete(resPath); } catch { }
            }
            return false;
        }

        private static string RunCmdQuick(string fileName, string args)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(fileName, args)
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using (Process p = Process.Start(psi))
                {
                    if (p == null) return "(failed to start)";
                    string so = p.StandardOutput.ReadToEnd();
                    string se = p.StandardError.ReadToEnd();
                    p.WaitForExit(4500);
                    string res = (so + "\n" + se).Trim();
                    return string.IsNullOrEmpty(res) ? "(empty)" : res;
                }
            }
            catch (Exception ex) { return "(err: " + ex.Message + ")"; }
        }

        public static string RunDeepLanDiagnostics(string selectedIp, int port, string lastTunnelLog, string proxyHost, int proxyPort)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("=== TimeHover LAN Wormhole Deep Diagnostics ===");
            sb.AppendLine("Selected URL: http://" + selectedIp + ":" + port.ToString(CultureInfo.InvariantCulture) + "/");
            sb.AppendLine("v2rayN/TUN Active: " + IsV2RayTunActive());

            // 1. Self TCP reachability test on loopback and LAN IP
            sb.AppendLine("Loopback TCP Test (127.0.0.1:" + port + "): " + TestTcpConnect("127.0.0.1", port));
            sb.AppendLine("LAN IP TCP Test (" + selectedIp + ":" + port + "): " + TestTcpConnect(selectedIp, port));

            // 2. Detected LAN interfaces
            sb.AppendLine("\n[Network Interfaces (UP IPv4)]");
            List<LanInterfaceOption> ifs = DetectLanInterfaces();
            for (int i = 0; i < ifs.Count; i++)
                sb.AppendLine(" - " + ifs[i].Ip + " | " + ifs[i].Name + " | Gateway=" + ifs[i].HasGateway);

            // 3. Active Windows Network Profile & Firewall Policy & 3rd-Party Firewall/AV
            sb.AppendLine("\n[Windows Network Profile]");
            sb.AppendLine(RunCmdQuick("powershell.exe", "-NoProfile -Command \"Get-NetConnectionProfile | Select-Object Name,InterfaceAlias,NetworkCategory | Format-Table -AutoSize | Out-String\""));

            sb.AppendLine("[Windows Firewall Profiles]");
            sb.AppendLine(RunCmdQuick("powershell.exe", "-NoProfile -Command \"Get-NetFirewallProfile | Select-Object Name,Enabled,DefaultInboundAction,AllowInboundRules | Format-Table -AutoSize | Out-String\""));

            sb.AppendLine("[TimeHover Firewall Rules]");
            sb.AppendLine(RunCmdQuick("powershell.exe", "-NoProfile -Command \"Get-NetFirewallRule -DisplayName 'TimeHover*' -ErrorAction SilentlyContinue | Select-Object DisplayName,Enabled,Direction,Action,Profile | Format-Table -AutoSize | Out-String\""));

            sb.AppendLine("[3rd-Party Firewall / Antivirus Products]");
            sb.AppendLine(RunCmdQuick("powershell.exe", "-NoProfile -Command \"Get-CimInstance -Namespace root/SecurityCenter2 -ClassName FirewallProduct -ErrorAction SilentlyContinue | Select-Object displayName,productState | Format-Table -AutoSize | Out-String\""));

            sb.AppendLine("[Listening Socket Check]");
            sb.AppendLine(RunCmdQuick("cmd.exe", "/c netstat -ano -p TCP | findstr :" + port.ToString(CultureInfo.InvariantCulture)));

            sb.AppendLine("[LAN ARP Neighbors on Subnet]");
            string prefix = selectedIp;
            int lastDot = selectedIp.LastIndexOf('.');
            if (lastDot > 0) prefix = selectedIp.Substring(0, lastDot + 1);
            sb.AppendLine(RunCmdQuick("cmd.exe", "/c arp -a | findstr " + prefix));

            sb.AppendLine("\n[Router & Phone Reachability Test (AP Isolation Check)]");
            string gwIp = prefix + "1";
            sb.AppendLine("Ping Router (" + gwIp + "): " + PingHostQuick(gwIp));
            sb.AppendLine("Router Web TCP (" + gwIp + ":80): " + TestTcpConnect(gwIp, 80));
            sb.AppendLine("Ping Phone Candidate (" + prefix + "100): " + PingHostQuick(prefix + "100"));

            sb.AppendLine("\n[v2rayN / Local Proxy & OpenSSH Tunnel Diagnostics]");
            List<KeyValuePair<string, int>> proxies = DiscoverActiveLocalProxies(proxyHost, proxyPort);
            sb.AppendLine("Configured Proxy (" + proxyHost + ":" + proxyPort + "): " + TestTcpConnect(proxyHost, proxyPort));
            if (proxies.Count == 0)
            {
                sb.AppendLine("Active Local Proxies Detected: (none)");
            }
            else
            {
                StringBuilder pList = new StringBuilder();
                for (int i = 0; i < proxies.Count; i++)
                {
                    if (i > 0) pList.Append(", ");
                    pList.Append(proxies[i].Key).Append(":").Append(proxies[i].Value.ToString(CultureInfo.InvariantCulture));
                }
                sb.AppendLine("Active Local Proxies Detected: " + pList.ToString());
            }
            sb.AppendLine("OpenSSH Version: " + RunCmdQuick("ssh.exe", "-V"));
            sb.AppendLine("Last Tunnel Output:\n" + (string.IsNullOrEmpty(lastTunnelLog) ? "(none)" : lastTunnelLog));

            return sb.ToString().Trim();
        }

        private static string PingHostQuick(string host)
        {
            try
            {
                using (Ping ping = new Ping())
                {
                    PingReply reply = ping.Send(host, 1200);
                    if (reply != null && reply.Status == IPStatus.Success)
                        return "OK (" + reply.RoundtripTime.ToString(CultureInfo.InvariantCulture) + "ms)";
                    return (reply != null) ? reply.Status.ToString() : "NoReply";
                }
            }
            catch (Exception ex)
            {
                string detail = (ex.InnerException != null && !string.IsNullOrEmpty(ex.InnerException.Message))
                    ? ex.InnerException.Message
                    : ex.Message;
                return "ERR (" + detail + ")";
            }
        }

        private static string TestTcpConnect(string host, int port)
        {
            try
            {
                using (TcpClient c = new TcpClient())
                {
                    IAsyncResult ar = c.BeginConnect(host, port, null, null);
                    bool ok = ar.AsyncWaitHandle.WaitOne(1200);
                    if (ok && c.Connected) { c.EndConnect(ar); return "PASS"; }
                    return "TIMEOUT";
                }
            }
            catch (Exception ex) { return "FAIL (" + ex.Message + ")"; }
        }

        public void Start()
        {
            if (_listener != null) return;
            _token = GenerateSecureToken(14);
            _cts = new CancellationTokenSource();

            int bindPort = (_preferredPort >= 1024 && _preferredPort <= 65535) ? _preferredPort : 0;
            try
            {
                _listener = new TcpListener(IPAddress.Any, bindPort);
                _listener.Start();
            }
            catch
            {
                // Self-healing fallback to ephemeral port if preferred port is occupied
                _listener = new TcpListener(IPAddress.Any, 0);
                _listener.Start();
            }
            _port = ((IPEndPoint)_listener.LocalEndpoint).Port;

            CancellationToken ct = _cts.Token;
            Task acceptLoop = Task.Run(async delegate
            {
                while (!ct.IsCancellationRequested)
                {
                    bool transientErr = false;
                    try
                    {
                        TcpClient client = await _listener.AcceptTcpClientAsync();
                        if (!_connGate.Wait(0))
                        {
                            try { client.Close(); } catch { }
                            continue;
                        }
                        Task bg = Task.Run(delegate
                        {
                            try { HandleClient(client, ct); }
                            finally { try { _connGate.Release(); } catch { } }
                        });
                        if (bg == null) { }
                    }
                    catch
                    {
                        if (ct.IsCancellationRequested) break;
                        transientErr = true;
                    }
                    if (transientErr)
                    {
                        try { await Task.Delay(120, ct); } catch { break; }
                    }
                }
            });
            if (acceptLoop == null) { }
        }

        public string BuildUrl(string ip)
        {
            if (!string.IsNullOrEmpty(_publicTunnelUrl))
            {
                return _publicTunnelUrl.TrimEnd('/') + "/?t=" + _token;
            }
            return string.Format(CultureInfo.InvariantCulture, "http://{0}:{1}/?t={2}", ip, _port, _token);
        }

        public static List<KeyValuePair<string, int>> DiscoverActiveLocalProxies(string configuredHost, int configuredPort)
        {
            List<KeyValuePair<string, int>> candidates = new List<KeyValuePair<string, int>>();
            Action<string, int> addCand = delegate (string h, int p)
            {
                if (string.IsNullOrWhiteSpace(h) || p < 1 || p > 65535) return;
                string hh = h.Trim();
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (string.Equals(candidates[i].Key, hh, StringComparison.OrdinalIgnoreCase) && candidates[i].Value == p) return;
                }
                candidates.Add(new KeyValuePair<string, int>(hh, p));
            };

            // 1. Configured proxy from AppSettings (e.g. v2rayN 127.0.0.1:10808)
            addCand(configuredHost, configuredPort);

            // 2. Active Windows System Proxy from Registry
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings"))
                {
                    if (rk != null)
                    {
                        object enObj = rk.GetValue("ProxyEnable");
                        int en = (enObj is int) ? (int)enObj : 0;
                        string ps = rk.GetValue("ProxyServer") as string;
                        if (en == 1 && !string.IsNullOrWhiteSpace(ps))
                        {
                            string[] parts = ps.Split(new char[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
                            for (int i = 0; i < parts.Length; i++)
                            {
                                string entry = parts[i].Trim();
                                int eq = entry.IndexOf('=');
                                if (eq >= 0) entry = entry.Substring(eq + 1).Trim();
                                entry = entry.Replace("http://", string.Empty).Replace("https://", string.Empty).Replace("socks5://", string.Empty).Replace("socks://", string.Empty);
                                int col = entry.LastIndexOf(':');
                                int pp;
                                if (col > 0 && int.TryParse(entry.Substring(col + 1), out pp))
                                {
                                    addCand(entry.Substring(0, col), pp);
                                }
                            }
                        }
                    }
                }
            }
            catch { }

            // 3. Common local VPN/Proxy ports (v2rayN SOCKS/HTTP, Nekoray, Clash, Hiddify, Sing-box)
            int[] commonPorts = new int[] { 10808, 10809, 2080, 2081, 7890, 7897, 1080 };
            for (int i = 0; i < commonPorts.Length; i++) addCand("127.0.0.1", commonPorts[i]);

            List<KeyValuePair<string, int>> active = new List<KeyValuePair<string, int>>();
            for (int i = 0; i < candidates.Count; i++)
            {
                if (TestTcpConnect(candidates[i].Key, candidates[i].Value) == "PASS")
                {
                    active.Add(candidates[i]);
                }
            }
            return active;
        }

        private static string EnsureEphemeralSshKey(string sshExePath, Action<string> log)
        {
            try
            {
                string keyPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "timehover_tunnel_ed25519");
                if (File.Exists(keyPath)) return keyPath;

                string sshDir = System.IO.Path.GetDirectoryName(sshExePath);
                string keygenExe = !string.IsNullOrEmpty(sshDir) ? System.IO.Path.Combine(sshDir, "ssh-keygen.exe") : "ssh-keygen.exe";
                if (!File.Exists(keygenExe)) keygenExe = "ssh-keygen.exe";

                ProcessStartInfo psi = new ProcessStartInfo(keygenExe, "-t ed25519 -N \"\" -f \"" + keyPath + "\" -q")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    CreateNoWindow = true
                };
                using (Process p = Process.Start(psi))
                {
                    if (p != null) p.WaitForExit(5000);
                }
                if (File.Exists(keyPath))
                {
                    try
                    {
                        RunCmdQuick("icacls.exe", "\"" + keyPath + "\" /inheritance:r /grant:r \"" + Environment.UserName + ":(R,W)\"");
                    }
                    catch { }
                    if (log != null) log("SSH ephemeral key ready.");
                    return keyPath;
                }
            }
            catch (Exception ex)
            {
                if (log != null) log("ssh-keygen note: " + ex.Message);
            }
            return string.Empty;
        }

        private static string TryExtractTunnelUrl(string line)
        {
            if (string.IsNullOrEmpty(line)) return null;
            int searchFrom = 0;
            while (searchFrom < line.Length)
            {
                int idx = line.IndexOf("https://", searchFrom, StringComparison.OrdinalIgnoreCase);
                if (idx < 0) break;
                int end = idx + 8;
                while (end < line.Length)
                {
                    char c = line[end];
                    if (char.IsWhiteSpace(c) || c == '"' || c == '\'' || c == '<' || c == '>' || c == ')' || c == ']' || c == ',') break;
                    end++;
                }
                string cand = line.Substring(idx, end - idx).TrimEnd('.', ';', ':', '/');
                searchFrom = end;

                Uri uri;
                if (!Uri.TryCreate(cand, UriKind.Absolute, out uri)) continue;
                string host = (uri.Host ?? string.Empty).ToLowerInvariant();
                if (string.IsNullOrEmpty(host)) continue;

                // Strictly match actual public tunnel subdomains (never marketing/docs URLs like pinggy.io or localhost.run/docs!)
                bool isValidHost =
                    host.EndsWith(".pinggy-free.link", StringComparison.Ordinal) ||
                    host.EndsWith(".pinggy.link", StringComparison.Ordinal) ||
                    host.EndsWith(".pinggy.net", StringComparison.Ordinal) ||
                    host.EndsWith(".pinggy.online", StringComparison.Ordinal) ||
                    host.EndsWith(".lhr.life", StringComparison.Ordinal) ||
                    host.EndsWith(".lhrtunnel.link", StringComparison.Ordinal) ||
                    host.EndsWith(".serveousercontent.com", StringComparison.Ordinal) ||
                    (host.EndsWith(".serveo.net", StringComparison.Ordinal) && host.Length > ".serveo.net".Length) ||
                    host.EndsWith(".trycloudflare.com", StringComparison.Ordinal);

                if (isValidHost)
                {
                    return uri.Scheme + "://" + uri.Host;
                }
            }
            return null;
        }

        private static string FindCloudflaredExe()
        {
            try
            {
                string exeDir = System.IO.Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
                if (!string.IsNullOrEmpty(exeDir))
                {
                    string beside = System.IO.Path.Combine(exeDir, "cloudflared.exe");
                    if (File.Exists(beside)) return beside;
                }
                string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                string[] extra = new string[]
                {
                    System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "cloudflared", "cloudflared.exe"),
                    System.IO.Path.Combine(localApp, "Microsoft", "WinGet", "Links", "cloudflared.exe")
                };
                for (int i = 0; i < extra.Length; i++)
                {
                    if (File.Exists(extra[i])) return extra[i];
                }
                string whereOut = RunCmdQuick("where.exe", "cloudflared.exe");
                if (!string.IsNullOrEmpty(whereOut) && whereOut.IndexOf("cloudflared.exe", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    string first = whereOut.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)[0].Trim();
                    if (File.Exists(first)) return first;
                }
            }
            catch { }
            return string.Empty;
        }

        // Zero-Install HTTPS Reverse Tunnel via Windows 10/11 OpenSSH + In-Process C# SOCKS5/HTTP Proxy Bridge
        // Bypasses AP Isolation, Ethernet/Wi-Fi modem separation, Windows Firewall, and ISP restrictions seamlessly!
        public void StartBypassTunnel()
        {
            StartBypassTunnel(null);
        }

        public void StartBypassTunnel(string overrideMode)
        {
            StopBypassTunnel();
            string mode = string.IsNullOrWhiteSpace(overrideMode) ? (string.IsNullOrWhiteSpace(ConnectMode) ? "Auto" : ConnectMode) : overrideMode.Trim();
            if (TunnelStateChanged != null) TunnelStateChanged("connecting", "در حال ایجاد تونل امن (" + mode + ")...");

            int localPort = _port;
            string pHost = _proxyHost;
            int pPort = _proxyPort;
            string route = string.IsNullOrWhiteSpace(TunnelRoute) ? "Auto" : TunnelRoute.Trim();
            string proto = string.IsNullOrWhiteSpace(ProxyProtocol) ? "Auto" : ProxyProtocol.Trim();
            string customCmd = CustomTunnelCmd ?? string.Empty;

            Task bg = Task.Run(delegate
            {
                StringBuilder logBuf = new StringBuilder();
                Action<string> appendLog = delegate (string msg)
                {
                    if (string.IsNullOrEmpty(msg)) return;
                    lock (logBuf)
                    {
                        if (logBuf.Length < 4500) logBuf.AppendLine(msg);
                    }
                };

                try
                {
                    string sshExe = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "OpenSSH", "ssh.exe");
                    if (!File.Exists(sshExe)) sshExe = "ssh.exe";

                    List<KeyValuePair<string, int>> activeProxies = DiscoverActiveLocalProxies(pHost, pPort);
                    appendLog("Mode=" + mode + " | Route=" + route + " | Proto=" + proto + " | Active Proxies=" + activeProxies.Count.ToString(CultureInfo.InvariantCulture));
                    for (int i = 0; i < activeProxies.Count; i++)
                    {
                        appendLog("  Proxy[" + i + "]: " + activeProxies[i].Key + ":" + activeProxies[i].Value.ToString(CultureInfo.InvariantCulture));
                    }

                    bool allowProxy = !string.Equals(route, "DirectOnly", StringComparison.OrdinalIgnoreCase) && activeProxies.Count > 0;
                    bool allowDirect = !string.Equals(route, "ProxyOnly", StringComparison.OrdinalIgnoreCase);

                    bool foundUrl = false;
                    int attemptNum = 0;

                    // 1. Custom Tunnel Command mode (ngrok / bore / frpc / tailscale / custom ssh)
                    if (string.Equals(mode, "Custom", StringComparison.OrdinalIgnoreCase))
                    {
                        if (string.IsNullOrWhiteSpace(customCmd))
                        {
                            appendLog("Custom tunnel command is empty in Settings.");
                        }
                        else
                        {
                            attemptNum++;
                            string expanded = customCmd.Replace("{PORT}", localPort.ToString(CultureInfo.InvariantCulture));
                            appendLog("--- Attempt #" + attemptNum + ": Custom (" + expanded + ") ---");
                            string proxyEnv = allowProxy ? ("http://" + activeProxies[0].Key + ":" + activeProxies[0].Value.ToString(CultureInfo.InvariantCulture)) : null;
                            foundUrl = RunTunnelProcessAndWait("cmd.exe", "/c " + expanded, proxyEnv, appendLog, logBuf, 16000, true);
                        }
                    }

                    // 2. Cloudflare Quick Tunnel (when explicitly requested OR in Auto mode if cloudflared.exe is installed)
                    if (!foundUrl && !_disposed && (string.Equals(mode, "Cloudflared", StringComparison.OrdinalIgnoreCase) || string.Equals(mode, "Auto", StringComparison.OrdinalIgnoreCase)))
                    {
                        string cfExe = FindCloudflaredExe();
                        if (!string.IsNullOrEmpty(cfExe))
                        {
                            attemptNum++;
                            StopBypassTunnel();
                            appendLog("--- Attempt #" + attemptNum + ": cloudflared HTTP2 ---");
                            string cfArgs = string.Format(CultureInfo.InvariantCulture, "tunnel --no-autoupdate --protocol http2 --url http://127.0.0.1:{0}", localPort);
                            string proxyEnv = allowProxy ? ("http://" + activeProxies[0].Key + ":" + activeProxies[0].Value.ToString(CultureInfo.InvariantCulture)) : null;
                            foundUrl = RunTunnelProcessAndWait(cfExe, cfArgs, proxyEnv, appendLog, logBuf, 15000, false);
                        }
                        else if (string.Equals(mode, "Cloudflared", StringComparison.OrdinalIgnoreCase))
                        {
                            appendLog("cloudflared.exe not found in PATH or TimeHover folder.");
                        }
                    }

                    // 3. OpenSSH Zero-Install Tunnels (Pinggy + localhost.run) via In-Process SOCKS5/HTTP Bridge and/or Direct
                    if (!foundUrl && !_disposed && !string.Equals(mode, "Custom", StringComparison.OrdinalIgnoreCase) && !string.Equals(mode, "Cloudflared", StringComparison.OrdinalIgnoreCase))
                    {
                        string ephemKey = EnsureEphemeralSshKey(sshExe, appendLog);
                        string keyOpts = !string.IsNullOrEmpty(ephemKey)
                            ? ("-i \"" + ephemKey + "\" -o IdentitiesOnly=yes -o BatchMode=yes ")
                            : "-o PubkeyAuthentication=no -o BatchMode=yes ";
                        string noKeyOpts = "-o PubkeyAuthentication=no -o BatchMode=yes ";
                        string baseOpts = "-o StrictHostKeyChecking=no -o UserKnownHostsFile=NUL -o CheckHostIP=no -o ServerAliveInterval=25 -o ServerAliveCountMax=3 -o ConnectTimeout=12 -o ExitOnForwardFailure=yes -T ";

                        bool wantPinggy = string.Equals(mode, "Auto", StringComparison.OrdinalIgnoreCase) || string.Equals(mode, "Pinggy", StringComparison.OrdinalIgnoreCase);
                        bool wantLhr = string.Equals(mode, "Auto", StringComparison.OrdinalIgnoreCase) || string.Equals(mode, "LocalhostRun", StringComparison.OrdinalIgnoreCase);

                        List<string[]> plan = new List<string[]>();
                        if (allowProxy)
                        {
                            if (wantPinggy) plan.Add(new string[] { "Pinggy via Proxy", "1", "a.pinggy.io", "443", "free", string.Format(CultureInfo.InvariantCulture, "-R0:127.0.0.1:{0}", localPort), keyOpts });
                            if (wantLhr) plan.Add(new string[] { "localhost.run via Proxy", "1", "localhost.run", "22", "nokey", string.Format(CultureInfo.InvariantCulture, "-R 80:127.0.0.1:{0}", localPort), noKeyOpts });
                        }
                        if (allowDirect)
                        {
                            if (wantPinggy) plan.Add(new string[] { "Pinggy Direct", "0", "a.pinggy.io", "443", "free", string.Format(CultureInfo.InvariantCulture, "-R0:127.0.0.1:{0}", localPort), keyOpts });
                            if (wantLhr) plan.Add(new string[] { "localhost.run Direct", "0", "localhost.run", "22", "nokey", string.Format(CultureInfo.InvariantCulture, "-R 80:127.0.0.1:{0}", localPort), noKeyOpts });
                        }

                        for (int idx = 0; idx < plan.Count && !foundUrl && !_disposed; idx++)
                        {
                            string[] step = plan[idx];
                            bool useProxy = (step[1] == "1");
                            string targetHost = step[2];
                            int targetPort = int.Parse(step[3], CultureInfo.InvariantCulture);
                            string sshUser = step[4];
                            string fwdSpec = step[5];
                            string authOpts = step[6];

                            int proxyPasses = useProxy ? Math.Min(activeProxies.Count, 2) : 1;
                            for (int pi = 0; pi < proxyPasses && !foundUrl && !_disposed; pi++)
                            {
                                attemptNum++;
                                StopBypassTunnel();
                                appendLog("--- Attempt #" + attemptNum + ": " + step[0] + (useProxy ? (" (" + activeProxies[pi].Key + ":" + activeProxies[pi].Value + ")") : "") + " ---");

                                string sshArgs;
                                if (useProxy)
                                {
                                    LocalProxySshBridge bridge = new LocalProxySshBridge(activeProxies[pi].Key, activeProxies[pi].Value, targetHost, targetPort, proto, appendLog);
                                    bridge.Start();
                                    _tunnelBridge = bridge;
                                    sshArgs = string.Format(
                                        CultureInfo.InvariantCulture,
                                        "-p {0} {1}{2}{3} {4}@127.0.0.1",
                                        bridge.LocalPort, authOpts, baseOpts, fwdSpec, sshUser);
                                }
                                else
                                {
                                    sshArgs = string.Format(
                                        CultureInfo.InvariantCulture,
                                        "-p {0} {1}{2}{3} {4}@{5}",
                                        targetPort, authOpts, baseOpts, fwdSpec, sshUser, targetHost);
                                }

                                foundUrl = RunTunnelProcessAndWait(sshExe, sshArgs, null, appendLog, logBuf, 14000, false);
                            }
                        }
                    }

                    lock (logBuf) { _lastTunnelLog = logBuf.ToString().Trim(); }
                    if (!foundUrl)
                    {
                        StopBypassTunnel();
                        if (TunnelStateChanged != null) TunnelStateChanged("error", "تونل HTTPS برقرار نشد — برای جزئیات «کپی گزارش عیب‌یابی» را بزنید.");
                    }
                }
                catch (Exception ex)
                {
                    appendLog("Exception: " + ex.Message);
                    lock (logBuf) { _lastTunnelLog = logBuf.ToString().Trim(); }
                    StopBypassTunnel();
                    if (TunnelStateChanged != null) TunnelStateChanged("error", "خطا در ایجاد تونل: " + ex.Message);
                }
            });
            if (bg == null) { }
        }

        private bool RunTunnelProcessAndWait(string exePath, string args, string httpProxyEnv, Action<string> appendLog, StringBuilder logBuf, int waitMs, bool allowAnyPublicUrl)
        {
            bool foundUrl = false;
            ProcessStartInfo psi = new ProcessStartInfo(exePath, args)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = true,
                CreateNoWindow = true
            };
            if (!string.IsNullOrEmpty(httpProxyEnv))
            {
                try
                {
                    psi.EnvironmentVariables["HTTP_PROXY"] = httpProxyEnv;
                    psi.EnvironmentVariables["HTTPS_PROXY"] = httpProxyEnv;
                }
                catch { }
            }

            Process proc = Process.Start(psi);
            if (proc == null)
            {
                appendLog("Failed to start: " + exePath);
                return false;
            }
            _tunnelProc = proc;

            Action<string> scanLine = delegate (string line)
            {
                if (string.IsNullOrEmpty(line)) return;
                appendLog(line);
                if (foundUrl) return;
                string extracted = TryExtractTunnelUrl(line);
                if (string.IsNullOrEmpty(extracted) && allowAnyPublicUrl)
                {
                    int hIdx = line.IndexOf("https://", StringComparison.OrdinalIgnoreCase);
                    if (hIdx < 0) hIdx = line.IndexOf("http://", StringComparison.OrdinalIgnoreCase);
                    if (hIdx >= 0)
                    {
                        int end = hIdx;
                        while (end < line.Length && !char.IsWhiteSpace(line[end]) && line[end] != '"' && line[end] != '\'') end++;
                        string cand = line.Substring(hIdx, end - hIdx).TrimEnd('.', ',', ';', ')');
                        Uri u;
                        if (Uri.TryCreate(cand, UriKind.Absolute, out u) && !string.Equals(u.Host, "127.0.0.1", StringComparison.Ordinal) && !string.Equals(u.Host, "localhost", StringComparison.OrdinalIgnoreCase))
                        {
                            extracted = u.Scheme + "://" + u.Authority;
                        }
                    }
                }
                if (!string.IsNullOrEmpty(extracted))
                {
                    foundUrl = true;
                    _publicTunnelUrl = extracted;
                    lock (logBuf) { _lastTunnelLog = logBuf.ToString().Trim(); }
                    if (TunnelStateChanged != null) TunnelStateChanged("connected", extracted);
                }
            };

            proc.OutputDataReceived += delegate (object s, DataReceivedEventArgs e) { scanLine(e.Data); };
            proc.ErrorDataReceived += delegate (object s, DataReceivedEventArgs e) { scanLine(e.Data); };
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();

            int steps = Math.Max(4, waitMs / 400);
            for (int i = 0; i < steps && !foundUrl && !proc.HasExited && !_disposed; i++)
            {
                Thread.Sleep(400);
            }
            return foundUrl;
        }

        public void StopBypassTunnel()
        {
            _publicTunnelUrl = string.Empty;
            Process p = _tunnelProc;
            _tunnelProc = null;
            if (p != null)
            {
                try { if (!p.HasExited) p.Kill(); } catch { }
                try { p.Dispose(); } catch { }
            }
            LocalProxySshBridge b = _tunnelBridge;
            _tunnelBridge = null;
            if (b != null)
            {
                try { b.Dispose(); } catch { }
            }
        }

        public void AddSharedFile(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path)) return;
            lock (_sync)
            {
                for (int i = 0; i < _sharedFiles.Count; i++)
                {
                    if (string.Equals(_sharedFiles[i].FullPath, path, StringComparison.OrdinalIgnoreCase)) return;
                }
                FileInfo fi = new FileInfo(path);
                _sharedFiles.Add(new WormholeSharedFile
                {
                    FullPath = fi.FullName,
                    FileName = fi.Name,
                    SizeBytes = fi.Length
                });
            }
        }

        public void RemoveSharedFile(string fullPath)
        {
            lock (_sync)
            {
                for (int i = _sharedFiles.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(_sharedFiles[i].FullPath, fullPath, StringComparison.OrdinalIgnoreCase))
                    {
                        _sharedFiles.RemoveAt(i);
                    }
                }
            }
        }

        public List<WormholeSharedFile> GetSharedFilesSnapshot()
        {
            lock (_sync) { return new List<WormholeSharedFile>(_sharedFiles); }
        }

        public void SetSharedClipboardText(string text)
        {
            lock (_sync) { _sharedClipText = text ?? string.Empty; }
        }

        public void SetBurnSecret(string secretText)
        {
            lock (_sync)
            {
                WipeBurnBytesLocked();
                if (!string.IsNullOrEmpty(secretText))
                {
                    _burnSecretUtf8 = Encoding.UTF8.GetBytes(secretText);
                    _burnConsumed = false;
                }
            }
        }

        private void WipeBurnBytesLocked()
        {
            if (_burnSecretUtf8 != null)
            {
                Array.Clear(_burnSecretUtf8, 0, _burnSecretUtf8.Length);
                _burnSecretUtf8 = null;
            }
        }

        private bool TryConsumeBurnSecret(out string secret)
        {
            secret = null;
            lock (_sync)
            {
                if (_burnSecretUtf8 == null || _burnSecretUtf8.Length == 0) return false;
                secret = Encoding.UTF8.GetString(_burnSecretUtf8);
                WipeBurnBytesLocked();
                _burnConsumed = true;
            }
            if (BurnSecretConsumed != null) BurnSecretConsumed();
            return true;
        }

        private void GetBurnStatus(out bool ready, out bool burned)
        {
            lock (_sync)
            {
                ready = (_burnSecretUtf8 != null && _burnSecretUtf8.Length > 0);
                burned = _burnConsumed;
            }
        }

        private static string GenerateSecureToken(int hexLen)
        {
            byte[] buf = new byte[(hexLen + 1) / 2];
            using (RNGCryptoServiceProvider rng = new RNGCryptoServiceProvider()) { rng.GetBytes(buf); }
            StringBuilder sb = new StringBuilder(hexLen);
            for (int i = 0; i < buf.Length; i++) sb.Append(buf[i].ToString("x2"));
            return sb.ToString().Substring(0, hexLen);
        }

        private static bool FixedTimeEquals(string a, string b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= (a[i] ^ b[i]);
            return diff == 0;
        }

        private static string ReadAsciiLine(NetworkStream ns, int maxLen)
        {
            StringBuilder sb = new StringBuilder(64);
            byte[] one = new byte[1];
            while (sb.Length < maxLen)
            {
                int r = ns.Read(one, 0, 1);
                if (r <= 0) return null;
                if (one[0] == 10) break;
                if (one[0] != 13) sb.Append((char)one[0]);
            }
            return sb.ToString();
        }

        private static long CopyBodyToStream(NetworkStream ns, Stream dest, long contentLength, bool isChunked, long maxBytes, CancellationToken ct)
        {
            long total = 0;
            byte[] buf = new byte[65536];
            if (isChunked)
            {
                while (!ct.IsCancellationRequested && total < maxBytes)
                {
                    string sizeLine = ReadAsciiLine(ns, 128);
                    if (sizeLine == null) break;
                    int semi = sizeLine.IndexOf(';');
                    if (semi >= 0) sizeLine = sizeLine.Substring(0, semi);
                    long chunkSize;
                    if (!long.TryParse(sizeLine.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out chunkSize) || chunkSize <= 0)
                    {
                        break;
                    }
                    long rem = chunkSize;
                    while (rem > 0 && !ct.IsCancellationRequested)
                    {
                        int toRead = (int)Math.Min(buf.Length, rem);
                        int n = ns.Read(buf, 0, toRead);
                        if (n <= 0) return total;
                        if (total < maxBytes)
                        {
                            int toWrite = (int)Math.Min(n, maxBytes - total);
                            dest.Write(buf, 0, toWrite);
                            total += toWrite;
                        }
                        rem -= n;
                    }
                    ReadAsciiLine(ns, 16); // consume trailing CRLF after chunk
                }
                return total;
            }

            long target = Math.Min(maxBytes, Math.Max(0, contentLength));
            while (total < target && !ct.IsCancellationRequested)
            {
                int n = ns.Read(buf, 0, (int)Math.Min(buf.Length, target - total));
                if (n <= 0) break;
                dest.Write(buf, 0, n);
                total += n;
            }
            return total;
        }

        private static string ReadBodyUtf8(NetworkStream ns, long contentLength, bool isChunked, int maxBytes, CancellationToken ct)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                CopyBodyToStream(ns, ms, contentLength, isChunked, maxBytes, ct);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }

        private static string JsonEscape(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            StringBuilder sb = new StringBuilder(s.Length + 8);
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\') sb.Append("\\\\");
                else if (c == '"') sb.Append("\\\"");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\t') sb.Append("\\t");
                else sb.Append(c);
            }
            return sb.ToString();
        }

        private void HandleClient(TcpClient client, CancellationToken ct)
        {
            using (client)
            {
                try
                {
                    client.NoDelay = true;
                    client.ReceiveTimeout = 20000;
                    client.SendTimeout = 20000;
                    NetworkStream ns = client.GetStream();

                    MemoryStream headerBuf = new MemoryStream();
                    byte[] one = new byte[1];
                    int tail = 0;
                    while (headerBuf.Length < 16384)
                    {
                        int r = ns.Read(one, 0, 1);
                        if (r <= 0) return;
                        headerBuf.WriteByte(one[0]);
                        if ((tail == 0 || tail == 2) && one[0] == 13) tail++;
                        else if ((tail == 1 || tail == 3) && one[0] == 10) tail++;
                        else tail = (one[0] == 13) ? 1 : 0;
                        if (tail == 4) break;
                    }

                    string headerText = Encoding.ASCII.GetString(headerBuf.ToArray());
                    string[] lines = headerText.Split(new string[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries);
                    if (lines.Length == 0) return;

                    string[] reqParts = lines[0].Split(' ');
                    if (reqParts.Length < 2) return;
                    string method = reqParts[0].ToUpperInvariant();
                    string rawTarget = reqParts[1];

                    long contentLength = 0;
                    bool isChunked = false;
                    bool expectContinue = false;
                    string forwardedFor = string.Empty;
                    string wsKey = string.Empty;
                    string upgradeHdr = string.Empty;
                    for (int i = 1; i < lines.Length; i++)
                    {
                        int col = lines[i].IndexOf(':');
                        if (col <= 0) continue;
                        string hk = lines[i].Substring(0, col).Trim();
                        string hv = lines[i].Substring(col + 1).Trim();
                        if (string.Equals(hk, "Content-Length", StringComparison.OrdinalIgnoreCase)) long.TryParse(hv, out contentLength);
                        else if (string.Equals(hk, "Transfer-Encoding", StringComparison.OrdinalIgnoreCase) && hv.IndexOf("chunked", StringComparison.OrdinalIgnoreCase) >= 0) isChunked = true;
                        else if (string.Equals(hk, "Expect", StringComparison.OrdinalIgnoreCase) && hv.IndexOf("100-continue", StringComparison.OrdinalIgnoreCase) >= 0) expectContinue = true;
                        else if (string.Equals(hk, "Sec-WebSocket-Key", StringComparison.OrdinalIgnoreCase)) wsKey = hv;
                        else if (string.Equals(hk, "Upgrade", StringComparison.OrdinalIgnoreCase)) upgradeHdr = hv;
                        else if (string.Equals(hk, "X-Forwarded-For", StringComparison.OrdinalIgnoreCase) || string.Equals(hk, "CF-Connecting-IP", StringComparison.OrdinalIgnoreCase))
                        {
                            if (string.IsNullOrEmpty(forwardedFor)) forwardedFor = hv.Split(',')[0].Trim();
                        }
                    }
                    if (expectContinue)
                    {
                        byte[] cont = Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                        ns.Write(cont, 0, cont.Length);
                        ns.Flush();
                    }

                    string pathPart = rawTarget;
                    Dictionary<string, string> query = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    int qIdx = rawTarget.IndexOf('?');
                    if (qIdx >= 0)
                    {
                        pathPart = rawTarget.Substring(0, qIdx);
                        string qs = rawTarget.Substring(qIdx + 1);
                        string[] pairs = qs.Split('&');
                        for (int i = 0; i < pairs.Length; i++)
                        {
                            int eq = pairs[i].IndexOf('=');
                            if (eq > 0)
                            {
                                string k = Uri.UnescapeDataString(pairs[i].Substring(0, eq));
                                string v = Uri.UnescapeDataString(pairs[i].Substring(eq + 1).Replace('+', ' '));
                                query[k] = v;
                            }
                        }
                    }

                    if (pathPart == "/favicon.ico")
                    {
                        SendTextResponse(ns, 204, "No Content", "image/x-icon", string.Empty);
                        return;
                    }

                    string reqToken;
                    if (!query.TryGetValue("t", out reqToken) || !FixedTimeEquals(reqToken, _token))
                    {
                        SendTextResponse(ns, 403, "Forbidden", "text/plain; charset=utf-8", "403 Forbidden - Invalid Wormhole Token");
                        return;
                    }

                    if (method == "OPTIONS")
                    {
                        SendTextResponse(ns, 204, "No Content", "text/plain", string.Empty);
                        return;
                    }

                    if (method == "GET" && pathPart == "/ping")
                    {
                        SendTextResponse(ns, 200, "OK", "application/json", "{\"ok\":true,\"ws\":" + (UseWebSocket ? "true" : "false") + "}");
                        return;
                    }

                    if (method == "GET" && pathPart == "/ws" && UseWebSocket && !string.IsNullOrEmpty(wsKey) && upgradeHdr.IndexOf("websocket", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        HandleWebSocketSession(client, ns, wsKey, ct);
                        return;
                    }

                    if (method == "GET" && pathPart == "/monitors")
                    {
                        List<RemoteMonitorInfo> mons = PhoneRemoteMirrorEngine.GetMonitors();
                        StringBuilder msb = new StringBuilder();
                        msb.Append("[");
                        for (int i = 0; i < mons.Count; i++)
                        {
                            if (i > 0) msb.Append(",");
                            msb.Append("{\"idx\":").Append(mons[i].Index.ToString(CultureInfo.InvariantCulture))
                               .Append(",\"label\":\"").Append(JsonEscape(mons[i].Label))
                               .Append("\",\"w\":").Append(mons[i].Width.ToString(CultureInfo.InvariantCulture))
                               .Append(",\"h\":").Append(mons[i].Height.ToString(CultureInfo.InvariantCulture))
                               .Append(",\"primary\":").Append(mons[i].IsPrimary ? "true" : "false").Append("}");
                        }
                        if (mons.Count > 1)
                        {
                            msb.Append(",{\"idx\":-1,\"label\":\"همه مانیتورها (یکجا)\",\"w\":0,\"h\":0,\"primary\":false}");
                        }
                        msb.Append("]");
                        SendTextResponse(ns, 200, "OK", "application/json; charset=utf-8", msb.ToString());
                        return;
                    }

                    if (method == "GET" && pathPart == "/state")
                    {
                        List<WormholeSharedFile> snapFiles = GetSharedFilesSnapshot();
                        string snapClip;
                        lock (_sync) { snapClip = _sharedClipText ?? string.Empty; }
                        StringBuilder jsb = new StringBuilder();
                        jsb.Append("{\"ok\":true,\"clip\":\"").Append(JsonEscape(snapClip)).Append("\",\"files\":[");
                        for (int i = 0; i < snapFiles.Count; i++)
                        {
                            if (i > 0) jsb.Append(",");
                            jsb.Append("{\"idx\":").Append(i.ToString(CultureInfo.InvariantCulture))
                               .Append(",\"name\":\"").Append(JsonEscape(snapFiles[i].FileName))
                               .Append("\",\"size\":\"").Append(JsonEscape(FormatBytes(snapFiles[i].SizeBytes))).Append("\"}");
                        }
                        jsb.Append("]}");
                        SendTextResponse(ns, 200, "OK", "application/json; charset=utf-8", jsb.ToString());
                        return;
                    }

                    if ((method == "GET" || method == "HEAD") && (pathPart == "/" || pathPart == "/index.html"))
                    {
                        try
                        {
                            IPEndPoint remEp = client.Client.RemoteEndPoint as IPEndPoint;
                            string ipLabel = (remEp != null) ? remEp.Address.ToString() : "unknown";
                            if (!string.IsNullOrEmpty(_publicTunnelUrl) && (ipLabel == "127.0.0.1" || ipLabel == "::1"))
                            {
                                ipLabel = string.IsNullOrEmpty(forwardedFor) ? "HTTPS-Tunnel" : ("Tunnel:" + forwardedFor);
                            }
                            if (PhoneConnected != null) PhoneConnected(ipLabel);
                        }
                        catch { }
                        SendTextResponse(ns, 200, "OK", "text/html; charset=utf-8", method == "HEAD" ? string.Empty : BuildMobilePageHtml());
                        return;
                    }

                    if (method == "GET" && pathPart == "/frame")
                    {
                        if (!AllowScreenMirror) { SendTextResponse(ns, 403, "Forbidden", "text/plain; charset=utf-8", "Disabled"); return; }
                        int scrIdx = 0;
                        int maxW = 1100;
                        long qual = 60;
                        if (string.Equals(DefaultMirrorQuality, "Fast", StringComparison.OrdinalIgnoreCase)) { maxW = 800; qual = 45; }
                        else if (string.Equals(DefaultMirrorQuality, "High", StringComparison.OrdinalIgnoreCase)) { maxW = 1440; qual = 75; }
                        else if (string.Equals(DefaultMirrorQuality, "Ultra", StringComparison.OrdinalIgnoreCase)) { maxW = 1920; qual = 84; }
                        string sVal; int tmpI;
                        if (query.TryGetValue("s", out sVal) && int.TryParse(sVal, out tmpI)) scrIdx = tmpI;
                        if (query.TryGetValue("w", out sVal) && int.TryParse(sVal, out tmpI)) maxW = Math.Max(480, Math.Min(2560, tmpI));
                        if (query.TryGetValue("q", out sVal) && int.TryParse(sVal, out tmpI)) qual = Math.Max(25, Math.Min(92, tmpI));
                        byte[] jpg = PhoneRemoteMirrorEngine.CaptureScreenJpeg(scrIdx, maxW, qual);
                        if (jpg != null && jpg.Length > 0)
                        {
                            byte[] hdrBytes = Encoding.ASCII.GetBytes(string.Format(
                                CultureInfo.InvariantCulture,
                                "HTTP/1.1 200 OK\r\nContent-Type: image/jpeg\r\nContent-Length: {0}\r\nCache-Control: no-store, no-cache\r\nConnection: close\r\n\r\n",
                                jpg.Length));
                            ns.Write(hdrBytes, 0, hdrBytes.Length);
                            ns.Write(jpg, 0, jpg.Length);
                            ns.Flush();
                        }
                        else
                        {
                            SendTextResponse(ns, 503, "Service Unavailable", "text/plain", "No frame");
                        }
                        return;
                    }

                    if (method == "GET" && pathPart == "/stream")
                    {
                        if (!AllowScreenMirror) { SendTextResponse(ns, 403, "Forbidden", "text/plain; charset=utf-8", "Disabled"); return; }
                        if (!_streamGate.Wait(0)) { SendTextResponse(ns, 503, "Service Unavailable", "text/plain; charset=utf-8", "Busy"); return; }
                        try
                        {
                            int scrIdx = 0;
                            int maxW = 1100;
                            long qual = 60;
                            if (string.Equals(DefaultMirrorQuality, "Fast", StringComparison.OrdinalIgnoreCase)) { maxW = 800; qual = 45; }
                            else if (string.Equals(DefaultMirrorQuality, "High", StringComparison.OrdinalIgnoreCase)) { maxW = 1440; qual = 75; }
                            else if (string.Equals(DefaultMirrorQuality, "Ultra", StringComparison.OrdinalIgnoreCase)) { maxW = 1920; qual = 84; }
                            string sVal; int tmpI;
                            if (query.TryGetValue("s", out sVal) && int.TryParse(sVal, out tmpI)) scrIdx = tmpI;
                            if (query.TryGetValue("w", out sVal) && int.TryParse(sVal, out tmpI)) maxW = Math.Max(480, Math.Min(2560, tmpI));
                            if (query.TryGetValue("q", out sVal) && int.TryParse(sVal, out tmpI)) qual = Math.Max(25, Math.Min(92, tmpI));
                            StreamMjpegLoop(ns, scrIdx, maxW, qual, ct);
                        }
                        finally { try { _streamGate.Release(); } catch { } }
                        return;
                    }

                    if ((method == "POST" || method == "GET") && pathPart == "/tap")
                    {
                        if (!AllowRemoteControl || !AllowScreenMirror) { SendTextResponse(ns, 403, "Forbidden", "application/json", "{\"ok\":false}"); return; }
                        string sx, sy, sbtn; double nx, ny;
                        if (query.TryGetValue("x", out sx) && query.TryGetValue("y", out sy) &&
                            double.TryParse(sx, NumberStyles.Float, CultureInfo.InvariantCulture, out nx) &&
                            double.TryParse(sy, NumberStyles.Float, CultureInfo.InvariantCulture, out ny))
                        {
                            int scrIdx = 0;
                            string ss;
                            if (query.TryGetValue("s", out ss)) int.TryParse(ss, out scrIdx);
                            bool isRight = query.TryGetValue("btn", out sbtn) && string.Equals(sbtn, "right", StringComparison.OrdinalIgnoreCase);
                            PhoneRemoteMirrorEngine.ClickNormalizedScreen(scrIdx, nx, ny, isRight);
                        }
                        SendTextResponse(ns, 200, "OK", "application/json", "{\"ok\":true}");
                        return;
                    }

                    if ((method == "POST" || method == "GET") && pathPart.StartsWith("/rm/"))
                    {
                        if (!AllowRemoteControl) { SendTextResponse(ns, 403, "Forbidden", "application/json", "{\"ok\":false}"); return; }
                        if (pathPart == "/rm/move")
                        {
                            string sdx, sdy; int dx = 0, dy = 0;
                            if (query.TryGetValue("dx", out sdx)) int.TryParse(sdx, out dx);
                            if (query.TryGetValue("dy", out sdy)) int.TryParse(sdy, out dy);
                            PhoneRemoteMirrorEngine.MoveMouseRelative(dx, dy);
                            SendTextResponse(ns, 200, "OK", "application/json", "{\"ok\":true}");
                            return;
                        }
                        if (pathPart == "/rm/click")
                        {
                            string sbtn;
                            PhoneRemoteMirrorEngine.MouseClick(query.TryGetValue("btn", out sbtn) && string.Equals(sbtn, "right", StringComparison.OrdinalIgnoreCase));
                            SendTextResponse(ns, 200, "OK", "application/json", "{\"ok\":true}");
                            return;
                        }
                        if (pathPart == "/rm/scroll")
                        {
                            string sdy; int dy = 0;
                            if (query.TryGetValue("dy", out sdy)) int.TryParse(sdy, out dy);
                            PhoneRemoteMirrorEngine.MouseScroll(dy);
                            SendTextResponse(ns, 200, "OK", "application/json", "{\"ok\":true}");
                            return;
                        }
                        if (pathPart == "/rm/key")
                        {
                            string act;
                            if (query.TryGetValue("a", out act)) PhoneRemoteMirrorEngine.ExecuteRemoteAction(act);
                            SendTextResponse(ns, 200, "OK", "application/json", "{\"ok\":true}");
                            return;
                        }
                        if (pathPart == "/rm/type")
                        {
                            PhoneRemoteMirrorEngine.TypeUnicodeText(ReadBodyUtf8(ns, contentLength, isChunked, 16384, ct));
                            SendTextResponse(ns, 200, "OK", "application/json", "{\"ok\":true}");
                            return;
                        }
                    }

                    if (method == "GET" && pathPart == "/burn/status")
                    {
                        if (!AllowBurnVault) { SendTextResponse(ns, 403, "Forbidden", "application/json", "{\"ok\":false}"); return; }
                        bool ready, burned;
                        GetBurnStatus(out ready, out burned);
                        SendTextResponse(ns, 200, "OK", "application/json", string.Format("{{\"ready\":{0},\"burned\":{1}}}", ready ? "true" : "false", burned ? "true" : "false"));
                        return;
                    }

                    if (method == "POST" && pathPart == "/burn")
                    {
                        if (!AllowBurnVault) { SendTextResponse(ns, 403, "Forbidden", "application/json", "{\"ok\":false}"); return; }
                        string secret;
                        if (TryConsumeBurnSecret(out secret))
                            SendTextResponse(ns, 200, "OK", "application/json; charset=utf-8", "{\"ok\":true,\"secret\":\"" + JsonEscape(secret) + "\"}");
                        else
                            SendTextResponse(ns, 410, "Gone", "application/json; charset=utf-8", "{\"ok\":false,\"burned\":true}");
                        return;
                    }

                    if (method == "GET" && pathPart.StartsWith("/dl/"))
                    {
                        if (!AllowFiles) { SendTextResponse(ns, 403, "Forbidden", "text/plain", "Disabled"); return; }
                        int idx;
                        if (int.TryParse(pathPart.Substring(4), out idx))
                        {
                            WormholeSharedFile sf = null;
                            lock (_sync) { if (idx >= 0 && idx < _sharedFiles.Count) sf = _sharedFiles[idx]; }
                            if (sf != null && File.Exists(sf.FullPath))
                            {
                                StreamFileResponse(ns, sf);
                                if (FileDownloadedByPhone != null) FileDownloadedByPhone(sf.FileName);
                                return;
                            }
                        }
                        SendTextResponse(ns, 404, "Not Found", "text/plain", "File not found");
                        return;
                    }

                    if (method == "POST" && pathPart == "/upload")
                    {
                        if (!AllowFiles) { SendTextResponse(ns, 403, "Forbidden", "text/plain", "Disabled"); return; }
                        if (contentLength < 0 || contentLength > MaxUploadBytes) { SendTextResponse(ns, 413, "Payload Too Large", "text/plain", "Too large"); return; }
                        string rawName;
                        if (!query.TryGetValue("name", out rawName) || string.IsNullOrWhiteSpace(rawName)) rawName = "phone-file-" + DateTime.Now.ToString("HHmmss") + ".bin";
                        string safeName = SanitizeFileName(rawName);
                        if (!Directory.Exists(_receiveDir)) Directory.CreateDirectory(_receiveDir);
                        string destPath = GetUniqueFilePath(_receiveDir, safeName);

                        long received = 0;
                        using (FileStream fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            received = CopyBodyToStream(ns, fs, contentLength, isChunked, MaxUploadBytes, ct);
                        }
                        SendTextResponse(ns, 200, "OK", "application/json", "{\"ok\":true}");
                        if (FileReceivedFromPhone != null) FileReceivedFromPhone(destPath, received);
                        return;
                    }

                    if (method == "POST" && pathPart == "/clip")
                    {
                        if (!AllowFiles) { SendTextResponse(ns, 403, "Forbidden", "application/json", "{\"ok\":false}"); return; }
                        string txt = ReadBodyUtf8(ns, contentLength, isChunked, 262144, ct);
                        SendTextResponse(ns, 200, "OK", "application/json", "{\"ok\":true}");
                        if (!string.IsNullOrEmpty(txt) && TextReceivedFromPhone != null) TextReceivedFromPhone(txt);
                        return;
                    }

                    SendTextResponse(ns, 404, "Not Found", "text/plain", "Not Found");
                }
                catch { }
            }
        }

        // Pure C# 5 RFC 6455 WebSocket Engine: 60Hz Trackpad + Instant Keys + Client-Ack Adaptive Binary Screen Stream
        private void HandleWebSocketSession(TcpClient client, NetworkStream ns, string wsKey, CancellationToken ct)
        {
            string accept;
            using (SHA1 sha1 = SHA1.Create())
            {
                byte[] hash = sha1.ComputeHash(Encoding.ASCII.GetBytes(wsKey.Trim() + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"));
                accept = Convert.ToBase64String(hash);
            }
            string resp = "HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: " + accept + "\r\n\r\n";
            byte[] respBytes = Encoding.ASCII.GetBytes(resp);
            ns.Write(respBytes, 0, respBytes.Length);
            ns.Flush();

            client.ReceiveTimeout = 0;
            client.SendTimeout = 15000;
            object writeLock = new object();
            bool mirActive = false;
            int mirScreen = 0;
            int mirW = 1100;
            long mirQ = 60;

            Action sendOneFrame = delegate
            {
                if (!mirActive || !AllowScreenMirror || ct.IsCancellationRequested) return;
                byte[] jpg = PhoneRemoteMirrorEngine.CaptureScreenJpeg(mirScreen, mirW, mirQ);
                if (jpg != null && jpg.Length > 0)
                {
                    SendWsFrame(ns, writeLock, 0x02, jpg);
                }
            };

            try
            {
                while (!ct.IsCancellationRequested && !_disposed)
                {
                    byte opcode;
                    byte[] payload = ReadWsFrame(ns, out opcode);
                    if (payload == null) break;

                    if (opcode == 0x08) // Close
                    {
                        SendWsFrame(ns, writeLock, 0x08, new byte[0]);
                        break;
                    }
                    if (opcode == 0x09) // Ping -> Pong
                    {
                        SendWsFrame(ns, writeLock, 0x0A, payload);
                        continue;
                    }
                    if (opcode != 0x01) continue; // Text commands

                    string msg = Encoding.UTF8.GetString(payload);
                    if (string.IsNullOrEmpty(msg)) continue;

                    if (msg == "nf")
                    {
                        sendOneFrame();
                        continue;
                    }
                    if (msg.StartsWith("mv|", StringComparison.Ordinal))
                    {
                        if (!AllowRemoteControl) continue;
                        string[] p = msg.Split('|');
                        int dx, dy;
                        if (p.Length >= 3 && int.TryParse(p[1], out dx) && int.TryParse(p[2], out dy))
                            PhoneRemoteMirrorEngine.MoveMouseRelative(dx, dy);
                    }
                    else if (msg.StartsWith("ck|", StringComparison.Ordinal))
                    {
                        if (!AllowRemoteControl) continue;
                        PhoneRemoteMirrorEngine.MouseClick(msg.IndexOf("right", StringComparison.OrdinalIgnoreCase) >= 0);
                    }
                    else if (msg.StartsWith("sc|", StringComparison.Ordinal))
                    {
                        if (!AllowRemoteControl) continue;
                        int dy;
                        if (int.TryParse(msg.Substring(3), out dy)) PhoneRemoteMirrorEngine.MouseScroll(dy);
                    }
                    else if (msg.StartsWith("ky|", StringComparison.Ordinal))
                    {
                        if (!AllowRemoteControl) continue;
                        PhoneRemoteMirrorEngine.ExecuteRemoteAction(msg.Substring(3));
                    }
                    else if (msg.StartsWith("ty|", StringComparison.Ordinal))
                    {
                        if (!AllowRemoteControl) continue;
                        PhoneRemoteMirrorEngine.TypeUnicodeText(msg.Substring(3));
                    }
                    else if (msg.StartsWith("tp|", StringComparison.Ordinal))
                    {
                        if (!AllowRemoteControl || !AllowScreenMirror) continue;
                        string[] p = msg.Split('|');
                        int sIdx; double nx, ny;
                        if (p.Length >= 5 && int.TryParse(p[1], out sIdx) &&
                            double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out nx) &&
                            double.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out ny))
                        {
                            PhoneRemoteMirrorEngine.ClickNormalizedScreen(sIdx, nx, ny, string.Equals(p[4], "right", StringComparison.OrdinalIgnoreCase));
                        }
                    }
                    else if (msg.StartsWith("mr|", StringComparison.Ordinal))
                    {
                        string[] p = msg.Split('|');
                        int onVal, sIdx, wVal, qVal;
                        if (p.Length >= 5 && int.TryParse(p[1], out onVal) && int.TryParse(p[2], out sIdx) && int.TryParse(p[3], out wVal) && int.TryParse(p[4], out qVal))
                        {
                            mirActive = (onVal == 1) && AllowScreenMirror;
                            mirScreen = sIdx;
                            mirW = Math.Max(480, Math.Min(2560, wVal));
                            mirQ = Math.Max(25, Math.Min(92, qVal));
                            if (mirActive) sendOneFrame();
                        }
                    }
                }
            }
            catch { }
        }

        private static bool ReadExactStream(NetworkStream ns, byte[] buf, int count)
        {
            int off = 0;
            while (off < count)
            {
                int n = ns.Read(buf, off, count - off);
                if (n <= 0) return false;
                off += n;
            }
            return true;
        }

        private static byte[] ReadWsFrame(NetworkStream ns, out byte opcode)
        {
            opcode = 0;
            byte[] h2 = new byte[2];
            if (!ReadExactStream(ns, h2, 2)) return null;
            opcode = (byte)(h2[0] & 0x0F);
            bool masked = (h2[1] & 0x80) != 0;
            long len = (h2[1] & 0x7F);
            if (len == 126)
            {
                byte[] ext = new byte[2];
                if (!ReadExactStream(ns, ext, 2)) return null;
                len = (ext[0] << 8) | ext[1];
            }
            else if (len == 127)
            {
                byte[] ext = new byte[8];
                if (!ReadExactStream(ns, ext, 8)) return null;
                len = 0;
                for (int i = 0; i < 8; i++) len = (len << 8) | ext[i];
            }
            if (len < 0 || len > 1048576) return null;

            byte[] mask = null;
            if (masked)
            {
                mask = new byte[4];
                if (!ReadExactStream(ns, mask, 4)) return null;
            }
            byte[] data = new byte[len];
            if (len > 0 && !ReadExactStream(ns, data, (int)len)) return null;
            if (masked && mask != null)
            {
                for (int i = 0; i < data.Length; i++) data[i] = (byte)(data[i] ^ mask[i & 3]);
            }
            return data;
        }

        private static void SendWsFrame(NetworkStream ns, object writeLock, byte opcode, byte[] payload)
        {
            if (payload == null) payload = new byte[0];
            int len = payload.Length;
            byte[] header;
            if (len < 126)
            {
                header = new byte[2];
                header[0] = (byte)(0x80 | (opcode & 0x0F));
                header[1] = (byte)len;
            }
            else if (len <= 65535)
            {
                header = new byte[4];
                header[0] = (byte)(0x80 | (opcode & 0x0F));
                header[1] = 126;
                header[2] = (byte)((len >> 8) & 0xFF);
                header[3] = (byte)(len & 0xFF);
            }
            else
            {
                header = new byte[10];
                header[0] = (byte)(0x80 | (opcode & 0x0F));
                header[1] = 127;
                long l64 = len;
                for (int i = 7; i >= 0; i--) header[2 + (7 - i)] = (byte)((l64 >> (i * 8)) & 0xFF);
            }
            lock (writeLock)
            {
                ns.Write(header, 0, header.Length);
                if (len > 0) ns.Write(payload, 0, len);
                ns.Flush();
            }
        }

        private void StreamMjpegLoop(NetworkStream ns, int screenIndex, int maxWidth, long jpegQuality, CancellationToken ct)
        {
            byte[] hdrBytes = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: multipart/x-mixed-replace; boundary=frame\r\nCache-Control: no-store, no-cache\r\nPragma: no-cache\r\nConnection: close\r\n\r\n");
            ns.Write(hdrBytes, 0, hdrBytes.Length);
            ns.Flush();
            while (!ct.IsCancellationRequested && AllowScreenMirror)
            {
                byte[] jpg = PhoneRemoteMirrorEngine.CaptureScreenJpeg(screenIndex, maxWidth, jpegQuality);
                if (jpg != null && jpg.Length > 0)
                {
                    byte[] pBytes = Encoding.ASCII.GetBytes(string.Format(CultureInfo.InvariantCulture, "--frame\r\nContent-Type: image/jpeg\r\nContent-Length: {0}\r\n\r\n", jpg.Length));
                    ns.Write(pBytes, 0, pBytes.Length);
                    ns.Write(jpg, 0, jpg.Length);
                    ns.Write(new byte[] { 13, 10 }, 0, 2);
                    ns.Flush();
                }
                Thread.Sleep(95);
            }
        }

        private static void SendTextResponse(NetworkStream ns, int code, string status, string contentType, string body)
        {
            byte[] data = Encoding.UTF8.GetBytes(body ?? string.Empty);
            byte[] hdrBytes = Encoding.ASCII.GetBytes(string.Format(
                CultureInfo.InvariantCulture,
                "HTTP/1.1 {0} {1}\r\nContent-Type: {2}\r\nContent-Length: {3}\r\nAccess-Control-Allow-Origin: *\r\nAccess-Control-Allow-Methods: GET, POST, OPTIONS\r\nAccess-Control-Allow-Headers: *\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n",
                code, status, contentType, data.Length));
            ns.Write(hdrBytes, 0, hdrBytes.Length);
            ns.Write(data, 0, data.Length);
            ns.Flush();
        }

        private static void StreamFileResponse(NetworkStream ns, WormholeSharedFile sf)
        {
            FileInfo fi = new FileInfo(sf.FullPath);
            byte[] hdrBytes = Encoding.ASCII.GetBytes(string.Format(
                CultureInfo.InvariantCulture,
                "HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Disposition: attachment; filename=\"{0}\"; filename*=UTF-8''{1}\r\nContent-Length: {2}\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n",
                MakeAsciiSafeName(sf.FileName), Uri.EscapeDataString(sf.FileName), fi.Length));
            ns.Write(hdrBytes, 0, hdrBytes.Length);
            byte[] buf = new byte[65536];
            using (FileStream fs = new FileStream(sf.FullPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                int n;
                while ((n = fs.Read(buf, 0, buf.Length)) > 0) ns.Write(buf, 0, n);
            }
            ns.Flush();
        }

        private static string SanitizeFileName(string name)
        {
            string onlyName = System.IO.Path.GetFileName(name ?? "file.bin");
            char[] invalid = System.IO.Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(onlyName.Length);
            for (int i = 0; i < onlyName.Length; i++)
            {
                char c = onlyName[i];
                bool bad = (c == '/' || c == '\\');
                for (int j = 0; !bad && j < invalid.Length; j++) if (c == invalid[j]) bad = true;
                sb.Append(bad ? '_' : c);
            }
            string res = sb.ToString().Trim();
            return (string.IsNullOrEmpty(res) || res == "." || res == "..") ? "file.bin" : res;
        }

        private static string MakeAsciiSafeName(string name)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < name.Length; i++) { char c = name[i]; sb.Append((c >= 32 && c < 127 && c != '"' && c != '\\') ? c : '_'); }
            string res = sb.ToString().Trim();
            return string.IsNullOrEmpty(res) ? "download.bin" : res;
        }

        private static string GetUniqueFilePath(string dir, string fileName)
        {
            string path = System.IO.Path.Combine(dir, fileName);
            if (!File.Exists(path)) return path;
            string stem = System.IO.Path.GetFileNameWithoutExtension(fileName);
            string ext = System.IO.Path.GetExtension(fileName);
            for (int i = 1; i < 1000; i++)
            {
                string cand = System.IO.Path.Combine(dir, string.Format(CultureInfo.InvariantCulture, "{0} ({1}){2}", stem, i, ext));
                if (!File.Exists(cand)) return cand;
            }
            return System.IO.Path.Combine(dir, stem + "-" + Guid.NewGuid().ToString("N").Substring(0, 6) + ext);
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 1024) return bytes + " B";
            if (bytes < 1024 * 1024) return (bytes / 1024.0).ToString("0.0", CultureInfo.InvariantCulture) + " KB";
            if (bytes < 1024L * 1024L * 1024L) return (bytes / (1024.0 * 1024.0)).ToString("0.00", CultureInfo.InvariantCulture) + " MB";
            return (bytes / (1024.0 * 1024.0 * 1024.0)).ToString("0.00", CultureInfo.InvariantCulture) + " GB";
        }

        private static string HtmlEscape(string s)
        {
            if (string.IsNullOrEmpty(s)) return string.Empty;
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
        }

        private string BuildMobilePageHtml()
        {
            List<WormholeSharedFile> files = GetSharedFilesSnapshot();
            string clip;
            lock (_sync) { clip = _sharedClipText; }

            StringBuilder sb = new StringBuilder();
            sb.Append("<!DOCTYPE html><html lang=\"fa\" dir=\"rtl\"><head><meta charset=\"utf-8\">");
            sb.Append("<meta name=\"viewport\" content=\"width=device-width,initial-scale=1,maximum-scale=1,user-scalable=no\">");
            sb.Append("<title>TimeHover Command Deck</title><style>");
            sb.Append("*{box-sizing:border-box}body{margin:0;padding:14px;font-family:system-ui,-apple-system,Tahoma,sans-serif;background:linear-gradient(160deg,#080d1a,#0f172a);color:#f1f5f9;min-height:100vh}");
            sb.Append(".wrap{max-width:480px;margin:0 auto}.tabs{display:flex;gap:6px;margin-bottom:14px;background:rgba(255,255,255,.05);padding:5px;border-radius:14px;border:1px solid rgba(255,255,255,.1)}");
            sb.Append(".tab{flex:1;border:0;background:transparent;color:#94a3b8;padding:8px 4px;border-radius:10px;font-size:11.5px;font-weight:700;cursor:pointer;font-family:inherit}.tab.act{background:#10b981;color:#042f1e}");
            sb.Append(".pane{display:none}.pane.act{display:block}.card{background:rgba(255,255,255,.06);border:1px solid rgba(255,255,255,.11);border-radius:16px;padding:14px;margin-bottom:12px}");
            sb.Append("h1{font-size:16px;margin:0 0 10px;color:#34d399;text-align:center}");
            sb.Append(".btn{display:block;width:100%;text-align:center;background:#10b981;color:#042f1e;font-weight:700;border:0;border-radius:12px;padding:11px;font-size:13.5px;text-decoration:none;cursor:pointer;font-family:inherit}");
            sb.Append(".btn2{background:rgba(56,189,248,.18);color:#7dd3fc;border:1px solid rgba(56,189,248,.35);margin-top:8px}.btnRed{background:rgba(239,68,68,.2);color:#fca5a5;border:1px solid rgba(239,68,68,.4)}");
            sb.Append(".file{display:flex;justify-content:space-between;align-items:center;gap:10px;padding:10px;border-radius:11px;background:rgba(255,255,255,.04);margin-bottom:8px}");
            sb.Append(".fname{font-size:13px;word-break:break-all}.fsize{font-size:11px;color:#94a3b8;direction:ltr}.dl{background:#10b981;color:#042f1e;padding:7px 12px;border-radius:9px;text-decoration:none;font-size:12px;font-weight:700;white-space:nowrap}");
            sb.Append("textarea{width:100%;min-height:72px;border-radius:10px;border:1px solid rgba(255,255,255,.15);background:rgba(15,23,42,.85);color:#f8fafc;padding:10px;font-family:inherit;font-size:13px}");
            sb.Append(".prog{height:7px;border-radius:99px;background:rgba(255,255,255,.1);overflow:hidden;margin-top:10px;display:none}.bar{height:100%;width:0;background:#34d399;transition:width .15s}");
            sb.Append(".st{font-size:12px;color:#34d399;margin-top:8px;min-height:16px}");
            sb.Append(".pad{height:210px;border-radius:16px;background:radial-gradient(circle at 50% 50%,rgba(16,185,129,.12),rgba(15,23,42,.9));border:1.5px solid rgba(52,211,153,.35);touch-action:none;display:flex;align-items:center;justify-content:center;color:#64748b;font-size:12px;user-select:none}");
            sb.Append(".grid2{display:grid;grid-template-columns:1fr 1fr;gap:8px;margin-top:8px}.grid3{display:grid;grid-template-columns:repeat(3,1fr);gap:7px;margin-top:8px}");
            sb.Append(".kbtn{background:rgba(255,255,255,.08);color:#e2e8f0;border:1px solid rgba(255,255,255,.13);border-radius:11px;padding:10px 6px;font-size:12px;font-weight:700;cursor:pointer;font-family:inherit}.kbtn:active{background:rgba(16,185,129,.25)}");
            sb.Append("#scrImg{width:100%;border-radius:12px;border:1px solid rgba(52,211,153,.4);background:#020617;display:block;min-height:180px;object-fit:contain;touch-action:manipulation}");
            sb.Append(".mbar{display:flex;flex-wrap:wrap;gap:6px;margin-bottom:8px}.mpill{flex:1;min-width:85px;background:rgba(255,255,255,.07);color:#cbd5e1;border:1px solid rgba(255,255,255,.15);border-radius:9px;padding:7px 6px;font-size:11.5px;font-weight:700;cursor:pointer;font-family:inherit}.mpill.act{background:#10b981;color:#042f1e;border-color:#34d399}");
            sb.Append(".grid4{display:grid;grid-template-columns:repeat(4,1fr);gap:6px;margin-top:8px}");
            sb.Append("#fsStage{position:fixed;inset:0;z-index:9999;background:#000;display:none;align-items:center;justify-content:center;overflow:hidden;touch-action:none}#fsStage.open{display:flex}");
            sb.Append("#fsImg{max-width:100vw;max-height:100vh;width:100vw;height:100vh;object-fit:contain;display:block;user-select:none;-webkit-user-drag:none}");
            sb.Append("#fsStage.rot #fsImg{width:100vh;height:100vw;max-width:100vh;max-height:100vw;transform:rotate(90deg);transform-origin:center center}");
            sb.Append("#fsBar{position:fixed;top:10px;left:10px;right:10px;z-index:10001;display:flex;flex-wrap:wrap;gap:6px;justify-content:center;background:rgba(15,23,42,.82);backdrop-filter:blur(8px);padding:7px;border-radius:14px;border:1px solid rgba(255,255,255,.16);transition:opacity .2s}#fsBar.hid{opacity:0;pointer-events:none}");
            sb.Append(".fsb{background:rgba(255,255,255,.12);color:#f8fafc;border:1px solid rgba(255,255,255,.18);border-radius:9px;padding:6px 10px;font-size:11.5px;font-weight:700;cursor:pointer;font-family:inherit}.fsb.act{background:#10b981;color:#042f1e}.fsb.red{background:rgba(239,68,68,.35);color:#fecaca}");
            sb.Append("#fsToggle{position:fixed;bottom:14px;right:14px;z-index:10002;background:rgba(15,23,42,.75);color:#34d399;border:1px solid rgba(52,211,153,.5);border-radius:99px;width:40px;height:40px;font-size:16px;cursor:pointer;display:none;align-items:center;justify-content:center}#fsStage.open #fsToggle{display:flex}");
            sb.Append("</style></head><body><div class=\"wrap\"><h1>⚡ مرکز فرماندهی TimeHover</h1><div id=\"connSt\" style=\"text-align:center;font-size:11.5px;color:#94a3b8;margin:-4px 0 10px\">⏳ در حال بررسی ارتباط با کامپیوتر...</div><div class=\"tabs\">");

            int firstTab = AllowFiles ? 0 : (AllowRemoteControl ? 1 : (AllowScreenMirror ? 2 : 3));
            if (AllowFiles) sb.Append("<button class=\"tab").Append(firstTab == 0 ? " act" : "").Append("\" onclick=\"swTab(0,this)\">📁 فایل</button>");
            if (AllowRemoteControl) sb.Append("<button class=\"tab").Append(firstTab == 1 ? " act" : "").Append("\" onclick=\"swTab(1,this)\">🖱️ ریموت</button>");
            if (AllowScreenMirror) sb.Append("<button class=\"tab").Append(firstTab == 2 ? " act" : "").Append("\" onclick=\"swTab(2,this)\">🖥️ مانیتور</button>");
            if (AllowBurnVault) sb.Append("<button class=\"tab").Append(firstTab == 3 ? " act" : "").Append("\" onclick=\"swTab(3,this)\">🔥 یک‌بارخوان</button>");
            sb.Append("</div>");

            sb.Append("<div id=\"p0\" class=\"pane").Append(firstTab == 0 ? " act" : "").Append("\">");
            if (files.Count > 0)
            {
                sb.Append("<div class=\"card\"><div style=\"font-size:13px;font-weight:700;margin-bottom:10px;color:#34d399\">📥 فایل‌های آماده دانلود از کامپیوتر</div>");
                for (int i = 0; i < files.Count; i++)
                {
                    sb.Append("<div class=\"file\"><div><div class=\"fname\">").Append(HtmlEscape(files[i].FileName))
                      .Append("</div><div class=\"fsize\">").Append(HtmlEscape(FormatBytes(files[i].SizeBytes)))
                      .Append("</div></div><a class=\"dl\" href=\"/dl/").Append(i).Append("?t=").Append(_token).Append("\">دانلود</a></div>");
                }
                sb.Append("</div>");
            }
            if (!string.IsNullOrWhiteSpace(clip))
            {
                sb.Append("<div class=\"card\"><div style=\"font-size:13px;font-weight:700;margin-bottom:8px;color:#38bdf8\">📋 کلیپ‌بورد کامپیوتر</div>");
                sb.Append("<textarea id=\"pcClip\" readonly>").Append(HtmlEscape(clip)).Append("</textarea>");
                sb.Append("<button class=\"btn btn2\" onclick=\"navigator.clipboard.writeText(document.getElementById('pcClip').value).then(function(){document.getElementById('cst').textContent='✓ کپی شد!'})\">کپی در گوشی</button><div id=\"cst\" class=\"st\"></div></div>");
            }
            sb.Append("<div class=\"card\"><div style=\"font-size:13px;font-weight:700;margin-bottom:10px;color:#fbbf24\">📤 ارسال فایل یا عکس به کامپیوتر</div>");
            sb.Append("<input id=\"fi\" type=\"file\" multiple style=\"display:none\" onchange=\"uploadFiles(this.files)\">");
            sb.Append("<button class=\"btn\" onclick=\"document.getElementById('fi').click()\">انتخاب عکس، ویدیو یا فایل</button>");
            sb.Append("<div id=\"pw\" class=\"prog\"><div id=\"pb\" class=\"bar\"></div></div><div id=\"ust\" class=\"st\"></div></div>");
            sb.Append("<div class=\"card\"><div style=\"font-size:13px;font-weight:700;margin-bottom:8px;color:#c4b5fd\">💬 ارسال متن به کلیپ‌بورد کامپیوتر</div>");
            sb.Append("<textarea id=\"phTxt\" placeholder=\"متن یا لینک...\"></textarea>");
            sb.Append("<button class=\"btn btn2\" onclick=\"sendText()\">ارسال به کلیپ‌بورد PC</button><div id=\"tst\" class=\"st\"></div></div></div>");

            sb.Append("<div id=\"p1\" class=\"pane").Append(firstTab == 1 ? " act" : "").Append("\">");
            sb.Append("<div class=\"card\"><div id=\"tpad\" class=\"pad\">انگشتتان را اینجا بکشید (ترک‌پد زنده) • ضربه = کلیک</div>");
            sb.Append("<div class=\"grid2\"><button class=\"kbtn\" onclick=\"rmClick('left')\">کلیک چپ</button><button class=\"kbtn\" onclick=\"rmClick('right')\">کلیک راست</button></div>");
            sb.Append("<div class=\"grid2\"><button class=\"kbtn\" onclick=\"rmScroll(240)\">⬆ اسکرول بالا</button><button class=\"kbtn\" onclick=\"rmScroll(-240)\">⬇ اسکرول پایین</button></div></div>");
            sb.Append("<div class=\"card\"><div style=\"font-size:12.5px;font-weight:700;margin-bottom:7px;color:#7dd3fc\">🎙️ کیبورد و تایپ صوتی فارسی مستقیم در کامپیوتر</div>");
            sb.Append("<textarea id=\"voiceBox\" placeholder=\"اینجا تایپ کنید یا میکروفون کیبورد گوشی را بزنید...\"></textarea>");
            sb.Append("<div class=\"grid2\"><button class=\"btn\" onclick=\"rmType()\">تایپ زنده در PC</button><button class=\"kbtn\" onclick=\"rmKey('enter')\">↵ Enter</button></div>");
            sb.Append("<div class=\"grid3\"><button class=\"kbtn\" onclick=\"rmKey('backspace')\">⌫ پاک کردن</button><button class=\"kbtn\" onclick=\"rmKey('space')\">فاصله</button><button class=\"kbtn\" onclick=\"rmKey('esc')\">Esc</button></div></div>");
            sb.Append("<div class=\"card\"><div style=\"font-size:12.5px;font-weight:700;margin-bottom:7px;color:#fbbf24\">🎬 کنترلر مدیا، ارائه و سیستم</div>");
            sb.Append("<div class=\"grid3\"><button class=\"kbtn\" onclick=\"rmKey('prev')\">⏮ قبلی</button><button class=\"kbtn\" onclick=\"rmKey('playpause')\">⏯ پخش/توقف</button><button class=\"kbtn\" onclick=\"rmKey('next')\">⏭ بعدی</button></div>");
            sb.Append("<div class=\"grid3\"><button class=\"kbtn\" onclick=\"rmKey('voldown')\">🔉 کم</button><button class=\"kbtn\" onclick=\"rmKey('volmute')\">🔇 بی‌صدا</button><button class=\"kbtn\" onclick=\"rmKey('volup')\">🔊 زیاد</button></div>");
            sb.Append("<div class=\"grid3\"><button class=\"kbtn\" onclick=\"rmKey('slide_prev')\">➡ اسلاید قبل</button><button class=\"kbtn\" onclick=\"rmKey('slide_next')\">⬅ اسلاید بعد</button><button class=\"kbtn btnRed\" onclick=\"rmKey('lock')\">🔒 قفل PC</button></div></div></div>");

            sb.Append("<div id=\"p2\" class=\"pane").Append(firstTab == 2 ? " act" : "").Append("\">");
            sb.Append("<div class=\"card\"><div style=\"font-size:12.5px;font-weight:700;margin-bottom:8px;color:#34d399\">🖥️ مانیتور زنده کامپیوتر (ضربه = کلیک)</div>");
            sb.Append("<div id=\"monBar\" class=\"mbar\"></div>");
            sb.Append("<img id=\"scrImg\" alt=\"پخش زنده صفحه کامپیوتر\" onclick=\"tapMirror(event,false)\">");
            sb.Append("<div class=\"grid2\"><button class=\"btn\" onclick=\"openFs(false)\">⛶ تمام‌صفحه عمودی</button><button class=\"btn btn2\" style=\"margin-top:0\" onclick=\"openFs(true)\">🔄 تمام‌صفحه افقی</button></div>");
            sb.Append("<div class=\"grid4\"><button class=\"kbtn\" onclick=\"setMirQ(720,42)\">سریع</button><button class=\"kbtn\" onclick=\"setMirQ(1100,60)\">متعادل</button><button class=\"kbtn\" onclick=\"setMirQ(1440,76)\">HD</button><button class=\"kbtn\" onclick=\"setMirQ(1920,85)\">فوق‌العاده</button></div>");
            sb.Append("<div class=\"grid2\"><button id=\"tapModeBtn\" class=\"kbtn\" onclick=\"toggleTapBtn()\">🖱️ حالت ضربه: کلیک چپ</button><button class=\"kbtn\" onclick=\"loadMonitors()\">🔄 بروزرسانی مانیتورها</button></div>");
            sb.Append("<div id=\"mst\" class=\"st\"></div></div></div>");
            sb.Append("<div id=\"fsStage\"><div id=\"fsBar\"><button class=\"fsb\" onclick=\"toggleFsRot()\">🔄 افقی/عمودی</button><button id=\"fsMonBtn\" class=\"fsb\" onclick=\"cycleMonitor()\">🖥️ مانیتور</button><button class=\"fsb\" onclick=\"setMirQ(1100,60)\">متعادل</button><button class=\"fsb\" onclick=\"setMirQ(1600,78)\">HD</button><button class=\"fsb\" onclick=\"setMirQ(1920,86)\">Ultra</button><button id=\"fsTapBtn\" class=\"fsb\" onclick=\"toggleTapBtn()\">چپ</button><button class=\"fsb red\" onclick=\"closeFs()\">✕ خروج</button></div><img id=\"fsImg\" onclick=\"tapMirror(event,true)\"><button id=\"fsToggle\" onclick=\"document.getElementById('fsBar').classList.toggle('hid')\">⚙</button></div>");

            sb.Append("<div id=\"p3\" class=\"pane").Append(firstTab == 3 ? " act" : "").Append("\">");
            sb.Append("<div class=\"card\"><div style=\"font-size:13.5px;font-weight:700;margin-bottom:8px;color:#fbbf24\">🔥 پاکت خودتخریب یک‌بارخوان (RAM-Only)</div>");
            sb.Append("<p style=\"font-size:12px;color:#94a3b8;margin:0 0 12px\">به محض باز کردن پاکت، محتوا فقط یک‌بار نمایش داده شده و در همان میلی‌ثانیه از RAM کامپیوتر صفر و نابود می‌شود.</p>");
            sb.Append("<div id=\"burnBox\"></div></div></div>");

            sb.Append("<script>var TOK='").Append(_token).Append("',USE_WS=").Append(UseWebSocket ? "true" : "false").Append(",mirW=1100,mirQ=60,mirOn=false,mirPoll=null,mirScr=0,mons=[],tapBtn='left',fsOpen=false,fsRot=false,ws=null,wsReady=false,lastBlobUrl=null;");
            sb.Append("function setSt(m,err){var el=document.getElementById('connSt');if(el){el.textContent=m;el.style.color=err?'#fca5a5':'#34d399';}}");
            sb.Append("function api(u,opt){return fetch(u,opt||{}).then(function(r){if(!r.ok)throw new Error('HTTP '+r.status);return r;}).catch(function(e){setSt('⚠️ خطای ارتباط با PC: '+(e&&e.message?e.message:'قطع شد'),true);throw e;});}");
            sb.Append("function wsSend(s){if(wsReady&&ws&&ws.readyState===1){ws.send(s);return true;}return false;}");
            sb.Append("function connectWs(){if(!USE_WS||!window.WebSocket)return;try{var proto=location.protocol==='https:'?'wss://':'ws://';ws=new WebSocket(proto+location.host+'/ws?t='+TOK);ws.binaryType='blob';ws.onopen=function(){wsReady=true;setSt('⚡ متصل (WebSocket کم‌تاخیر) ✓',false);if(mirOn)wsSend('mr|1|'+mirScr+'|'+mirW+'|'+mirQ);};ws.onclose=function(){wsReady=false;if(mirOn&&!mirPoll)pollMir();setTimeout(connectWs,2500);};ws.onerror=function(){wsReady=false;};ws.onmessage=function(ev){if(ev.data instanceof Blob){var u=URL.createObjectURL(ev.data);var prev=lastBlobUrl;lastBlobUrl=u;var target=document.getElementById(fsOpen?'fsImg':'scrImg');if(target){target.onload=function(){if(prev)URL.revokeObjectURL(prev);if(mirOn&&wsReady)wsSend('nf');};target.src=u;}else if(prev){URL.revokeObjectURL(prev);}}};}catch(e){wsReady=false;}}");
            sb.Append("api('/ping?t='+TOK).then(function(){setSt('🟢 متصل به کامپیوتر — آماده فرمان ✓',false);connectWs();}).catch(function(){});");
            sb.Append("function loadMonitors(){api('/monitors?t='+TOK).then(function(r){return r.json()}).then(function(list){mons=list||[];var bar=document.getElementById('monBar');if(!bar)return;if(mons.length<=1){bar.innerHTML='';return;}bar.innerHTML='';mons.forEach(function(m){var b=document.createElement('button');b.className='mpill'+(m.idx===mirScr?' act':'');b.textContent=m.label+(m.w>0?' ('+m.w+'×'+m.h+')':'');b.onclick=function(){mirScr=m.idx;loadMonitors();if(mirOn)startMir();};bar.appendChild(b);});var fb=document.getElementById('fsMonBtn');if(fb){var cur=mons.find(function(x){return x.idx===mirScr})||mons[0];fb.textContent='🖥️ '+(cur?cur.label:'مانیتور');}}).catch(function(){});}");
            sb.Append("function cycleMonitor(){if(!mons||mons.length<=1)return;var i=mons.findIndex(function(x){return x.idx===mirScr});mirScr=mons[(i+1)%mons.length].idx;loadMonitors();if(mirOn)startMir();}");
            sb.Append("function toggleTapBtn(){tapBtn=(tapBtn==='left')?'right':'left';var t=document.getElementById('tapModeBtn');if(t)t.textContent='🖱️ حالت ضربه: '+(tapBtn==='left'?'کلیک چپ':'کلیک راست');var f=document.getElementById('fsTapBtn');if(f)f.textContent=(tapBtn==='left'?'چپ':'راست');}");
            sb.Append("function startMir(){stopMir();mirOn=true;if(wsSend('mr|1|'+mirScr+'|'+mirW+'|'+mirQ))return;pollMir();}");
            sb.Append("function pollMir(){if(!mirOn||wsReady)return;var img=document.getElementById(fsOpen?'fsImg':'scrImg');if(!img)return;img.onload=function(){if(mirOn&&!wsReady)mirPoll=setTimeout(pollMir,180);};img.onerror=function(){if(mirOn&&!wsReady)mirPoll=setTimeout(pollMir,700);};img.src='/frame?t='+TOK+'&s='+mirScr+'&w='+mirW+'&q='+mirQ+'&r='+Date.now();}");
            sb.Append("function stopMir(){mirOn=false;wsSend('mr|0|'+mirScr+'|'+mirW+'|'+mirQ);if(mirPoll){clearTimeout(mirPoll);mirPoll=null;}['scrImg','fsImg'].forEach(function(id){var im=document.getElementById(id);if(im){im.onload=null;im.onerror=null;}});}");
            sb.Append("function openFs(landscape){fsOpen=true;fsRot=!!landscape;var st=document.getElementById('fsStage');st.classList.add('open');st.classList.toggle('rot',fsRot);if(st.requestFullscreen){st.requestFullscreen().catch(function(){});}else if(st.webkitRequestFullscreen){try{st.webkitRequestFullscreen();}catch(e){}}if(mirW<1440){mirW=1440;mirQ=76;}startMir();}");
            sb.Append("function toggleFsRot(){fsRot=!fsRot;document.getElementById('fsStage').classList.toggle('rot',fsRot);}");
            sb.Append("function closeFs(){fsOpen=false;fsRot=false;var st=document.getElementById('fsStage');st.classList.remove('open');st.classList.remove('rot');if(document.fullscreenElement&&document.exitFullscreen){document.exitFullscreen().catch(function(){});}if(mirOn)startMir();}");
            sb.Append("function swTab(i,btn){document.querySelectorAll('.tab').forEach(function(b){b.classList.remove('act')});btn.classList.add('act');document.querySelectorAll('.pane').forEach(function(p,idx){p.classList.toggle('act',idx===i)});if(i===2){loadMonitors();startMir();}else if(mirOn){stopMir();}if(i===3)checkBurn();}");
            sb.Append("function setMirQ(w,q){mirW=w;mirQ=q;if(mirOn)startMir();}");
            sb.Append("function tapMirror(e,isFs){var img=e.target,r=img.getBoundingClientRect();var rx=(e.clientX-r.left)/Math.max(1,r.width),ry=(e.clientY-r.top)/Math.max(1,r.height);var nx=rx,ny=ry;if(isFs&&fsRot){nx=ry;ny=1-rx;}if(img.naturalWidth&&img.naturalHeight){var natA=img.naturalWidth/img.naturalHeight;var dispW=(isFs&&fsRot)?r.height:r.width,dispH=(isFs&&fsRot)?r.width:r.height;var boxA=dispW/Math.max(1,dispH);if(natA>boxA){var hF=boxA/natA;ny=(ny-(1-hF)/2)/hF;}else{var wF=natA/boxA;nx=(nx-(1-wF)/2)/wF;}}nx=Math.max(0,Math.min(1,nx));ny=Math.max(0,Math.min(1,ny));if(!wsSend('tp|'+mirScr+'|'+nx.toFixed(4)+'|'+ny.toFixed(4)+'|'+tapBtn)){api('/tap?t='+TOK+'&s='+mirScr+'&x='+nx.toFixed(4)+'&y='+ny.toFixed(4)+'&btn='+tapBtn,{method:'POST'}).catch(function(){});}var mst=document.getElementById('mst');if(mst)mst.textContent='✓ کلیک روی مانیتور ارسال شد';}");
            sb.Append("function rmClick(b){if(!wsSend('ck|'+b))api('/rm/click?t='+TOK+'&btn='+b,{method:'POST'}).catch(function(){});}");
            sb.Append("function rmScroll(d){if(!wsSend('sc|'+d))api('/rm/scroll?t='+TOK+'&dy='+d,{method:'POST'}).catch(function(){});}");
            sb.Append("function rmKey(a){if(!wsSend('ky|'+a))api('/rm/key?t='+TOK+'&a='+a,{method:'POST'}).catch(function(){});}");
            sb.Append("function rmType(){var el=document.getElementById('voiceBox');if(!el.value)return;var v=el.value;if(wsSend('ty|'+v)){el.value='';return;}api('/rm/type?t='+TOK,{method:'POST',body:v}).then(function(){el.value='';}).catch(function(){});}");
            sb.Append("(function(){var pad=document.getElementById('tpad');if(!pad)return;var lx=0,ly=0,accX=0,accY=0,moved=false,tm=null;pad.addEventListener('touchstart',function(e){if(e.touches.length===1){lx=e.touches[0].clientX;ly=e.touches[0].clientY;moved=false;}},{passive:true});pad.addEventListener('touchmove',function(e){if(e.touches.length===1){var cx=e.touches[0].clientX,cy=e.touches[0].clientY;accX+=(cx-lx)*1.9;accY+=(cy-ly)*1.9;lx=cx;ly=cy;if(Math.abs(accX)>2||Math.abs(accY)>2)moved=true;if(!tm){tm=setTimeout(function(){var dx=Math.round(accX),dy=Math.round(accY);accX=0;accY=0;tm=null;if(dx||dy){if(!wsSend('mv|'+dx+'|'+dy))api('/rm/move?t='+TOK+'&dx='+dx+'&dy='+dy,{method:'POST'}).catch(function(){});}},wsReady?18:60);}}},{passive:true});pad.addEventListener('touchend',function(){if(!moved)rmClick('left');});})();");
            sb.Append("function checkBurn(){var box=document.getElementById('burnBox');api('/burn/status?t='+TOK).then(function(r){return r.json()}).then(function(d){if(d.ready){box.innerHTML='<button class=\"btn btnRed\" onclick=\"openBurn()\">🔥 باز کردن پاکت و نابودسازی فوری</button>';}else if(d.burned){box.innerHTML='<div class=\"st\" style=\"color:#fca5a5\">🔥 این پاکت قبلاً باز شده و برای همیشه از RAM پاک شده است.</div>';}else{box.innerHTML='<div class=\"st\" style=\"color:#94a3b8\">هنوز پاکتی روی کامپیوتر قفل نشده است.</div>';}}).catch(function(){});}");
            sb.Append("function openBurn(){var box=document.getElementById('burnBox');api('/burn?t='+TOK,{method:'POST'}).then(function(r){return r.json()}).then(function(d){if(d.ok){box.innerHTML='<textarea id=\"bSec\" readonly></textarea><button class=\"btn btn2\" onclick=\"navigator.clipboard.writeText(document.getElementById(\\'bSec\\').value)\">کپی متن محرمانه</button><div class=\"st\" style=\"color:#fca5a5\">✓ از حافظه RAM کامپیوتر صفر و نابود شد!</div>';document.getElementById('bSec').value=d.secret;}else{checkBurn();}}).catch(function(){});}");
            sb.Append("async function uploadFiles(files){if(!files||!files.length)return;var pw=document.getElementById('pw'),pb=document.getElementById('pb'),st=document.getElementById('ust');pw.style.display='block';try{for(var i=0;i<files.length;i++){var f=files[i];st.textContent='در حال ارسال ('+(i+1)+'/'+files.length+'): '+f.name;await new Promise(function(res,rej){var x=new XMLHttpRequest();x.open('POST','/upload?t='+TOK+'&name='+encodeURIComponent(f.name));x.upload.onprogress=function(e){if(e.lengthComputable)pb.style.width=Math.round(e.loaded*100/e.total)+'%'};x.onload=function(){if(x.status>=200&&x.status<300)res();else rej(new Error('HTTP '+x.status));};x.onerror=function(){rej(new Error('Network error'))};x.send(f)});}pb.style.width='100%';st.textContent='✓ ارسال با موفقیت کامل شد!';}catch(e){st.textContent='⚠️ خطا در ارسال فایل: '+(e&&e.message?e.message:'ناموفق');}}");
            sb.Append("function sendText(){var v=document.getElementById('phTxt').value;if(!v)return;api('/clip?t='+TOK,{method:'POST',body:v}).then(function(){document.getElementById('tst').textContent='✓ در کلیپ‌بورد کامپیوتر کپی شد!';document.getElementById('phTxt').value='';}).catch(function(){document.getElementById('tst').textContent='⚠️ خطا در ارسال متن';});}");
            sb.Append("</script></div></body></html>");
            return sb.ToString();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            AllowScreenMirror = false;
            AllowRemoteControl = false;
            lock (_sync)
            {
                WipeBurnBytesLocked();
                _sharedClipText = string.Empty;
                _sharedFiles.Clear();
            }
            _token = string.Empty;
            StopBypassTunnel();
            try { if (_cts != null) _cts.Cancel(); } catch { }
            try { if (_listener != null) _listener.Stop(); } catch { }
            try { _connGate.Dispose(); } catch { }
            try { _streamGate.Dispose(); } catch { }
            _listener = null;
        }
    }

    // Pure C# ISO/IEC 18004 QR Code Encoder (Byte Mode, Error Correction Level M, Versions 1..6)
    public static class NativeQrEncoder
    {
        private static readonly int[,] VersionSpecsM = new int[,]
        {
            { 16, 1, 10 },
            { 28, 1, 16 },
            { 44, 1, 26 },
            { 64, 2, 18 },
            { 86, 2, 24 },
            { 108, 4, 16 }
        };

        private static readonly int[] AlignmentCenters = new int[] { 0, 18, 22, 26, 30, 34 };

        public static bool[,] Encode(string text)
        {
            byte[] payload = Encoding.UTF8.GetBytes(text ?? string.Empty);
            int version = -1;
            for (int v = 1; v <= 6; v++) { if (payload.Length <= VersionSpecsM[v - 1, 0] - 2) { version = v; break; } }
            if (version < 0) throw new ArgumentException("QR payload too long for Version 1..6");

            int totalDataCw = VersionSpecsM[version - 1, 0];
            int numBlocks = VersionSpecsM[version - 1, 1];
            int ecPerBlock = VersionSpecsM[version - 1, 2];

            List<int> bits = new List<int>(totalDataCw * 8);
            AppendBits(bits, 0x4, 4);
            AppendBits(bits, payload.Length, 8);
            for (int i = 0; i < payload.Length; i++) AppendBits(bits, payload[i], 8);
            AppendBits(bits, 0, Math.Min(4, totalDataCw * 8 - bits.Count));
            while (bits.Count % 8 != 0) bits.Add(0);

            byte[] dataCw = new byte[totalDataCw];
            int byteIdx = 0;
            for (int i = 0; i < bits.Count; i += 8)
            {
                int b = 0;
                for (int k = 0; k < 8; k++) b = (b << 1) | bits[i + k];
                dataCw[byteIdx++] = (byte)b;
            }
            byte[] pad = new byte[] { 0xEC, 0x11 };
            int pIdx = 0;
            while (byteIdx < totalDataCw) { dataCw[byteIdx++] = pad[pIdx & 1]; pIdx++; }

            int blockDataLen = totalDataCw / numBlocks;
            byte[][] dataBlocks = new byte[numBlocks][];
            byte[][] ecBlocks = new byte[numBlocks][];
            byte[] genPoly = BuildRsGenerator(ecPerBlock);

            for (int b = 0; b < numBlocks; b++)
            {
                dataBlocks[b] = new byte[blockDataLen];
                Array.Copy(dataCw, b * blockDataLen, dataBlocks[b], 0, blockDataLen);
                ecBlocks[b] = ComputeRsRemainder(dataBlocks[b], genPoly);
            }

            List<byte> finalCodewords = new List<byte>(totalDataCw + numBlocks * ecPerBlock);
            for (int i = 0; i < blockDataLen; i++) for (int b = 0; b < numBlocks; b++) finalCodewords.Add(dataBlocks[b][i]);
            for (int i = 0; i < ecPerBlock; i++) for (int b = 0; b < numBlocks; b++) finalCodewords.Add(ecBlocks[b][i]);

            int size = version * 4 + 17;
            bool[,] modules = new bool[size, size];
            bool[,] isFunction = new bool[size, size];

            DrawFinderPattern(modules, isFunction, 0, 0);
            DrawFinderPattern(modules, isFunction, size - 7, 0);
            DrawFinderPattern(modules, isFunction, 0, size - 7);

            for (int i = 8; i < size - 8; i++)
            {
                SetFunc(modules, isFunction, i, 6, (i % 2) == 0);
                SetFunc(modules, isFunction, 6, i, (i % 2) == 0);
            }
            if (version >= 2)
            {
                int c = AlignmentCenters[version - 1];
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                        SetFunc(modules, isFunction, c + dx, c + dy, Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1);
            }
            ReserveFormatAreas(modules, isFunction, size);
            SetFunc(modules, isFunction, 8, size - 8, true);

            int bitTotal = finalCodewords.Count * 8;
            int bitPos = 0;
            bool upward = true;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < size; vert++)
                {
                    int y = upward ? (size - 1 - vert) : vert;
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        if (!isFunction[y, x])
                        {
                            bool bit = false;
                            if (bitPos < bitTotal) { bit = ((finalCodewords[bitPos >> 3] >> (7 - (bitPos & 7))) & 1) != 0; bitPos++; }
                            modules[y, x] = bit;
                        }
                    }
                }
                upward = !upward;
            }

            int bestMask = 0, bestPenalty = int.MaxValue;
            for (int m = 0; m < 8; m++)
            {
                bool[,] cand = (bool[,])modules.Clone();
                ApplyMask(cand, isFunction, size, m);
                DrawFormatBits(cand, size, 0, m);
                int pen = ComputePenalty(cand, size);
                if (pen < bestPenalty) { bestPenalty = pen; bestMask = m; }
            }
            ApplyMask(modules, isFunction, size, bestMask);
            DrawFormatBits(modules, size, 0, bestMask);
            return modules;
        }

        public static BitmapSource RenderToBitmap(string text, int pixelsPerModule)
        {
            bool[,] mat = Encode(text);
            int n = mat.GetLength(0), quiet = 4, totalMods = n + quiet * 2, imgSize = totalMods * pixelsPerModule;
            byte[] pixels = new byte[imgSize * imgSize * 4];
            for (int y = 0; y < imgSize; y++)
            {
                int my = (y / pixelsPerModule) - quiet;
                for (int x = 0; x < imgSize; x++)
                {
                    int mx = (x / pixelsPerModule) - quiet;
                    bool dark = (mx >= 0 && mx < n && my >= 0 && my < n && mat[my, mx]);
                    int idx = (y * imgSize + x) * 4;
                    pixels[idx] = dark ? (byte)28 : (byte)255;
                    pixels[idx + 1] = dark ? (byte)22 : (byte)255;
                    pixels[idx + 2] = dark ? (byte)15 : (byte)255;
                    pixels[idx + 3] = 255;
                }
            }
            WriteableBitmap wb = new WriteableBitmap(imgSize, imgSize, 96, 96, PixelFormats.Bgra32, null);
            wb.WritePixels(new Int32Rect(0, 0, imgSize, imgSize), pixels, imgSize * 4, 0);
            wb.Freeze();
            return wb;
        }

        private static void AppendBits(List<int> bits, int val, int len) { for (int i = len - 1; i >= 0; i--) bits.Add((val >> i) & 1); }
        private static void SetFunc(bool[,] m, bool[,] f, int x, int y, bool dark) { m[y, x] = dark; f[y, x] = true; }
        private static void DrawFinderPattern(bool[,] m, bool[,] f, int ox, int oy)
        {
            int size = m.GetLength(0);
            for (int dy = -1; dy <= 7; dy++)
                for (int dx = -1; dx <= 7; dx++)
                {
                    int x = ox + dx, y = oy + dy;
                    if (x < 0 || y < 0 || x >= size || y >= size) continue;
                    bool dark = (dx >= 0 && dx <= 6 && dy >= 0 && dy <= 6) && (dx == 0 || dx == 6 || dy == 0 || dy == 6 || (dx >= 2 && dx <= 4 && dy >= 2 && dy <= 4));
                    SetFunc(m, f, x, y, dark);
                }
        }
        private static void ReserveFormatAreas(bool[,] m, bool[,] f, int size)
        {
            for (int i = 0; i <= 8; i++) if (i != 6) { f[8, i] = true; f[i, 8] = true; }
            for (int i = size - 8; i < size; i++) { f[8, i] = true; f[i, 8] = true; }
        }
        private static void DrawFormatBits(bool[,] m, int size, int eccFormatBits, int mask)
        {
            int data = (eccFormatBits << 3) | mask, rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ (((rem >> 9) & 1) * 0x537);
            int bits = ((data << 10) | rem) ^ 0x5412;
            for (int i = 0; i <= 5; i++) m[i, 8] = ((bits >> i) & 1) != 0;
            m[7, 8] = ((bits >> 6) & 1) != 0; m[8, 8] = ((bits >> 7) & 1) != 0; m[8, 7] = ((bits >> 8) & 1) != 0;
            for (int i = 9; i < 15; i++) m[8, 14 - i] = ((bits >> i) & 1) != 0;
            for (int i = 0; i < 8; i++) m[8, size - 1 - i] = ((bits >> i) & 1) != 0;
            for (int i = 8; i < 15; i++) m[size - 15 + i, 8] = ((bits >> i) & 1) != 0;
        }
        private static void ApplyMask(bool[,] m, bool[,] f, int size, int mask)
        {
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    if (f[y, x]) continue;
                    bool inv = (mask == 0) ? ((x + y) % 2 == 0) : (mask == 1) ? (y % 2 == 0) : (mask == 2) ? (x % 3 == 0)
                        : (mask == 3) ? ((x + y) % 3 == 0) : (mask == 4) ? (((y / 2) + (x / 3)) % 2 == 0)
                        : (mask == 5) ? (((x * y) % 2) + ((x * y) % 3) == 0) : (mask == 6) ? ((((x * y) % 2) + ((x * y) % 3)) % 2 == 0)
                        : ((((x + y) % 2) + ((x * y) % 3)) % 2 == 0);
                    if (inv) m[y, x] = !m[y, x];
                }
        }
        private static int ComputePenalty(bool[,] m, int size)
        {
            int pen = 0;
            for (int y = 0; y < size; y++)
            {
                int runH = 1, runV = 1;
                for (int x = 1; x < size; x++)
                {
                    if (m[y, x] == m[y, x - 1]) { runH++; if (runH == 5) pen += 3; else if (runH > 5) pen++; } else runH = 1;
                    if (m[x, y] == m[x - 1, y]) { runV++; if (runV == 5) pen += 3; else if (runV > 5) pen++; } else runV = 1;
                }
            }
            for (int y = 0; y < size - 1; y++)
                for (int x = 0; x < size - 1; x++)
                    if (m[y, x] == m[y, x + 1] && m[y, x] == m[y + 1, x] && m[y, x] == m[y + 1, x + 1]) pen += 3;
            return pen;
        }
        private static byte GfMul(byte a, byte b)
        {
            int res = 0, aa = a, bb = b;
            for (int i = 0; i < 8; i++) { if ((bb & 1) != 0) res ^= aa; bool hi = (aa & 0x80) != 0; aa = (aa << 1) & 0xFF; if (hi) aa ^= 0x1D; bb >>= 1; }
            return (byte)res;
        }
        private static byte[] BuildRsGenerator(int degree)
        {
            byte[] poly = new byte[degree]; poly[degree - 1] = 1; byte root = 1;
            for (int i = 0; i < degree; i++) { for (int j = 0; j < degree; j++) { poly[j] = GfMul(poly[j], root); if (j + 1 < degree) poly[j] ^= poly[j + 1]; } root = GfMul(root, 2); }
            return poly;
        }
        private static byte[] ComputeRsRemainder(byte[] data, byte[] gen)
        {
            byte[] rem = new byte[gen.Length];
            for (int i = 0; i < data.Length; i++) { byte factor = (byte)(data[i] ^ rem[0]); Array.Copy(rem, 1, rem, 0, rem.Length - 1); rem[rem.Length - 1] = 0; for (int j = 0; j < gen.Length; j++) rem[j] ^= GfMul(gen[j], factor); }
            return rem;
        }
    }

    // Ultra-Polished Compact Fluent Glass UI for the Unified LAN Wormhole & Phone Controller
    public class LanWormholeWindow : Window
    {
        private readonly LanWormholeServer _server;
        private readonly ComboBox _cmbInterface;
        private readonly ComboBox _cmbTunnelMode;
        private readonly Image _qrImage;
        private readonly TextBlock _urlText;
        private readonly TextBlock _countdownText;
        private readonly TextBlock _liveStatusText;
        private readonly Ellipse _liveStatusDot;
        private readonly Border _dropZone;
        private readonly TextBox _txtBurnSecret;
        private readonly TextBlock _burnStatusText;
        private readonly StackPanel _filesPanel;
        private readonly StackPanel _logPanel;
        private readonly StackPanel _tabFilesPane;
        private readonly StackPanel _tabBurnPane;
        private readonly StackPanel _tabNetPane;
        private readonly Button _tabBtnFiles;
        private readonly Button _tabBtnBurn;
        private readonly Button _tabBtnNet;
        private readonly DispatcherTimer _expiryTimer;
        private DateTime _expiresAt;

        public LanWormholeWindow(string[] initialFiles, AppSettings settings)
        {
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ResizeMode = ResizeMode.NoResize;
            Width = 418;
            SizeToContent = SizeToContent.Height;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            AllowDrop = true;
            FlowDirection = FlowDirection.RightToLeft;

            if (settings != null && !string.IsNullOrWhiteSpace(settings.FontFamilyName))
            {
                try { FontFamily = new FontFamily(settings.FontFamilyName); } catch { }
            }

            _server = new LanWormholeServer(settings);
            if (initialFiles != null)
            {
                for (int i = 0; i < initialFiles.Length; i++) _server.AddSharedFile(initialFiles[i]);
            }
            _server.Start();

            int mins = (settings != null) ? Math.Max(1, Math.Min(60, settings.WormholeTimeoutMinutes)) : 5;
            _expiresAt = DateTime.Now.AddMinutes(mins);

            LinearGradientBrush bgBrush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            bgBrush.GradientStops.Add(new GradientStop(Color.FromArgb(250, 11, 17, 30), 0.0));
            bgBrush.GradientStops.Add(new GradientStop(Color.FromArgb(250, 7, 11, 20), 1.0));

            Border outer = new Border
            {
                CornerRadius = new CornerRadius(24),
                BorderThickness = new Thickness(1.2),
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, 52, 211, 153)),
                Background = bgBrush,
                Padding = new Thickness(18, 16, 18, 16),
                Margin = new Thickness(10)
            };
            outer.Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 24, ShadowDepth = 6, Opacity = 0.6 };

            StackPanel main = new StackPanel();

            // 1. Sleek Top Header
            Grid hdr = new Grid { Margin = new Thickness(0, 0, 0, 12), Cursor = Cursors.SizeAll };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel titleStack = new StackPanel();
            StackPanel titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _liveStatusDot = new Ellipse { Width = 8, Height = 8, Fill = BrushFromHex("#10B981"), Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
            titleRow.Children.Add(_liveStatusDot);
            titleRow.Children.Add(new TextBlock { Text = "کرم‌چاله و کنترلر بی‌سیم", Foreground = Brushes.White, FontSize = 13.8, FontWeight = FontWeights.Bold });
            titleStack.Children.Add(titleRow);

            _liveStatusText = new TextBlock
            {
                Text = string.Format("آماده اتصال روی Wi-Fi • پورت {0} (بدون عبور از پروکسی)", CalendarEngine.ToPersianDigits(_server.Port)),
                Foreground = BrushFromHex("#94A3B8"),
                FontSize = 9.5,
                Margin = new Thickness(0, 2, 0, 0)
            };
            titleStack.Children.Add(_liveStatusText);
            Grid.SetColumn(titleStack, 0);
            hdr.Children.Add(titleStack);

            Border cdPill = new Border
            {
                CornerRadius = new CornerRadius(10),
                Background = BrushFromHex("#1C10B981"),
                BorderBrush = BrushFromHex("#5510B981"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _countdownText = new TextBlock { Text = "۰۵:۰۰", Foreground = BrushFromHex("#6EE7B7"), FontSize = 10.6, FontWeight = FontWeights.Bold, FlowDirection = FlowDirection.LeftToRight };
            cdPill.Child = _countdownText;
            Grid.SetColumn(cdPill, 1);
            hdr.Children.Add(cdPill);

            Button btnClose = MakeRoundedButton("✕", "#24EF4444", "#44EF4444", "#FCA5A5", 10, 28, 28);
            btnClose.Margin = new Thickness(6, 0, 0, 0);
            btnClose.ToolTip = "بستن و تخریب فوری";
            btnClose.Click += delegate { Close(); };
            Grid.SetColumn(btnClose, 2);
            hdr.Children.Add(btnClose);
            hdr.MouseLeftButtonDown += delegate (object s, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) { try { DragMove(); } catch { } } };
            main.Children.Add(hdr);

            // 2. Hero QR Stage Card
            Border qrCard = new Border
            {
                CornerRadius = new CornerRadius(18),
                Background = BrushFromHex("#12FFFFFF"),
                BorderBrush = BrushFromHex("#22FFFFFF"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14, 14, 14, 12),
                Margin = new Thickness(0, 0, 0, 10)
            };
            StackPanel qrStack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };

            Border qrGlow = new Border
            {
                CornerRadius = new CornerRadius(16),
                BorderThickness = new Thickness(2),
                BorderBrush = BrushFromHex("#8810B981"),
                Background = Brushes.White,
                Padding = new Thickness(8),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            qrGlow.Effect = new DropShadowEffect { Color = Color.FromRgb(16, 185, 129), BlurRadius = 18, ShadowDepth = 0, Opacity = 0.28 };
            _qrImage = new Image { Width = 166, Height = 166, Stretch = Stretch.Uniform };
            RenderOptions.SetBitmapScalingMode(_qrImage, BitmapScalingMode.NearestNeighbor);
            qrGlow.Child = _qrImage;
            qrStack.Children.Add(qrGlow);

            Border urlPill = new Border
            {
                CornerRadius = new CornerRadius(9),
                Background = BrushFromHex("#1838BDF8"),
                BorderBrush = BrushFromHex("#4438BDF8"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 4, 11, 4),
                Margin = new Thickness(0, 10, 0, 6),
                HorizontalAlignment = HorizontalAlignment.Center,
                Cursor = Cursors.Hand,
                ToolTip = "کلیک برای کپی آدرس محلی"
            };
            _urlText = new TextBlock { Foreground = BrushFromHex("#7DD3FC"), FontSize = 10.4, FontWeight = FontWeights.SemiBold, FlowDirection = FlowDirection.LeftToRight };
            urlPill.Child = _urlText;
            urlPill.MouseLeftButtonUp += delegate
            {
                try
                {
                    Clipboard.SetText(_urlText.Text);
                    _urlText.Text = "✓ آدرس کپی شد!";
                    DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.4) };
                    t.Tick += delegate { t.Stop(); RefreshQrAndUrl(); };
                    t.Start();
                }
                catch { }
            };
            qrStack.Children.Add(urlPill);

            // Sleek Glass Permission Toggle Pills (Zero ugly default checkboxes!)
            StackPanel pillRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) };
            Button pillRemote = MakeTogglePill("🖱️ ریموت و ترک‌پد", _server.AllowRemoteControl);
            pillRemote.Click += delegate
            {
                _server.AllowRemoteControl = !_server.AllowRemoteControl;
                UpdateTogglePillStyle(pillRemote, "🖱️ ریموت و ترک‌پد", _server.AllowRemoteControl);
            };
            Button pillMirror = MakeTogglePill("🖥️ مانیتور زنده", _server.AllowScreenMirror);
            pillMirror.Margin = new Thickness(6, 0, 0, 0);
            pillMirror.Click += delegate
            {
                _server.AllowScreenMirror = !_server.AllowScreenMirror;
                UpdateTogglePillStyle(pillMirror, "🖥️ مانیتور زنده", _server.AllowScreenMirror);
            };
            Button pillTunnel = MakeRoundedButton("🌐 تونل ضد-محدودیت مودم", "#1C0284C7", "#5538BDF8", "#7DD3FC", 9, 0, 26);
            pillTunnel.Padding = new Thickness(9, 0, 9, 0);
            pillTunnel.FontSize = 9.6;
            pillTunnel.FontWeight = FontWeights.Bold;
            pillTunnel.Margin = new Thickness(6, 0, 0, 0);
            pillTunnel.ToolTip = "دور زدن محدودیت AP Isolation مودم (Wi-Fi به Ethernet) با تونل امن HTTPS بدون نیاز به تنظیمات مودم";
            pillTunnel.Click += delegate
            {
                if (!string.IsNullOrEmpty(_server.PublicTunnelUrl))
                {
                    _server.StopBypassTunnel();
                    pillTunnel.Content = "🌐 تونل ضد-محدودیت مودم";
                    pillTunnel.Background = BrushFromHex("#1C0284C7");
                    pillTunnel.Foreground = BrushFromHex("#7DD3FC");
                    RefreshQrAndUrl();
                    AddLog("📡 بازگشت به حالت شبکه محلی Wi-Fi.");
                }
                else
                {
                    pillTunnel.Content = "⏳ در حال اتصال...";
                    string selMode = _server.ConnectMode;
                    if (_cmbTunnelMode != null)
                    {
                        string[] modeMap = new string[] { "Auto", "Pinggy", "LocalhostRun", "Cloudflared", "Custom" };
                        if (_cmbTunnelMode.SelectedIndex >= 0 && _cmbTunnelMode.SelectedIndex < modeMap.Length) selMode = modeMap[_cmbTunnelMode.SelectedIndex];
                    }
                    _server.StartBypassTunnel(selMode);
                }
            };

            _server.TunnelStateChanged += delegate (string state, string info)
            {
                Dispatcher.InvokeAsync(new Action(delegate
                {
                    if (state == "connected")
                    {
                        pillTunnel.Content = "🌐 تونل HTTPS فعال ✓";
                        pillTunnel.Background = BrushFromHex("#2410B981");
                        pillTunnel.Foreground = BrushFromHex("#6EE7B7");
                        _liveStatusText.Text = "🌐 تونل امن HTTPS فعال است • روی هر گوشی و هر مودمی باز می‌شود ✓";
                        _liveStatusText.Foreground = BrushFromHex("#6EE7B7");
                        RefreshQrAndUrl();
                        AddLog("✓ تونل HTTPS فعال شد؛ QR جدید را با گوشی اسکن کنید!");
                    }
                    else if (state == "error")
                    {
                        pillTunnel.Content = "🌐 تونل ضد-محدودیت مودم";
                        pillTunnel.Background = BrushFromHex("#1C0284C7");
                        pillTunnel.Foreground = BrushFromHex("#7DD3FC");
                        AddLog("! " + info);
                    }
                }));
            };

            pillRow.Children.Add(pillRemote);
            pillRow.Children.Add(pillMirror);
            pillRow.Children.Add(pillTunnel);
            qrStack.Children.Add(pillRow);

            _cmbInterface = new ComboBox { Width = 250, FontSize = 10, Margin = new Thickness(0, 8, 0, 0), FlowDirection = FlowDirection.LeftToRight };
            List<LanInterfaceOption> ifaces = LanWormholeServer.DetectLanInterfaces(_server.IncludeMeshVpn);
            for (int i = 0; i < ifaces.Count; i++) _cmbInterface.Items.Add(ifaces[i]);
            _cmbInterface.SelectedIndex = 0;
            _cmbInterface.SelectionChanged += delegate { RefreshQrAndUrl(); };
            if (ifaces.Count <= 1) _cmbInterface.Visibility = Visibility.Collapsed;
            qrStack.Children.Add(_cmbInterface);

            _cmbTunnelMode = new ComboBox { Width = 250, FontSize = 9.8, Margin = new Thickness(0, 5, 0, 0), ToolTip = "انتخاب سریع موتور تونل اتصال" };
            _cmbTunnelMode.Items.Add("🌐 موتور تونل: هوشمند (سریع‌ترین خودکار)");
            _cmbTunnelMode.Items.Add("⚡ موتور تونل: Pinggy HTTPS (پیشنهادی)");
            _cmbTunnelMode.Items.Add("🔗 موتور تونل: localhost.run HTTPS");
            _cmbTunnelMode.Items.Add("☁️ موتور تونل: Cloudflare (cloudflared)");
            _cmbTunnelMode.Items.Add("🛠️ موتور تونل: دستور سفارشی (Custom)");
            string defM = (_server.ConnectMode ?? "Auto").Trim();
            if (string.Equals(defM, "Pinggy", StringComparison.OrdinalIgnoreCase)) _cmbTunnelMode.SelectedIndex = 1;
            else if (string.Equals(defM, "LocalhostRun", StringComparison.OrdinalIgnoreCase)) _cmbTunnelMode.SelectedIndex = 2;
            else if (string.Equals(defM, "Cloudflared", StringComparison.OrdinalIgnoreCase)) _cmbTunnelMode.SelectedIndex = 3;
            else if (string.Equals(defM, "Custom", StringComparison.OrdinalIgnoreCase)) _cmbTunnelMode.SelectedIndex = 4;
            else _cmbTunnelMode.SelectedIndex = 0;
            qrStack.Children.Add(_cmbTunnelMode);

            qrCard.Child = qrStack;
            main.Children.Add(qrCard);

            // 3. Compact 3-Tab Segmented Control Bar (Clean, Spacious, Zero Clutter!)
            Border segHost = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = BrushFromHex("#10FFFFFF"),
                BorderBrush = BrushFromHex("#1EFFFFFF"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(4),
                Margin = new Thickness(0, 0, 0, 10)
            };
            UniformGrid segGrid = new UniformGrid { Rows = 1 };
            _tabBtnFiles = MakeRoundedButton("📁 فایل و کلیپ‌بورد", "#10B981", "#34D399", "#042F1E", 9, 0, 29);
            _tabBtnFiles.FontWeight = FontWeights.Bold;
            _tabBtnFiles.Margin = new Thickness(2, 0, 2, 0);
            _tabBtnFiles.Click += delegate { SwitchBottomTab(0); };

            _tabBtnBurn = MakeRoundedButton("🔥 پاکت یک‌بارخوان", "#00000000", "#00000000", "#94A3B8", 9, 0, 29);
            _tabBtnBurn.FontWeight = FontWeights.SemiBold;
            _tabBtnBurn.Margin = new Thickness(2, 0, 2, 0);
            _tabBtnBurn.Click += delegate { SwitchBottomTab(1); };

            bool fwPortOk = LanWormholeServer.IsFirewallPortRulePresent(_server.Port);
            bool tunOn = LanWormholeServer.IsV2RayTunActive();
            _tabBtnNet = MakeRoundedButton((fwPortOk && !tunOn) ? "🛡️ شبکه ✓" : "⚠️ فایروال و شبکه", "#00000000", "#00000000", (fwPortOk && !tunOn) ? "#94A3B8" : "#FBBF24", 9, 0, 29);
            _tabBtnNet.FontWeight = FontWeights.SemiBold;
            _tabBtnNet.Margin = new Thickness(2, 0, 2, 0);
            _tabBtnNet.Click += delegate { SwitchBottomTab(2); };

            segGrid.Children.Add(_tabBtnFiles);
            segGrid.Children.Add(_tabBtnBurn);
            segGrid.Children.Add(_tabBtnNet);
            segHost.Child = segGrid;
            main.Children.Add(segHost);

            // --- TAB 0: Files & Clipboard ---
            _tabFilesPane = new StackPanel();
            _dropZone = new Border
            {
                CornerRadius = new CornerRadius(11),
                Background = BrushFromHex("#1210B981"),
                BorderBrush = BrushFromHex("#5510B981"),
                BorderThickness = new Thickness(1.1),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 8),
                Cursor = Cursors.Hand
            };
            _dropZone.Child = new TextBlock { Text = "📁 فایل‌ها را اینجا رها کنید (Drag & Drop) یا کلیک کنید", Foreground = BrushFromHex("#A7F3D0"), FontSize = 10.2, FontWeight = FontWeights.Medium, HorizontalAlignment = HorizontalAlignment.Center };
            _dropZone.MouseLeftButtonUp += delegate { BrowseAndAddFiles(); };
            _tabFilesPane.Children.Add(_dropZone);

            Grid btnGrid = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            btnGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Button btnAddFiles = MakeRoundedButton("＋ انتخاب فایل", "#10B981", "#34D399", "#042F1E", 10, 0, 32);
            btnAddFiles.FontWeight = FontWeights.Bold;
            btnAddFiles.Click += delegate { BrowseAndAddFiles(); };
            Grid.SetColumn(btnAddFiles, 0);
            btnGrid.Children.Add(btnAddFiles);

            Button btnShareClip = MakeRoundedButton("📋 ارسال کلیپ‌بورد", "#1E38BDF8", "#5538BDF8", "#7DD3FC", 10, 0, 32);
            btnShareClip.FontWeight = FontWeights.SemiBold;
            btnShareClip.Click += delegate
            {
                try
                {
                    if (Clipboard.ContainsText()) { _server.SetSharedClipboardText(Clipboard.GetText()); AddLog("✓ متن کلیپ‌بورد روی گوشی آماده شد."); }
                    else AddLog("! کلیپ‌بورد حاوی متن نیست.");
                }
                catch { }
            };
            Grid.SetColumn(btnShareClip, 2);
            btnGrid.Children.Add(btnShareClip);
            _tabFilesPane.Children.Add(btnGrid);

            _filesPanel = new StackPanel();
            _tabFilesPane.Children.Add(_filesPanel);
            main.Children.Add(_tabFilesPane);

            // --- TAB 1: Burn-After-Reading Vault ---
            _tabBurnPane = new StackPanel { Visibility = Visibility.Collapsed };
            Border burnCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = BrushFromHex("#18F59E0B"),
                BorderBrush = BrushFromHex("#44F59E0B"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 10, 11, 10)
            };
            StackPanel burnStack = new StackPanel();
            burnStack.Children.Add(new TextBlock { Text = "🔥 پاکت خودتخریب یک‌بارخوان (فقط در RAM)", Foreground = BrushFromHex("#FBBF24"), FontSize = 10.6, FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 4) });
            burnStack.Children.Add(new TextBlock { Text = "رمز یا متن حساس را اینجا قفل کنید؛ به محض اینکه گوشی ۱ بار باز کند، از RAM کامپیوتر صفر و نابود می‌شود.", Foreground = BrushFromHex("#CBD5E1"), FontSize = 9.5, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 7) });
            Grid burnRow = new Grid();
            burnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            burnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            burnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _txtBurnSecret = new TextBox
            {
                Background = BrushFromHex("#CC0F172A"),
                Foreground = Brushes.White,
                CaretBrush = Brushes.White,
                BorderBrush = BrushFromHex("#38FFFFFF"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 5, 8, 5),
                FontSize = 10.5
            };
            Grid.SetColumn(_txtBurnSecret, 0);
            burnRow.Children.Add(_txtBurnSecret);

            Button btnLockBurn = MakeRoundedButton("🔥 قفل پاکت", "#D97706", "#F59E0B", "#FFFBEB", 9, 86, 30);
            btnLockBurn.FontWeight = FontWeights.Bold;
            btnLockBurn.Click += delegate
            {
                string sec = _txtBurnSecret.Text;
                if (string.IsNullOrWhiteSpace(sec)) return;
                _server.SetBurnSecret(sec);
                _txtBurnSecret.Text = string.Empty;
                _burnStatusText.Text = "🔥 پاکت در RAM قفل شد (۰/۱ خوانده شده — منتظر گوشی)";
                _burnStatusText.Foreground = BrushFromHex("#FBBF24");
                _burnStatusText.Visibility = Visibility.Visible;
            };
            Grid.SetColumn(btnLockBurn, 2);
            burnRow.Children.Add(btnLockBurn);
            burnStack.Children.Add(burnRow);

            _burnStatusText = new TextBlock { FontSize = 9.8, Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };
            burnStack.Children.Add(_burnStatusText);
            burnCard.Child = burnStack;
            _tabBurnPane.Children.Add(burnCard);
            main.Children.Add(_tabBurnPane);

            // --- TAB 2: Smart Network, Firewall & v2rayN Diagnostics ---
            _tabNetPane = new StackPanel { Visibility = Visibility.Collapsed };
            Border netCard = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = BrushFromHex("#1438BDF8"),
                BorderBrush = BrushFromHex("#3838BDF8"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(11, 10, 11, 10)
            };
            StackPanel netStack = new StackPanel();
            TextBlock fwDiagTxt = new TextBlock
            {
                Text = fwPortOk
                    ? string.Format("✓ پورت ثابت {0} در فایروال ویندوز باز است.", CalendarEngine.ToPersianDigits(_server.Port))
                    : string.Format("⚠️ پورت {0} هنوز در فایروال ثبت نشده (یا قاعده مسدودکننده قدیمی وجود دارد).", CalendarEngine.ToPersianDigits(_server.Port)),
                Foreground = BrushFromHex(fwPortOk ? "#6EE7B7" : "#FDE68A"),
                FontSize = 10.2,
                FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 5)
            };
            netStack.Children.Add(fwDiagTxt);

            netStack.Children.Add(new TextBlock
            {
                Text = tunOn
                    ? "⚠️ حالت TUN در v2rayN روشن شناسایی شد! TUN می‌تواند پاسخ‌های LAN را منحرف کند؛ برای اتصال گوشی، حالت System Proxy در v2rayN کاملاً سازگار است یا Bypass LAN را فعال کنید."
                    : "✓ ترافیک کرم‌چاله مستقیم روی Wi-Fi محلی است و از پروکسی v2rayN عبور نمی‌کند. اگر گوشی باز هم وصل نشد، در تنظیمات مودم گزینه AP/Client Isolation را خاموش کنید.",
                Foreground = BrushFromHex(tunOn ? "#FCA5A5" : "#CBD5E1"),
                FontSize = 9.5,
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 15,
                Margin = new Thickness(0, 0, 0, 8)
            });

            Grid fwBtnRow = new Grid();
            fwBtnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fwBtnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            fwBtnRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Button btnFixFw = MakeRoundedButton("🛡️ باز کردن قطعی فایروال (پورت " + CalendarEngine.ToPersianDigits(_server.Port) + ")", "#D97706", "#F59E0B", "#FFFBEB", 9, 0, 31);
            btnFixFw.FontWeight = FontWeights.Bold;
            btnFixFw.Click += delegate
            {
                string detail;
                bool ok = LanWormholeServer.EnsureFirewallRuleElevated(_server.Port, out detail);
                if (ok)
                {
                    fwDiagTxt.Text = string.Format("✓ تایید شد! قوانین فایروال و AllowInboundRules روی پورت {0} فعال شدند.", CalendarEngine.ToPersianDigits(_server.Port));
                    fwDiagTxt.Foreground = BrushFromHex("#6EE7B7");
                    _tabBtnNet.Content = "🛡️ شبکه ✓";
                    AddLog("✓ فایروال ویندوز با تایید واقعی PowerShell باز شد.");
                }
                else
                {
                    fwDiagTxt.Text = "! ثبت فایروال کامل نشد (" + (string.IsNullOrEmpty(detail) ? "UAC لغو شد" : detail) + ")";
                    fwDiagTxt.Foreground = BrushFromHex("#FCA5A5");
                    AddLog("! خطا یا لغو UAC هنگام ثبت فایروال.");
                }
            };
            Grid.SetColumn(btnFixFw, 0);
            fwBtnRow.Children.Add(btnFixFw);

            Button btnDiag = MakeRoundedButton("📋 کپی گزارش عیب‌یابی", "#1E38BDF8", "#5538BDF8", "#E0F2FE", 9, 128, 31);
            btnDiag.FontSize = 9.7;
            btnDiag.FontWeight = FontWeights.SemiBold;
            btnDiag.ToolTip = "جمع‌آوری کامل وضعیت فایروال، آنتی‌ویروس، پروفایل شبکه و ARP و کپی در کلیپ‌بورد";
            btnDiag.Click += delegate
            {
                btnDiag.Content = "در حال بررسی...";
                LanInterfaceOption opt = _cmbInterface.SelectedItem as LanInterfaceOption;
                string curIp = (opt != null) ? opt.Ip : "127.0.0.1";
                int curPort = _server.Port;
                Task bgDiag = Task.Run(delegate
                {
                    string report = LanWormholeServer.RunDeepLanDiagnostics(curIp, curPort, _server.LastTunnelLog, _server.ProxyHost, _server.ProxyPort);
                    Dispatcher.InvokeAsync(new Action(delegate
                    {
                        try { Clipboard.SetText(report); } catch { }
                        btnDiag.Content = "✓ گزارش کپی شد!";
                        AddLog("📋 گزارش کامل عیب‌یابی شبکه در کلیپ‌بورد کپی شد (بدون اطلاعات محرمانه).");
                        DispatcherTimer rt = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
                        rt.Tick += delegate { rt.Stop(); btnDiag.Content = "📋 کپی گزارش عیب‌یابی"; };
                        rt.Start();
                    }));
                });
                if (bgDiag == null) { }
            };
            Grid.SetColumn(btnDiag, 2);
            fwBtnRow.Children.Add(btnDiag);
            netStack.Children.Add(fwBtnRow);
            netCard.Child = netStack;
            _tabNetPane.Children.Add(netCard);
            main.Children.Add(_tabNetPane);

            // Live Activity Log
            _logPanel = new StackPanel { Margin = new Thickness(0, 6, 0, 8) };
            main.Children.Add(_logPanel);

            // 4. Footer Controls
            Grid foot = new Grid();
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(6) });
            foot.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            Button btnOpenDir = MakeRoundedButton("📂 پوشه دریافتی", "#14FFFFFF", "#26FFFFFF", "#CBD5E1", 9, 0, 29);
            btnOpenDir.Click += delegate
            {
                try { if (!Directory.Exists(_server.ReceiveDirectory)) Directory.CreateDirectory(_server.ReceiveDirectory); Process.Start("explorer.exe", _server.ReceiveDirectory); }
                catch { }
            };
            Grid.SetColumn(btnOpenDir, 0);
            foot.Children.Add(btnOpenDir);

            Button btnExtend = MakeRoundedButton("+۵ دقیقه", "#14FFFFFF", "#26FFFFFF", "#CBD5E1", 9, 68, 29);
            btnExtend.Click += delegate { _expiresAt = _expiresAt.AddMinutes(5); UpdateCountdown(); };
            Grid.SetColumn(btnExtend, 2);
            foot.Children.Add(btnExtend);

            Button btnDestroy = MakeRoundedButton("تخریب فوری", "#22EF4444", "#44EF4444", "#FCA5A5", 9, 80, 29);
            btnDestroy.Click += delegate { Close(); };
            Grid.SetColumn(btnDestroy, 4);
            foot.Children.Add(btnDestroy);

            main.Children.Add(foot);
            outer.Child = main;
            Content = outer;

            // Open Network Diagnostics tab automatically ONLY if firewall port isn't open yet or TUN is detected
            if (!fwPortOk || tunOn) SwitchBottomTab(2);

            DragEnter += delegate { _dropZone.Background = BrushFromHex("#3310B981"); _dropZone.BorderBrush = BrushFromHex("#34D399"); };
            DragLeave += delegate { _dropZone.Background = BrushFromHex("#1210B981"); _dropZone.BorderBrush = BrushFromHex("#5510B981"); };
            Drop += delegate (object s, DragEventArgs e)
            {
                _dropZone.Background = BrushFromHex("#1210B981");
                _dropZone.BorderBrush = BrushFromHex("#5510B981");
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] dropped = e.Data.GetData(DataFormats.FileDrop) as string[];
                    if (dropped != null) { for (int i = 0; i < dropped.Length; i++) _server.AddSharedFile(dropped[i]); RefreshSharedFilesUi(); SwitchBottomTab(0); }
                }
            };

            _server.PhoneConnected += delegate (string phoneIp)
            {
                Dispatcher.InvokeAsync(new Action(delegate
                {
                    LanInterfaceOption opt = _cmbInterface.SelectedItem as LanInterfaceOption;
                    bool viaTunnel = phoneIp.StartsWith("Tunnel:", StringComparison.Ordinal) || phoneIp == "HTTPS-Tunnel";
                    bool isSelfPc = !viaTunnel && (phoneIp == "127.0.0.1" || (opt != null && string.Equals(phoneIp, opt.Ip, StringComparison.Ordinal)));
                    _liveStatusDot.Fill = BrushFromHex("#34D399");
                    _liveStatusText.Text = viaTunnel
                        ? ("📱 گوشی از طریق تونل HTTPS متصل شد ✓")
                        : (isSelfPc
                            ? ("💻 مرورگر همین سیستم متصل شد (" + phoneIp + ") • منتظر گوشی")
                            : ("📱 گوشی متصل شد (" + phoneIp + ") • ارتباط مستقیم فعال ✓"));
                    _liveStatusText.Foreground = BrushFromHex("#6EE7B7");
                    if (!isSelfPc) _tabBtnNet.Content = "🛡️ شبکه ✓";
                }));
            };
            _server.FileReceivedFromPhone += delegate (string fullPath, long bytes)
            {
                Dispatcher.InvokeAsync(new Action(delegate
                {
                    AddLog(string.Format("📥 دریافت از گوشی: {0} ({1})", System.IO.Path.GetFileName(fullPath), LanWormholeServer.FormatBytes(bytes)));
                    try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
                }));
            };
            _server.TextReceivedFromPhone += delegate (string txt)
            {
                Dispatcher.InvokeAsync(new Action(delegate
                {
                    try { Clipboard.SetText(txt); } catch { }
                    AddLog("📋 متن گوشی کپی شد: " + (txt.Length > 32 ? txt.Substring(0, 31) + "…" : txt));
                    try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
                }));
            };
            _server.FileDownloadedByPhone += delegate (string fname)
            {
                Dispatcher.InvokeAsync(new Action(delegate { AddLog("📤 گوشی دانلود کرد: " + fname); }));
            };
            _server.BurnSecretConsumed += delegate
            {
                Dispatcher.InvokeAsync(new Action(delegate
                {
                    _burnStatusText.Text = "✓ پاکت یک‌بارخوان توسط گوشی باز و از RAM نابود شد!";
                    _burnStatusText.Foreground = BrushFromHex("#FCA5A5");
                    _burnStatusText.Visibility = Visibility.Visible;
                    AddLog("🔥 پاکت محرمانه خوانده و از RAM پاک شد.");
                    try { System.Media.SystemSounds.Asterisk.Play(); } catch { }
                }));
            };

            RefreshQrAndUrl();
            RefreshSharedFilesUi();

            _expiryTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _expiryTimer.Tick += delegate { UpdateCountdown(); };
            _expiryTimer.Start();
            UpdateCountdown();
        }

        private void SwitchBottomTab(int idx)
        {
            _tabFilesPane.Visibility = (idx == 0) ? Visibility.Visible : Visibility.Collapsed;
            _tabBurnPane.Visibility = (idx == 1) ? Visibility.Visible : Visibility.Collapsed;
            _tabNetPane.Visibility = (idx == 2) ? Visibility.Visible : Visibility.Collapsed;

            StyleSegTab(_tabBtnFiles, idx == 0, "#10B981", "#042F1E");
            StyleSegTab(_tabBtnBurn, idx == 1, "#D97706", "#FFFBEB");
            StyleSegTab(_tabBtnNet, idx == 2, "#0284C7", "#F0F9FF");
        }

        private static void StyleSegTab(Button btn, bool active, string activeBg, string activeFg)
        {
            btn.Background = BrushFromHex(active ? activeBg : "#00000000");
            btn.BorderBrush = BrushFromHex(active ? activeBg : "#00000000");
            btn.Foreground = BrushFromHex(active ? activeFg : "#94A3B8");
            btn.FontWeight = active ? FontWeights.Bold : FontWeights.SemiBold;
        }

        private static Button MakeTogglePill(string label, bool isOn)
        {
            Button btn = MakeRoundedButton(label + (isOn ? " ✓" : " ✕"), isOn ? "#2210B981" : "#14FFFFFF", isOn ? "#6634D399" : "#26FFFFFF", isOn ? "#6EE7B7" : "#94A3B8", 9, 0, 26);
            btn.Padding = new Thickness(10, 0, 10, 0);
            btn.FontSize = 9.8;
            btn.FontWeight = FontWeights.SemiBold;
            return btn;
        }

        private static void UpdateTogglePillStyle(Button btn, string label, bool isOn)
        {
            btn.Content = label + (isOn ? " ✓" : " ✕");
            btn.Background = BrushFromHex(isOn ? "#2210B981" : "#14FFFFFF");
            btn.BorderBrush = BrushFromHex(isOn ? "#6634D399" : "#26FFFFFF");
            btn.Foreground = BrushFromHex(isOn ? "#6EE7B7" : "#94A3B8");
        }

        private void BrowseAndAddFiles()
        {
            OpenFileDialog dlg = new OpenFileDialog { Multiselect = true, Title = "انتخاب فایل برای ارسال به گوشی" };
            if (dlg.ShowDialog() == true)
            {
                for (int i = 0; i < dlg.FileNames.Length; i++) _server.AddSharedFile(dlg.FileNames[i]);
                RefreshSharedFilesUi();
            }
        }

        public void AddFiles(string[] paths)
        {
            if (paths == null) return;
            for (int i = 0; i < paths.Length; i++) _server.AddSharedFile(paths[i]);
            RefreshSharedFilesUi();
        }

        private void RefreshQrAndUrl()
        {
            LanInterfaceOption opt = _cmbInterface.SelectedItem as LanInterfaceOption;
            string ip = (opt != null) ? opt.Ip : "127.0.0.1";
            string url = _server.BuildUrl(ip);
            _urlText.Text = url;
            try { _qrImage.Source = NativeQrEncoder.RenderToBitmap(url, 6); } catch { }
        }

        private void RefreshSharedFilesUi()
        {
            _filesPanel.Children.Clear();
            List<WormholeSharedFile> list = _server.GetSharedFilesSnapshot();
            if (list.Count == 0) return;

            for (int i = 0; i < Math.Min(4, list.Count); i++)
            {
                WormholeSharedFile item = list[i];
                Border chip = new Border
                {
                    CornerRadius = new CornerRadius(9),
                    Background = BrushFromHex("#14FFFFFF"),
                    BorderBrush = BrushFromHex("#20FFFFFF"),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(9, 4.5, 7, 4.5),
                    Margin = new Thickness(0, 0, 0, 4)
                };
                Grid row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                TextBlock nameTxt = new TextBlock { Text = item.FileName, Foreground = BrushFromHex("#F1F5F9"), FontSize = 10.2, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(nameTxt, 0);
                row.Children.Add(nameTxt);

                TextBlock szTxt = new TextBlock { Text = LanWormholeServer.FormatBytes(item.SizeBytes), Foreground = BrushFromHex("#94A3B8"), FontSize = 9.4, FlowDirection = FlowDirection.LeftToRight, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(szTxt, 1);
                row.Children.Add(szTxt);

                Button rmBtn = MakeRoundedButton("✕", "#18EF4444", "#30EF4444", "#FCA5A5", 6, 20, 20);
                rmBtn.FontSize = 9;
                string capturedPath = item.FullPath;
                rmBtn.Click += delegate { _server.RemoveSharedFile(capturedPath); RefreshSharedFilesUi(); };
                Grid.SetColumn(rmBtn, 2);
                row.Children.Add(rmBtn);

                chip.Child = row;
                _filesPanel.Children.Add(chip);
            }
        }

        private void AddLog(string msg)
        {
            if (_logPanel.Children.Count >= 3) _logPanel.Children.RemoveAt(0);
            _logPanel.Children.Add(new TextBlock { Text = msg, Foreground = BrushFromHex("#6EE7B7"), FontSize = 9.8, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 2, 0, 0) });
        }

        private void UpdateCountdown()
        {
            TimeSpan rem = _expiresAt - DateTime.Now;
            if (rem.TotalSeconds <= 0) { Close(); return; }
            _countdownText.Text = string.Format("⏳ {0}:{1}", CalendarEngine.ToPersianDigits((int)rem.TotalMinutes), CalendarEngine.ToPersianDigits(rem.Seconds.ToString("00")));
        }

        private static SolidColorBrush BrushFromHex(string hex)
        {
            SolidColorBrush b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            b.Freeze();
            return b;
        }

        private static Button MakeRoundedButton(string text, string bgHex, string borderHex, string fgHex, double radius, double width, double height)
        {
            Button btn = new Button
            {
                Content = text,
                FontSize = 10.3,
                Foreground = BrushFromHex(fgHex),
                Background = BrushFromHex(bgHex),
                BorderBrush = BrushFromHex(borderHex),
                BorderThickness = new Thickness(1),
                Height = height,
                Cursor = Cursors.Hand
            };
            if (width > 0) btn.Width = width;

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border));
            bd.Name = "bd";
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            bd.SetBinding(Border.BackgroundProperty, new Binding("Background") { RelativeSource = RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderBrushProperty, new Binding("BorderBrush") { RelativeSource = RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderThicknessProperty, new Binding("BorderThickness") { RelativeSource = RelativeSource.TemplatedParent });
            bd.SetBinding(Border.PaddingProperty, new Binding("Padding") { RelativeSource = RelativeSource.TemplatedParent });

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.OpacityProperty, 0.85, "bd"));
            tpl.Triggers.Add(hover);

            btn.Template = tpl;
            return btn;
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            try { _expiryTimer.Stop(); } catch { }
            try { _server.Dispose(); } catch { }
        }
    }
}
