using System.Security.Claims;
using Microsoft.Extensions.Logging;
using Tharga.Team;
using Tharga.Team.Blazor.Features.Simulation;

namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// Re-evaluates a caller's team-membership/consent claims for the team they currently have selected and,
/// when they have changed since the circuit was established, produces a refreshed principal. Pure decision
/// logic (no timers, no framework auth-state plumbing) so it can be unit-tested directly;
/// <see cref="TeamRevalidatingAuthenticationStateProvider"/> drives it on an interval.
/// </summary>
/// <remarks>
/// Only team-derived claims are recomputed. Team-independent system scopes (granted by the caller's app
/// roles), the app roles themselves, and every other identity claim are preserved. Recompute failures are
/// swallowed (fail-open): the current claims are kept and the next interval retries, so a transient error
/// never signs a user out.
/// <para>
/// <b>With system role assignments on (Tharga/Team#607) the assigned roles are read again too</b>, with or
/// without a team selected: the roles an assignment added (<see cref="AssignedSystemRoles"/>) are replaced by
/// the ones assigned now, the system scopes follow, and the team claims are then built from the roles as they
/// now are, since consent is resolved from them. A role the identity provider or the enricher granted is never
/// touched, and neither is a system scope no role grants.
/// </para>
/// </remarks>
internal sealed class TeamClaimRevalidator
{
    private readonly TeamMembershipClaimsBuilder _membershipClaimsBuilder;
    private readonly ISystemRoleRegistry _systemRoleRegistry;
    private readonly ILogger<TeamClaimRevalidator> _logger;
    private readonly AssignedSystemRoles _assignedRoles;

    public TeamClaimRevalidator(
        TeamMembershipClaimsBuilder membershipClaimsBuilder,
        ISystemRoleRegistry systemRoleRegistry = null,
        ILogger<TeamClaimRevalidator> logger = null,
        AssignedSystemRoles assignedRoles = null)
    {
        _membershipClaimsBuilder = membershipClaimsBuilder;
        _systemRoleRegistry = systemRoleRegistry;
        _logger = logger;
        _assignedRoles = assignedRoles is { IsOn: true } ? assignedRoles : null;
    }

    /// <summary>
    /// Returns a refreshed principal when the caller's team claims, or their assigned system roles, have changed, or <c>null</c> when they
    /// are unchanged (or there is nothing to revalidate, or the recompute failed).
    /// </summary>
    public async Task<ClaimsPrincipal> TryRefreshAsync(ClaimsPrincipal principal)
    {
        try
        {
            if (principal?.Identity is not ClaimsIdentity { IsAuthenticated: true } identity)
                return null;

            // The selected team travels on the principal as the team_id marker claim — no cookie or
            // HttpContext exists inside a live SignalR circuit.
            var teamKey = principal.FindFirst(Constants.TeamKeyCookie)?.Value;
            var hasTeam = !string.IsNullOrEmpty(teamKey);
            if (!hasTeam && _assignedRoles == null)
                return null;

            // Issued from the caller before any simulation: it removed their app roles, and consent is resolved from them.
            var source = AccessSimulationFilter.RestoreRemovedRoles(principal);
            var sourceIdentity = (ClaimsIdentity)source.Identity;

            // System scopes are not team-derived; they are kept regardless and excluded from the comparison.
            var systemScopes = TeamDerivedClaims.SystemScopesOf(source, _systemRoleRegistry);

            var kept = sourceIdentity.Claims.Where(c => !IsMembershipClaim(c, systemScopes));
            if (_assignedRoles != null) kept = AssignedSystemRoles.Without(kept);

            var newIdentity = new ClaimsIdentity(
                kept,
                sourceIdentity.AuthenticationType,
                sourceIdentity.NameClaimType,
                sourceIdentity.RoleClaimType);

            var others = source.Identities.Where(i => !ReferenceEquals(i, sourceIdentity));
            var refreshed = new ClaimsPrincipal(new[] { newIdentity }.Concat(others));

            if (_assignedRoles != null)
            {
                // Asked of the principal being rebuilt, which no longer carries the roles the old assignments added: asked of the caller as
                // they were, each of those would count as held already and never come back.
                await _assignedRoles.AddAsync(refreshed, newIdentity);
                FollowRoles(newIdentity, systemScopes, TeamDerivedClaims.SystemScopesOf(refreshed, _systemRoleRegistry));
            }

            if (hasTeam)
            {
                // Built from the roles as they now are when assignments are on, since consent is resolved from them; otherwise from the
                // caller as they were, as before.
                var freshMembership = await _membershipClaimsBuilder.BuildAsync(_assignedRoles == null ? source : refreshed, teamKey, recordActivity: false);

                foreach (var claim in freshMembership)
                {
                    if (!newIdentity.HasClaim(claim.Type, claim.Value))
                        newIdentity.AddClaim(new Claim(claim.Type, claim.Value));
                }

                // The rebuild above restores every claim an access simulation removed, so it is re-applied
                // here. Without this a simulation would expire on its own at the next interval -- silently,
                // and up to ClaimRevalidation.Interval after the caller started it.
                AccessSimulationFilter.Apply(refreshed, await _membershipClaimsBuilder.ResolveSimulationAsync(ActiveSimulation(principal, teamKey), teamKey));
            }

            // Compared *after* filtering, and against the same objects the filter mutated. Comparing the
            // unfiltered fresh claims against the caller's filtered current ones would differ on every
            // pass, reporting a change each interval for as long as a simulation was active.
            var currentMembership = identity.Claims.Where(c => IsCompared(c, systemScopes));
            var refreshedMembership = newIdentity.Claims.Where(c => IsCompared(c, systemScopes));
            if (KeySet(currentMembership).SetEquals(KeySet(refreshedMembership)))
                return null;

            return refreshed;
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Team claim revalidation failed; keeping current claims until the next interval.");
            return null;
        }
    }

