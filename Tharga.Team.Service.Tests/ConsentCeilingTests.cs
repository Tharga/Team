using System.Security.Claims;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// Nobody below Administrator consents to more than they hold, or puts it in a custom role (Tharga/Team#673).
/// </summary>
/// <remarks>
/// A consented caller can hold <c>team:manage</c>, <c>member:manage</c> and <c>apikey:manage</c> without the team's content.
/// With the first they could write a content scope into the role they came in with; with the others make a key or a member
/// holding <c>team:manage</c>, which counts as the team's own, and have it consent to everything.
/// </remarks>
public class ConsentCeilingTests
{
    private const string Team = "T1";
    private const string Developer = "Developer";
    private const string Support = "Support";
    private const string Reader = "Reader";
    private const string RecordRead = "record:read";

    private static readonly string[] SupportScopes = [TeamScopes.Manage, TeamScopes.MemberManage, ApiKeyScopes.Manage];

    private static ClaimsPrincipal Caller(AccessLevel level, string[] scopes, params Claim[] provenance)
        => new(new ClaimsIdentity(
        [
            new Claim(TeamClaimTypes.TeamKey, Team), new Claim(TeamClaimTypes.AccessLevel, level.ToString()),
            .. scopes.Select(x => new Claim(TeamClaimTypes.Scope, x)), .. provenance
        ], "Test"));

    private static ClaimsPrincipal Consented() => Caller(AccessLevel.Custom, SupportScopes);
    private static ClaimsPrincipal KeyMadeByThem() => Caller(AccessLevel.Custom, SupportScopes, new Claim(TeamClaimTypes.ApiKeyId, "k1"));
    private static ClaimsPrincipal MemberMadeByThem() => Caller(AccessLevel.Custom, SupportScopes, new Claim(TeamClaimTypes.MemberKey, "m1"));
    private static ClaimsPrincipal Administrator() => Caller(AccessLevel.Administrator, [.. SupportScopes, RecordRead], new Claim(TeamClaimTypes.MemberKey, "a1"));

    public static TheoryData<bool> KeyOrMember => [true, false];

    private static ClaimsPrincipal Direct(bool key) => key ? KeyMadeByThem() : MemberMadeByThem();

    private static (AuthorizationTeamServiceDecorator Sut, ITeamService Inner) Build(ClaimsPrincipal caller, TestTeam team = null, ConsentOptions consent = null)
    {
        var scopes = new ScopeRegistry();
        scopes.Register(RecordRead, AccessLevel.Viewer);
        foreach (var scope in SupportScopes) scopes.Register(scope, AccessLevel.Administrator);

        var roles = new TenantRoleRegistry();
        roles.Register(Support, SupportScopes);
        scopes.SetRoleRegistry(roles);

        team = (team ?? new TestTeam()) with { Key = Team };
        team = team with { CustomRoles = team.CustomRoles ?? [new TenantRoleDefinition(Reader, [RecordRead])] };
        var inner = Substitute.For<ITeamService>();
        inner.GetTeamByKeyAsync(Team).Returns(team);
        inner.GetTeamCustomRolesAsync(Team).Returns(team.CustomRoles);

        var accessor = Substitute.For<ITeamPrincipalAccessor>();
        accessor.GetCurrentAsync().Returns(new ValueTask<ClaimsPrincipal>(caller));

        return (new AuthorizationTeamServiceDecorator(inner, new TeamAuthorizer(accessor), new TeamLifecycleOptions(), scopes, roles,
            consentOptions: consent, tenantRoleService: new TenantRoleService(inner, scopes, roles)), inner);
    }

    private static async Task RefusedAsync(ITeamService inner, Func<Task> act, string because)
    {
        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(act);

        Assert.Contains(because, ex.Message);
        await inner.DidNotReceiveWithAnyArgs().SetTeamConsentAsync(default, default, default);
        await inner.DidNotReceiveWithAnyArgs().SetTeamConsentAsync(default, default, default, default);
        await inner.DidNotReceiveWithAnyArgs().SetTeamCustomRolesAsync(default, default);
        await inner.DidNotReceiveWithAnyArgs().ApproveTeamAccessRequestAsync(default, default, default);
    }

    // --- who may set it ---

    [Fact]
    public async Task AnAdministrator_MayConsentToAnyRole()
    {
        var (sut, inner) = Build(Administrator());

        await sut.SetTeamConsentAsync(Team, [Developer], AccessLevel.Custom, [Support, Reader]);

        await inner.Received(1).SetTeamConsentAsync(Team, Arg.Is<string[]>(x => x.SequenceEqual(new[] { Developer })), AccessLevel.Custom,
            Arg.Is<string[]>(x => x.SequenceEqual(new[] { Support, Reader })));
    }

