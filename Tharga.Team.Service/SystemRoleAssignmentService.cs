using System.Security.Claims;
using Microsoft.Extensions.Options;

namespace Tharga.Team.Service;

/// <summary>
/// Default <see cref="ISystemRoleAssignmentService"/> (Tharga/Team#607): the roles <c>ConfigureSystemRoles</c> defines, kept in
/// <see cref="ISystemRoleAssignmentStore"/>, within the ceiling that nobody hands out more than they hold.
/// </summary>
/// <remarks>
/// <b>The ceiling, and why it has no exemption.</b> A role reaches the holder's claims as the role itself, so it grants its system
/// scopes and, for a role teams can consent to (<see cref="ConsentOptions.Roles"/>), entry to every team that consented to it. The
/// caller must therefore hold each of those scopes, and the consent role itself: teams consent to roles by name, so holding another
/// consent role reaches other teams. The system-key ceiling lets <see cref="SystemApiKeyScopes.Oversee"/> grant anything; that scope
/// is about keys, and is not borrowed here. Revoking needs the same, so a lesser user manager cannot strip a greater one.
/// </remarks>
internal sealed class SystemRoleAssignmentService(
    ISystemRoleAssignmentStore store,
    IUserService users,
    ITeamPrincipalAccessor principal,
    TimeProvider time,
    ISystemRoleRegistry roles = null,
    IOptions<ConsentOptions> consent = null,
    ITeamEntryNotifier notifier = null) : ISystemRoleAssignmentService
{
    private readonly string[] _consentRoles = consent?.Value.Roles ?? new ConsentOptions().Roles ?? [];

    public Task<IReadOnlyList<SystemRoleAssignment>> GetAssignmentsAsync(CancellationToken cancellationToken = default)
        => store.GetAllAsync(cancellationToken);

    public async Task<IReadOnlyList<AssignableSystemRole>> GetAssignableRolesAsync(CancellationToken cancellationToken = default)
    {
        var caller = await principal.GetCurrentAsync();
        return [.. (roles?.RoleNames ?? []).Order(StringComparer.OrdinalIgnoreCase).Select(name => Describe(caller, name))];
    }

    public async Task<bool> AssignAsync(string userKey, string roleName, CancellationToken cancellationToken = default)
    {
        var name = Defined(roleName)
                   ?? throw new InvalidOperationException($"'{roleName}' is not a system role. The roles that can be assigned are the ones ConfigureSystemRoles defines: {Listed()}.");

        var caller = await principal.GetCurrentAsync();
        EnsureHolds(caller, name, "assign");

        var user = await users.GetUserByKeyAsync(userKey) ?? throw new InvalidOperationException($"There is no user with key '{userKey}'.");
        var assignedBy = (await users.GetCurrentUserAsync(caller, recordActivity: false))?.Key;

        var added = await store.AddAsync(new SystemRoleAssignment
        {
            UserKey = user.Key,
            RoleName = name,
            AssignedAt = time.GetUtcNow().UtcDateTime,
            AssignedBy = assignedBy
        }, cancellationToken);

        if (added) Announce(user.Key);
        return added;
    }

    public async Task<bool> RevokeAsync(string userKey, string roleName, CancellationToken cancellationToken = default)
    {
        // A role no longer defined grants nothing, so there is nothing to check before taking it away.
        var name = Defined(roleName);
        if (name != null) EnsureHolds(await principal.GetCurrentAsync(), name, "revoke");

        var removed = await store.RemoveAsync(userKey, name ?? roleName, cancellationToken);

        if (removed) Announce(userKey);
        return removed;
    }

    /// <summary>The role as the host defined it, matched as the registry matches it, or null when it is not defined.</summary>
    private string Defined(string roleName)
        => string.IsNullOrWhiteSpace(roleName) ? null : roles?.RoleNames.FirstOrDefault(x => string.Equals(x, roleName, StringComparison.OrdinalIgnoreCase));

    private string Listed() => roles?.RoleNames.Count > 0 ? string.Join(", ", roles.RoleNames.Order(StringComparer.OrdinalIgnoreCase)) : "none";

    private AssignableSystemRole Describe(ClaimsPrincipal caller, string name)
    {
        var scopes = roles.GetScopesForRoles([name]);
        var held = (caller?.FindAll(TeamClaimTypes.SystemScope).Select(c => c.Value) ?? []).ToHashSet(StringComparer.Ordinal);
        var isConsent = _consentRoles.Contains(name, StringComparer.OrdinalIgnoreCase);

        return new AssignableSystemRole
        {
            Name = name,
            Scopes = scopes,
            Consent = isConsent,
            MissingScopes = [.. scopes.Where(s => !held.Contains(s)).Distinct().Order(StringComparer.Ordinal)],
            MissingConsentRole = isConsent && caller?.HasClaim(ClaimTypes.Role, name) != true
        };
    }

    private void EnsureHolds(ClaimsPrincipal caller, string name, string verb)
    {
        var role = Describe(caller, name);
        if (role.CanAssign) return;

        var lacking = new List<string>(role.MissingScopes);
        if (role.MissingConsentRole) lacking.Add($"the role '{name}' itself, which teams consent to");

        throw new UnauthorizedAccessException(
            $"You cannot {verb} the role '{name}': it grants what you do not hold yourself ({string.Join(", ", lacking)}). You can only assign what you hold.");
    }

    /// <summary>The person's live circuits re-evaluate their claims now; a host relaying the notifier reaches its other instances too.</summary>
    private void Announce(string userKey) => notifier?.Notify(new TeamEntryInvalidatedEventArgs { UserKey = userKey });
}
