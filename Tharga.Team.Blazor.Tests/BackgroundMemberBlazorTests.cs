using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Tharga.Team.Blazor.Framework;
using Tharga.Team.Service;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// Background work running as a member (Tharga/Team#655) in a Blazor host: registered by <c>AddThargaTeamBlazor</c>, holding the claims a request in that team would, and never
/// reaching somebody's page, a visitor's included.
/// </summary>
public sealed class BackgroundMemberBlazorTests : IDisposable
{
    private const string Read = "data:read";
    private const string Write = "data:write";

    // Unique per test, since resolved members are remembered for the whole process.
    private readonly string _teamKey = $"team-a-{Guid.NewGuid():N}";
    private readonly string _otherTeam = $"team-b-{Guid.NewGuid():N}";
    private readonly string _userKey = $"user-{Guid.NewGuid():N}";
    private readonly ServiceProvider _provider;
    private readonly IServiceScope _scope;

    public BackgroundMemberBlazorTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<AuthenticationStateProvider, ServerAuthenticationStateProvider>();
        services.AddThargaScopes(scopes =>
        {
            scopes.Register(Read, AccessLevel.Viewer);
            scopes.Register(Write, AccessLevel.Administrator);
        });
        services.AddThargaTeamBlazor(o =>
        {
            o.SkipAuthStateDecoration = true;
            o.RegisterTeamService<Teams, Users>();
        });

