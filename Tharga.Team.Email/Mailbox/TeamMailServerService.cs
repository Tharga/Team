using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Tharga.Team.Email.Mailbox;

/// <summary>Tests a team's mail server settings and tells how reading its mailbox is going. Enforces nothing: the scope proxy it is registered behind checks every call.</summary>
internal sealed class TeamMailServerService(GuardedMailConnector connector, ILogger<MailClient> logger = null, ITeamMailServerProvider provider = null, ITeamMailServerStateStore states = null) : ITeamMailServerService
{
    public async Task<TeamMailServerReadStatus> GetReadStatusAsync(string teamKey, CancellationToken cancellationToken = default)
    {
        var mail = provider == null ? null : (await provider.GetAsync(teamKey, cancellationToken))?.Mail;
        if (mail?.Imap?.IsConfigured != true) return null;

        var state = states == null ? null : await states.GetAsync(teamKey, TeamMailServerMailbox.KeyOf(mail), cancellationToken);

        return new TeamMailServerReadStatus { LastReadAt = state?.LastReadAt, LastFailedAt = state?.LastFailedAt, LastFailure = state?.LastFailure };
    }

    public Task<MailConnectionResult> TestReadAsync(string teamKey, MailOptions mail, CancellationToken cancellationToken = default)
        => TestAsync(mail, (client, x) => client.TestReadAsync(true, x), cancellationToken);

    public Task<MailConnectionResult> TestSendAsync(string teamKey, MailOptions mail, CancellationToken cancellationToken = default)
        => TestAsync(mail, (client, x) => client.TestSendAsync(x), cancellationToken);

    /// <summary>The whole test has the time of one operation, so a server that answers a little at a time cannot hold it open.</summary>
    private async Task<MailConnectionResult> TestAsync(MailOptions mail, Func<MailClient, CancellationToken, Task<MailConnectionResult>> test, CancellationToken cancellationToken)
    {
        var options = mail ?? new MailOptions();
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(options.Timeout);

        return ForTheTeam(await test(new MailClient(Options.Create(options), logger, connector: connector), limit.Token));
    }

    /// <summary>One message for every server that was not reached, so a refused address reads like a silent one.</summary>
    private static MailConnectionResult ForTheTeam(MailConnectionResult result)
        => result.Kind == MailConnectionKind.Unreachable ? result with { Error = MailConnectionException.UnreachableMessage } : result;
}
