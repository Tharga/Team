using Tharga.Team;

namespace Tharga.Team.Blazor.Features.Scopes;

/// <summary>
/// One row of the scope reference: a configured scope, its description, and who grants it
/// (the access levels and tenant roles).
/// </summary>
/// <param name="Name">The scope name.</param>
/// <param name="Description">Human-readable description, or null when none was registered.</param>
/// <param name="AccessLevels">The access levels that grant this scope. Always empty for a grant-only scope.</param>
/// <param name="Roles">The tenant roles that name this scope.</param>
/// <param name="GrantOnly">
/// True when the scope is registered grant-only. Such a row exists precisely so the scope is documented:
/// it is granted by no access level, so without the flag it would read as an ordinary scope that simply
/// nobody happens to have.
/// </param>
/// <param name="Group">The key of the <see cref="ScopeGroup"/> the scope is shown under, or null when ungrouped.</param>
/// <param name="AppliesTo">
/// Who the access levels grant the scope to. <see cref="ScopePrincipals.Members"/> means API keys at those levels do
/// not get it (Tharga/Team#412), which the page marks so nobody reads a key's missing scope as a defect.
/// </param>
public sealed record ScopeRow(
    string Name,
    string Description,
    IReadOnlyList<AccessLevel> AccessLevels,
    IReadOnlyList<string> Roles,
    bool GrantOnly = false,
    string Group = null,
    ScopePrincipals AppliesTo = ScopePrincipals.All);

/// <summary>
/// How a single scope is granted under the current selection: by the selected access level, by one or
/// more of the selected roles, and/or by the user's personal scope overrides. <see cref="Granted"/> is the
/// union — true when the scope is granted by any source.
/// </summary>
public sealed record ScopeGrant(bool Granted, bool ByLevel, IReadOnlyList<string> ByRoles, bool ByOverride);

/// <summary>
/// Builds the read-only scope reference shown by <c>ScopeView</c> directly from the registries, so it
/// always reflects the live configuration. Pure (no DI, no rendering) to keep it unit-testable.
/// </summary>
public static class ScopeReference
{
    // Access levels that grant scopes by default. Custom grants nothing by default and is omitted.
    private static readonly AccessLevel[] Levels =
        [AccessLevel.Owner, AccessLevel.Administrator, AccessLevel.User, AccessLevel.Viewer];

    /// <summary>
    /// Projects every registered scope to a <see cref="ScopeRow"/>, resolving which access levels and
    /// tenant roles grant it. Returns an empty list when no scope registry is configured.
    /// </summary>
    /// <param name="scopes">The configured scope registry, or null when scopes are not configured.</param>
    /// <param name="roles">The configured tenant role registry, or null when roles are not configured.</param>
    /// <remarks>
    /// <b>Sees code-registered roles only.</b> <see cref="ITenantRoleRegistry"/> is team-blind, so a team's
    /// own custom roles are absent from the rows this produces. Prefer <see cref="BuildForRoles"/> with a
    /// list resolved for the team — building from the registry alone is what made <c>ScopeView</c> tell a
    /// member they lacked scopes a custom role had granted them (Tharga/Team#292).
    /// </remarks>
    public static IReadOnlyList<ScopeRow> Build(IScopeRegistry scopes, ITenantRoleRegistry roles)
        => BuildForRoles(scopes, roles?.All);

