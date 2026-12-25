using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Tharga.Team.Email.Mailbox;

/// <summary>Reads a team's own mailbox over IMAP: through the guarded connection, always over TLS, and within the limits for a server the host does not know.</summary>
internal sealed class MailClientOwnMailboxSource(GuardedMailConnector connector, IOptions<TeamMailServerOptions> options, TimeProvider time, ILogger<MailClient> logger = null) : IOwnMailboxSource
{
    private readonly MailReadHealth _health = new(time);

    public Task<MailFetchResult> FetchAsync(string teamKey, TeamMailServer server, MailFetchPosition position, CancellationToken cancellationToken)
    {
        var mailbox = new OwnedMailbox { Owner = teamKey, ReceivedSince = Utc(server.ReadSince), ReadTimeout = options.Value.ReadTimeout };
        var client = new MailClient(Options.Create(server.Mail), logger, health: _health, connector: connector, owned: mailbox);

        return client.FetchAsync(position, true, cancellationToken);
    }

    private static DateTimeOffset Utc(DateTime time)
        => new(time.Kind == DateTimeKind.Local ? time.ToUniversalTime() : DateTime.SpecifyKind(time, DateTimeKind.Utc));
}
