using System.Security.Claims;

namespace Tharga.Team.Service;

/// <summary>
/// What a caller may hand out: nothing beyond what they hold themselves (Tharga/Team#409).
/// </summary>
/// <remarks>
/// <b>One rule, one place, for every surface that grants</b> — API keys (<c>ApiKeyManagementService</c>), and
/// members, consent and custom roles (<c>AuthorizationTeamServiceDecorator</c>). Holding <c>apikey:manage</c> or <c>member:manage</c>
/// says a caller may <i>administer</i>; it did not say how much they may give. Latent while only Administrators
/// held those scopes, an escalation as soon as a host handed either to a lower level, role or override: mint an
/// Administrator key, or raise your own row.
/// <para>
/// What a grant would carry is composed by <see cref="TeamGrantResolver"/>, the one copy of that rule, so the
/// ceiling cannot disagree with the claims it protects.
/// </para>
/// <para>
/// <b>Who is exempt:</b> an Owner or Administrator of the team already holds every registered scope, so the
/// subset test would only ever refuse them the grant-only scopes — which exist to be handed out. For keys,
/// <see cref="SystemApiKeyScopes.Oversee"/> is the audit escape and exempts too.
/// </para>
/// </remarks>
internal sealed class GrantCeiling
{
    private readonly IScopeRegistry _scopeRegistry;
    private readonly TeamGrantResolver _resolver;

    private readonly PrincipalKind _kind;

    // kind: what is being granted to. A key's grant is composed as a key would carry it (Tharga/Team#412).
    public GrantCeiling(IScopeRegistry scopeRegistry, ITenantRoleService tenantRoleService, PrincipalKind kind = PrincipalKind.Member)
    {
        _kind = kind;
        _scopeRegistry = scopeRegistry;
        _resolver = new TeamGrantResolver(null, scopeRegistry, tenantRoleService);
    }

    /// <summary>
    /// Whether the caller may give anything: an Owner or Administrator of <paramref name="teamKey"/>, or, for keys,
    /// holder of the oversight scope.
    /// </summary>
    public static bool IsExempt(ClaimsPrincipal caller, string teamKey, bool oversightExempts)
    {
        var level = TeamScopePolicy.AccessLevelFor(caller, teamKey);
        if (level is AccessLevel.Owner or AccessLevel.Administrator) return true;

        return oversightExempts && TeamScopePolicy.HasSystemScope(caller, SystemApiKeyScopes.Oversee);
    }

    /// <summary>
    /// Refuses names that are not registered scopes, for every caller. An unregistered override is a grant of
    /// nothing today and of something the day a scope by that name is registered.
    /// </summary>
    /// <remarks>
    /// <b>Only the names an edit adds are checked</b> (Tharga/Team#661). A scope can be retired while keys and
    /// members still hold it as an override; checking those too refused every edit of them, removing the retired
    /// name included.
    /// </remarks>
    /// <param name="overrides">The overrides the target would hold.</param>
    /// <param name="existingOverrides">The overrides the target holds now; none for a new key or member.</param>
    public void EnsureOverridesRegistered(IEnumerable<string> overrides, IEnumerable<string> existingOverrides = null)
    {
        if (_scopeRegistry == null || overrides == null) return;

        var known = _scopeRegistry.All.Select(s => s.Name).ToHashSet(StringComparer.Ordinal);
        var existing = (existingOverrides ?? []).ToHashSet(StringComparer.Ordinal);
        var unknown = overrides.Where(o => !known.Contains(o) && !existing.Contains(o)).Distinct().Order().ToArray();
        if (unknown.Length == 0) return;

        throw new InvalidOperationException($"These are not registered scopes and cannot be granted: {string.Join(", ", unknown)}.");
    }

    /// <summary>
    /// Refuses a grant of <paramref name="level"/>, <paramref name="roles"/> and <paramref name="overrides"/> that
    /// holds anything the caller does not.
    /// </summary>
    /// <remarks>
    /// <c>existingOverrides</c> are the overrides the target holds now, which <see cref="EnsureOverridesRegistered"/>
    /// does not check again; none for a new key or member.
    /// </remarks>
    public async Task EnsureCanGrantAsync(ClaimsPrincipal caller, string teamKey, AccessLevel? level, IEnumerable<string> roles, IEnumerable<string> overrides, bool oversightExempts, IEnumerable<string> existingOverrides = null)
    {
        EnsureOverridesRegistered(overrides, existingOverrides);
        if (IsExempt(caller, teamKey, oversightExempts)) return;

        EnsureLevelGrantable(level);
        RefuseGrantOf(await MissingAsync(caller, teamKey, level, roles, overrides));
    }