    private static bool IsMembershipClaim(Claim claim, IReadOnlySet<string> systemScopes) => TeamDerivedClaims.IsTeamDerived(claim, systemScopes);

    /// <summary>What a refresh can change: the team claims, and with assignments on the roles, their markers and the system scopes too.</summary>
    private bool IsCompared(Claim claim, IReadOnlySet<string> systemScopes)
        => IsMembershipClaim(claim, systemScopes)
           || (_assignedRoles != null && claim.Type is ClaimTypes.Role or TeamClaimTypes.SystemScope or AssignedSystemRoles.ClaimType);

    /// <summary>
    /// The system scopes follow the roles: one the roles granted before and grant no longer goes, one they grant now comes. A system scope no
    /// role granted (the host's enricher may add one itself) is left as it is.
    /// </summary>
    private static void FollowRoles(ClaimsIdentity identity, IReadOnlySet<string> grantedBefore, IReadOnlySet<string> grantedNow)
    {
        foreach (var gone in identity.FindAll(c => c.Type == TeamClaimTypes.SystemScope && grantedBefore.Contains(c.Value) && !grantedNow.Contains(c.Value)).ToArray())
            identity.RemoveClaim(gone);

        foreach (var scope in grantedNow.Where(s => !identity.HasClaim(TeamClaimTypes.SystemScope, s)))
            identity.AddClaim(new Claim(TeamClaimTypes.SystemScope, scope));
    }

    /// <summary>
    /// The simulation the caller currently has active, read from the marker claim the HTTP-side
    /// transformation stamped on.
    /// </summary>
    /// <remarks>
    /// There is no cookie and no <c>HttpContext</c> inside a live circuit, which is why the raw value
    /// travels on the principal. It stays raw rather than parsed so it is obviously untrusted wherever
    /// it is read.
    /// <para>
    /// Read for <paramref name="teamKey"/>, through the same check the transformation uses, so the two paths agree
    /// on whether a simulation is in force (Tharga/Team#276).
    /// </para>
    /// </remarks>
    private static AccessSimulation ActiveSimulation(ClaimsPrincipal principal, string teamKey)
        => AccessSimulationCookie.ReadForTeam(principal.FindFirst(AccessSimulationCookie.ClaimType)?.Value, teamKey);

    private static HashSet<string> KeySet(IEnumerable<Claim> claims)
        => claims.Select(c => c.Type + "\0" + c.Value).ToHashSet(StringComparer.Ordinal);
}
