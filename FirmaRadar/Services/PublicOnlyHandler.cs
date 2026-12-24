using System.Net;
using System.Net.Sockets;

namespace FirmaRadar.Services
{
    /// <summary>
    /// Müşterinin yazdığı adreslere bağlanırken yalnızca internetteki sunuculara izin verir.
    /// Aksi halde "http://127.0.0.1" gibi bir adresle sunucunun iç servislerine ulaşılabilirdi. Yönlendirmeler de buradan geçer.
    /// </summary>
    public static class PublicOnlyHandler
    {
        public static HttpMessageHandler Create() => new SocketsHttpHandler
        {
            UseProxy = false,
            UseCookies = false,
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 5,
            ConnectTimeout = TimeSpan.FromSeconds(8),
            AutomaticDecompression = DecompressionMethods.All,
            ConnectCallback = async (context, ct) =>
            {
                var port = context.DnsEndPoint.Port;
                var addresses = (await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, ct)).Where(IsPublic).ToArray();

                if (addresses.Length == 0 || port is not (80 or 443))
                    throw new HttpRequestException("Bu adrese bağlanılamaz.");

                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(addresses, port, ct);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        };

        public static bool IsPublic(IPAddress ip)
        {
            if (ip.IsIPv4MappedToIPv6)
                ip = ip.MapToIPv4();

            if (IPAddress.IsLoopback(ip))
                return false;

            var b = ip.GetAddressBytes();

            if (ip.AddressFamily == AddressFamily.InterNetworkV6)
                return (b[0] & 0xE0) == 0x20 &&                          // yalnızca genel 2000::/3
                       !(b[0] == 0x20 && b[1] == 0x02) &&                // 6to4 içine IPv4 gömülebilir
                       !(b[0] == 0x20 && b[1] == 0x01 && b[2] == 0 && b[3] == 0); // Teredo

            return !(b[0] is 0 or 10 or 127 or >= 224 ||
                     (b[0] == 100 && b[1] is >= 64 and < 128) ||
                     (b[0] == 169 && b[1] == 254) ||
                     (b[0] == 172 && b[1] is >= 16 and < 32) ||
                     (b[0] == 192 && b[1] == 168) ||
                     (b[0] == 192 && b[1] == 0 && b[2] is 0 or 2) ||
                     (b[0] == 198 && b[1] is 18 or 19));
        }
    }
}
