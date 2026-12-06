using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;

namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// Puts the system roles assigned in the application on the holder's claims (Tharga/Team#607), and says which claims came from there.
/// </summary>
/// <remarks>
/// <b>As the role itself, with a marker beside it.</b> A role claim is what everything else already reads: the system scopes
/// (<see cref="ISystemRoleRegistry"/>), consent to a team, and the host's own role checks, so an assigned role counts exactly as one from
/// the identity provider. The marker (<see cref="ClaimType"/>) records which role claims an assignment added, so a refresh takes away those
/// and nothing else: a role the caller held already is not marked, and a revoke never touches it.
/// <para>
/// <b>On only when <see cref="ISystemRoleAssignmentService"/> is registered</b> (<c>o.EnableSystemRoleAssignments</c>, or
/// <c>AddThargaSystemRoleAssignments</c> on the granular path). Off, it reads nothing, so a host that does not use assignments sees no
/// change.
/// </para>
/// <para>
/// <b>Never for an API key.</b> A key with an owner resolves to the owner's user record (Tharga/Team#547), and the owner's roles are the
/// owner's.
/// </para>
/// </remarks>
internal sealed class AssignedSystemRoles
{
    /// <summary>Claim type marking a role claim that an assignment added; its value is the role's name.</summary>
    public const string ClaimType = "tharga_assigned_role";

    private readonly ISystemRoleAssignmentStore _store;
    private readonly IUserService _users;
    private readonly ISystemRoleRegistry _roles;

    /// <param name="store">The assignments, or null when they are switched off.</param>
    /// <param name="users">Resolves the caller's user key.</param>
    /// <param name="roles">The roles the host defines; an assignment of any other grants nothing.</param>
    public AssignedSystemRoles(ISystemRoleAssignmentStore store, IUserService users, ISystemRoleRegistry roles)
    {
        _store = store;
        _users = users;
        _roles = roles;
    }

    /// <summary>Whether assignments are switched on.</summary>
    public bool IsOn => _store != null && _users != null;

    /// <summary>The instance for <paramref name="services"/>: on when <see cref="ISystemRoleAssignmentService"/> is registered, off otherwise.</summary>
    public static AssignedSystemRoles Create(IServiceProvider services)
        => new(StoreOf(services), services.GetService<IUserService>(), services.GetService<ISystemRoleRegistry>());

    /// <summary>The store when assignments are switched on, so a deleted user's go with them; null when they are off.</summary>
    public static ISystemRoleAssignmentStore StoreOf(IServiceProvider services)
        => services.GetService<IServiceProviderIsService>()?.IsService(typeof(ISystemRoleAssignmentService)) == true
            ? services.GetService<ISystemRoleAssignmentStore>()
            : null;

    /// <summary>
    /// Adds to <paramref name="identity"/> each role assigned to <paramref name="principal"/>'s user that the host still defines and the
    /// caller does not already hold, each with its marker.
    /// </summary>
    public async Task AddAsync(ClaimsPrincipal principal, ClaimsIdentity identity, CancellationToken cancellationToken = default)
    {
        if (!IsOn || principal == null || identity == null) return;
        if (principal.HasClaim(c => c.Type == TeamClaimTypes.ApiKeyId)) return;

        var defined = _roles?.RoleNames ?? [];
        if (defined.Count == 0) return;

        var userKey = (await _users.GetCurrentUserAsync(principal, recordActivity: false))?.Key;
        if (string.IsNullOrEmpty(userKey)) return;

        foreach (var assigned in await _store.GetRolesAsync(userKey, cancellationToken))
        {
            var name = defined.FirstOrDefault(x => string.Equals(x, assigned, StringComparison.OrdinalIgnoreCase));
            if (name == null || identity.HasClaim(ClaimTypes.Role, name) || principal.HasClaim(ClaimTypes.Role, name)) continue;

            identity.AddClaim(new Claim(ClaimTypes.Role, name));
            identity.AddClaim(new Claim(ClaimType, name));
        }
    }

    /// <summary><paramref name="claims"/> without what an assignment added: the markers, and the role claims they mark.</summary>
    public static IEnumerable<Claim> Without(IEnumerable<Claim> claims)
    {
        var all = claims as IReadOnlyCollection<Claim> ?? [.. claims];
        var marked = all.Where(c => c.Type == ClaimType).Select(c => c.Value).ToHashSet(StringComparer.Ordinal);
        if (marked.Count == 0) return all;

        return all.Where(c => c.Type != ClaimType && !(c.Type == ClaimTypes.Role && marked.Contains(c.Value)));
    }
}
