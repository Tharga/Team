namespace Tharga.Team.Email.Mailbox;

/// <summary>Tests a team's own mail server settings before they are saved.</summary>
/// <remarks>
/// <b>Behind <see cref="MailboxScopes.Manage"/></b>, because a test makes the application connect to a server somebody
/// typed. Nothing is stored, no mail is sent and the mailbox is only read. Neither test throws for a server that does not
/// work: the result says what went wrong. TLS is always required, whatever <see cref="MailServerOptions.UseSsl"/> says, and
/// is in place before the password is sent.
/// </remarks>
public interface ITeamMailServerService
{
    /// <summary>Connects to <see cref="MailOptions.Imap"/>, signs in and opens <see cref="MailOptions.Folder"/> read-only, and says how many mails it holds and which folders exist.</summary>
    [RequireScope(MailboxScopes.Manage, Audit = AuditMode.Change)]
    Task<MailConnectionResult> TestReadAsync(string teamKey, MailOptions mail, CancellationToken cancellationToken = default);

    /// <summary>Connects to <see cref="MailOptions.Smtp"/> and signs in, without sending anything.</summary>
    [RequireScope(MailboxScopes.Manage, Audit = AuditMode.Change)]
    Task<MailConnectionResult> TestSendAsync(string teamKey, MailOptions mail, CancellationToken cancellationToken = default);
}
