// Adapted from WebSpark.HttpClientUtility's MIT-licensed demo by Mark Hazleton.
// Maintained with the Make Bold Solutions documentation samples.
using System.Net;
using System.Net.Sockets;

namespace MakeBoldSolutions.Documentation.Samples;

/// <summary>
/// Keeps requests for visitor-supplied URLs on the public internet, so the demo cannot be used to
/// reach its own host or the network around it (server-side request forgery).
/// </summary>
/// <remarks>
/// The check runs when a connection opens, on the address actually dialled. Checking the URL first
/// is not enough: a public page can redirect to a private address, and a host name can resolve
/// differently the second time.
/// </remarks>
public static class PublicNetworkOnly
{
    /// <summary>Creates a primary handler that connects only to public addresses.</summary>
    public static SocketsHttpHandler CreateHandler() => new()
    {
        // With a proxy, the callback would see the proxy's address instead of the target's.
        UseProxy = false,
        MaxAutomaticRedirections = 10,
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        ConnectCallback = ConnectAsync,
    };

    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, CancellationToken cancellationToken)
    {
        var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, cancellationToken);
        var allowed = Array.FindAll(addresses, IsPublic);
        if (allowed.Length == 0)
        {
            throw new HttpRequestException($"'{context.DnsEndPoint.Host}' is not a public address. This demo only connects to the public internet.");
        }

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            // Connect to the addresses that were checked, not to the name, which would resolve again.
            await socket.ConnectAsync(allowed, context.DnsEndPoint.Port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <summary>Whether an address is globally routable.</summary>
    public static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        return address.AddressFamily switch
        {
            AddressFamily.InterNetwork => !NonPublicV4.Any(network => network.Contains(address)),
            AddressFamily.InterNetworkV6 => GlobalV6.Contains(address) && !NonPublicV6.Any(network => network.Contains(address)),
            _ => false,
        };
    }

    // IANA special-purpose address registries.
    private static readonly IPNetwork[] NonPublicV4 = Parse(
        "0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8", "169.254.0.0/16", "172.16.0.0/12",
        "192.0.0.0/24", "192.0.2.0/24", "192.88.99.0/24", "192.168.0.0/16", "198.18.0.0/15",
        "198.51.100.0/24", "203.0.113.0/24", "224.0.0.0/3");

    private static readonly IPNetwork GlobalV6 = IPNetwork.Parse("2000::/3");

    // Teredo and 6to4 embed an IPv4 address, which could be a private one.
    private static readonly IPNetwork[] NonPublicV6 = Parse("2001::/23", "2001:db8::/32", "2002::/16", "3fff::/20");

    private static IPNetwork[] Parse(params string[] networks) => Array.ConvertAll(networks, IPNetwork.Parse);
}
