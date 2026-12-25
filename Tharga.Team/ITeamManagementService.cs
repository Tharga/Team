namespace Tharga.Team;

/// <summary>
/// The scope-checked entry point for team operations — <b>the interface a component, controller or MCP
/// provider should inject</b>. Every member carries a <c>[RequireScope]</c> attribute enforced by
/// <c>ScopeProxy</c>, so a caller lacking the scope is refused before the operation runs.
/// </summary>
/// <remarks>
/// <see cref="ITeamService"/> is the internal path beneath this one: it is the contract a host implements,
/// and its reads are deliberately unchecked so that framework code — building claims, revalidating a
/// circuit — can read without needing the very scopes it is in the middle of computing. Calling it from a
/// first-level surface bypasses authorization entirely, which is why the read methods below exist.
/// </remarks>
public interface ITeamManagementService
{
    [RequireScope(TeamScopes.Manage)]
    Task RenameTeamAsync(string teamKey, string name);

    /// <summary>
    /// Delete a team. Requires being its <b>Owner</b> (with <c>AllowTeamCreation</c>), or the
    /// <c>teams:delete</c> system scope.
    /// </summary>
    /// <remarks>
    /// <b>From 3.20.3, <c>team:manage</c> on the team is no longer sufficient.</b> That scope is registered
    /// at <see cref="AccessLevel.Administrator"/>, so it admitted any administrator — while the UI had
    /// always offered Delete to the Owner alone. The service now agrees with the button.
    /// <para>
    /// The attribute below is the team-bound half of the signature and does not state the whole rule; the
    /// Owner check lives in <c>AuthorizationTeamServiceDecorator</c>, because no scope can express it —
    /// every registered scope is granted to Administrator as well.
    /// </para>
    /// <para>
    /// The delete is recoverable by default; <see cref="ITeamService.PurgeTeamAsync{TMember}"/> is the
    /// irreversible one and needs <c>teams:purge</c>.
    /// </para>
    /// </remarks>
    [RequireScope(TeamScopes.Manage)]
    Task DeleteTeamAsync(string teamKey);

    [RequireScope(TeamScopes.MemberManage)]
    Task AddMemberAsync(string teamKey, InviteUserModel model);

    [RequireScope(TeamScopes.MemberManage)]
    Task RemoveMemberAsync(string teamKey, string userKey);

    [RequireScope(TeamScopes.MemberManage)]
    Task SetMemberRoleAsync(string teamKey, string userKey, AccessLevel accessLevel);

    /// <summary>
    /// Suspends a member's access to the team, or restores it. The member keeps their membership, access
    /// level, roles and history, and still sees the team in the selector — they are simply granted no
    /// team scopes, so every scoped operation refuses.
    /// </summary>
    /// <remarks>
    /// Reuses <see cref="TeamScopes.MemberManage"/>, which already authorizes <see cref="RemoveMemberAsync"/> —
    /// strictly more destructive, so a separate grant would guard the lesser act more carefully than the
    /// greater one.
    /// <para>
    /// The Owner cannot be suspended, and a member cannot suspend themselves. Both are refused by the
    /// service, not merely hidden in the UI.
    /// </para>
    /// <para>
    /// Distinct from <c>IUserManagementService.SetUserDisabledAsync</c>, which blocks a person from the
    /// whole application. This one is bounded to a single team.
    /// </para>
    /// </remarks>
    [RequireScope(TeamScopes.MemberManage)]
    Task SetMemberSuspendedAsync(string teamKey, string userKey, bool suspended);

    /// <summary>
    /// Gives an outstanding invitation a fresh lifetime, <b>keeping its code</b>.
    /// </summary>
    /// <remarks>
    /// <b>The point is what it does not do: mint a new code.</b> A link that has already been mailed keeps
    /// working, so extending an invitation costs the recipient nothing and needs no second message. That is
    /// only possible because the expiry lives on the invitation record rather than being derived from its
    /// creation time — see <see cref="Invitation.ExpiresAt"/>.
    /// <para>
    /// An operation rather than a settable expiry, so it can be authorized and audited as one fact.
    /// </para>
    /// <para>
    /// The new expiry is <c>now</c> plus the configured <see cref="InvitationOptions.Lifetime"/>. Where no
    /// lifetime is configured invitations do not expire, and extending clears any expiry the invitation was
    /// carrying.
    /// </para>
    /// </remarks>
    [RequireScope(TeamScopes.MemberManage)]
    Task ExtendInvitationAsync(string teamKey, string inviteKey);

