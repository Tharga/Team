namespace Tharga.Team.Service.Tests;

/// <summary>
/// Concrete TeamServiceBase for testing. Supports configurable team/member data.
/// </summary>
internal class TestTeamService : TeamServiceBase
{
    private readonly Dictionary<string, TestTeam> _teams = new();

    public TestTeamService(IUserService userService, ITeamCache cache = null, InvitationOptions invitationOptions = null)
        : base(userService, cache: cache, invitationOptions: invitationOptions) { }

    /// <summary>Counts calls so a test can tell "renewed the existing invitation" from "added a second one".</summary>
    public int AddTeamMemberCallCount { get; private set; }

    /// <summary>
    /// Leaves the invitation lookups to <see cref="TeamServiceBase"/>'s defaults, as a host with its own store
    /// that never overrode them would.
    /// </summary>
    public bool UseDefaultInvitationLookups { get; init; }

    /// <summary>How <see cref="GetTeamAsync"/> presents the stored team — as a host's own team type might.</summary>
    public TestTeamShape Shape { get; init; }

    /// <summary>Counts removals that reached the store, so a test can tell "refused" from "removed".</summary>
    public int RemoveTeamMemberCallCount { get; private set; }

    protected override Task<Invitation> GetInvitationInternalAsync(string teamKey, string inviteKey)
    {
        if (UseDefaultInvitationLookups) return base.GetInvitationInternalAsync(teamKey, inviteKey);

        _teams.TryGetValue(teamKey, out var team);
        var member = team?.Members?.FirstOrDefault(x => x.Invitation != null && x.Invitation.InviteKey == inviteKey);
        return Task.FromResult(member?.Invitation);
    }

    protected override Task SetTeamMemberInvitationExpiryAsync(string teamKey, string inviteKey, DateTime? expiresAt)
    {
        _teams.TryGetValue(teamKey, out var team);
        if (team?.Members == null) return Task.CompletedTask;

        var index = Array.FindIndex(team.Members, x => x.Invitation != null && x.Invitation.InviteKey == inviteKey);
        if (index >= 0)
        {
            team.Members[index] = team.Members[index] with
            {
                Invitation = team.Members[index].Invitation with { ExpiresAt = expiresAt }
            };
        }

        return Task.CompletedTask;
    }

    public void AddTeam(string teamKey, string name, params TestMember[] members)
    {
        _teams[teamKey] = new TestTeam
        {
            Key = teamKey,
            Name = name,
            Members = members
        };
    }

    protected override IAsyncEnumerable<ITeam> GetTeamsAsync(IUser user) => _teams.Values.ToAsyncEnumerable<ITeam>();

    public int GetTeamCallCount { get; private set; }

    protected override Task<ITeam> GetTeamAsync(string teamKey)
    {
        GetTeamCallCount++;
        if (teamKey == null) return Task.FromResult<ITeam>(null);
        _teams.TryGetValue(teamKey, out var team);
        if (team == null) return Task.FromResult<ITeam>(null);

        return Task.FromResult<ITeam>(Shape switch
        {
            TestTeamShape.WithoutMembers => new TestTeamWithoutMembers { Key = team.Key, Name = team.Name },
            TestTeamShape.MembersAsList => new TestTeamWithMemberList { Key = team.Key, Name = team.Name, Members = team.Members.ToList() },
            _ => team
        });
    }

    protected override Task<ITeam> CreateTeamAsync(string teamKey, string name, IUser user, string displayName = null)
    {
        var team = new TestTeam { Key = teamKey, Name = name, Members = [new TestMember { Key = user.Key, Name = displayName, AccessLevel = AccessLevel.Owner, State = MembershipState.Member }] };
        _teams[teamKey] = team;
        return Task.FromResult<ITeam>(team);
    }

    protected override Task SetTeamNameAsync(string teamKey, string name) => Task.CompletedTask;
    protected override Task DeleteTeamAsync(string teamKey) { _teams.Remove(teamKey); return Task.CompletedTask; }
    protected override Task AddTeamMemberAsync(string teamKey, InviteUserModel model)
    {
        AddTeamMemberCallCount++;
        return Task.CompletedTask;
    }
    /// <summary>
    /// Actually drops the member, so a test can assert <i>who</i> left rather than only that nothing threw.
    /// </summary>
    protected override Task RemoveTeamMemberAsync(string teamKey, string userKey)
    {
        RemoveTeamMemberCallCount++;
        if (_teams.TryGetValue(teamKey, out var team) && team.Members != null)
            _teams[teamKey] = team with { Members = team.Members.Where(x => x.Key != userKey).ToArray() };

        return Task.CompletedTask;
    }

