namespace Tharga.Team.Email.Mailbox;

/// <summary>
/// Where a mail in a team's own mailbox goes: always to that team, never to the postmaster.
/// </summary>
/// <remarks>
/// The item after <c>+</c> is read only from an address that is the mailbox's own once the item is taken away. The domain alone
/// does not tell: at a public mail provider everybody shares it, and somebody else's <c>+tag</c> in Cc would be taken for an item.
/// </remarks>
internal static class OwnMailboxRoute
{
    public static MailRouteDecision Decide(IReadOnlyList<string> deliveredTo, string teamKey, MailOptions mailbox)
    {
        var own = OwnAddresses(mailbox);
        var ours = deliveredTo.Select(x => (Address: x, Item: ItemOf(x, own))).Where(x => x.Item != null).ToArray();
        var withItem = ours.FirstOrDefault(x => x.Item.Length > 0);
        var address = withItem.Address ?? ours.FirstOrDefault().Address ?? deliveredTo.FirstOrDefault() ?? own.FirstOrDefault();

        return new MailRouteDecision(teamKey, withItem.Item, address, MailRouteReason.OwnMailbox, null);
    }

    /// <summary>The item in one of our addresses, empty when it has none; null for an address that is not ours.</summary>
    private static string ItemOf(string address, string[] own)
    {
        var normalized = Normalize(address);
        if (own.Contains(normalized)) return string.Empty;

        var at = normalized.LastIndexOf('@');
        var plus = at < 0 ? -1 : normalized.IndexOf('+', 0, at);
        if (plus <= 0) return null;

        return own.Contains(normalized[..plus] + normalized[at..]) ? normalized[(plus + 1)..at] : null;
    }

    private static string[] OwnAddresses(MailOptions mailbox) =>
    [
        .. new[] { mailbox.FromAddress, mailbox.Imap.UserName }
            .Concat((mailbox.SendAs ?? []).Select(x => x?.Address))
            .Select(Normalize)
            .Where(x => x.Contains('@'))
            .Distinct()
    ];

    private static string Normalize(string address) => address?.Trim().Trim('<', '>').Trim().ToLowerInvariant() ?? string.Empty;
}