    /// <summary>
    /// Projects every registered scope to a <see cref="ScopeRow"/> against an explicit role list — the
    /// team's roles, merged from code and its own definitions.
    /// </summary>
    /// <param name="scopes">The configured scope registry, or null when scopes are not configured.</param>
    /// <param name="roles">
    /// The roles to credit, usually from <c>ITenantRoleService.GetRolesAsync(teamKey)</c>. Null or empty
    /// credits nothing, which is not an error — it is what a team with no roles looks like.
    /// </param>
    /// <remarks>
    /// <b>Named rather than overloaded on purpose.</b> A second <c>Build</c> taking a list would make the
    /// existing <c>Build(scopes, null)</c> ambiguous — a compile error in every caller passing a bare null,
    /// consumers included. A fix for a display defect should not cost anyone a cast.
    /// </remarks>
    public static IReadOnlyList<ScopeRow> BuildForRoles(IScopeRegistry scopes, IReadOnlyList<TenantRoleDefinition> roles)
    {
        if (scopes == null) return Array.Empty<ScopeRow>();

        // Resolve level -> scope-set via the registry's own logic rather than reimplementing the math.
        var byLevel = Levels.ToDictionary(l => l, l => new HashSet<string>(scopes.GetScopesForAccessLevel(l)));
        var roleList = roles ?? Array.Empty<TenantRoleDefinition>();

        return scopes.All
            .OrderBy(s => s.Name, StringComparer.Ordinal)
            .Select(s => new ScopeRow(
                s.Name,
                s.Description,
                Levels.Where(l => byLevel[l].Contains(s.Name)).ToList(),
                roleList.Where(r => r.Scopes != null && r.Scopes.Contains(s.Name)).Select(r => r.Name).ToList(),
                s.GrantOnly,
                s.Group,
                s.AppliesTo))
            .ToList();
    }

    /// <summary>
    /// The rows for scopes that apply to the team: every row whose scope the team's
    /// <see cref="ITeamScopeVisibilityProvider"/> does not hide. All of them when nothing is hidden.
    /// </summary>
    /// <param name="rows">The rows from <see cref="BuildForRoles"/>.</param>
    /// <param name="hidden">The scopes hidden for the team, or null.</param>
    /// <remarks>
    /// <b>Unlike role visibility, which <c>ScopeView</c> deliberately ignores</b> (Tharga/Team#292). A hidden
    /// role can still be granting access, and leaving it off the page would understate what a member holds. A
    /// hidden scope belongs to a feature that is switched off for the team, so it doesn't apply there
    /// (Tharga/Team#334). That holds only while the host also refuses the scope at runtime when the feature
    /// is off; the page trusts it to.
    /// </remarks>
    public static IReadOnlyList<ScopeRow> WithoutHidden(IReadOnlyList<ScopeRow> rows, IReadOnlySet<string> hidden)
    {
        if (rows == null) return Array.Empty<ScopeRow>();
        if (hidden is not { Count: > 0 }) return rows;
        return rows.Where(r => !hidden.Contains(r.Name)).ToList();
    }

    /// <summary>
    /// The roles that grant at least one scope the team can see — what the role selector offers. A role whose
    /// every scope is hidden for the team is left out; a role with no scopes at all is kept, since nothing
    /// hides it.
    /// </summary>
    /// <param name="roles">The roles resolved for the team.</param>
    /// <param name="hidden">The scopes hidden for the team, or null.</param>
    /// <remarks>
    /// <b>Derived from the scopes, not from role visibility.</b> <c>ScopeView</c> ignores
    /// <see cref="ITenantRoleVisibilityProvider"/> on purpose (Tharga/Team#292). A role left out here grants
    /// nothing that applies to the team, so listing it would only advertise a switched-off feature — the
    /// "role bar" half of "a hidden scope is not counted anywhere" (Tharga/Team#318).
    /// </remarks>
    public static IReadOnlyList<TenantRoleDefinition> WithVisibleScopes(IReadOnlyList<TenantRoleDefinition> roles, IReadOnlySet<string> hidden)
    {
        if (roles == null) return Array.Empty<TenantRoleDefinition>();
        if (hidden is not { Count: > 0 }) return roles;
        return roles.Where(r => r.Scopes is not { Count: > 0 } || r.Scopes.Any(s => !hidden.Contains(s))).ToList();
    }

