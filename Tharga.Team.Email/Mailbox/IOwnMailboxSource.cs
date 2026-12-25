namespace Tharga.Team.Email.Mailbox;

/// <summary>Reads a team's own mailbox, each message with its raw content and UID.</summary>
internal interface IOwnMailboxSource
{
    Task<MailFetchResult> FetchAsync(string teamKey, TeamMailServer server, MailFetchPosition position, CancellationToken cancellationToken);
}
