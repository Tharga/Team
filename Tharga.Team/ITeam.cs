namespace Tharga.Team;

public interface ITeam
{
    string Key { get; }
    string Name { get; }
    string Icon { get; }

    /// <summary>
    /// Global roles that have been granted access to this team via consent.
    /// Null or empty means no consent granted.
    /// </summary>
    string[] ConsentedRoles => null;

    /// <summary>
    /// Access level granted to consented roles. Null falls back to the configured default consent level.
    /// </summary>
    AccessLevel? ConsentAccessLevel => null;

    /// <summary>
    /// Tenant roles whose scopes the consented roles get in this team, besides those of <see cref="ConsentAccessLevel"/>.
    /// With <see cref="AccessLevel.Custom"/> they are the whole grant. Null or empty means the level only.
    /// </summary>
    string[] ConsentedTenantRoles => null;

    /// <summary>
    /// Set while the consent above is temporary — granted by an approved access request and due to return to the
    /// previous consent. Null when the consent is standing.
    /// </summary>
    /// <remarks>
    /// <b>Read consent through <see cref="TeamConsent.Resolve"/>, never from <see cref="ConsentedRoles"/>,
    /// <see cref="ConsentAccessLevel"/> and <see cref="ConsentedTenantRoles"/> directly</b> — those still hold the
    /// temporary consent after it has run out.
    /// </remarks>
    TemporaryConsent TemporaryConsent => null;

    /// <summary>Requests for access to this team: every pending one, and the most recent decided ones.</summary>
    IReadOnlyList<TeamAccessRequest> AccessRequests => null;

    /// <summary>
    /// Custom roles defined at runtime for this team (created / updated / deleted without a code deploy).
    /// Null or empty means only code-registered roles apply. Each role's scopes are constrained to
    /// app-registered scopes.
    /// </summary>
    IReadOnlyList<TenantRoleDefinition> CustomRoles => null;

    /// <summary>
    /// When the team was soft-deleted, or <c>null</c> while it is live.
    /// </summary>
    /// <remarks>
    /// A default interface member, so a host implementing <see cref="ITeam"/> directly keeps compiling —
    /// the same reason <see cref="ConsentedRoles"/> is one.
    /// <para>
    /// A soft-deleted team is excluded from every read and grants no access; it exists so a deletion can be
    /// undone, and so its storage can be dropped later as a separate, more privileged act.
    /// </para>
    /// </remarks>
    DateTime? DeletedAt => null;

    /// <summary>Identity of whoever soft-deleted the team, or <c>null</c> while it is live.</summary>
    string DeletedBy => null;

    /// <summary>
    /// Whether the team is soft-deleted.
    /// </summary>
    /// <remarks>
    /// <b>Derived from <see cref="DeletedAt"/> rather than stored beside it.</b> Two fields that must agree
    /// eventually disagree — a restore that clears one and not the other leaves a team that is deleted by
    /// one reading and live by the other, and every read path then depends on which it happened to consult.
    /// One value, one answer.
    /// </remarks>
    bool IsDeleted => DeletedAt != null;
}

public interface ITeam<TMember> : ITeam
    where TMember : ITeamMember
{
    public TMember[] Members { get; init; }
}
