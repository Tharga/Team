using System.Security.Cryptography;
using System.Text;

namespace Tharga.Team.Email.Mailbox;

/// <summary>Tells a team's mailboxes apart, so pointing the team at another one starts that one afresh.</summary>
internal static class TeamMailServerMailbox
{
    private const string DefaultFolder = "INBOX";

    /// <summary>The server, user and folder as one value. A hash, because the user is often a person's address and the value is stored.</summary>
    public static string KeyOf(MailOptions mail)
    {
        var mailbox = string.Join('\n', mail.Imap.Host?.Trim().ToLowerInvariant(), mail.Imap.UserName?.Trim(), mail.Folder ?? DefaultFolder);

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(mailbox)));
    }
}
