using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Paker.Core;

// ─────────────────────────────────────────────────────────────────────────────
//  „Wyślij przez Paker” – przesyłanie pliku w sieci lokalnej (komputer → telefon).
//
//  Odkrywanie (UDP, port DiscoveryPort):
//      telefon (broadcast) → "PAKER1?"
//      komputer (unicast)  → "PAKER1 <port TCP> <nazwa urządzenia>"
//
//  Pobranie (TCP, jeden wiersz tekstu UTF-8 zakończony \n):
//      telefon  → "PAKER1 <kod>"
//      komputer → "OK <rozmiar> <nazwa pliku>"  + dokładnie <rozmiar> bajtów pliku
//                 "BAD <pozostałe próby>"        – zły kod
//                 "GONE"                         – plik już niedostępny (wygasł, pobrany, wyczerpane próby)
//                 "BUSY"                         – trwa pobieranie przez kogoś innego
//      telefon  → "THX" po zapisaniu całego pliku (dopiero wtedy komputer uznaje wysyłkę za udaną)
//
//  Kod ma 3 cyfry; łącznie są 3 próby (niezależnie od tego, kto próbuje). Po trzeciej złej próbie,
//  po upływie czasu albo po pierwszym udanym pobraniu serwer przestaje nasłuchiwać.
// ─────────────────────────────────────────────────────────────────────────────

/// <summary>Stałe i funkcje pomocnicze protokołu „Wyślij przez Paker”.</summary>
public static class LanProtocol
{
    public const string Magic = "PAKER1";
    public const string VerifiedMagic = "PAKER2";
    public const int DiscoveryPort = 47321;
    public const int TcpPort = 47322;
    public const int MaxAttempts = 3;
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromMinutes(5);

    internal const string DiscoverRequest = "PAKER1?";
    internal const string Ack = "THX";
    internal const int MaxLine = 512;

    /// <summary>Adres instrukcji „Wyślij przez Paker” (docs/ w repozytorium) – po polsku albo po angielsku.</summary>
    public static string HelpUrl(string repo) =>
        $"https://github.com/{repo}/blob/main/docs/" + (L.Language == "pl" ? "wysylanie.md" : "sending.en.md");

    /// <summary>Losowy kod 000–999 (kryptograficzny generator liczb losowych).</summary>
    public static string NewCode() => RandomNumberGenerator.GetInt32(0, 1000).ToString("D3");

    public static bool IsValidCode(string? s) => s is { Length: 3 } && s.All(c => c is >= '0' and <= '9');

