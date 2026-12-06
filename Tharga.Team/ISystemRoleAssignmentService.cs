namespace Tharga.Team;

/// <summary>
/// Assigning and revoking system roles in the application, so a host needs no store, admin UI or enricher of its own to say
/// who holds one (Tharga/Team#607). Requires a <i>system</i> <c>users:manage</c> grant, and is registered only when the host
/// sets <c>o.EnableSystemRoleAssignments</c>.
/// </summary>
/// <remarks>
/// <b>What a role grants stays with the host</b>, in <c>ConfigureSystemRoles</c>; the roles defined there are the ones that can
/// be assigned. An assigned role reaches the holder's claims as the role itself, so its system scopes, and consent to any team
/// that consented to it, follow as they do for a role from the identity provider.
/// <para>
/// <b>Additive.</b> A person holds a role when the identity provider, the host's enricher or an assignment grants it. Revoking
/// an assignment never takes away a role one of the others grants.
/// </para>
/// <para>
/// <b>Nobody can hand out more than they hold.</b> <c>users:manage</c> says a caller may administer users, not how much they may
/// give, so assigning a role, and revoking it, also needs every system scope the role grants and, for a role teams can consent
/// to, the role itself. Nothing is exempt. <see cref="GetAssignableRolesAsync"/> answers the same rule for a view.
/// </para>
/// <para>
/// <b>Takes effect at once.</b> A change is announced through <see cref="ITeamEntryNotifier"/>, so the person's live circuits
/// are brought up to date now, and on other instances where the host relays it; otherwise within the claim revalidation
/// interval. An HTTP request reads the assignments as it arrives.
/// </para>
/// </remarks>
public interface ISystemRoleAssignmentService
{
    /// <summary>Every assignment.</summary>
    [RequireScope(SystemUserScopes.Manage)]
    Task<IReadOnlyList<SystemRoleAssignment>> GetAssignmentsAsync(CancellationToken cancellationToken = default);

    /// <summary>The roles defined in <c>ConfigureSystemRoles</c>, each with what it grants and whether the caller may assign it.</summary>
    [RequireScope(SystemUserScopes.Manage)]
    Task<IReadOnlyList<AssignableSystemRole>> GetAssignableRolesAsync(CancellationToken cancellationToken = default);

    /// <summary>Assigns the role to the user; false when they already held it.</summary>
    /// <exception cref="InvalidOperationException">The role is not defined, or there is no such user.</exception>
    /// <exception cref="UnauthorizedAccessException">The role grants something the caller does not hold.</exception>
    [RequireScope(SystemUserScopes.Manage)]
    Task<bool> AssignAsync(string userKey, string roleName, CancellationToken cancellationToken = default);

    /// <summary>Revokes the user's assigned role; false when it was not assigned. A role the identity provider or the enricher grants stays.</summary>
    /// <exception cref="UnauthorizedAccessException">The role grants something the caller does not hold.</exception>
    [RequireScope(SystemUserScopes.Manage)]
    Task<bool> RevokeAsync(string userKey, string roleName, CancellationToken cancellationToken = default);
}

/// <summary>A role defined in <c>ConfigureSystemRoles</c>, as seen by the caller who would assign it.</summary>
public sealed record AssignableSystemRole
{
    /// <summary>The role's name.</summary>
    public required string Name { get; init; }

    /// <summary>The system scopes the role grants.</summary>
    public required IReadOnlyList<string> Scopes { get; init; }

    /// <summary>Whether teams can consent to the role, so holding it can reach into those teams.</summary>
    public bool Consent { get; init; }

    /// <summary>The system scopes the role grants that the caller does not hold.</summary>
    public IReadOnlyList<string> MissingScopes { get; init; } = [];

    /// <summary>Whether the role is one teams can consent to and the caller does not hold it.</summary>
    public bool MissingConsentRole { get; init; }

    /// <summary>Whether the caller may assign and revoke the role.</summary>
    public bool CanAssign => MissingScopes.Count == 0 && !MissingConsentRole;
}
