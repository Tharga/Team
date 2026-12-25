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

    /// <summary>How often each team's own mailbox is read. Default one minute. <see cref="MailOptions.PollInterval"/> on a team's own settings is not used.</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>How many teams' mailboxes one instance reads at the same time. Default 10. One that is slow holds one of these places until <see cref="ReadTimeout"/>.</summary>
    public int MaxParallelReads { get; set; } = 10;

    /// <summary>How long one read of a team's mailbox may take in all. Default two minutes. What was read by then is kept, and the next read continues after it.</summary>
    public TimeSpan ReadTimeout { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>
    /// How long sending one mail through a team's server may take in all. Default two minutes, and never longer than half of <c>UserMailOptions.Lease</c>, so that no other
    /// instance takes the mail meanwhile and sends it again. The queue waits while a mail is sent.
    /// </summary>
    public TimeSpan SendTimeout { get; set; } = TimeSpan.FromMinutes(2);
}
