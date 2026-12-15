namespace Tharga.Team.Service;

/// <summary>Why nothing may act for a person in a team.</summary>
internal enum MemberRefusal
{
    /// <summary>They may be acted for.</summary>
    None,

    /// <summary>They are not a member: never were, left, were removed, or have an invitation they have not accepted.</summary>
    NotAMember,

    /// <summary>They are suspended from the team.</summary>
    Suspended,

    /// <summary>Their user record is gone.</summary>
    UserMissing,

    /// <summary>They are disabled in the application.</summary>
    UserDisabled,

    /// <summary>They are a member with no access level, who holds nothing.</summary>
    NoAccess
}

/// <summary>What a person may do in a team right now, or why nothing may act for them there.</summary>
/// <param name="Refusal">Why not, or <see cref="MemberRefusal.None"/>.</param>
/// <param name="Grant">What they hold; null when refused.</param>
/// <param name="User">Their user record; null when refused.</param>
internal sealed record MemberStandingResult(MemberRefusal Refusal, TeamGrant Grant = null, IUser User = null);

/// <summary>
/// Whether something that acts for a person while they are not there may still do so in a team: a personal API key
/// (Tharga/Team#323), or background work running as them (Tharga/Team#655).
/// </summary>
/// <remarks>
/// <b>One copy of the rule</b>, because what stands in for a person must stop with them, and two copies could disagree about
/// when that is. What they hold comes from <see cref="TeamGrantResolver.ResolveFromMemberAsync"/>, as their own claims do.
/// <para>
/// <b>It does not catch a fault in the store.</b> Each caller decides what not knowing means, and neither may take it for a yes.
/// </para>
/// </remarks>
internal sealed class MemberStanding(ITeamService teamService, IUserService userService, IScopeRegistry scopeRegistry = null, ITenantRoleService tenantRoleService = null)
{
    /// <param name="teamKey">The team.</param>
    /// <param name="userKey">The person, whose member key is their user key.</param>
    public async Task<MemberStandingResult> ResolveAsync(string teamKey, string userKey)
    {
        var member = await teamService.GetTeamMemberAsync(teamKey, userKey);
        if (member == null || member.State != MembershipState.Member) return new MemberStandingResult(MemberRefusal.NotAMember);
        if (member.SuspendedAt != null) return new MemberStandingResult(MemberRefusal.Suspended);

        var user = await userService.GetUserByKeyAsync(userKey);
        if (user == null) return new MemberStandingResult(MemberRefusal.UserMissing);
        if (user.DisabledAt != null) return new MemberStandingResult(MemberRefusal.UserDisabled);

        var grant = await new TeamGrantResolver(teamService, scopeRegistry, tenantRoleService).ResolveFromMemberAsync(teamKey, member);

        return grant == null ? new MemberStandingResult(MemberRefusal.NoAccess) : new MemberStandingResult(MemberRefusal.None, grant, user);
    }
}