    [Fact]
    public async Task ACallerConsentedIn_CannotChangeTheirConsent()
    {
        var (sut, inner) = Build(Consented());

        await RefusedAsync(inner, () => sut.SetTeamConsentAsync(Team, [Developer], AccessLevel.Custom, [Support]), "through its consent");
    }

    [Fact]
    public async Task WithoutTeamManage_ItIsRefused()
    {
        var (sut, inner) = Build(Caller(AccessLevel.User, [RecordRead], new Claim(TeamClaimTypes.MemberKey, "m1")));

        await RefusedAsync(inner, () => sut.SetTeamConsentAsync(Team, [Developer], AccessLevel.Custom, [Support]), TeamScopes.Manage);
    }

    // --- the roles ---

    [Fact]
    public async Task ARoleThatDoesNotExist_IsRefused_ForAnAdministratorToo()
    {
        var (sut, inner) = Build(Administrator());

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => sut.SetTeamConsentAsync(Team, [Developer], AccessLevel.Custom, [Support, "Typo"]));

        Assert.Contains("Typo", ex.Message);
        Assert.DoesNotContain(Support, ex.Message);
        await inner.DidNotReceiveWithAnyArgs().SetTeamConsentAsync(default, default, default, default);
    }

    /// <summary>A custom role can be deleted while a consent names it. Refusing it would refuse every other change of the consent.</summary>
    [Fact]
    public async Task ARoleTheConsentAlreadyNames_MayStay_ThoughItIsGone()
    {
        var (sut, inner) = Build(Administrator(), new TestTeam { ConsentedRoles = [Developer], ConsentAccessLevel = AccessLevel.Custom, ConsentedTenantRoles = ["Gone"] });

        await sut.SetTeamConsentAsync(Team, [Developer], AccessLevel.Viewer, ["Gone", Support]);

        await inner.ReceivedWithAnyArgs(1).SetTeamConsentAsync(default, default, default, default);
    }

    [Theory, MemberData(nameof(KeyOrMember))]
    public async Task BelowAdministrator_ARoleWithinWhatTheyHold_IsAllowed(bool key)
    {
        var (sut, inner) = Build(Direct(key));

        await sut.SetTeamConsentAsync(Team, [Developer], AccessLevel.Custom, [Support]);

        await inner.ReceivedWithAnyArgs(1).SetTeamConsentAsync(default, default, default, default);
    }

    [Theory, MemberData(nameof(KeyOrMember))]
    public async Task BelowAdministrator_ARoleBeyondWhatTheyHold_IsRefused(bool key)
    {
        var (sut, inner) = Build(Direct(key));

        await RefusedAsync(inner, () => sut.SetTeamConsentAsync(Team, [Developer], AccessLevel.Custom, [Support, Reader]), RecordRead);
    }

    // --- the level ---

    [Theory]
    [InlineData(true, AccessLevel.Administrator, "Administrator")]
    [InlineData(false, AccessLevel.Administrator, "Administrator")]
    [InlineData(true, AccessLevel.Viewer, RecordRead)]
    [InlineData(false, AccessLevel.Viewer, RecordRead)]
    public async Task BelowAdministrator_ALevelBeyondWhatTheyHold_IsRefused_InBothCalls(bool key, AccessLevel level, string because)
    {
        var (sut, inner) = Build(Direct(key));

        await RefusedAsync(inner, () => sut.SetTeamConsentAsync(Team, [Developer], level), because);
        await RefusedAsync(inner, () => sut.SetTeamConsentAsync(Team, [Developer], level, []), because);
    }

    /// <summary>No level means the host's default, so that is the one compared.</summary>
    [Fact]
    public async Task BelowAdministrator_NoLevel_IsComparedAsTheDefaultOne()
    {
        var (sut, inner) = Build(KeyMadeByThem(), consent: new ConsentOptions { AccessLevel = AccessLevel.Administrator });

        await RefusedAsync(inner, () => sut.SetTeamConsentAsync(Team, [Developer]), "Administrator");
    }

    private static readonly TestTeam OpenAtAdministrator = new() { ConsentedRoles = [Developer], ConsentAccessLevel = AccessLevel.Administrator };

    [Fact]
    public async Task BelowAdministrator_WhatIsAlreadyConsented_MayStay()
    {
        var (sut, inner) = Build(KeyMadeByThem(), OpenAtAdministrator);

        await sut.SetTeamConsentAsync(Team, [Developer], AccessLevel.Administrator, [Support]);

        await inner.ReceivedWithAnyArgs(1).SetTeamConsentAsync(default, default, default, default);
    }

    [Fact]
    public async Task BelowAdministrator_WhatIsAlreadyConsented_IsNotOpenedToAnotherRole()
    {
        var (sut, inner) = Build(KeyMadeByThem(), OpenAtAdministrator);

        await RefusedAsync(inner, () => sut.SetTeamConsentAsync(Team, [Developer, "Everybody"], AccessLevel.Administrator), "Administrator");
    }

    [Fact]
    public async Task BelowAdministrator_ATemporaryConsent_IsNotMadeStanding()
    {
        var (sut, inner) = Build(KeyMadeByThem(), OpenAtAdministrator with { TemporaryConsent = new TemporaryConsent { ExpiresAt = DateTime.UtcNow.AddHours(1) } });

        await RefusedAsync(inner, () => sut.SetTeamConsentAsync(Team, [Developer], AccessLevel.Administrator), "Administrator");
    }

    [Theory, MemberData(nameof(KeyOrMember))]
    public async Task BelowAdministrator_TakingConsentAway_IsAlwaysAllowed(bool key)
    {
        var (sut, inner) = Build(Direct(key), OpenAtAdministrator);

        await sut.SetTeamConsentAsync(Team, []);

        await inner.ReceivedWithAnyArgs(1).SetTeamConsentAsync(default, default, default);
    }

    // --- approving a request is consenting ---

    private static TestTeam Asked(AccessLevel level) => new()
    {
        AccessRequests = [new TeamAccessRequest { Id = "r1", RequesterKey = "dev", AccessLevel = level, RequestedAt = DateTime.UtcNow }]
    };

    [Theory, MemberData(nameof(KeyOrMember))]
    public async Task BelowAdministrator_ARequestForMoreThanTheyHold_CannotBeApproved(bool key)
    {
        var (sut, inner) = Build(Direct(key), Asked(AccessLevel.Administrator));

        await RefusedAsync(inner, () => sut.ApproveTeamAccessRequestAsync(Team, "r1", [Developer]), "Administrator");
    }

    [Fact]
    public async Task BelowAdministrator_ARequestWithinWhatTheyHold_CanBeApproved()
    {
        var (sut, inner) = Build(Caller(AccessLevel.User, [TeamScopes.Manage, RecordRead], new Claim(TeamClaimTypes.MemberKey, "m1")), Asked(AccessLevel.Viewer));

        await sut.ApproveTeamAccessRequestAsync(Team, "r1", [Developer]);

        await inner.ReceivedWithAnyArgs(1).ApproveTeamAccessRequestAsync(default, default, default);
    }

    [Fact]
    public async Task AnAdministrator_MayApproveAnyRequest()
    {
        var (sut, inner) = Build(Administrator(), Asked(AccessLevel.Administrator));

        await sut.ApproveTeamAccessRequestAsync(Team, "r1", [Developer]);

        await inner.ReceivedWithAnyArgs(1).ApproveTeamAccessRequestAsync(default, default, default);
    }

    // --- custom roles ---

    private static readonly TestTeam WithCustomSupport = new()
    {
        CustomRoles = [new TenantRoleDefinition("Helpdesk", SupportScopes), new TenantRoleDefinition(Reader, [RecordRead])]
    };

    [Fact]
    public async Task AConsentedCaller_CannotAddAScopeTheyLack_ToTheRoleTheyCameInWith()
    {
        var (sut, inner) = Build(Consented(), WithCustomSupport);

        await RefusedAsync(inner, () => sut.SetTeamCustomRolesAsync(Team,
            [new TenantRoleDefinition("Helpdesk", [.. SupportScopes, RecordRead]), new TenantRoleDefinition(Reader, [RecordRead])]), RecordRead);
    }

    /// <summary>A new name is a new role: what another one already carries does not count for it.</summary>
    [Fact]
    public async Task BelowAdministrator_ANewRoleWithAScopeTheyLack_IsRefused()
    {
        var (sut, inner) = Build(MemberMadeByThem(), WithCustomSupport);

        await RefusedAsync(inner, () => sut.SetTeamCustomRolesAsync(Team, [.. WithCustomSupport.CustomRoles, new TenantRoleDefinition("Copy", [RecordRead])]), RecordRead);
    }

    [Fact]
    public async Task BelowAdministrator_ScopesARoleAlreadyHas_MayStay_AndTheirOwnMayBeAdded()
    {
        var (sut, inner) = Build(Consented(), WithCustomSupport);
        TenantRoleDefinition[] changed = [new TenantRoleDefinition(Reader, [RecordRead, TeamScopes.Manage], "Described"), new TenantRoleDefinition("Keys", [ApiKeyScopes.Manage])];

        await sut.SetTeamCustomRolesAsync(Team, changed);

        await inner.Received(1).SetTeamCustomRolesAsync(Team, changed);
    }

    [Fact]
    public async Task AnAdministrator_MayPutAnyScopeInARole()
    {
        var (sut, inner) = Build(Administrator(), WithCustomSupport);

        await sut.SetTeamCustomRolesAsync(Team, [new TenantRoleDefinition("Helpdesk", [.. SupportScopes, RecordRead])]);

        await inner.ReceivedWithAnyArgs(1).SetTeamCustomRolesAsync(default, default);
    }
}
