namespace Tharga.Team.Email.Mailbox;

/// <summary>
/// How a team's mail address is made, and how long a replaced key keeps working.
/// </summary>
public class TeamMailboxOptions
{
    /// <summary>The domain every team address is on, e.g. <c>example.app</c>. The catch-all mailbox receives the whole domain.</summary>
    public string Domain { get; set; }

    /// <summary>Written before the key in the local part, e.g. <c>case-</c> for <c>case-{key}@…</c>; empty for none, which is how every address was made before this option existed.</summary>
    public string Prefix { get; set; } = string.Empty;

    /// <summary>Written after the key in the local part, e.g. <c>-case</c> for <c>{key}-case@…</c>; empty for none.</summary>
    public string Suffix { get; set; } = string.Empty;

    /// <summary>
    /// Earlier formats that are still understood, so changing <see cref="Prefix"/> or <see cref="Suffix"/> does not stop the addresses already handed out from routing.
    /// An address in one of these routes to the same key and item as the same key in the configured format, and a retiring key keeps working through its
    /// retirement period. They are only read, never made: every address shown or sent is in the configured format.
    /// </summary>
    public List<TeamMailAddressFormat> AcceptedFormats { get; set; } = [];

    /// <summary>
    /// Lets a team choose its own prefix, <c>{teamprefix}-{key}{Suffix}@{Domain}</c>, in place of <see cref="Prefix"/> (Tharga/Team#563). Off by default:
    /// the word a team picks appears on your domain, so allow it only where that is fine.
    /// </summary>
    /// <remarks>
    /// While it is on, an address of the form <c>{word}-{key}</c> routes by its key whatever the word, so changing a prefix strands no address, and an
    /// unknown key read that way is not taken as ours. Turned off again, every team gets your format back and addresses made with a team's prefix no longer
    /// route; the prefixes are kept for when it is turned on.
    /// </remarks>
    public bool AllowTeamPrefix { get; set; }

    /// <summary>How many characters a key has. Twelve lowercase letters and digits is about 62 bits.</summary>
    public int KeyLength { get; set; } = 12;

    /// <summary>
    /// The catch-all mailbox every team address lands in. Mail is read only when <see cref="MailOptions.Imap"/>
    /// is configured; the mailbox is only ever read, never changed.
    /// </summary>
    public MailOptions Mail { get; set; } = new();

    /// <summary>How long a replaced key is still accepted after a rotation.</summary>
    public TimeSpan RetirementPeriod { get; set; } = TimeSpan.FromDays(90);

    /// <summary>How long the postmaster keeps mail no team owns before deleting it, with its content.</summary>
    public TimeSpan PostmasterRetention { get; set; } = TimeSpan.FromDays(90);

    /// <summary>
    /// The lowest access level that holds <see cref="MailboxScopes.Read"/>; <c>null</c> registers it grant-only,
    /// so only a role or an override confers it.
    /// </summary>
    public AccessLevel? ReadAccessLevel { get; set; } = AccessLevel.User;

    /// <summary>The lowest access level that holds <see cref="MailboxScopes.Handle"/>; <c>null</c> for grant-only.</summary>
    public AccessLevel? HandleAccessLevel { get; set; } = AccessLevel.User;

    /// <summary>The lowest access level that holds <see cref="MailboxScopes.Manage"/>; <c>null</c> for grant-only.</summary>
    public AccessLevel? ManageAccessLevel { get; set; } = AccessLevel.Administrator;
}