    /// <summary>„192.168.1.10” albo „192.168.1.10:47322” (bez portu – port domyślny).</summary>
    public static bool TryParseEndPoint(string? text, out IPEndPoint endPoint)
    {
        endPoint = null!;
        text = text?.Trim() ?? "";
        if (text.Length == 0) return false;
        string host = text;
        int port = TcpPort;
        int colon = text.LastIndexOf(':');
        if (colon > 0 && text.IndexOf(':') == colon)
        {
            host = text[..colon];
            if (!int.TryParse(text[(colon + 1)..], out port) || port is < 1 or > 65535) return false;
        }
        if (!IPAddress.TryParse(host, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork) return false;
        endPoint = new IPEndPoint(ip, port);
        return true;
    }

    /// <summary>Adresy IPv4 tego urządzenia w sieci lokalnej (do ręcznego wpisania w telefonie).</summary>
    public static List<IPAddress> LocalAddresses()
    {
        var list = new List<(IPAddress ip, int rank)>();
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (!IsUsable(ni)) continue;
                IPInterfaceProperties props;
                try { props = ni.GetIPProperties(); } catch { continue; }
                // Android: .NET nie zna bram (PlatformNotSupportedException) – traktujemy kartę jak zwykłą sieć
                bool gateway;
                try { gateway = props.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.Equals(IPAddress.Any)); }
                catch { gateway = true; }
                foreach (var ua in props.UnicastAddresses)
                {
                    var ip = ua.Address;
                    if (ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip)) continue;
                    var b = ip.GetAddressBytes();
                    if (b[0] == 169 && b[1] == 254) continue; // brak DHCP
                    // najpierw karty z bramą (prawdziwa sieć domowa), potem wirtualne (Hyper-V, VPN…)
                    int rank = (gateway ? 0 : 2) + (ni.NetworkInterfaceType is NetworkInterfaceType.Wireless80211 or NetworkInterfaceType.Ethernet ? 0 : 1);
                    // Android: wlan0 = Wi-Fi; rmnet/ccmni = dane komórkowe, tun = VPN – nie pokazujemy ich jako pierwszych
                    var n = ni.Name ?? "";
                    if (n.StartsWith("wlan", StringComparison.OrdinalIgnoreCase)) rank -= 1;
                    else if (n.StartsWith("rmnet", StringComparison.OrdinalIgnoreCase) || n.StartsWith("ccmni", StringComparison.OrdinalIgnoreCase) ||
                             n.StartsWith("tun", StringComparison.OrdinalIgnoreCase) || n.StartsWith("dummy", StringComparison.OrdinalIgnoreCase)) rank += 10;
                    list.Add((ip, rank));
                }
            }
        }
        catch { }
        return list.OrderBy(x => x.rank).Select(x => x.ip).Distinct().ToList();
    }

    /// <summary>Karta działa i nie jest pętlą zwrotną. Android często podaje stan „Unknown” zamiast „Up”.</summary>
    private static bool IsUsable(NetworkInterface ni)
    {
        try
        {
            if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) return false;
            return ni.OperationalStatus is OperationalStatus.Up or OperationalStatus.Unknown;
        }
        catch { return true; }
    }

    /// <summary>Adresy rozgłoszeniowe sieci, do których należy urządzenie (+ 255.255.255.255).</summary>
    internal static List<IPAddress> BroadcastAddresses()
    {
        var list = new List<IPAddress> { IPAddress.Broadcast };
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (!IsUsable(ni)) continue;
                UnicastIPAddressInformationCollection addrs;
                try { addrs = ni.GetIPProperties().UnicastAddresses; } catch { continue; }
                foreach (var ua in addrs)
                {
                    if (ua.Address.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ua.Address)) continue;
                    IPAddress? mask = null;
                    try { mask = ua.IPv4Mask; } catch { }
                    var mb = mask?.GetAddressBytes();
                    if (mb == null || mb.Length != 4 || mb.All(x => x == 0))
                    {
                        // Android nie zawsze podaje maskę – długość prefiksu
                        int prefix = 0;
                        try { prefix = ua.PrefixLength; } catch { }
                        if (prefix is <= 0 or > 30) continue;
                        uint m = prefix == 0 ? 0 : uint.MaxValue << (32 - prefix);
                        mb = new[] { (byte)(m >> 24), (byte)(m >> 16), (byte)(m >> 8), (byte)m };
                    }
                    var ab = ua.Address.GetAddressBytes();
                    var bc = new byte[4];
                    for (int i = 0; i < 4; i++) bc[i] = (byte)(ab[i] | ~mb[i]);
                    var bip = new IPAddress(bc);
                    if (!list.Contains(bip)) list.Add(bip);
                }
            }
        }
        catch { }
        return list;
    }

    /// <summary>Bezpieczna nazwa pliku z sieci: bez ścieżek, znaków niedozwolonych i nazw zarezerwowanych.</summary>
    public static string SafeFileName(string? name)
    {
        name ??= "";
        name = name.Replace('\\', '/');
        name = name[(name.LastIndexOf('/') + 1)..];
        var bad = "<>:\"/\\|?*";
        var sb = new StringBuilder(name.Length);
        foreach (var ch in name) sb.Append(char.IsControl(ch) || bad.Contains(ch) ? '_' : ch);
        name = sb.ToString().Trim().Trim('.').Trim();
        if (name.Length > 180)
        {
            var ext = Path.GetExtension(name);
            if (ext.Length > 20) ext = "";
            name = name[..(180 - ext.Length)] + ext;
        }
        var stem = Path.GetFileNameWithoutExtension(name).ToUpperInvariant();
        if (stem is "CON" or "PRN" or "AUX" or "NUL" || (stem.Length == 4 && (stem.StartsWith("COM") || stem.StartsWith("LPT")) && char.IsDigit(stem[3])))
            name = "_" + name;
        return name.Length == 0 ? "plik" : name;
    }

    /// <summary>Nazwa urządzenia do wyświetlenia (bez znaków sterujących, max 64 znaki).</summary>
    public static string CleanDeviceName(string? name)
    {
        var s = new string((name ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (s.Length > 64) s = s[..64];
        return s.Length == 0 ? "Paker" : s;
    }

    // ── wiersze tekstu (czytane bajt po bajcie, żeby nie zjeść danych pliku, które przychodzą zaraz potem) ──

    internal static string? ReadLine(Stream s, int max)
    {
        var buf = new List<byte>(64);
        while (true)
        {
            int b = s.ReadByte();
            if (b < 0) return buf.Count == 0 ? null : Decode(buf);
            if (b == '\n') return Decode(buf);
            if (buf.Count >= max) throw new IOException("line too long");
            buf.Add((byte)b);
        }
    }

    internal static async Task<string?> ReadLineAsync(Stream s, int max, CancellationToken ct)
    {
        var buf = new List<byte>(64);
        var one = new byte[1];
        while (true)
        {
            int n = await s.ReadAsync(one.AsMemory(0, 1), ct).ConfigureAwait(false);
            if (n <= 0) return buf.Count == 0 ? null : Decode(buf);
            if (one[0] == '\n') return Decode(buf);
            if (buf.Count >= max) throw new IOException("line too long");
            buf.Add(one[0]);
        }
    }

    private static string Decode(List<byte> b) => Encoding.UTF8.GetString(b.ToArray()).TrimEnd('\r');

    internal static byte[] Line(string text) => Encoding.UTF8.GetBytes(text.Replace('\n', ' ').Replace('\r', ' ') + "\n");
}

public enum LanSendState
{
    /// <summary>Czeka na telefon.</summary>
    Waiting,
    /// <summary>Telefon podał dobry kod – trwa przesyłanie.</summary>
    Sending,
    /// <summary>Plik został pobrany.</summary>
    Done,
    /// <summary>Minął czas ważności kodu.</summary>
    Expired,
    /// <summary>Wyczerpano próby wpisania kodu.</summary>
    Locked,
    /// <summary>Zatrzymane przez użytkownika.</summary>
    Stopped,
}

/// <summary>
/// Udostępnia jeden plik w sieci lokalnej do pobrania przez Pakera na telefonie.
/// Zdarzenie <see cref="Changed"/> jest wywoływane z wątków w tle.
/// </summary>
public sealed class LanSender : IDisposable
{
    private readonly object _gate = new();
    private readonly string _path;
    private readonly TimeSpan _lifetime;
    private TcpListener? _listener;
    private UdpClient? _udp;
    private Timer? _timer;
    private volatile bool _stopped;
    private bool _qrUsed;
    private TcpClient? _activeClient;
    private readonly string _qrToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
    public bool IntegrityVerified { get; private set; }
    public bool LastTransferFailed { get; private set; }
    private long _sent;
    private long _lastRaise;

    public string FileName { get; }
    public long FileSize { get; }
    public string DeviceName { get; }
    public string Code { get; }
    public int Port { get; private set; }
    public int AttemptsLeft { get; private set; } = LanProtocol.MaxAttempts;
    public DateTime ExpiresUtc { get; private set; }
    public LanSendState State { get; private set; } = LanSendState.Waiting;
    /// <summary>Adres telefonu, który pobiera / pobrał plik.</summary>
    public string? Receiver { get; private set; }
    /// <summary>Czy telefon znajdzie komputer automatycznie (port UDP był wolny).</summary>
    public bool DiscoveryAvailable { get; private set; }
    public long BytesSent => Interlocked.Read(ref _sent);

    public string? GetQrPayload()
    {
        lock (_gate)
        {
            if (_qrUsed || _stopped || State != LanSendState.Waiting || DateTime.UtcNow >= ExpiresUtc || Port <= 0) return null;
            return LanQr.Create(LanProtocol.LocalAddresses(), Port, _qrToken, ExpiresUtc);
        }
    }

    public event Action? Changed;

    public LanSender(string path, string? displayName = null, string? deviceName = null, TimeSpan? lifetime = null, string? code = null)
    {
        _path = Path.GetFullPath(path);
        var fi = new FileInfo(_path);
        if (!fi.Exists) throw new FileNotFoundException(L.F("Nie znaleziono pliku: {0}", path), path);
        FileSize = fi.Length;
        FileName = LanProtocol.SafeFileName(displayName ?? fi.Name);
        DeviceName = LanProtocol.CleanDeviceName(deviceName ?? Environment.MachineName);
        _lifetime = lifetime ?? LanProtocol.DefaultLifetime;
        Code = code != null && LanProtocol.IsValidCode(code) ? code : LanProtocol.NewCode();
    }

    /// <summary>Zaczyna nasłuchiwać (TCP + odpowiedzi na wyszukiwanie w sieci).</summary>
    public void Start(int tcpPort = LanProtocol.TcpPort, int discoveryPort = LanProtocol.DiscoveryPort)
    {
        _listener = TryListen(tcpPort) ?? TryListen(0) ?? throw new IOException(L.T("Nie udało się uruchomić udostępniania w sieci."));
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        ExpiresUtc = DateTime.UtcNow + _lifetime;
        _timer = new Timer(_ => Expire(), null, _lifetime, Timeout.InfiniteTimeSpan);
        new Thread(AcceptLoop) { IsBackground = true, Name = "Paker LAN accept" }.Start();
        StartDiscovery(discoveryPort);
    }

    private static TcpListener? TryListen(int port)
    {
        try
        {
            var l = new TcpListener(IPAddress.Any, port);
            if (OperatingSystem.IsWindows()) l.Server.ExclusiveAddressUse = true; // nikt inny nie podepnie się pod ten sam port
            l.Start(8);
            return l;
        }
        catch (SocketException) { return null; }
    }

    private void StartDiscovery(int port)
    {
        try
        {
            var u = new UdpClient(AddressFamily.InterNetwork);
            // kilka okien wysyłania naraz na jednym komputerze – każde dostaje zapytanie rozgłoszeniowe
            u.ExclusiveAddressUse = false;
            u.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            u.Client.Bind(new IPEndPoint(IPAddress.Any, port));
            // Windows: bez tego odpowiedź do telefonu, który już zamknął gniazdo, psuje kolejne Receive (WSAECONNRESET)
            if (OperatingSystem.IsWindows()) { try { u.Client.IOControl(unchecked((int)0x9800000C), new byte[] { 0, 0, 0, 0 }, null); } catch { } }
            _udp = u;
            DiscoveryAvailable = true;
            new Thread(DiscoveryLoop) { IsBackground = true, Name = "Paker LAN discovery" }.Start();
        }
        catch { DiscoveryAvailable = false; }
    }

    private void DiscoveryLoop()
    {
        var u = _udp;
        if (u == null) return;
        var reply = Encoding.UTF8.GetBytes($"{LanProtocol.Magic} {Port} {DeviceName}");
        while (!_stopped)
        {
            IPEndPoint? from = null;
            byte[] data;
            try { data = u.Receive(ref from); }
            catch (SocketException) when (!_stopped) { continue; } // np. ICMP „port niedostępny” z poprzedniej odpowiedzi
            catch { break; }
            if (from == null || data.Length > 64) continue;
            if (Encoding.UTF8.GetString(data).Trim() != LanProtocol.DiscoverRequest) continue;
            if (State != LanSendState.Waiting) continue;
            try { u.Send(reply, reply.Length, from); } catch { }
        }
    }

    private void AcceptLoop()
    {
        var l = _listener;
        if (l == null) return;
        while (!_stopped)
        {
            TcpClient c;
            try { c = l.AcceptTcpClient(); }
            catch { break; }
            ThreadPool.QueueUserWorkItem(_ => Handle(c));
        }
    }

    private void Handle(TcpClient c)
    {
        using (c)
        {
            try
            {
                c.NoDelay = true;
                c.ReceiveTimeout = 15000; // kto nic nie wysyła – rozłączamy (bez zużywania prób)
                c.SendTimeout = 30000;
                var s = c.GetStream();
                var line = LanProtocol.ReadLine(s, 128);
                if (line == null) return;
                var parts = line.Trim().Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length != 2 || (parts[0] != LanProtocol.Magic && parts[0] != LanProtocol.VerifiedMagic)) return;
                bool verified = parts[0] == LanProtocol.VerifiedMagic;
                string secret = parts[1].Trim();
                bool qr = verified && LanQr.IsToken(secret);
                if (verified && !LanQr.IsLocalPeer((c.Client.RemoteEndPoint as IPEndPoint)?.Address)) return;
                bool valid = qr
                    ? CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(secret), Encoding.ASCII.GetBytes(_qrToken))
                    : LanProtocol.IsValidCode(secret) && CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(secret), Encoding.ASCII.GetBytes(Code));

                string reply;
                bool send = false, locked = false;
                lock (_gate)
                {
                    if (State == LanSendState.Sending) reply = "BUSY";
                    else if (State != LanSendState.Waiting || _stopped || DateTime.UtcNow >= ExpiresUtc || (qr && _qrUsed)) reply = "GONE";
                    else if (valid)
                    {
                        State = LanSendState.Sending;
                        if (qr) _qrUsed = true;
                        IntegrityVerified = false;
                        LastTransferFailed = false;
                        _activeClient = c;
                        Receiver = (c.Client.RemoteEndPoint as IPEndPoint)?.Address.ToString();
                        Interlocked.Exchange(ref _sent, 0);
                        reply = verified ? $"OFFER {FileSize.ToString(System.Globalization.CultureInfo.InvariantCulture)} {Convert.ToBase64String(Encoding.UTF8.GetBytes(FileName))} {Convert.ToBase64String(Encoding.UTF8.GetBytes(DeviceName))}" : $"OK {FileSize} {FileName}";
                        send = true;
                    }
                    else
                    {
                        AttemptsLeft = Math.Max(0, AttemptsLeft - 1);
                        if (AttemptsLeft == 0) { State = LanSendState.Locked; locked = true; reply = "GONE"; }
                        else reply = $"BAD {AttemptsLeft}";
                    }
                }
                Raise(force: true);
                try { s.Write(LanProtocol.Line(reply)); s.Flush(); } catch { }
                if (locked) { StopNetwork(); return; }
                if (!send) return;

                bool ok = false;
                string? hash = null;
                try
                {
                    if (verified)
                    {
                        c.ReceiveTimeout = 60000;
                        if (LanProtocol.ReadLine(s, 32) != "ACCEPT") throw new IOException("declined");
                    }
                    using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    using (var f = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16))
                    {
                        var buf = new byte[1 << 16];
                        long left = FileSize;
                        while (left > 0)
                        {
                            if (_stopped) throw new OperationCanceledException();
                            int n = f.Read(buf, 0, (int)Math.Min(buf.Length, left));
                            if (n <= 0) throw new IOException("file changed");
                            if (verified) digest.AppendData(buf, 0, n);
                            s.Write(buf, 0, n);
                            left -= n;
                            Interlocked.Add(ref _sent, n);
                            Raise();
                        }
                    }
                    s.Flush();
                    c.ReceiveTimeout = verified ? 300000 : 60000;
                    if (verified)
                    {
                        hash = Convert.ToHexString(digest.GetHashAndReset());
                        s.Write(LanProtocol.Line("SHA256 " + hash)); s.Flush();
                        ok = LanProtocol.ReadLine(s, 96) == "VERIFIED " + hash;
                    }
                    else ok = LanProtocol.ReadLine(s, 16)?.Trim() == LanProtocol.Ack;
                }
                catch { ok = false; }

                bool finished;
                lock (_gate)
                {
                    if (State == LanSendState.Sending)
                    {
                        if (ok)
                        {
                            IntegrityVerified = verified;
                            State = LanSendState.Done;
                        }
                        else if (_stopped) State = LanSendState.Stopped;
                        else if (DateTime.UtcNow >= ExpiresUtc) State = LanSendState.Expired;
                        else { State = LanSendState.Waiting; LastTransferFailed = true; } // przerwane – można spróbować jeszcze raz tym samym kodem
                    }
                    if (_activeClient == c) _activeClient = null;
                    finished = State != LanSendState.Waiting;
                }
                if (ok && verified && State == LanSendState.Done)
                {
                    try { s.Write(LanProtocol.Line("DONE")); s.Flush(); } catch { }
                }
                if (finished) StopNetwork();
                Raise(force: true);
            }
            catch { }
        }
    }

    private void Expire()
    {
        bool changed = false;
        lock (_gate)
        {
            if (State == LanSendState.Waiting) { State = LanSendState.Expired; changed = true; }
        }
        if (changed) { StopNetwork(); Raise(force: true); }
    }

    /// <summary>Zatrzymuje udostępnianie (przerywa też trwające przesyłanie).</summary>
    public void Stop()
    {
        bool changed = false;
        lock (_gate)
        {
            if (State is LanSendState.Waiting or LanSendState.Sending) { State = LanSendState.Stopped; changed = true; }
        }
        _stopped = true;
        try { _activeClient?.Close(); } catch { }
        StopNetwork();
        if (changed) Raise(force: true);
    }

    private void StopNetwork()
    {
        _stopped = true;
        try { _listener?.Stop(); } catch { }
        try { _udp?.Close(); } catch { }
        try { _timer?.Dispose(); } catch { }
    }

    private void Raise(bool force = false)
    {
        var now = Environment.TickCount64;
        if (!force && now - Interlocked.Read(ref _lastRaise) < 100) return;
        Interlocked.Exchange(ref _lastRaise, now);
        try { Changed?.Invoke(); } catch { }
    }

    public void Dispose() => Stop();
}