    /// <summary>
    /// The member's own role assignments, narrowed to those the page knows about — what the role selector shows
    /// as already selected.
    /// </summary>
    /// <param name="memberRoles">The member's assigned role names, from their team member record.</param>
    /// <param name="known">The roles resolved for the team, from <see cref="BuildForRoles"/>'s own list.</param>
    /// <remarks>
    /// <b>Pure so it can be tested; the narrowing is where the defect lived.</b> Filtering against the
    /// code-registered roles alone dropped every custom role the member held, and the scopes those roles
    /// granted then rendered as not held — on the page people open to find out what they hold
    /// (Tharga/Team#292). An assignment naming a role the team no longer defines is still dropped, which is
    /// correct: there is nothing to credit it with.
    /// </remarks>
    public static IReadOnlyList<string> PreselectedRoles(IEnumerable<string> memberRoles, IReadOnlyList<TenantRoleDefinition> known)
    {
        var names = new HashSet<string>((known ?? Array.Empty<TenantRoleDefinition>()).Select(r => r.Name), StringComparer.Ordinal);
        return (memberRoles ?? Array.Empty<string>()).Where(names.Contains).ToList();
    }

    /// <summary>
    /// What to show for the role <paramref name="name"/>: the host's label for it, or the identifier itself when the host gave
    /// none, gave an empty one, or supplied no <paramref name="label"/> at all.
    /// </summary>
    /// <remarks>
    /// <b>Only ever for display.</b> The identifier stays the value the page matches a member's assigned roles against, which is
    /// why a host cannot get this by handing the page roles named by their label.
    /// </remarks>
    public static string RoleText(Func<string, string> label, string name)
    {
        var text = label?.Invoke(name);
        return string.IsNullOrWhiteSpace(text) ? name : text;
    }

    /// <summary>
    /// Returns the system scopes the current principal actually holds: the registered system scopes
    /// (<paramref name="system"/>) whose name appears in the principal's granted <paramref name="userScopes"/>
    /// (its <c>Scope</c> claims). Not a full catalog — only what the user has. Ordered by name.
    /// </summary>
    public static IReadOnlyList<SystemScopeDefinition> UserSystemScopes(ISystemScopeRegistry system, IEnumerable<string> userScopes)
    {
        if (system == null) return Array.Empty<SystemScopeDefinition>();

        var held = userScopes as IReadOnlySet<string> ?? new HashSet<string>(userScopes ?? Enumerable.Empty<string>());

        return system.All
            .Where(s => held.Contains(s.Name))
            .OrderBy(s => s.Name, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Maps an actual access level to the value selectable in the access-level bar: Owner collapses to
    /// Administrator (they grant identical scopes), and Custom maps to null (no base scopes — its effective
    /// scopes come solely from roles and overrides). An unset level maps to null as well: it grants no base scopes.
    /// </summary>
    public static AccessLevel? ToSelectableLevel(AccessLevel? actual) => actual switch
    {
        null => null,
        AccessLevel.Owner => AccessLevel.Administrator,
        AccessLevel.Custom => null,
        _ => actual,
    };

    /// <summary>
    /// Resolves how <paramref name="row"/> is granted under the current selection: by the selected access
    /// <paramref name="level"/>, by any of the <paramref name="selectedRoles"/>, and/or by the user's
    /// personal scope <paramref name="overrides"/>.
    /// </summary>
    public static ScopeGrant Resolve(ScopeRow row, AccessLevel? level, IReadOnlyCollection<string> selectedRoles, IReadOnlyCollection<string> overrides)
    {
        var byLevel = level.HasValue && row.AccessLevels.Contains(level.Value);
        var byRoles = selectedRoles == null
            ? (IReadOnlyList<string>)Array.Empty<string>()
            : row.Roles.Where(selectedRoles.Contains).ToList();
        var byOverride = overrides != null && overrides.Contains(row.Name);
        return new ScopeGrant(byLevel || byRoles.Count > 0 || byOverride, byLevel, byRoles, byOverride);
    }
}
