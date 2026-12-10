using System.Reflection;

namespace Tharga.Team;

/// <summary>
/// A storage extension point on <see cref="TeamServiceBase"/> that a host can reach without having
/// implemented it.
/// </summary>
/// <param name="Member">The member a host is expected to override.</param>
/// <param name="Consequence">What goes wrong when it is not overridden.</param>
public sealed record TeamServiceGap(string Member, string Consequence)
{
    public override string ToString() => $"{Member} — {Consequence}";
}

/// <summary>
/// Finds storage extension points a host has left un-overridden while granting what reaches them.
/// </summary>
/// <remarks>
/// The <see cref="UserServiceCompleteness"/> counterpart for teams. A storage base such as
/// <c>TeamServiceRepositoryBase</c> overrides everything listed here, so a host on the built-in Mongo store
/// reports nothing; the gaps only appear for a host extending <see cref="TeamServiceBase"/> directly.
/// </remarks>
public static class TeamServiceCompleteness
{
    private const BindingFlags Declared =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    /// <summary>
    /// The gaps in <paramref name="teamServiceType"/>, filtered to what the host can actually reach.
    /// </summary>
    /// <param name="teamServiceType">The registered team service.</param>
    /// <param name="teamsReadReachable">
    /// Whether any caller can hold <see cref="SystemTeamScopes.Read"/> — through a system role, or a system
    /// API key. Without it nobody gets past the authorization check to cross-team listing, so that gap is not
    /// reported. The invitation lookup is reported regardless, since any invitation reaches it.
    /// </param>
    public static IReadOnlyList<TeamServiceGap> Find(Type teamServiceType, bool teamsReadReachable)
        => Find(teamServiceType, teamsReadReachable, invitationsByEmail: false);

    /// <summary>
    /// The gaps in <paramref name="teamServiceType"/>, filtered to what the host can actually reach.
    /// </summary>
    /// <param name="teamServiceType">The registered team service.</param>
    /// <param name="teamsReadReachable">As in <see cref="Find(Type, bool)"/>.</param>
    /// <param name="invitationsByEmail">
    /// Whether <see cref="InvitationOptions.VerifiedEMail"/> is set, so signed-in users are shown the invitations
    /// sent to their address. Without it nothing looks invitations up by address, so that gap is not reported.
    /// </param>
    public static IReadOnlyList<TeamServiceGap> Find(Type teamServiceType, bool teamsReadReachable, bool invitationsByEmail)
        => Find(teamServiceType, teamsReadReachable, invitationsByEmail, addMemberReachable: false);

    /// <summary>
    /// The gaps in <paramref name="teamServiceType"/>, filtered to what the host can actually reach.
    /// </summary>
    /// <param name="teamServiceType">The registered team service.</param>
    /// <param name="teamsReadReachable">As in <see cref="Find(Type, bool)"/>.</param>
    /// <param name="invitationsByEmail">As in <see cref="Find(Type, bool, bool)"/>.</param>
    /// <param name="addMemberReachable">
    /// Whether a system role maps <see cref="SystemTeamScopes.AddMember"/>, so somebody can add an existing user to a
    /// team directly. The toolkit registers the scope itself, so its registration says nothing about whether anyone holds
    /// it; a role mapping does.
    /// </param>
    public static IReadOnlyList<TeamServiceGap> Find(Type teamServiceType, bool teamsReadReachable, bool invitationsByEmail, bool addMemberReachable)
    {
        if (teamServiceType == null || !typeof(TeamServiceBase).IsAssignableFrom(teamServiceType)) return [];

        var gaps = new List<TeamServiceGap>();

        // Either member satisfies it: the public one is virtual too, and a host may have overridden that instead.
        if (teamsReadReachable && !Overrides(teamServiceType, "GetAllTeamsInternalAsync") && !Overrides(teamServiceType, nameof(TeamServiceBase.GetAllTeamsAsync)))
        {
            gaps.Add(new TeamServiceGap("GetAllTeamsInternalAsync",
                $"'{SystemTeamScopes.Read}' is grantable, and cross-team listing throws — every team page fails for a " +
                $"caller holding it. Override it to enumerate your store, or stop granting the scope"));
        }

        // Unconditional: every invitation link the toolkit mints is the short form, which only this lookup resolves.
        if (!Overrides(teamServiceType, "GetTeamKeyByInviteKeyInternalAsync"))
        {
            gaps.Add(new TeamServiceGap("GetTeamKeyByInviteKeyInternalAsync",
                "every invitation link carries only its code, and without this lookup none of them resolves — the " +
                "recipient is told the link is no longer valid. Override it to find the single live team holding " +
                "an outstanding invitation with that code"));
        }

        if (invitationsByEmail && !Overrides(teamServiceType, "GetInvitationsByEmailInternalAsync"))
        {
            gaps.Add(new TeamServiceGap("GetInvitationsByEmailInternalAsync",
                $"'{nameof(InvitationOptions)}.{nameof(InvitationOptions.VerifiedEMail)}' is set, and without this lookup " +
                "no signed-in user is ever shown the invitations sent to their address. Override it to find the " +
                "outstanding invitations for an address in live teams, or leave the option unset"));
        }

        if (addMemberReachable && !Overrides(teamServiceType, "AddAcceptedTeamMemberAsync"))
        {
            gaps.Add(new TeamServiceGap("AddAcceptedTeamMemberAsync",
                $"a system role maps '{SystemTeamScopes.AddMember}', and adding an existing user to a team directly " +
                "throws. Override it to add an accepted member in one write that refuses a deleted team and a user " +
                "already on it, or stop mapping the scope"));
        }

        return gaps;
    }

    /// <summary>
    /// Whether any type between <paramref name="type"/> and <see cref="TeamServiceBase"/> declares a member
    /// named <paramref name="member"/>, any overload. Walking the chain matters: a host may extend an
    /// intermediate base of its own, and that base's override counts.
    /// </summary>
    public static bool Overrides(Type type, string member)
    {
        for (var current = type; current != null && current != typeof(TeamServiceBase); current = current.BaseType)
        {
            if (current.GetMethods(Declared).Any(m => m.Name == member)) return true;
        }

        return false;
    }
}
