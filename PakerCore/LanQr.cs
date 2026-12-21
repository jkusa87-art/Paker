using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Globalization;

namespace Paker.Core;

/// <summary>Short-lived, single-session LAN transfer invitation, not a URL.</summary>
public sealed record LanQrInvitation(string Token, DateTimeOffset Expires, IReadOnlyList<IPEndPoint> EndPoints);

public static class LanQr
{
    public static bool IsToken(string? token) => token is { Length: 32 } && token.All(c => c is >= '0' and <= '9' or >= 'A' and <= 'F');
    private static bool IsPrivate(IPAddress ip)
    {
        if (ip.AddressFamily != AddressFamily.InterNetwork) return false;
        var b = ip.GetAddressBytes();
        return b[0] == 10 || b[0] == 172 && b[1] >= 16 && b[1] <= 31 || b[0] == 192 && b[1] == 168;
    }
    public static string? Create(IEnumerable<IPAddress> addresses, int port, string token, DateTime expiresUtc)
    {
        if (!IsToken(token) || port is < 1 or > 65535) return null;
        var eps = addresses.Where(IsPrivate).Distinct().Take(4).Select(ip => new IPEndPoint(ip, port).ToString()).ToArray();
        if (eps.Length == 0) return null;
        return "PAKER2|" + new DateTimeOffset(expiresUtc).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture) + "|" + token + "|" + string.Join(",", eps);
    }
    public static bool TryParse(string? payload, out LanQrInvitation? invitation, DateTimeOffset? now = null)
    {
        invitation = null;
        if (payload is null || payload.Length > 256) return false;
        var parts = payload.Split('|');
        if (parts.Length != 4 || parts[0] != "PAKER2" || !IsToken(parts[2]) ||
            !long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long seconds)) return false;
        DateTimeOffset expiry;
        try { expiry = DateTimeOffset.FromUnixTimeSeconds(seconds); } catch (ArgumentOutOfRangeException) { return false; }
        var time = now ?? DateTimeOffset.UtcNow;
        if (expiry <= time || expiry - time > TimeSpan.FromMinutes(10)) return false;
        var endpoints = parts[3].Split(',');
        if (endpoints.Length is < 1 or > 4) return false;
        var list = new List<IPEndPoint>();
        foreach (var item in endpoints)
        {
            if (!LanProtocol.TryParseEndPoint(item, out var ep) || !IsPrivate(ep.Address) || ep.ToString() != item || list.Contains(ep)) return false;
            list.Add(ep);
        }
        invitation = new LanQrInvitation(parts[2], expiry, list.AsReadOnly());
        return true;
    }
    public static bool IsLocalPeer(IPAddress? ip)
    {
        if (ip == null) return false;
        if (IPAddress.IsLoopback(ip)) return ip.AddressFamily == AddressFamily.InterNetwork;
        if (!IsPrivate(ip)) return false;
        try
        {
            foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                foreach (var ua in ni.GetIPProperties().UnicastAddresses)
                {
                    if (!IsPrivate(ua.Address)) continue;
                    int prefix = ua.PrefixLength;
                    if (prefix is < 1 or > 32) continue;
                    byte[] a = ua.Address.GetAddressBytes(), b = ip.GetAddressBytes();
                    bool matches = true;
                    for (int bit = 0; bit < prefix; bit++)
                        if (((a[bit / 8] ^ b[bit / 8]) & (128 >> (bit % 8))) != 0) { matches = false; break; }
                    if (matches) return true;
                }
            }
        }
        catch { }
        return false;
    }
}
