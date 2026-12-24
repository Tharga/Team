using System.Net;
using System.Net.Sockets;

namespace Tharga.Team.Email;

/// <summary>Connects to mail servers on the public internet only.</summary>
/// <remarks>
/// The name is resolved once and the connection is made to an address that was checked, so a name that resolves
/// differently a moment later reaches nothing else.
/// </remarks>
internal static class PublicMailServerConnector
{
    private const int Nat64PrefixLength = 12;

    private static readonly IPNetwork Nat64 = IPNetwork.Parse("64:ff9b::/96");
    private static readonly IPNetwork GlobalUnicast = IPNetwork.Parse("2000::/3");

    private static readonly IPNetwork[] NotPublic =
    [
        .. new[]
        {
            "0.0.0.0/8", "10.0.0.0/8", "100.64.0.0/10", "127.0.0.0/8", "169.254.0.0/16", "172.16.0.0/12", "192.0.0.0/24",
            "192.0.2.0/24", "192.168.0.0/16", "198.18.0.0/15", "198.51.100.0/24", "203.0.113.0/24", "224.0.0.0/4", "240.0.0.0/4",
            AzurePlatform,
            "2001::/23", "2001:db8::/32", "2002::/16", "3fff::/20"
        }.Select(x => IPNetwork.Parse(x))
    ];

    /// <summary>Azure's own services answer every virtual machine here, on an address that looks public.</summary>
    private const string AzurePlatform = "168.63.129.16/32";

    public static Task<Socket> ConnectAsync(string host, int port, CancellationToken cancellationToken)
        => ConnectAsync(host, port, Dns.GetHostAddressesAsync, OpenAsync, cancellationToken);

    internal static async Task<Socket> ConnectAsync(
        string host,
        int port,
        Func<string, CancellationToken, Task<IPAddress[]>> resolve,
        Func<IPAddress, int, CancellationToken, Task<Socket>> open,
        CancellationToken cancellationToken)
    {
        var allowed = (await resolve(host, cancellationToken)).Where(IsPublic).ToArray();
        if (allowed.Length == 0) throw new MailConnectionException(MailConnectionKind.Unreachable, MailConnectionException.UnreachableMessage);

        SocketException last = null;
        foreach (var address in allowed)
        {
            try
            {
                return await open(address, port, cancellationToken);
            }
            catch (SocketException e)
            {
                last = e;
            }
        }

        throw last;
    }

    /// <summary>Whether an address is on the public internet: not this machine, a private or shared network, or a range set aside for something else.</summary>
    internal static bool IsPublic(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        else if (Nat64.Contains(address)) address = new IPAddress(address.GetAddressBytes().AsSpan(Nat64PrefixLength));

        if (address.AddressFamily == AddressFamily.InterNetworkV6 && !GlobalUnicast.Contains(address)) return false;

        return !NotPublic.Any(x => x.Contains(address));
    }

    private static async Task<Socket> OpenAsync(IPAddress address, int port, CancellationToken cancellationToken)
    {
        var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(address, port, cancellationToken);
            return socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }
}
