namespace Tharga.Team;

/// <summary>
/// Maps app/global roles (e.g. "Developer", "Administrator") to system-level scopes, so privileged users gain
/// those scopes as claims — the user-side counterpart to a system API key's explicit scope list.
/// </summary>
public interface ISystemRoleRegistry
{
    /// <summary>Returns the distinct system scopes granted by the given role names.</summary>
    IReadOnlyList<string> GetScopesForRoles(IEnumerable<string> roleNames);

    /// <summary>
    /// The names of the roles defined, which are the ones <see cref="ISystemRoleAssignmentService"/> can assign (Tharga/Team#607).
    /// </summary>
    /// <remarks>Empty by default, so a host's own registry keeps compiling and offers nothing to assign until it lists its roles.</remarks>
    IReadOnlyCollection<string> RoleNames => [];
}
