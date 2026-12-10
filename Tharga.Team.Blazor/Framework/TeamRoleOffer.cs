namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// The tenant roles a team offers its members: the code-registered roles, plus the team's own custom roles when dynamic
/// roles are on, less what the host hides for that team. One copy for every surface that hands roles out, so the team
/// page and the users list cannot offer different roles for the same team.
/// </summary>
internal static class TeamRoleOffer
{
    /// <summary>Code-registered roles plus, when <paramref name="dynamicRoles"/>, the team's custom roles. Code roles win on a name clash.</summary>
    internal static IReadOnlyList<TenantRoleDefinition> For(ITeam team, IReadOnlyList<TenantRoleDefinition> codeRoles, bool dynamicRoles)
    {
        if (!dynamicRoles || team?.CustomRoles is not { Count: > 0 }) return codeRoles;

        var codeNames = codeRoles.Select(r => r.Name).ToHashSet(StringComparer.Ordinal);
        return [.. codeRoles.Concat(team.CustomRoles.Where(r => !codeNames.Contains(r.Name)))];
    }

    /// <summary><see cref="For"/>, less the roles <paramref name="visibility"/> hides for the team.</summary>
    internal static async Task<IReadOnlyList<TenantRoleDefinition>> VisibleAsync(ITeam team, IReadOnlyList<TenantRoleDefinition> codeRoles, bool dynamicRoles,
        ITenantRoleVisibilityProvider visibility)
    {
        var roles = For(team, codeRoles, dynamicRoles);
        if (roles.Count == 0 || visibility == null || team == null) return roles;

        var visible = new List<TenantRoleDefinition>(roles.Count);
        foreach (var role in roles)
        {
            if (await visibility.IsRoleVisibleAsync(team.Key, role.Name)) visible.Add(role);
        }

        return visible;
    }
}
