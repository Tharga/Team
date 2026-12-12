using System.Security.Claims;
using Tharga.Team;

namespace Tharga.Team.Blazor.Features.Simulation;

/// <summary>
/// Reads the access simulation on a <see cref="ClaimsPrincipal"/>, and the caller without it, for code that enforces access outside a component: a
/// controller, an MCP provider, a background job or a service of your own (Tharga/Team#651).
/// </summary>
/// <remarks>
/// <b>A simulation narrows claims, and nothing else.</b> Access you compute from your own data, such as which records a member's tenant roles reach, is
/// read from the member record, which a simulation does not change, so it is the caller's own. Ask <see cref="ActiveFor"/> whether a simulation is in
/// force, compute that access for its target instead, and never let it go beyond what the caller holds.
/// <para>
/// It reads only what the principal carries, so it works wherever the principal does: on an HTTP request, in a circuit, in a hub, and on a principal
/// rebuilt behind Azure SignalR. In a component, <see cref="AccessSimulationState.GetActiveAsync"/> answers the same question for the circuit's user.
/// </para>
/// </remarks>
public static class AccessSimulationClaims
{
    /// <summary>The simulation applied to <paramref name="principal"/>'s access in the team <paramref name="teamKey"/>, or null when there is none.</summary>
    /// <remarks>
    /// <b>A simulation applies in the team it was started in only</b>, while that is the team the principal's claims were issued for. In any other team
    /// the caller has their real access, and null is returned there, as <see cref="ITeamGrantService"/> answers it.
    /// <para>
    /// Returned as the simulation records it: <see cref="AccessSimulation.AccessLevel"/>, <see cref="AccessSimulation.Roles"/> and the
    /// <see cref="AccessSimulation.Scopes"/> named beyond what those grant are together the target. The scopes the caller actually keeps are their scope
    /// claims. Like the cookie it comes from, it is a request and not a grant: whatever it names, the caller holds no more than their own access.
    /// </para>
    /// </remarks>
    public static AccessSimulation ActiveFor(ClaimsPrincipal principal, string teamKey)
    {
        if (principal == null || string.IsNullOrEmpty(teamKey)) return null;
        if (!string.Equals(principal.FindFirst(TeamClaimTypes.SelectedTeamKey)?.Value, teamKey, StringComparison.Ordinal)) return null;

        return AccessSimulationCookie.ReadForTeam(principal.FindFirst(AccessSimulationCookie.ClaimType)?.Value, teamKey);
    }

    /// <summary>
    /// <paramref name="principal"/> without its access simulation: the application roles the simulation removed are back, and it no longer reports a
    /// simulation. The same instance when no simulation is on it; the principal passed in is not changed.
    /// </summary>
    /// <remarks>
    /// <b>Only what the claims carry can come back.</b> The team scopes, the access level and the team roles were issued under the simulation and stay
    /// as issued, and so do system scopes a simulation dropped: issuing them again takes the store. Read it for the caller's identity and application
    /// roles, to bound what a simulation may show.
    /// <para>
    /// <b>Do not authorize on it</b> while a simulation is in force: it is the caller's own access, which is what the simulation exists to set aside.
    /// </para>
    /// </remarks>
    public static ClaimsPrincipal WithoutSimulation(ClaimsPrincipal principal)
    {
        if (principal == null) return null;

        var restored = AccessSimulationFilter.RestoreRemovedRoles(principal);
        if (ReferenceEquals(restored, principal) && !principal.HasClaim(c => c.Type == AccessSimulationCookie.ClaimType)) return principal;

        return new ClaimsPrincipal(restored.Identities.Select(identity => new ClaimsIdentity(
            identity.Claims.Where(c => c.Type != AccessSimulationCookie.ClaimType),
            identity.AuthenticationType,
            identity.NameClaimType,
            identity.RoleClaimType)));
    }
}
