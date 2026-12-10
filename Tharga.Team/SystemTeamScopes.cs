namespace Tharga.Team;

/// <summary>
/// System-level (cross-team) scope constants for team operations. Unlike the in-team <see cref="TeamScopes"/>
/// (which authorize only the caller's own team), these authorize across any team and are granted to system
/// API keys or privileged roles. The toolkit defines them; the consumer applies them as they see fit
/// (e.g. <c>o.ConfigureSystemRoles</c> mapping a role to the scope, or a system API key's scope list).
/// </summary>
public static class SystemTeamScopes
{
    /// <summary>
    /// Authorizes deleting <b>any</b> team, regardless of membership and regardless of the
    /// <c>AllowTeamCreation</c> self-service option. The unconditional, cross-team delete path.
    /// </summary>
    public const string Delete = "teams:delete";

    /// <summary>
    /// Authorizes permanently removing a soft-deleted team, including dropping its storage.
    /// </summary>
    /// <remarks>
    /// <b>Separate from <see cref="Delete"/> because it is the only irreversible one</b>, and because it is
    /// the only one needing whatever privilege the storage adapter requires to destroy a team's data — for
    /// the MongoDB adapter in a per-team-database deployment, <c>dropDatabase</c>. That privilege is one
    /// most managed deployments will not grant permanently: Atlas's <c>readWriteAnyDatabase</c> does not
    /// include it.
    /// <para>
    /// Splitting it means a deployment can withhold both this scope and the database grant and still delete
    /// teams normally, which is what Tharga/Team#224 asked for.
    /// </para>
    /// <para>
    /// <b>Restoring needs no scope of its own.</b> It is strictly less destructive than the delete it
    /// undoes, so <see cref="Delete"/> covers it — anyone trusted to remove a team is trusted to change
    /// their mind. A third scope would be a grant nobody has asked for and one more thing to map.
    /// </para>
    /// </remarks>
    public const string Purge = "teams:purge";

    /// <summary>
    /// Authorizes enumerating <b>any</b> team via <c>ITeamService.GetAllTeamsAsync</c>, regardless of
    /// membership — the discovery path for oversight roles (support, administration).
    /// </summary>
    /// <remarks>
    /// Discovery only. Holding this grants no access <i>inside</i> a team: selecting a team the caller
    /// is not a member of still yields only the scopes that team has consented to, and none if it has
    /// consented to nothing. Contrast with the in-team <see cref="TeamScopes.Read"/>, which authorizes
    /// reading the caller's own team.
    /// <para>
    /// <b>Granting it needs a store that can list every team.</b> It switches the consuming UI —
    /// <c>TeamComponent</c>, <c>TeamSelector</c>, the Users view — into cross-team oversight mode, which lists
    /// teams from <c>GetAllTeamsAsync</c> instead of from the caller's memberships. The built-in store
    /// (<c>TeamServiceRepositoryBase</c>) implements it. A team service deriving <see cref="TeamServiceBase"/>
    /// directly must override <c>GetAllTeamsInternalAsync</c>; without it the call throws
    /// <see cref="NotSupportedException"/>, and a startup check reports the gap as soon as anything can grant
    /// this scope. The default used to return nothing instead, and the symptom was every holder, Owners
    /// included, being told they are not a member of a team.
    /// </para>
    /// </remarks>
    public const string Read = "teams:read";

    /// <summary>
    /// Authorizes making an existing member the <b>sole owner</b> of <b>any</b> team, whatever its current
    /// owner count — none, one, or several.
    /// </summary>
    /// <remarks>
    /// <b>Why this is its own scope.</b> The rule this codebase already applies is that a new scope is
    /// warranted when an operation is irreversible or crosses a tenant boundary. This does the second: the
    /// caller is by definition not a member of the team they are acting on. It is also privilege escalation
    /// by construction — it hands someone <c>Owner</c> and takes it from whoever held it — so it earns its
    /// own grant and its own audit entry rather than riding on a scope granted for something else.
    /// <para>
    /// Deliberately <b>not</b> <see cref="Delete"/>: authorizing repair with the right to destroy would
    /// mean the only way to fix a team is to hold the right to delete it. Deliberately not the in-team
    /// <c>team:manage</c> either, which is <c>TeamKey</c>-bound and so cannot fit a non-member.
    /// </para>
    /// <para>
    /// <b>This grant can depose a sitting owner, and is meant to.</b> The two cases it exists for are a team
    /// synced from a legacy system carrying several owners, which must be reduced to one, and a handover the
    /// sitting owner cannot perform themselves — they have left, or the account is gone.
    /// <c>ITeamService.TransferOwnershipAsync</c> remains the in-team path and still requires the caller to
    /// <i>be</i> the owner; this is the operator path, and the two are not alternatives.
    /// </para>
    /// <para>
    /// <b>Renamed from <c>teams:assign-owner</c> (3.9.0–3.13.0), which authorized only the ownerless-repair
    /// case.</b> The name changed with the capability rather than being widened in place, so a host that
    /// granted the old string does not silently acquire the ability to depose owners. The old name authorizes
    /// nothing.
    /// </para>
    /// </remarks>
    public const string SetOwner = "teams:set-owner";

    /// <summary>
    /// Authorizes making an existing user a member of <b>any</b> team, directly, with no invitation.
    /// </summary>
    /// <remarks>
    /// <b>Why this is its own scope.</b> Like <see cref="SetOwner"/> it crosses a tenant boundary: the caller is by
    /// definition not a member of the team they add someone to, and the person added gains whatever access the chosen
    /// level and roles grant there. The in-team <c>member:manage</c> cannot fit, since it is bound to the caller's own
    /// team. The operation is for support staff when the invitation route fails: an invitation sent to a misspelled
    /// address, or a person who signed in some other way and has an account but no team.
    /// <para>
    /// <b>It does not hand out <see cref="AccessLevel.Owner"/>.</b> That is <see cref="SetOwner"/>, which only chooses
    /// among existing members, so making somebody new the owner takes both grants and two deliberate steps.
    /// </para>
    /// <para>
    /// <b>Granted together with <see cref="SystemUserScopes.Manage"/>.</b> The operation reads the user it adds, which
    /// is user administration, so the gate asks for both and names both when it refuses.
    /// </para>
    /// </remarks>
    public const string AddMember = "teams:add-member";

    /// <summary>
    /// Authorizes renaming <b>any</b> team and setting or clearing its icon, regardless of membership.
    /// The oversight equivalent of the in-team <c>team:manage</c>, for the two operations that are
    /// presentational.
    /// </summary>
    /// <remarks>
    /// <b>Deliberately narrower than in-team <c>team:manage</c>, which also covers consent and custom
    /// roles.</b> Those are authorization: consent is a team's own statement about what it exposes
    /// inbound, and an operator overriding it is a far larger claim than fixing a typo in a name. Rename
    /// and icon change how a team looks; consent changes who can reach it.
    /// <para>
    /// Extending this scope to consent would need a deliberate decision and its own name. An
    /// architecture-level rule cannot express "these two members of that scope but not those two", so a
    /// test asserts the boundary instead.
    /// </para>
    /// </remarks>
    public const string Manage = "teams:manage";
}