        _provider = services.BuildServiceProvider();
        _scope = _provider.CreateScope();
    }

    public void Dispose()
    {
        _scope.Dispose();
        _provider.Dispose();
    }

    private T Get<T>() => _scope.ServiceProvider.GetRequiredService<T>();

    private Task AsMember(Func<Task> work) => Get<IBackgroundMemberScope>().RunAsAsync(_teamKey, _userKey, work);

    private BlazorTeamPrincipalAccessor Accessor(AuthenticationStateProvider state) => new(Get<IHttpContextAccessor>(), state);

    [Fact]
    public async Task TheBlazorHostsAccessor_AnswersWithTheMember_InsideTheScopeOnly()
    {
        var accessor = Get<ITeamPrincipalAccessor>();
        Assert.IsType<BlazorTeamPrincipalAccessor>(accessor);
        Assert.Null(await accessor.GetCurrentAsync());

        await AsMember(async () => Assert.True(TeamScopePolicy.HasDirectTeamScope(await accessor.GetCurrentAsync(), Write, _teamKey)));

        Assert.Null(await accessor.GetCurrentAsync());
    }

    /// <summary>The claims a signed-in request in the team is issued, so nothing that reads them can tell the member's own call from work done for them.</summary>
    [Fact]
    public async Task TheMembersTeamClaims_AreTheOnesARequestInTheTeamIsIssued()
    {
        var signedIn = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "sub-" + _userKey)], "Cookies"));
        var issued = await Get<TeamMembershipClaimsBuilder>().BuildAsync(signedIn, _teamKey);

        await AsMember(async () =>
        {
            var background = await Get<ITeamPrincipalAccessor>().GetCurrentAsync();
            string[] identity = [ClaimTypes.NameIdentifier, ClaimTypes.Name, ClaimTypes.Email];

            Assert.NotEmpty(issued);
            Assert.Equal(
                issued.Select(c => (c.Type, c.Value)).Order(),
                background.Claims.Where(c => !identity.Contains(c.Type)).Select(c => (c.Type, c.Value)).Order());
        });
    }

    [Fact]
    public async Task InSomebodysCircuit_TheyAreTheCaller()
    {
        var carl = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Carl")], "Cookies"));

        await AsMember(async () => Assert.Same(carl, await Accessor(new FixedState(carl)).GetCurrentAsync()));
    }

    /// <summary>Work that raises an event a page listens to runs that page's handler on its own flow. A visitor's page must refuse as it did, not act as the member.</summary>
    [Fact]
    public async Task InAnAnonymousVisitorsCircuit_NobodyIsTheCaller()
    {
        var visitor = new ClaimsPrincipal(new ClaimsIdentity());

        await AsMember(async () =>
        {
            var caller = await Accessor(new FixedState(visitor)).GetCurrentAsync();

            Assert.Same(visitor, caller);
            Assert.False(TeamScopePolicy.HasTeamScope(caller, Read, _teamKey));
        });
    }

    [Fact]
    public async Task AskedAboutAnotherTeam_TheMemberHoldsNothing_EvenWhereTheyBelong()
    {
        await AsMember(async () =>
        {
            var caller = await Get<ITeamPrincipalAccessor>().GetCurrentAsync();

            Assert.True(await Get<ITeamGrantService>().HasTeamScopeAsync(caller, Read, _teamKey, TestContext.Current.CancellationToken));
            Assert.False(await Get<ITeamGrantService>().HasTeamScopeAsync(caller, Read, _otherTeam, TestContext.Current.CancellationToken));
        });
    }

    /// <summary>The gated user service reads no user without <c>users:manage</c>, which nobody holds before the work has a caller. The member must be read past it.</summary>
    [Fact]
    public async Task TheMemberIsRead_AlthoughReadingAUserIsGated()
    {
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Get<IUserService>().GetUserByKeyAsync(_userKey));

        await AsMember(async () =>
        {
            Assert.Equal(_userKey, (await Get<IUserService>().GetCurrentUserAsync()).Key);
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Get<IUserService>().GetUserByKeyAsync(_userKey));
        });
    }

    [Fact]
    public void TheHostsOwnImplementation_IsKept()
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => Mock.Of<IBackgroundMemberScope>());
        services.AddThargaTeamBlazor(o =>
        {
            o.SkipAuthStateDecoration = true;
            o.RegisterTeamService<Teams, Users>();
        });

        Assert.Single(services, d => d.ServiceType == typeof(IBackgroundMemberScope));
    }

    private sealed record Person : IUser
    {
        public string Key { get; init; }
        public string Identity { get; init; }
        public string Name => "Anna Lind";
        public string EMail => "anna@example.com";
    }

    private sealed record Member : ITeamMember
    {
        public string Key { get; init; }
        public string Name { get; init; }
        public Invitation Invitation { get; init; }
        public DateTime? LastSeen { get; init; }
        public MembershipState? State => MembershipState.Member;
        public AccessLevel? AccessLevel => Tharga.Team.AccessLevel.Administrator;
        public string[] TenantRoles => [];
        public string[] ScopeOverrides => [];
    }

    private sealed class Users(AuthenticationStateProvider state) : UserServiceBase(state)
    {
        protected override TimeSpan? LastSeenStampInterval => null;

        protected override Task<IUser> GetUserAsync(ClaimsPrincipal claimsPrincipal) => GetUserByKeyAsync(ResolveUserIdentity(claimsPrincipal)["sub-".Length..]);

        protected override IAsyncEnumerable<IUser> GetAllAsync() => AsyncEnumerable.Empty<IUser>();

        public override Task<IUser> GetUserByKeyAsync(string userKey) => Task.FromResult<IUser>(new Person { Key = userKey, Identity = "sub-" + userKey });
    }

    private sealed class Teams(IUserService userService) : TeamServiceBase(userService)
    {
        protected override Task<ITeamMember> GetTeamMembersAsync(string teamKey, string userKey) => Task.FromResult<ITeamMember>(new Member { Key = userKey });
        protected override IAsyncEnumerable<ITeam> GetTeamsAsync(IUser user) => throw new NotSupportedException();
        protected override Task<ITeam> GetTeamAsync(string teamKey) => Task.FromResult<ITeam>(null);
        protected override Task<ITeam> CreateTeamAsync(string teamKey, string name, IUser user, string displayName = null) => throw new NotSupportedException();
        protected override Task SetTeamNameAsync(string teamKey, string name) => throw new NotSupportedException();
        protected override Task DeleteTeamAsync(string teamKey) => throw new NotSupportedException();
        protected override Task AddTeamMemberAsync(string teamKey, InviteUserModel model) => throw new NotSupportedException();
        protected override Task RemoveTeamMemberAsync(string teamKey, string userKey) => throw new NotSupportedException();
        protected override Task<ITeam> SetTeamMemberInvitationResponseAsync(string teamKey, string userKey, string inviteKey, bool accept) => throw new NotSupportedException();
        protected override Task SetTeamMemberLastSeenAsync(string teamKey, string userKey) => throw new NotSupportedException();
        protected override Task SetTeamMemberRoleAsync(string teamKey, string userKey, AccessLevel accessLevel) => throw new NotSupportedException();
        protected override Task SetTeamMemberTenantRolesAsync(string teamKey, string userKey, string[] tenantRoles) => throw new NotSupportedException();
        protected override Task SetTeamMemberScopeOverridesAsync(string teamKey, string userKey, string[] scopeOverrides) => throw new NotSupportedException();
        protected override Task SetTeamMemberNameAsync(string teamKey, string userKey, string name) => throw new NotSupportedException();
        protected override Task SetTeamConsentInternalAsync(string teamKey, string[] consentedRoles, AccessLevel? accessLevel) => throw new NotSupportedException();
        protected override IAsyncEnumerable<ITeam> GetConsentedTeamsInternalAsync(string[] userRoles) => AsyncEnumerable.Empty<ITeam>();
        protected override Task SetTeamCustomRolesInternalAsync(string teamKey, IReadOnlyList<TenantRoleDefinition> customRoles) => throw new NotSupportedException();
    }

    private sealed class FixedState(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(user));
    }
}
