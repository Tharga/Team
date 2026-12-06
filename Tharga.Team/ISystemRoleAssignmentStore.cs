namespace Tharga.Team;

/// <summary>
/// Where the application keeps who holds which system role (Tharga/Team#607). The built-in default
/// (<c>MongoSystemRoleAssignmentStore</c> in <c>Tharga.Team.MongoDB</c>) keeps one document per user and role; a host can
/// replace it to keep them somewhere else.
/// </summary>
/// <remarks>
/// <b>Who holds a role, not what it grants.</b> What a role grants stays with the host, in <c>ConfigureSystemRoles</c>.
/// <para>
/// <b>Read by the claims path on every request</b> of a signed-in person while assignments are switched on
/// (<c>o.EnableSystemRoleAssignments</c>), so <see cref="GetRolesAsync"/> should be one indexed read. Changes go through
/// <see cref="ISystemRoleAssignmentService"/>, which checks who may make them; nothing should write here directly.
/// </para>
/// </remarks>
public interface ISystemRoleAssignmentStore
{
    /// <summary>The names of the roles assigned to the user; empty when none, or when <paramref name="userKey"/> is blank.</summary>
    Task<IReadOnlyList<string>> GetRolesAsync(string userKey, CancellationToken cancellationToken = default);

    /// <summary>Every assignment.</summary>
    Task<IReadOnlyList<SystemRoleAssignment>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>Stores <paramref name="assignment"/>; false when the user already held the role.</summary>
    Task<bool> AddAsync(SystemRoleAssignment assignment, CancellationToken cancellationToken = default);

    /// <summary>Removes the user's role; false when they did not hold it.</summary>
    Task<bool> RemoveAsync(string userKey, string roleName, CancellationToken cancellationToken = default);

    /// <summary>Removes every role the user holds, as when the user is deleted.</summary>
    Task RemoveForUserAsync(string userKey, CancellationToken cancellationToken = default);
}

/// <summary>That a user holds a system role, as assigned in the application (Tharga/Team#607).</summary>
public sealed record SystemRoleAssignment
{
    /// <summary>The key of the user who holds the role.</summary>
    public required string UserKey { get; init; }

    /// <summary>The role's name, as <c>ConfigureSystemRoles</c> defines it.</summary>
    public required string RoleName { get; init; }

    /// <summary>When the role was assigned, in UTC.</summary>
    public DateTime AssignedAt { get; init; }

    /// <summary>The key of the user who assigned it, or null when not known.</summary>
    public string AssignedBy { get; init; }
}