/// <summary>Komputer z Pakerem znaleziony w sieci.</summary>
public sealed record LanPeer(IPEndPoint EndPoint, string Name);

public enum LanReceiveStatus { Ok, WrongCode, Gone, Busy, Declined, ProtocolUnavailable }

public sealed record LanReceiveResult(LanReceiveStatus Status, int AttemptsLeft = 0, string? FileName = null, long Size = 0, bool Verified = false, bool SenderConfirmed = false);
public sealed record LanOffer(string FileName, long Size, string Sender);

/// <summary>Strona telefonu: wyszukiwanie komputerów i pobieranie pliku.</summary>
public static class LanReceiver
{
    /// <summary>Szuka komputerów, które właśnie udostępniają plik (zapytanie rozgłoszeniowe UDP).</summary>
    public static async Task<List<LanPeer>> DiscoverAsync(TimeSpan wait, CancellationToken ct = default, int discoveryPort = LanProtocol.DiscoveryPort)
    {
        var found = new Dictionary<string, LanPeer>();
        using var udp = new UdpClient(new IPEndPoint(IPAddress.Any, 0)) { EnableBroadcast = true };
        var req = Encoding.UTF8.GetBytes(LanProtocol.DiscoverRequest);
        var targets = LanProtocol.BroadcastAddresses();
        var end = DateTime.UtcNow + wait;
        var nextSend = DateTime.UtcNow;
        int rounds = 0;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var now = DateTime.UtcNow;
            if (now >= end) break;
            if (now >= nextSend && rounds < 3)
            {
                foreach (var t in targets)
                {
                    try { await udp.SendAsync(req, req.Length, new IPEndPoint(t, discoveryPort)).ConfigureAwait(false); } catch { }
                }
                rounds++;
                nextSend = now + TimeSpan.FromMilliseconds(500);
            }
            var until = rounds < 3 && nextSend < end ? nextSend : end;
            var span = until - DateTime.UtcNow;
            if (span < TimeSpan.FromMilliseconds(10)) span = TimeSpan.FromMilliseconds(10);
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(span);
            try
            {
                var r = await udp.ReceiveAsync(cts.Token).ConfigureAwait(false);
                if (r.Buffer.Length > 200) continue;
                var parts = Encoding.UTF8.GetString(r.Buffer).Trim().Split(' ', 3);
                if (parts.Length < 2 || parts[0] != LanProtocol.Magic || !int.TryParse(parts[1], out var port) || port is < 1 or > 65535) continue;
                var ep = new IPEndPoint(r.RemoteEndPoint.Address.MapToIPv4(), port);
                found[ep.ToString()] = new LanPeer(ep, LanProtocol.CleanDeviceName(parts.Length > 2 ? parts[2] : ep.Address.ToString()));
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
            catch (SocketException) { }
        }
        return found.Values.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(p => p.EndPoint.ToString()).ToList();
    }