    protected override Task<ITeam> SetTeamMemberInvitationResponseAsync(string teamKey, string userKey, string inviteKey, bool accept)
    {
        _teams.TryGetValue(teamKey, out var team);
        return Task.FromResult<ITeam>(team);
    }

    protected override Task<string> GetInvitedMemberNameAsync(string teamKey, string inviteKey)
    {
        if (UseDefaultInvitationLookups) return base.GetInvitedMemberNameAsync(teamKey, inviteKey);

        if (!_teams.TryGetValue(teamKey, out var team)) return Task.FromResult<string>(null);
        var member = team.Members.FirstOrDefault(m => m.Invitation != null && m.Invitation.InviteKey == inviteKey);
        return Task.FromResult(member?.Name);
    }

    /// <summary>The stamps that reached the store, so a test can tell "stamped" from "throttled".</summary>
    public List<(string TeamKey, string UserKey)> LastSeenStamps { get; } = new();

    /// <summary>The member stamp interval; the base default unless a test sets it.</summary>
    public TimeSpan? StampInterval { get; init; } = TimeSpan.FromMinutes(15);

    protected override TimeSpan? LastSeenStampInterval => StampInterval;

    protected override Task SetTeamMemberLastSeenAsync(string teamKey, string userKey)
    {
        LastSeenStamps.Add((teamKey, userKey));
        return Task.CompletedTask;
    }

    /// <summary>The times the activity signal named, so a test can tell the time written from when it was written.</summary>
    public List<(string TeamKey, string UserKey, DateTime LastSeen)> LastSeenAtStamps { get; } = new();

    protected override Task SetTeamMemberLastSeenAsync(string teamKey, string userKey, DateTime lastSeen)
    {
        LastSeenAtStamps.Add((teamKey, userKey, lastSeen));
        return Task.CompletedTask;
    }

    public int GetTeamMembersCallCount { get; private set; }

    protected override Task<ITeamMember> GetTeamMembersAsync(string teamKey, string userKey)
    {
        GetTeamMembersCallCount++;
        if (_teams.TryGetValue(teamKey, out var team))
        {
            var member = team.Members.FirstOrDefault(m => m.Key == userKey);
            return Task.FromResult<ITeamMember>(member);
        }
        return Task.FromResult<ITeamMember>(null);
    }

    protected override Task SetTeamMemberRoleAsync(string teamKey, string userKey, AccessLevel accessLevel) => Task.CompletedTask;
    public readonly List<(string TeamKey, string UserKey, DateTime? SuspendedAt, string SuspendedBy)> SuspendCalls = [];

    /// <summary>Stands in for a host store that never overrode the hook, so the base throws.</summary>
    public bool SimulateNoSuspendHook { get; init; }

    protected override Task SetTeamMemberSuspendedAsync(string teamKey, string userKey, DateTime? suspendedAt, string suspendedBy)
    {
        if (SimulateNoSuspendHook) return base.SetTeamMemberSuspendedAsync(teamKey, userKey, suspendedAt, suspendedBy);

        SuspendCalls.Add((teamKey, userKey, suspendedAt, suspendedBy));
        return Task.CompletedTask;
    }

    protected override Task SetTeamMemberTenantRolesAsync(string teamKey, string userKey, string[] tenantRoles) => Task.CompletedTask;
    protected override Task SetTeamMemberScopeOverridesAsync(string teamKey, string userKey, string[] scopeOverrides) => Task.CompletedTask;

    public string LastSetMemberName_TeamKey;
    public string LastSetMemberName_UserKey;
    public string LastSetMemberName_Name;
    public int SetMemberNameCallCount;
    protected override Task SetTeamMemberNameAsync(string teamKey, string userKey, string name)
    {
        SetMemberNameCallCount++;
        LastSetMemberName_TeamKey = teamKey;
        LastSetMemberName_UserKey = userKey;
        LastSetMemberName_Name = name;
        return Task.CompletedTask;
    }

    /// <summary>Stands in for a host store that never overrode the consent hook taking tenant roles.</summary>
    public bool SimulateNoConsentTenantRolesHook { get; init; }

    protected override Task SetTeamConsentInternalAsync(string teamKey, string[] consentedRoles, AccessLevel? accessLevel)
        => StoreConsent(teamKey, consentedRoles, accessLevel, null);

    protected override Task SetTeamConsentInternalAsync(string teamKey, string[] consentedRoles, AccessLevel? accessLevel, string[] consentedTenantRoles)
        => SimulateNoConsentTenantRolesHook
            ? base.SetTeamConsentInternalAsync(teamKey, consentedRoles, accessLevel, consentedTenantRoles)
            : StoreConsent(teamKey, consentedRoles, accessLevel, consentedTenantRoles);

