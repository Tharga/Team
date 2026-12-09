namespace Tharga.Team.Blazor.Framework;

/// <summary>Localizable strings rendered by <c>PendingInvitationsBadge</c>: its tooltip, also read out by screen readers.</summary>
/// <remarks>Two keys rather than one with a count, because languages word "one" and "several" differently.</remarks>
public static class PendingInvitationsBadgeText
{
    /// <summary>One invitation waiting to be answered.</summary>
    public static readonly TextKey One = new("team.pendingInvitations.one", "You have an invitation to answer");

    /// <summary>Several invitations waiting to be answered. <c>{0}</c> is how many.</summary>
    public static readonly TextKey Many = new("team.pendingInvitations.many", "You have {0} invitations to answer");

    public static readonly TextKey[] All = [One, Many];
}