    [RequireScope(TeamScopes.MemberManage)]
    Task SetMemberTenantRolesAsync(string teamKey, string userKey, string[] tenantRoles);

    [RequireScope(TeamScopes.MemberManage)]
    Task SetMemberScopeOverridesAsync(string teamKey, string userKey, string[] scopeOverrides);

    [RequireScope(TeamScopes.MemberManage)]
    Task SetMemberNameAsync(string teamKey, string userKey, string name);

    [RequireScope(TeamScopes.Manage)]
    Task TransferOwnershipAsync(string teamKey, string newOwnerUserKey);

    [RequireScope(TeamScopes.Manage)]
    Task SetTeamIconAsync(string teamKey, byte[] data, string contentType);

    [RequireScope(TeamScopes.Manage)]
    Task ClearTeamIconAsync(string teamKey);

    /// <summary>
    /// Replace the team's runtime-defined custom roles. Requires <c>team:manage</c> on the team. Each
    /// role's scopes must be app-registered scopes (rejected otherwise, as a privilege-escalation guard).
    /// Assigning these roles to members remains a <c>member:manage</c> operation.
    /// </summary>
    [RequireScope(TeamScopes.Manage)]
    Task SetTeamCustomRolesAsync(string teamKey, IReadOnlyList<TenantRoleDefinition> customRoles);

    /// <summary>
    /// Records that the current user is active in the team. Throttled, and a no-op for a non-member.
    /// </summary>
    /// <remarks>
    /// <b>Carries no scope</b>, like <see cref="ITeamDirectoryService.LeaveTeamAsync"/>: it stamps the caller's
    /// own membership and takes no user key, so there is nothing to point at anyone else. Selecting a team calls
    /// it, so requiring <c>team:read</c> would throw, on every selection, for a member on a custom level
    /// without it.
    /// </remarks>
    Task SetMemberLastSeenAsync(string teamKey);

    /// <summary>
    /// Accepts or declines the invitation holding <paramref name="inviteCode"/>.
    /// </summary>
    /// <remarks>
    /// <b>Carries no scope: the invite code is the check</b>, because whoever follows an invitation link holds
    /// nothing on the team yet. <c>TeamServiceBase</c> refuses a code it cannot find when
    /// <see cref="InvitationOptions.Lifetime"/> is set, and a store records a response only against the
    /// invitation holding that code. The response is recorded for whichever <paramref name="userKey"/> is passed,
    /// so pass the signed-in user's.
    /// </remarks>
    Task SetInvitationResponseAsync(string teamKey, string userKey, string inviteCode, bool accept);

    /// <summary>
    /// What the team exposes to the holders of <paramref name="consentedRoles"/>: the scopes of <paramref name="accessLevel"/>
    /// and nothing more. Requires <c>team:manage</c> on that team, held as a member or a key of the team.
    /// </summary>
    /// <remarks>
    /// Consent is a team's own statement about what it exposes inbound, so it is deliberately gated by
    /// the in-team manage scope rather than by any system grant — an operator overriding it would be a
    /// much larger claim than fixing a typo in a name.
    /// <para>
    /// <b>Tenant roles consented to before are removed</b>, so a call that does not know of them never leaves access behind.
    /// Use the overload taking tenant roles to keep them.
    /// </para>
    /// <para>
    /// Below Administrator, a caller can consent only to what they hold themselves in the team, as when they give a member
    /// or a key access. Taking consent away is always allowed.
    /// </para>
    /// </remarks>
    [RequireScope(TeamScopes.Manage)]
    Task SetTeamConsentAsync(string teamKey, string[] consentedRoles, AccessLevel? accessLevel = null);