    private Task StoreConsent(string teamKey, string[] consentedRoles, AccessLevel? accessLevel, string[] consentedTenantRoles)
    {
        if (_teams.TryGetValue(teamKey, out var team))
            _teams[teamKey] = team with { ConsentedRoles = consentedRoles, ConsentAccessLevel = accessLevel, ConsentedTenantRoles = consentedTenantRoles, TemporaryConsent = null };
        return Task.CompletedTask;
    }

    protected override IAsyncEnumerable<ITeam> GetConsentedTeamsInternalAsync(string[] userRoles) => AsyncEnumerable.Empty<ITeam>();

    protected override Task SetTeamCustomRolesInternalAsync(string teamKey, IReadOnlyList<TenantRoleDefinition> customRoles)
    {
        if (_teams.TryGetValue(teamKey, out var team))
            _teams[teamKey] = team with { CustomRoles = customRoles };
        return Task.CompletedTask;
    }

    /// <summary>Stands in for a host store that never overrode the access-request hooks, so the base throws.</summary>
    public bool SimulateNoAccessRequestHooks { get; init; }

    public TestTeam Team(string teamKey) => _teams[teamKey];

    public void MarkDeleted(string teamKey) => _teams[teamKey] = _teams[teamKey] with { DeletedAt = DateTime.UtcNow };

    /// <summary>Counts direct adds that reached the store, so a test can tell "refused before writing" from "refused by the write".</summary>
    public int AddAcceptedMemberCallCount { get; private set; }

    /// <summary>Runs inside the store write, before its checks, so a test can land a competing change first.</summary>
    public Action BeforeAddAccepted { get; set; }

    /// <summary>Stands in for a host store that never overrode the hook, so the base throws.</summary>
    public bool SimulateNoAddAcceptedHook { get; init; }

    /// <summary>The same conditions the MongoDB store puts in its filter: a live team, and no other row with the user's key.</summary>
    protected override Task<bool> AddAcceptedTeamMemberAsync(string teamKey, string userKey, AccessLevel accessLevel, string[] tenantRoles, string inviteKey)
    {
        if (SimulateNoAddAcceptedHook) return base.AddAcceptedTeamMemberAsync(teamKey, userKey, accessLevel, tenantRoles, inviteKey);

        AddAcceptedMemberCallCount++;
        BeforeAddAccepted?.Invoke();

        if (!_teams.TryGetValue(teamKey, out var team) || team.DeletedAt != null) return Task.FromResult(false);

        var members = (team.Members ?? []).ToArray();
        if (members.Any(x => x.Key == userKey && (inviteKey == null || x.Invitation?.InviteKey != inviteKey))) return Task.FromResult(false);

        if (inviteKey == null)
        {
            var member = new TestMember { Key = userKey, State = MembershipState.Member, AccessLevel = accessLevel, TenantRoles = tenantRoles };
            _teams[teamKey] = team with { Members = [.. members, member] };
            return Task.FromResult(true);
        }

        var index = Array.FindIndex(members, x => x.Invitation?.InviteKey == inviteKey);
        if (index < 0) return Task.FromResult(false);

        members[index] = members[index] with
        {
            Key = userKey,
            Name = null,
            State = MembershipState.Member,
            AccessLevel = accessLevel,
            TenantRoles = tenantRoles,
            Invitation = null
        };
        _teams[teamKey] = team with { Members = members };
        return Task.FromResult(true);
    }

    public void SeedConsent(string teamKey, string[] roles, AccessLevel? level, TemporaryConsent temporary = null)
        => _teams[teamKey] = _teams[teamKey] with { ConsentedRoles = roles, ConsentAccessLevel = level, TemporaryConsent = temporary };

    public void SeedAccessRequest(string teamKey, TeamAccessRequest request)
        => _teams[teamKey] = _teams[teamKey] with { AccessRequests = [.. _teams[teamKey].AccessRequests ?? [], request] };

    protected override Task AddAccessRequestAsync(string teamKey, TeamAccessRequest request)
    {
        if (SimulateNoAccessRequestHooks) return base.AddAccessRequestAsync(teamKey, request);

        var team = _teams[teamKey];
        var existing = (team.AccessRequests ?? [])
            .Select(x => x.Status == TeamAccessRequestStatus.Pending && x.RequesterKey == request.RequesterKey
                ? x with { Status = TeamAccessRequestStatus.Cancelled, DecidedBy = request.RequesterKey, DecidedAt = request.RequestedAt }
                : x);

        _teams[teamKey] = team with
        {
            AccessRequests = [.. new[] { request }.Concat(existing).OrderByDescending(x => x.RequestedAt).Take(TeamAccessRequestRules.HistoryLimit)]
        };
        return Task.CompletedTask;
    }

