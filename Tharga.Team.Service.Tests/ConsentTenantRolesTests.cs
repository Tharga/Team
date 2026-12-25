using System.Security.Claims;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// A consent can carry tenant roles besides its level (Tharga/Team#673). What it grants is one rule, so each case is asked
/// both for a person holding a consented role and for a system key naming the team.
/// </summary>
public class ConsentTenantRolesTests
{
    private const string TeamKey = "team-1";
    private const string Developer = "Developer";
    private const string Support = "Support";
    private const string Reader = "Reader";
    private const string RecordRead = "record:read";
    private const string RecordWrite = "record:write";

    private static readonly string[] SupportScopes = [ApiKeyScopes.Manage, TeamScopes.MemberManage, TeamScopes.Manage];

    public enum CallerKind
    {
        Person,
        SystemKey
    }

    public static TheoryData<CallerKind> Callers => [CallerKind.Person, CallerKind.SystemKey];

    /// <summary><see cref="Support"/> is registered in code, <see cref="Reader"/> is a custom role of the team's own.</summary>
    private static async Task<TeamContext> ResolveAsync(CallerKind kind, TestTeam team)
    {
        var scopes = new ScopeRegistry();
        scopes.Register(RecordRead, AccessLevel.Viewer);
        scopes.Register(RecordWrite, AccessLevel.User);
        foreach (var scope in SupportScopes) scopes.Register(scope, AccessLevel.Administrator);

        var roles = new TenantRoleRegistry();
        roles.Register(Support, SupportScopes);
        scopes.SetRoleRegistry(roles);

        team = team with { Key = TeamKey, CustomRoles = team.CustomRoles ?? [new TenantRoleDefinition(Reader, [RecordRead])] };
        var teamService = Substitute.For<ITeamService>();
        teamService.GetTeamMemberAsync(TeamKey, Arg.Any<string>()).Returns((ITeamMember)null);
        teamService.GetConsentedTeamsAsync(Arg.Any<string[]>()).Returns(new ITeam[] { team }.ToAsyncEnumerable());
        teamService.GetTeamByKeyAsync(TeamKey).Returns(team);
        teamService.GetTeamCustomRolesAsync(TeamKey).Returns(team.CustomRoles);

        Claim[] claims = kind == CallerKind.Person
            ? [new Claim(ClaimTypes.NameIdentifier, "dev"), new Claim(ClaimTypes.Role, Developer)]
            : [new Claim(TeamClaimTypes.IsSystemKey, "true")];

        return await new TeamContextResolver(teamService, scopes, new TenantRoleService(teamService, scopes, roles))
            .ResolveAsync(new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")), TeamKey);
    }

    private static TestTeam Consenting(AccessLevel? level, params string[] tenantRoles)
        => new() { ConsentedRoles = [Developer], ConsentAccessLevel = level, ConsentedTenantRoles = tenantRoles };

    private static string[] Sorted(TeamContext context) => [.. context.Scopes.Order(StringComparer.Ordinal)];

    /// <summary>The least-privilege case the feature is for: configuration, members and keys, and none of the content.</summary>
    [Theory, MemberData(nameof(Callers))]
    public async Task Custom_WithARole_GrantsExactlyThatRolesScopes(CallerKind caller)
    {
        var context = await ResolveAsync(caller, Consenting(AccessLevel.Custom, Support));

        Assert.Equal(SupportScopes.Order(StringComparer.Ordinal), Sorted(context));
        Assert.Equal(AccessLevel.Custom, context.AccessLevel);
        Assert.Null(context.MemberKey);
    }

    [Theory, MemberData(nameof(Callers))]
    public async Task ALevel_WithARole_GrantsBoth(CallerKind caller)
    {
        var context = await ResolveAsync(caller, Consenting(AccessLevel.Viewer, Support));

        Assert.Equal(SupportScopes.Append(RecordRead).Order(StringComparer.Ordinal), Sorted(context));
    }

    [Theory, MemberData(nameof(Callers))]
    public async Task ATeamsOwnCustomRole_Counts(CallerKind caller)
    {
        var context = await ResolveAsync(caller, Consenting(AccessLevel.Custom, Reader));

        Assert.Equal([RecordRead], Sorted(context));
    }

    [Theory, MemberData(nameof(Callers))]
    public async Task ARoleThatNoLongerExists_GrantsNothing(CallerKind caller)
    {
        var context = await ResolveAsync(caller, Consenting(AccessLevel.Custom, "Gone"));

        Assert.False(context.IsRefused);
        Assert.Empty(context.Scopes);
    }

    /// <summary>A team that never stored the field, and one that stored it empty, get the level's scopes and nothing else.</summary>
    [Theory]
    [InlineData(CallerKind.Person, true)]
    [InlineData(CallerKind.Person, false)]
    [InlineData(CallerKind.SystemKey, true)]
    [InlineData(CallerKind.SystemKey, false)]
    public async Task WithoutTenantRoles_TheLevelIsTheWholeGrant(CallerKind caller, bool stored)
    {
        var context = await ResolveAsync(caller, Consenting(AccessLevel.User) with { ConsentedTenantRoles = stored ? [] : null });

        Assert.Equal([RecordRead, RecordWrite], Sorted(context));
    }

    /// <summary>Tenant roles let nobody in by themselves: they say what is granted, the consented roles say to whom.</summary>
    [Theory, MemberData(nameof(Callers))]
    public async Task TenantRolesWithoutConsentedRoles_LetNobodyIn(CallerKind caller)
    {
        var context = await ResolveAsync(caller, Consenting(AccessLevel.Custom, Support) with { ConsentedRoles = [] });

        Assert.True(context.IsRefused);
    }

    [Theory, MemberData(nameof(Callers))]
    public async Task ATemporaryConsent_ReplacesTheRoles_AndTheyAreBackAfterIt(CallerKind caller)
    {
        TestTeam Until(DateTime expiresAt) => Consenting(AccessLevel.Viewer) with
        {
            ConsentedTenantRoles = null,
            TemporaryConsent = new TemporaryConsent
            {
                ExpiresAt = expiresAt,
                PreviousConsentedRoles = [Developer],
                PreviousConsentAccessLevel = AccessLevel.Custom,
                PreviousConsentedTenantRoles = [Support]
            }
        };

        Assert.Equal([RecordRead], Sorted(await ResolveAsync(caller, Until(DateTime.UtcNow.AddHours(1)))));
        Assert.Equal(SupportScopes.Order(StringComparer.Ordinal), Sorted(await ResolveAsync(caller, Until(DateTime.UtcNow.AddHours(-1)))));
    }

    // --- the consent in force ---

    [Fact]
    public void Resolve_IsNeverNull_AboutTenantRoles()
    {
        Assert.Empty(TeamConsent.Resolve(null, DateTime.UtcNow).TenantRoles);
        Assert.Empty(TeamConsent.Resolve(new TestTeam(), DateTime.UtcNow).TenantRoles);
        Assert.Empty(new ConsentInForce([Developer], AccessLevel.Viewer, null).TenantRoles);
    }

    [Fact]
    public void ATeamSummary_CarriesThem()
        => Assert.Equal([Support], TeamConsent.Resolve(TeamSummary.Of(Consenting(AccessLevel.Custom, Support)), DateTime.UtcNow).TenantRoles);

    // --- what approving a request records ---

    private static readonly TeamAccessRequest Request = new()
    {
        Id = "r1", RequesterKey = "dev", AccessLevel = AccessLevel.Viewer, Duration = TimeSpan.FromHours(1), RequestedAt = DateTime.UtcNow
    };

    [Fact]
    public void Approving_RemembersTheRoles()
    {
        var (_, temporary) = TeamAccessApproval.Plan(Consenting(AccessLevel.Custom, Support), Request, DateTime.UtcNow);

        Assert.Equal([Support], temporary.PreviousConsentedTenantRoles);
    }

    [Fact]
    public void ApprovingDuringARunningWindow_StillRemembersTheTeamsOwnRoles()
    {
        var team = Consenting(AccessLevel.User) with
        {
            TemporaryConsent = new TemporaryConsent { ExpiresAt = DateTime.UtcNow.AddHours(1), PreviousConsentedRoles = [Developer], PreviousConsentedTenantRoles = [Support] }
        };

        var (_, temporary) = TeamAccessApproval.Plan(team, Request, DateTime.UtcNow);

        Assert.Equal([Support], temporary.PreviousConsentedTenantRoles);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WithNoRolesBefore_NothingIsRemembered(bool hadConsent)
    {
        var (_, temporary) = TeamAccessApproval.Plan(hadConsent ? Consenting(AccessLevel.User) : new TestTeam(), Request, DateTime.UtcNow);

        Assert.Null(temporary.PreviousConsentedTenantRoles);
    }

    // --- setting it, at the service every store derives from ---

    private static TestTeamService Service(bool storeKnowsTenantRoles = true)
    {
        var service = new TestTeamService(Substitute.For<IUserService>()) { SimulateNoConsentTenantRolesHook = !storeKnowsTenantRoles };
        service.AddTeam(TeamKey, "Team");
        return service;
    }

    [Fact]
    public async Task Setting_StoresTheRolesOnce_AndTellsTheListeners()
    {
        var service = Service();
        var raised = 0;
        service.TeamsListChangedEvent += (_, _) => raised++;

        await service.SetTeamConsentAsync(TeamKey, [Developer], AccessLevel.Custom, [Support, Support]);

        Assert.Equal([Support], service.Team(TeamKey).ConsentedTenantRoles);
        Assert.Equal(AccessLevel.Custom, service.Team(TeamKey).ConsentAccessLevel);
        Assert.Equal(1, raised);
    }

    /// <summary>A caller written before tenant roles existed must not leave access behind that it does not know of.</summary>
    [Fact]
    public async Task Setting_WithoutTenantRoles_TakesThemAway()
    {
        var service = Service();
        await service.SetTeamConsentAsync(TeamKey, [Developer], AccessLevel.Custom, [Support]);

        await service.SetTeamConsentAsync(TeamKey, [Developer], AccessLevel.Viewer);

        Assert.Null(service.Team(TeamKey).ConsentedTenantRoles);
    }

    [Fact]
    public async Task TakingConsentAway_TakesTheRolesToo()
    {
        var service = Service();

        await service.SetTeamConsentAsync(TeamKey, [], null, [Support]);

        Assert.Null(service.Team(TeamKey).ConsentedTenantRoles);
    }

    /// <summary>Storing the level and dropping the roles would tell the team it consented to something it did not.</summary>
    [Fact]
    public async Task AStoreThatDoesNotKnowTenantRoles_RefusesThem_AndTakesTheRest()
    {
        var service = Service(storeKnowsTenantRoles: false);

        var ex = await Assert.ThrowsAsync<NotSupportedException>(() => service.SetTeamConsentAsync(TeamKey, [Developer], AccessLevel.Custom, [Support]));
        await service.SetTeamConsentAsync(TeamKey, [Developer], AccessLevel.Viewer, []);

        Assert.Contains("SetTeamConsentInternalAsync", ex.Message);
        Assert.Equal(AccessLevel.Viewer, service.Team(TeamKey).ConsentAccessLevel);
    }
}