    /// <summary>
    /// Łączy się z komputerem, podaje kod i – gdy jest dobry – pobiera plik do strumienia zwróconego przez
    /// <paramref name="openDestination"/> (nazwa pliku, rozmiar). <paramref name="progress"/> dostaje liczbę pobranych bajtów.
    /// </summary>
    public static async Task<LanReceiveResult> ReceiveAsync(IPEndPoint endPoint, string code, Func<string, long, Stream> openDestination,
        IProgress<long>? progress = null, CancellationToken ct = default, Func<Task>? commitDestination = null)
    {
        using var c = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
        try
        {
            using var cc = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cc.CancelAfter(TimeSpan.FromSeconds(6));
            await c.ConnectAsync(endPoint, cc.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new IOException(L.T("Urządzenie wysyłające nie odpowiada. Sprawdź, czy oba urządzenia są w tej samej sieci Wi-Fi i czy okno z kodem jest nadal otwarte."));
        }
        catch (SocketException)
        {
            throw new IOException(L.T("Nie można połączyć się z urządzeniem wysyłającym. Udostępnianie mogło się już zakończyć albo blokuje je zapora."));
        }

        var s = c.GetStream();
        await s.WriteAsync(LanProtocol.Line($"{LanProtocol.Magic} {code.Trim()}"), ct).ConfigureAwait(false);
        string? line;
        using (var lc = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            lc.CancelAfter(TimeSpan.FromSeconds(15));
            try { line = await LanProtocol.ReadLineAsync(s, LanProtocol.MaxLine, lc.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { line = null; }
        }
        if (line == null) throw new IOException(L.T("Urządzenie wysyłające przerwało połączenie."));

        var parts = line.Trim().Split(' ', 3);
        switch (parts[0])
        {
            case "BAD":
                return new LanReceiveResult(LanReceiveStatus.WrongCode, parts.Length > 1 && int.TryParse(parts[1], out var left) ? left : 0);
            case "GONE":
                return new LanReceiveResult(LanReceiveStatus.Gone);
            case "BUSY":
                return new LanReceiveResult(LanReceiveStatus.Busy);
            case "OK" when parts.Length == 3 && long.TryParse(parts[1], out var size) && size >= 0:
                break;
            default:
                throw new IOException(L.T("Nieznana odpowiedź urządzenia – zaktualizuj Pakera na obu urządzeniach."));
        }

        var total = long.Parse(parts[1]);
        var name = LanProtocol.SafeFileName(parts[2]);
        var dest = openDestination(name, total);
        try
        {
            var buf = new byte[1 << 16];
            long got = 0;
            using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
            while (got < total)
            {
                idle.CancelAfter(TimeSpan.FromSeconds(30)); // brak danych przez 30 s = zerwane połączenie
                int n;
                try { n = await s.ReadAsync(buf.AsMemory(0, (int)Math.Min(buf.Length, total - got)), idle.Token).ConfigureAwait(false); }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new IOException(L.T("Przesyłanie zostało przerwane.")); }
                if (n <= 0) throw new IOException(L.T("Przesyłanie zostało przerwane."));
                await dest.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
                got += n;
                progress?.Report(got);
            }
            await dest.FlushAsync(ct).ConfigureAwait(false);
        }
        finally { await dest.DisposeAsync().ConfigureAwait(false); }

        if (commitDestination != null) await commitDestination().ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        try { await s.WriteAsync(LanProtocol.Line(LanProtocol.Ack), ct).ConfigureAwait(false); await s.FlushAsync(ct).ConfigureAwait(false); } catch { }
        return new LanReceiveResult(LanReceiveStatus.Ok, 0, name, total);
    }

    // The verified protocol never reports success merely after writing a temporary stream.
    // commitDestination must finish the final save and verify the actual destination before returning.
    public static async Task<LanReceiveResult> ReceiveVerifiedAsync(IPEndPoint endPoint, string secret,
        Func<LanOffer, CancellationToken, Task<bool>> accept,
        Func<LanOffer, Stream> openDestination,
        Func<LanOffer, string, CancellationToken, Task> commitDestination,
        IProgress<long>? progress = null, CancellationToken ct = default)
    {
        if ((!LanProtocol.IsValidCode(secret) && !LanQr.IsToken(secret)) || !LanQr.IsLocalPeer(endPoint.Address))
            throw new IOException("Invalid local transfer endpoint or credential");
        using var c = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
        using (var connect = CancellationTokenSource.CreateLinkedTokenSource(ct))
        {
            connect.CancelAfter(TimeSpan.FromSeconds(6));
            await c.ConnectAsync(endPoint, connect.Token).ConfigureAwait(false);
        }
        var stream = c.GetStream();
        await stream.WriteAsync(LanProtocol.Line(LanProtocol.VerifiedMagic + " " + secret), ct).ConfigureAwait(false);
        async Task<string?> ReadTimed(int max, int seconds)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(seconds));
            return await LanProtocol.ReadLineAsync(stream, max, timeout.Token).ConfigureAwait(false);
        }
        var line = await ReadTimed(2048, 15).ConfigureAwait(false);
        if (line == null) return new LanReceiveResult(LanReceiveStatus.ProtocolUnavailable);
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) throw new IOException("Invalid transfer response");
        switch (parts[0])
        {
            case "BAD": return new LanReceiveResult(LanReceiveStatus.WrongCode, parts.Length == 2 && int.TryParse(parts[1], out var left) ? left : 0);
            case "GONE": return new LanReceiveResult(LanReceiveStatus.Gone);
            case "BUSY": return new LanReceiveResult(LanReceiveStatus.Busy);
        }
        if (parts.Length != 4 || parts[0] != "OFFER" || !long.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var total) || total < 0)
            throw new IOException("Invalid transfer offer");
        string Decode(string x) => new UTF8Encoding(false, true).GetString(Convert.FromBase64String(x));
        var offer = new LanOffer(LanProtocol.SafeFileName(Decode(parts[2])), total, LanProtocol.CleanDeviceName(Decode(parts[3])));
        if (!await accept(offer, ct).ConfigureAwait(false))
        {
            await stream.WriteAsync(LanProtocol.Line("DECLINE"), ct).ConfigureAwait(false);
            return new LanReceiveResult(LanReceiveStatus.Declined);
        }
        await stream.WriteAsync(LanProtocol.Line("ACCEPT"), ct).ConfigureAwait(false);
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using (var dest = openDestination(offer))
        {
            long got = 0;
            var buffer = new byte[1 << 16];
            while (got < total)
            {
                using var idle = CancellationTokenSource.CreateLinkedTokenSource(ct);
                idle.CancelAfter(TimeSpan.FromSeconds(30));
                int n = await stream.ReadAsync(buffer.AsMemory(0, (int)Math.Min(buffer.Length, total - got)), idle.Token).ConfigureAwait(false);
                if (n <= 0) throw new IOException("Transfer interrupted");
                digest.AppendData(buffer, 0, n);
                await dest.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
                got += n; progress?.Report(got);
            }
            await dest.FlushAsync(ct).ConfigureAwait(false);
        }
        string expected = Convert.ToHexString(digest.GetHashAndReset());
        if (await ReadTimed(96, 30).ConfigureAwait(false) != "SHA256 " + expected) throw new IOException("Transfer integrity check failed");
        await commitDestination(offer, expected, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        await stream.WriteAsync(LanProtocol.Line("VERIFIED " + expected), ct).ConfigureAwait(false);
        bool confirmed = false;
        try { confirmed = await ReadTimed(16, 15).ConfigureAwait(false) == "DONE"; } catch (IOException) { } catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
        return new LanReceiveResult(LanReceiveStatus.Ok, 0, offer.FileName, total, true, confirmed);
    }
}
