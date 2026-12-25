namespace Tharga.Team.Email.Mailbox;

/// <summary>Tests a team's own mail server settings before they are saved, and says how reading its mailbox is going.</summary>
/// <remarks>
/// <b>The tests are behind <see cref="MailboxScopes.Manage"/></b>, because a test makes the application connect to a server
/// somebody typed. Nothing is stored, no mail is sent and the mailbox is only read. Neither test throws for a server that does not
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

    /// <summary>
    /// When the team's own mailbox was last read, and why the last failed read failed, from whichever instance read it. Null when the
    /// team has no mailbox of its own; every value in it is null while it has not been read yet. Nothing is connected to.
    /// </summary>
    [RequireScope(MailboxScopes.Read)]
    Task<TeamMailServerReadStatus> GetReadStatusAsync(string teamKey, CancellationToken cancellationToken = default);
}
