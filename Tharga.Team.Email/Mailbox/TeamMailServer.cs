namespace Tharga.Team.Email.Mailbox;

/// <summary>A team's own mail server.</summary>
public sealed record TeamMailServer
{
    /// <summary>
    /// The settings. Reading uses <see cref="MailOptions.Imap"/>, <see cref="MailOptions.Folder"/> and
    /// <see cref="MailOptions.Timeout"/>, and takes <see cref="MailOptions.FromAddress"/> and <see cref="MailOptions.SendAs"/>
    /// as the mailbox's own addresses beside the user name. Mail marked <see cref="UserMail.SendAsTeam"/> is sent with
    /// <see cref="MailOptions.Smtp"/>, from <see cref="MailOptions.FromAddress"/> and <see cref="MailOptions.FromName"/>; without
    /// an SMTP host it goes as the application's.
    /// </summary>
    public required MailOptions Mail { get; init; }

    /// <summary>
    /// When the mailbox was connected, in UTC. Only mail its server received from then on is taken, so what it already held
    /// does not become work. Not used for sending.
    /// </summary>
    public required DateTime ReadSince { get; init; }
}