    /// <summary>
    /// <see cref="SetTeamConsentAsync(string, string[], AccessLevel?)"/>, granting also the scopes of
    /// <paramref name="consentedTenantRoles"/>. Requires <c>team:manage</c> on that team, held as a member or a key of the team.
    /// </summary>
    /// <remarks>
    /// <b>For access narrower than a level.</b> With <see cref="AccessLevel.Custom"/>, which has no scopes of its own, a
    /// consented caller gets exactly the scopes of the tenant roles.
    /// </remarks>
    /// <param name="teamKey">The team.</param>
    /// <param name="consentedRoles">The global roles let in. None or empty takes the consent away, tenant roles included.</param>
    /// <param name="accessLevel">The level they get, or null for the configured default.</param>
    /// <param name="consentedTenantRoles">
    /// Tenant roles of the team, registered in code or its own custom ones. All of them, not only the ones to add; null or
    /// empty for none. One that does not exist is refused, unless the consent already names it.
    /// </param>
    [RequireScope(TeamScopes.Manage)]
    Task SetTeamConsentAsync(string teamKey, string[] consentedRoles, AccessLevel? accessLevel, string[] consentedTenantRoles);

    /// <summary>
    /// The team's access requests, pending and recently decided. Requires <c>team:manage</c> held as a member.
    /// </summary>
    /// <remarks>
    /// Default interface members, so a host substituting this facet keeps compiling; they throw rather than answer
    /// nothing, because an empty list reads as "nobody is waiting".
    /// </remarks>
    [RequireScope(TeamScopes.Manage)]
    Task<IReadOnlyList<TeamAccessRequest>> GetAccessRequestsAsync(string teamKey)
        => throw new NotSupportedException($"'{GetType().Name}' does not implement {nameof(GetAccessRequestsAsync)}.");

    /// <summary>
    /// Approves a pending request: the team consents the configured consent roles at the requested level for the
    /// requested time, then returns to its previous consent. Everyone holding those roles gains that access — not only
    /// the requester. Requires <c>team:manage</c> held as a member.
    /// </summary>
    [RequireScope(TeamScopes.Manage)]
    Task ApproveTeamAccessRequestAsync(string teamKey, string requestId)
        => throw new NotSupportedException($"'{GetType().Name}' does not implement {nameof(ApproveTeamAccessRequestAsync)}.");

    /// <summary>Denies a pending request. Requires <c>team:manage</c> held as a member.</summary>
    [RequireScope(TeamScopes.Manage)]
    Task DenyTeamAccessRequestAsync(string teamKey, string requestId)
        => throw new NotSupportedException($"'{GetType().Name}' does not implement {nameof(DenyTeamAccessRequestAsync)}.");

    /// <summary>
    /// Makes an existing member the <b>sole owner</b> of the team, demoting every other owner to
    /// <see cref="AccessLevel.Administrator"/>. Requires the <see cref="SystemTeamScopes.SetOwner"/> system
    /// scope. Returns the user keys of the owners demoted, empty when nothing changed.
    /// </summary>
    /// <remarks>
    /// The scope is a <i>system</i> grant, unlike everything else here, for two reasons rather than one. On
    /// an ownerless team no in-team caller can exist. On a team that has an owner, the in-team caller who
    /// should move ownership <i>is</i> the owner, and they already have
    /// <c>ITeamService.TransferOwnershipAsync</c> — admitting an in-team fallback here would let an
    /// Administrator depose the owner, which <c>SetMemberRoleAsync</c> exists to refuse.
    /// <para>
    /// Enforcement lives in <c>AuthorizationTeamServiceDecorator</c>; the attribute below documents the
    /// team-bound half of the signature and does not describe the whole rule.
    /// </para>
    /// </remarks>
    [RequireScope(SystemTeamScopes.SetOwner)]
    Task<SetOwnerResult> SetOwnerAsync(string teamKey, string newOwnerUserKey);

