using System.Net.Sockets;

namespace Tharga.Team.Email;

/// <summary>Reaches a mail server whose name was typed by somebody the host does not trust with its network.</summary>
/// <remarks>
/// A <see cref="MailClient"/> given one connects only over the socket it returns, and requires TLS. Whatever
/// <paramref name="connect"/> throws to refuse an address is reported as a server that could not be reached, so the
/// answer does not tell a refused address from a silent one.
/// </remarks>
internal sealed class GuardedMailConnector(Func<string, int, CancellationToken, Task<Socket>> connect)
{
    /// <summary>A connected socket, or an exception; never null.</summary>
    public async Task<Socket> ConnectAsync(string host, int port, CancellationToken cancellationToken)
    {
        try
        {
            return await connect(host, port, cancellationToken) ?? throw Refused(null);
        }
        catch (Exception e) when (e is not (SocketException or OperationCanceledException or TimeoutException or IOException or MailConnectionException))
        {
            throw Refused(e);
        }
    }

    private static MailConnectionException Refused(Exception reason) => new(MailConnectionKind.Unreachable, MailConnectionException.UnreachableMessage, reason);
}
