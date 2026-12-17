using System.Security.Claims;
using Tharga.Team.Service;

namespace Tharga.Team;

/// <summary>The claims a <see cref="TeamGrant"/> is issued as. <b>One copy</b>, read for a signed-in caller and for background work running as a member.</summary>
internal static class TeamGrantClaims
{
    /// <summary>The role every caller with access to the team holds, whatever their level.</summary>
    internal const string TeamMemberRole = "TeamMember";

    /// <summary>What comes before the access level in the role that names it, such as <c>TeamAdministrator</c>.</summary>
    internal const string AccessLevelRolePrefix = "Team";

    /// <summary>The team, the two team roles, the access level, the member key when there is one, and every scope.</summary>
    public static IEnumerable<Claim> Of(string teamKey, TeamGrant grant)
    {
        yield return new Claim(TeamClaimTypes.TeamKey, teamKey);
        yield return new Claim(ClaimTypes.Role, TeamMemberRole);
        yield return new Claim(ClaimTypes.Role, $"{AccessLevelRolePrefix}{grant.AccessLevel}");
        yield return new Claim(TeamClaimTypes.AccessLevel, grant.AccessLevel.ToString());

        if (!string.IsNullOrEmpty(grant.MemberKey)) yield return new Claim(TeamClaimTypes.MemberKey, grant.MemberKey);

        foreach (var scope in grant.Scopes) yield return new Claim(TeamClaimTypes.Scope, scope);
    }
}