    protected override Task<bool> DecideAccessRequestAsync(string teamKey, string requestId, TeamAccessRequestStatus status, string decidedBy, DateTime decidedAt)
    {
        if (SimulateNoAccessRequestHooks) return base.DecideAccessRequestAsync(teamKey, requestId, status, decidedBy, decidedAt);

        return Task.FromResult(UpdatePending(teamKey, requestId, x => x with { Status = status, DecidedBy = decidedBy, DecidedAt = decidedAt }));
    }

    protected override Task<bool> ApproveAccessRequestAsync(string teamKey, string requestId, string decidedBy, DateTime decidedAt, DateTime? grantedUntil,
        string[] consentedRoles, AccessLevel accessLevel, TemporaryConsent temporaryConsent)
    {
        if (SimulateNoAccessRequestHooks)
            return base.ApproveAccessRequestAsync(teamKey, requestId, decidedBy, decidedAt, grantedUntil, consentedRoles, accessLevel, temporaryConsent);

        if (!UpdatePending(teamKey, requestId, x => x with { Status = TeamAccessRequestStatus.Approved, DecidedBy = decidedBy, DecidedAt = decidedAt, GrantedUntil = grantedUntil }))
            return Task.FromResult(false);

        _teams[teamKey] = _teams[teamKey] with { ConsentedRoles = consentedRoles, ConsentAccessLevel = accessLevel, ConsentedTenantRoles = null, TemporaryConsent = temporaryConsent };
        return Task.FromResult(true);
    }

    private bool UpdatePending(string teamKey, string requestId, Func<TeamAccessRequest, TeamAccessRequest> change)
    {
        var team = _teams[teamKey];
        var request = team.AccessRequests?.FirstOrDefault(x => x.Id == requestId);
        if (request is not { Status: TeamAccessRequestStatus.Pending }) return false;

        _teams[teamKey] = team with { AccessRequests = [.. team.AccessRequests.Select(x => x.Id == requestId ? change(x) : x)] };
        return true;
    }

    /// <summary>
    /// Puts custom roles into the store <b>without</b> going through <c>SetTeamCustomRolesAsync</c>, so a
    /// test can establish what the store holds without the write path invalidating the cache first.
    /// </summary>
    public void SeedCustomRoles(string teamKey, IReadOnlyList<TenantRoleDefinition> customRoles)
    {
        if (_teams.TryGetValue(teamKey, out var team))
            _teams[teamKey] = team with { CustomRoles = customRoles };
    }
}

internal record TestTeam : ITeam<TestMember>
{
    public string Key { get; init; }
    public string Name { get; init; }
    public string Icon { get; init; }
    public string[] ConsentedRoles { get; init; }
    public AccessLevel? ConsentAccessLevel { get; init; }
    public string[] ConsentedTenantRoles { get; init; }
    public IReadOnlyList<TenantRoleDefinition> CustomRoles { get; init; }
    public TestMember[] Members { get; init; } = [];
    public TemporaryConsent TemporaryConsent { get; init; }
    public IReadOnlyList<TeamAccessRequest> AccessRequests { get; init; }
    public DateTime? DeletedAt { get; init; }
}

public enum TestTeamShape
{
    MembersAsArray,
    WithoutMembers,
    MembersAsList
}

/// <summary>A team type exposing no roster at all.</summary>
internal record TestTeamWithoutMembers : ITeam
{
    public string Key { get; init; }
    public string Name { get; init; }
    public string Icon { get; init; }
}

/// <summary>A team type exposing its roster as a list rather than an array.</summary>
internal record TestTeamWithMemberList : ITeam
{
    public string Key { get; init; }
    public string Name { get; init; }
    public string Icon { get; init; }
    public List<TestMember> Members { get; init; } = [];
}

internal record TestMember : ITeamMember
{
    public string Key { get; init; }
    public string Name { get; init; }
    public Invitation Invitation { get; init; }
    public DateTime? LastSeen { get; init; }
    public MembershipState? State { get; init; }
    public AccessLevel? AccessLevel { get; init; }
    public string[] TenantRoles { get; init; } = [];
    public string[] ScopeOverrides { get; init; } = [];
    public DateTime? SuspendedAt { get; init; }
    public string SuspendedBy { get; init; }
}