    /// <summary>
    /// Refuses a consent to <paramref name="level"/> and <paramref name="tenantRoles"/> that opens anything the caller does
    /// not hold (Tharga/Team#673).
    /// </summary>
    /// <remarks>
    /// <b>A consent is a grant like any other.</b> Without this, a caller let in to administer but not to read could make a
    /// key or a member holding <c>team:manage</c> and have it consent to everything.
    /// </remarks>
    /// <param name="caller">Who consents.</param>
    /// <param name="teamKey">The team.</param>
    /// <param name="level">The level consented to.</param>
    /// <param name="tenantRoles">The tenant roles consented to.</param>
    /// <param name="standing">The level and tenant roles already open, for good, to everybody the consent names; null when there are none.</param>
    public async Task EnsureCanConsentAsync(ClaimsPrincipal caller, string teamKey, AccessLevel level, IEnumerable<string> tenantRoles, (AccessLevel Level, IEnumerable<string> TenantRoles)? standing)
    {
        if (IsExempt(caller, teamKey, oversightExempts: false)) return;

        if (standing?.Level != level) EnsureLevelGrantable(level);

        var missing = await MissingAsync(caller, teamKey, level, tenantRoles, []);
        if (missing.Length > 0 && standing is { } open)
            missing = [.. missing.Except(await _resolver.ResolveScopesAsync(teamKey, open.Level, open.TenantRoles, [], _kind))];

        RefuseGrantOf(missing);
    }

    /// <summary>Refuses putting any of <paramref name="scopes"/> in a role when the caller does not hold it (Tharga/Team#673).</summary>
    public static void EnsureHolds(ClaimsPrincipal caller, string teamKey, IEnumerable<string> scopes)
    {
        if (IsExempt(caller, teamKey, oversightExempts: false)) return;

        RefuseGrantOf(Missing(caller, teamKey, scopes));
    }

    // Owner and Administrator carry more than their scopes (what ownership and administration mean), so a
    // caller below them never hands either out, whatever the registry says the level holds.
    private static void EnsureLevelGrantable(AccessLevel? level)
    {
        if (level is AccessLevel.Owner or AccessLevel.Administrator)
            throw new UnauthorizedAccessException($"Only an Owner or Administrator of the team can grant the {level} level.");
    }

    private static void RefuseGrantOf(string[] missing)
    {
        if (missing.Length == 0) return;

        throw new UnauthorizedAccessException(
            $"This would grant scopes you do not hold yourself: {string.Join(", ", missing)}. You can only grant what you hold.");
    }

    /// <summary>
    /// Refuses touching something that holds more than the caller does: a key or member above them is not theirs
    /// to change, lock, delete or reveal.
    /// </summary>
    public async Task EnsureCanChangeAsync(ClaimsPrincipal caller, string teamKey, AccessLevel? targetLevel, IEnumerable<string> targetRoles, IEnumerable<string> targetOverrides, bool oversightExempts)
    {
        if (IsExempt(caller, teamKey, oversightExempts)) return;

        if (targetLevel is AccessLevel.Owner or AccessLevel.Administrator)
            throw new UnauthorizedAccessException($"This holds the {targetLevel} level, which only an Owner or Administrator of the team can change.");

        var missing = await MissingAsync(caller, teamKey, targetLevel, targetRoles, targetOverrides);
        if (missing.Length == 0) return;

        throw new UnauthorizedAccessException(
            $"This holds scopes you do not hold yourself ({string.Join(", ", missing)}), so it is not yours to change.");
    }

    /// <summary>Whether <paramref name="caller"/> holds everything the target does, for a UI deciding what to offer.</summary>
    public async Task<bool> CanChangeAsync(ClaimsPrincipal caller, string teamKey, AccessLevel? targetLevel, IEnumerable<string> targetRoles, IEnumerable<string> targetOverrides, bool oversightExempts)
    {
        try
        {
            await EnsureCanChangeAsync(caller, teamKey, targetLevel, targetRoles, targetOverrides, oversightExempts);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Whether <paramref name="caller"/> may hand on <paramref name="member"/>'s invitation in <paramref name="teamKey"/>. Whoever has its code
    /// joins with everything it gives, so it takes <c>member:manage</c> there and, below Administrator, holding as much (Tharga/Team#673).
    /// </summary>
    /// <remarks>What the pages offer, what the reads give a code by, and what <c>ExtendInvitationAsync</c> refuses by.</remarks>
    public async Task<bool> CanShareInvitationAsync(ClaimsPrincipal caller, string teamKey, ITeamMember member)
        => member?.Invitation != null
           && TeamScopePolicy.HasTeamScope(caller, TeamScopes.MemberManage, teamKey)
           && await CanChangeAsync(caller, teamKey, member.AccessLevel, member.TenantRoles, member.ScopeOverrides, oversightExempts: false);

    private async Task<string[]> MissingAsync(ClaimsPrincipal caller, string teamKey, AccessLevel? level, IEnumerable<string> roles, IEnumerable<string> overrides)
        => Missing(caller, teamKey, await _resolver.ResolveScopesAsync(teamKey, level, roles ?? [], overrides ?? [], _kind));

    private static string[] Missing(ClaimsPrincipal caller, string teamKey, IEnumerable<string> wanted)
    {
        var held = TeamScopePolicy.TeamScopesFor(caller, teamKey);

        return wanted.Where(s => !held.Contains(s)).Distinct().Order().ToArray();
    }
}
