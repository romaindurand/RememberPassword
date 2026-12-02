using System.Globalization;
using System.Net;

namespace RememberPassword
{
    internal static class ServerIdentity
    {
        internal static string FromConnection(string playFabId, ulong steamId, string host, int port)
        {
            if (!string.IsNullOrEmpty(playFabId))
                return "playfab:" + playFabId;
            if (steamId != 0)
                return "steam:" + steamId.ToString(CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(host) || port < 1 || port > ushort.MaxValue)
                return null;

            host = host.Trim();
            if (IPAddress.TryParse(host.Trim('[', ']'), out IPAddress address))
                host = (address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString();
            else
                host = host.ToLowerInvariant();

            return "address:[" + host + "]:" + port.ToString(CultureInfo.InvariantCulture);
        }
    }
}
