namespace Tharga.Team.Email.Mailbox;

/// <summary>A team's own mail server.</summary>
public sealed record TeamMailServer
{
    /// <summary>
    /// The settings. Reading uses <see cref="MailOptions.Imap"/>, <see cref="MailOptions.Folder"/> and
    /// <see cref="MailOptions.Timeout"/>, and takes <see cref="MailOptions.FromAddress"/> and <see cref="MailOptions.SendAs"/>
    /// as the mailbox's own addresses beside the user name.
    /// </summary>
    public required MailOptions Mail { get; init; }

    /// <summary>
    /// When the mailbox was connected, in UTC. Only mail its server received from then on is taken, so what it already held
    /// does not become work.
    /// </summary>
    public required DateTime ReadSince { get; init; }
}
