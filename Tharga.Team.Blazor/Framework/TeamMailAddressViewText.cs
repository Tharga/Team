namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// Localizable strings rendered by <c>TeamMailAddressView</c> — a team's mail address, and changing it — and by <c>TeamMailPrefixDialog</c>, where a team
/// chooses its own address prefix (Tharga/Team#563).
/// </summary>
public static class TeamMailAddressViewText
{
    public static readonly TextKey Title = new("team.mailbox.address.title", "Mail address");

    public static readonly TextKey Explanation = new("team.mailbox.address.explanation", "Mail sent to this address arrives in the team's mailbox.");

    public static readonly TextKey NoAddress = new("team.mailbox.address.none", "The team has no mail address yet.");

    public static readonly TextKey Issue = new("team.mailbox.address.issue", "Create address");

    public static readonly TextKey Copy = new("team.mailbox.address.copy", "Copy");

    public static readonly TextKey Copied = new("team.mailbox.address.copied", "The address was copied.");

    public static readonly TextKey Previous = new("team.mailbox.address.previous", "Previous address");

    /// <summary>Followed by the date the previous address stops being accepted.</summary>
    public static readonly TextKey RetiresOn = new("team.mailbox.address.retiresOn", "Still accepted until");

    public static readonly TextKey Rotate = new("team.mailbox.address.rotate", "Change address");

    public static readonly TextKey ConfirmRotateTitle = new("team.mailbox.address.confirmRotate.title", "Change the mail address?");

    public static readonly TextKey ConfirmRotateBody = new("team.mailbox.address.confirmRotate.body", "Everyone who writes to the team must be told the new address. The current one keeps working for a while, then mail sent to it no longer reaches the team.");

    public static readonly TextKey ConfirmRotateAccept = new("team.mailbox.address.confirmRotate.accept", "Change address");

    public static readonly TextKey ConfirmRotateCancel = new("team.mailbox.address.confirmRotate.cancel", "Cancel");

    /// <summary>The choice, when changing the address, to stop the current one at once instead of after a while (Tharga/Team#563).</summary>
    public static readonly TextKey RetireNowOption = new("team.mailbox.address.confirmRotate.retireNow", "Stop accepting the current address at once");

    /// <summary>Shown once <see cref="RetireNowOption"/> is chosen.</summary>
    public static readonly TextKey RetireNowWarning = new("team.mailbox.address.confirmRotate.retireNowWarning", "Mail sent to the current address will no longer reach the team, from now on. It goes to the postmaster instead of being lost. Use this when the address has leaked or attracts spam.");

    public static readonly TextKey SelectTeam = new("team.mailbox.address.selectTeam", "Select a team to see its mail address.");

    public static readonly TextKey NotPermitted = new("team.mailbox.address.notPermitted", "You do not have access to the team's mail address.");

    /// <summary>Followed by the team's own prefix, or <see cref="PrefixNone"/>.</summary>
    public static readonly TextKey PrefixLabel = new("team.mailbox.address.prefix", "Address prefix");

    public static readonly TextKey PrefixNone = new("team.mailbox.address.prefix.none", "None");

    public static readonly TextKey ChangePrefix = new("team.mailbox.address.prefix.change", "Change prefix");

    public static readonly TextKey PrefixDialogTitle = new("team.mailbox.address.prefix.title", "Address prefix");

    public static readonly TextKey PrefixHelp = new("team.mailbox.address.prefix.help", "Written before the team's key, so the address reads as the team's own. Addresses with the previous prefix keep reaching the team. Leave it empty for none.");

    public static readonly TextKey PrefixField = new("team.mailbox.address.prefix.field", "Prefix");

    /// <summary><c>{0}</c> is the longest prefix allowed.</summary>
    public static readonly TextKey PrefixInvalid = new("team.mailbox.address.prefix.invalid", "Use lowercase letters, digits and hyphens, starting and ending with a letter or digit, at most {0} characters.");

    public static readonly TextKey PrefixOk = new("team.mailbox.address.prefix.ok", "OK");

    public static readonly TextKey PrefixCancel = new("team.mailbox.address.prefix.cancel", "Cancel");

    public static readonly TextKey[] All =
    [
        Title, Explanation, NoAddress, Issue, Copy, Copied, Previous, RetiresOn, Rotate, ConfirmRotateTitle,
        ConfirmRotateBody, ConfirmRotateAccept, ConfirmRotateCancel, RetireNowOption, RetireNowWarning, SelectTeam, NotPermitted, PrefixLabel, PrefixNone, ChangePrefix,
        PrefixDialogTitle, PrefixHelp, PrefixField, PrefixInvalid, PrefixOk, PrefixCancel
    ];
}