    /// <summary>
    /// Makes an existing user a member of the team directly, with no invitation and no mail, at
    /// <paramref name="accessLevel"/> and with <paramref name="tenantRoles"/>. Requires the
    /// <see cref="SystemTeamScopes.AddMember"/> and <see cref="SystemUserScopes.Manage"/> system scopes.
    /// </summary>
    /// <remarks>
    /// The operator path for when the invitation route fails: the invitation went to a misspelled address, or the person
    /// signed in some other way and has an account but no team. A team's own administrators keep
    /// <see cref="AddMemberAsync"/>, which invites.
    /// <para>
    /// <b>Refusals are results</b> (<see cref="AddMemberOutcome"/>): a deleted or unknown team, an unknown or disabled
    /// user, someone already a member, and <see cref="AccessLevel.Owner"/>, which only <see cref="SetOwnerAsync"/>
    /// hands out. A missing grant throws <see cref="UnauthorizedAccessException"/>.
    /// </para>
    /// <para>
    /// <b>An invitation the person already has on the team becomes the membership</b>, at the level and roles given
    /// here, rather than staying beside it. One row per person: accepting the old link afterwards would otherwise add
    /// them a second time. The invitation is found by the user's key (one they declined) or by their email address.
    /// </para>
    /// <para>
    /// Enforcement lives in <c>AuthorizationTeamServiceDecorator</c>; the attribute below documents the operation's
    /// scope and does not describe the whole rule.
    /// </para>
    /// </remarks>
    [RequireScope(SystemTeamScopes.AddMember)]
    Task<AddMemberResult> AddUserAsMemberAsync(string teamKey, string userKey, AccessLevel accessLevel, string[] tenantRoles = null);

    /// <summary>One team and its members. Requires <c>team:read</c> on that team.</summary>
    /// <remarks>An invitation the caller may not share comes without its code: see <see cref="Invitation.InviteKey"/>.</remarks>
    [RequireScope(TeamScopes.Read)]
    Task<ITeam<TMember>> GetTeamAsync<TMember>(string teamKey) where TMember : ITeamMember;

    /// <summary>Team metadata without the roster. Requires <c>team:read</c> on that team.</summary>
    [RequireScope(TeamScopes.Read)]
    Task<ITeam> GetTeamByKeyAsync(string teamKey);

    /// <summary>The team's members. Requires <c>team:read</c> on that team.</summary>
    /// <remarks>An invitation the caller may not share comes without its code: see <see cref="Invitation.InviteKey"/>.</remarks>
    [RequireScope(TeamScopes.Read)]
    IAsyncEnumerable<ITeamMember> GetMembersAsync(string teamKey);

    /// <summary>The team's runtime-defined custom roles. Requires <c>team:read</c> on that team.</summary>
    /// <remarks>
    /// A read of team detail, so it is gated like the others — not like its write sibling
    /// <see cref="SetTeamCustomRolesAsync"/>, which needs <c>team:manage</c>. Seeing which roles a team
    /// defines is part of seeing the team.
    /// </remarks>
    [RequireScope(TeamScopes.Read)]
    Task<IReadOnlyList<TenantRoleDefinition>> GetTeamCustomRolesAsync(string teamKey);

    /// <summary>
    /// One <b>active</b> member of a team. Requires <c>team:read</c> on that team.
    /// </summary>
    /// <remarks>
    /// <b>Whether an invited or rejected member comes back here is up to the host's store, so do not
    /// rely on either answer.</b> This resolves through the store's "teams this user belongs to" query.
    /// The MongoDB store filters that query on <c>State == MembershipState.Member</c>, which makes a
    /// pending invitee indistinguishable from somebody who was never in the team; a store written
    /// differently may well return them.
    /// <para>
    /// So treat a non-null result as "has some membership" and null as "cannot act as a member" — never
    /// as a reliable answer to <i>which</i> state they are in. Anything that must tell the states apart —
    /// a message explaining a refusal, a roster count, an admin grid — has to use
    /// <see cref="GetMembersAsync"/>, which reads the team directly and is the only portable way to see
    /// every state.
    /// </para>
    /// <para>
    /// Not hypothetical: suspending a member shipped with this bug, refusing an invitee with "is not a
    /// member of team", which was both untrue and unhelpful.
    /// </para>
    /// </remarks>
    [RequireScope(TeamScopes.Read)]
    Task<ITeamMember> GetTeamMemberAsync(string teamKey, string userKey);
}
