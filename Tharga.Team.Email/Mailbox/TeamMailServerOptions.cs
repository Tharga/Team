using System.Net.Sockets;

namespace Tharga.Team.Email.Mailbox;

/// <summary>How the application connects to mail servers that teams name themselves.</summary>
public class TeamMailServerOptions
{
    /// <summary>
    /// Opens the connection to a team's server, given its host name and port; throw to refuse it. Unset, only addresses on
    /// the public internet are connected to, so a team cannot reach the host's own network.
    /// </summary>
    /// <remarks>
    /// <b>Setting it replaces the built-in check</b>, for a host whose teams use a mail server on its own network. Resolve the
    /// name once and connect to the address you checked: a name can resolve differently a moment later. It is used for
    /// reading, sending and testing, for teams' servers only, and stops when its cancellation token does. A refusal is
    /// reported as <see cref="MailConnectionKind.Unreachable"/>, with the reason in the log alone.
    /// </remarks>
    public Func<string, int, CancellationToken, Task<Socket>> ConnectTeamServer { get; set; }
}
