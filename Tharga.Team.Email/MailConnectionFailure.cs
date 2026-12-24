using System.Net.Sockets;
using MailKit;
using MailKit.Security;

namespace Tharga.Team.Email;

/// <summary>What kind of failure an exception from a mail server connection is.</summary>
internal static class MailConnectionFailure
{
    /// <summary>The kind of the outermost exception that has one, looking through what it wraps.</summary>
    public static MailConnectionKind KindOf(Exception exception)
    {
        for (var x = exception; x != null; x = x.InnerException)
        {
            if (Own(x) is { } kind) return kind;
        }

        return MailConnectionKind.Failed;
    }

    private static MailConnectionKind? Own(Exception exception) => exception switch
    {
        MailConnectionException x => x.Kind,
        AuthenticationException => MailConnectionKind.SignInRefused,
        FolderNotFoundException => MailConnectionKind.FolderNotFound,
        SslHandshakeException or System.Security.Authentication.AuthenticationException => MailConnectionKind.TlsFailed,
        SocketException { SocketErrorCode: SocketError.HostNotFound or SocketError.NoData } => MailConnectionKind.HostNotFound,
        SocketException or OperationCanceledException or TimeoutException or IOException or ServiceNotConnectedException => MailConnectionKind.Unreachable,
        _ => null
    };
}
