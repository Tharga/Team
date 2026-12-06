using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Tharga.Team;
using Tharga.Team.Blazor.Framework;
using Tharga.Team.Service;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// An assigned system role on the holder's claims (Tharga/Team#607): added as the role itself, so its system scopes and consent follow; never to an
/// API key; never taking away a role the identity provider or the enricher grants; and gone again at the next refresh once revoked, with or without a
/// team selected.
/// </summary>
public class SystemRoleAssignmentClaimsTests
{
    private const string TeamKey = "team-1";
    private const string UserKey = "user-1";
    private const string Developer = "Developer";
    private const string Support = "Support";
    private const string Ops = "Ops";

    private readonly MemoryAssignments _store = new();
    private readonly Mock<IUserService> _users = new();
    private readonly Mock<ITeamService> _teams = new();
    private readonly Mock<IHttpContextAccessor> _http = new();
    private readonly SystemRoleRegistry _roles = new();
    private bool _consents;

    public SystemRoleAssignmentClaimsTests()
    {
        _roles.Map(Developer, "system:a", "system:b");
        _roles.Map(Support, "system:c");
        _roles.Map(Ops, "system:a");

        var user = Mock.Of<IUser>(u => u.Key == UserKey);
        _users.Setup(x => x.GetCurrentUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        _users.Setup(x => x.GetCurrentUserAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<bool>())).ReturnsAsync(user);

        _teams.Setup(x => x.GetTeamMemberAsync(TeamKey, UserKey)).ReturnsAsync((ITeamMember)null);
        _teams.Setup(x => x.GetConsentedTeamsAsync(It.IsAny<string[]>()))
            .Returns((string[] roles) => _consents && roles.Contains(Developer) ? Teams(new ConsentedTeam(TeamKey)) : Teams());

        NoTeamSelected();
    }

    private sealed record ConsentedTeam(string Key) : ITeam
    {
        public string Name => Key;
        public string Icon => null;
        public AccessLevel? ConsentAccessLevel => AccessLevel.Viewer;
        public string[] ConsentedRoles => [Developer];
    }

    private static async IAsyncEnumerable<ITeam> Teams(params ITeam[] teams)
    {
        foreach (var team in teams) yield return team;
        await Task.CompletedTask;
    }

    private AssignedSystemRoles Assigned(bool on = true) => new(on ? _store : null, _users.Object, _roles);

    private TeamMembershipClaimsBuilder Builder() => new(_teams.Object, _users.Object, Options.Create(new ThargaBlazorOptions()), new ScopeRegistry());

    private TeamServerClaimsTransformation Transformation(bool on = true, ITeamClaimsEnricher enricher = null)
        => new(_http.Object, Builder(), _roles, enricher, Assigned(on));

    private TeamClaimRevalidator Revalidator(bool on = true) => new(Builder(), _roles, assignedRoles: Assigned(on));

    private void NoTeamSelected() => Cookie(null);

    private void TeamSelected() => Cookie(TeamKey);

    private void Cookie(string teamKey)
    {
        var cookies = new Mock<IRequestCookieCollection>();
        cookies.Setup(c => c.TryGetValue("selected_team_id", out teamKey)).Returns(teamKey != null);
        var request = new Mock<HttpRequest>();
        request.Setup(r => r.Cookies).Returns(cookies.Object);
        var context = new Mock<HttpContext>();
        context.Setup(c => c.Request).Returns(request.Object);
        _http.Setup(a => a.HttpContext).Returns(context.Object);
    }

    private static ClaimsPrincipal SignedIn(params Claim[] extra)
        => new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "alice"), .. extra], "Test"));

    private Task Assign(string role) => _store.AddAsync(new SystemRoleAssignment { UserKey = UserKey, RoleName = role });

    private Task Revoke(string role) => _store.RemoveAsync(UserKey, role);

    private static bool HasRole(ClaimsPrincipal principal, string role) => principal.HasClaim(ClaimTypes.Role, role);

    private static string[] SystemScopes(ClaimsPrincipal principal) => [.. principal.FindAll(TeamClaimTypes.SystemScope).Select(c => c.Value).Order()];

    private static bool Marked(ClaimsPrincipal principal, string role) => principal.HasClaim(AssignedSystemRoles.ClaimType, role);

    // ---- An HTTP request ----

    [Fact]
    public async Task AnAssignedRole_BringsItsSystemScopes_WithoutAnEnricher()
    {
        await Assign(Developer);

        var user = await Transformation().TransformAsync(SignedIn());

        Assert.True(HasRole(user, Developer));
        Assert.True(Marked(user, Developer));
        Assert.Equal(["system:a", "system:b"], SystemScopes(user));
    }

    [Fact]
    public async Task AnAssignedRole_OpensTheTeamsThatConsentedToIt()
    {
        _consents = true;
        await Assign(Developer);
        TeamSelected();

        var user = await Transformation().TransformAsync(SignedIn());

        Assert.True(user.HasClaim(TeamClaimTypes.TeamKey, TeamKey));
        Assert.Equal(nameof(AccessLevel.Viewer), user.FindFirst(TeamClaimTypes.AccessLevel)?.Value);
    }

    /// <summary>A role held already is not the assignment's to take away later, so it is not marked as the assignment's.</summary>
    [Fact]
    public async Task ARoleTheCallerAlreadyHolds_IsNotMarked()
    {
        await Assign(Developer);

        var user = await Transformation().TransformAsync(SignedIn(new Claim(ClaimTypes.Role, Developer)));

        Assert.Single(user.FindAll(ClaimTypes.Role), c => c.Value == Developer);
        Assert.False(Marked(user, Developer));
    }

    [Fact]
    public async Task TheEnricherRunsFirst_SoARoleItGrantsIsNotMarked()
    {
        await Assign(Developer);
        var enricher = new Mock<ITeamClaimsEnricher>();
        enricher.Setup(x => x.EnrichAsync(It.IsAny<ClaimsIdentity>()))
            .Callback<ClaimsIdentity>(identity => identity.AddClaim(new Claim(ClaimTypes.Role, Developer)))
            .Returns(Task.CompletedTask);

        var user = await Transformation(enricher: enricher.Object).TransformAsync(SignedIn());

        Assert.True(HasRole(user, Developer));
        Assert.False(Marked(user, Developer));
    }

    [Fact]
    public async Task ARoleTheHostNoLongerDefines_GrantsNothing()
    {
        await Assign("Retired");

        var user = await Transformation().TransformAsync(SignedIn());

        Assert.False(HasRole(user, "Retired"));
        Assert.Empty(SystemScopes(user));
    }

    /// <summary>An API key with an owner resolves to its owner's record (Tharga/Team#547); the owner's roles are the owner's, not the key's.</summary>
    [Fact]
    public async Task AnApiKey_NeverGainsItsOwnersRoles()
    {
        await Assign(Developer);

        var key = await Transformation().TransformAsync(SignedIn(new Claim(TeamClaimTypes.ApiKeyId, "key-1")));

        Assert.False(HasRole(key, Developer));
        Assert.Empty(SystemScopes(key));
        Assert.Equal(0, _store.Reads);
    }

    [Fact]
    public async Task SwitchedOff_NothingIsRead()
    {
        await Assign(Developer);

        var user = await Transformation(on: false).TransformAsync(SignedIn());

        Assert.False(HasRole(user, Developer));
        Assert.Equal(0, _store.Reads);
    }

    // ---- Transport (Tharga/Team#595) ----

    /// <summary>Carried, an assigned role would come back unmarked on the rebuild, and a revoke could then never take it away from that circuit.</summary>
    [Fact]
    public async Task Transport_LeavesAssignedRolesOut_AndTheRebuildReadsThemAgain()
    {
        await Assign(Developer);
        var user = await Transformation().TransformAsync(SignedIn(new Claim(ClaimTypes.Role, Support)));

        var transported = TeamClaims.ForTransport(user).ToArray();
        Assert.DoesNotContain(transported, c => c.Type == ClaimTypes.Role && c.Value == Developer);
        Assert.DoesNotContain(transported, c => c.Type == AssignedSystemRoles.ClaimType);
        Assert.Contains(transported, c => c.Type == ClaimTypes.Role && c.Value == Support);

        var services = new ServiceCollection()
            .AddSingleton(Builder())
            .AddSingleton<ISystemRoleRegistry>(_roles)
            .AddSingleton(Assigned())
            .BuildServiceProvider();
        var arriving = new ClaimsPrincipal(new ClaimsIdentity(transported, "Test"));

        var rebuilt = await TransportedClaims.RebuildAsync(arriving, services);
        Assert.True(Marked(rebuilt, Developer));
        Assert.Equal(["system:a", "system:b", "system:c"], SystemScopes(rebuilt));

        await Revoke(Developer);
        var afterRevoke = await TransportedClaims.RebuildAsync(new ClaimsPrincipal(new ClaimsIdentity(transported, "Test")), services);
        Assert.False(HasRole(afterRevoke, Developer));
        Assert.Equal(["system:c"], SystemScopes(afterRevoke));
    }

    // ---- The circuit's refresh ----

    [Fact]
    public async Task ARevoke_TakesTheRoleAndItsScopesAway_WithNoTeamSelected()
    {
        await Assign(Developer);
        var user = await Transformation().TransformAsync(SignedIn());
        await Revoke(Developer);

        var refreshed = await Revalidator().TryRefreshAsync(user);

        Assert.NotNull(refreshed);
        Assert.False(HasRole(refreshed, Developer));
        Assert.False(Marked(refreshed, Developer));
        Assert.Empty(SystemScopes(refreshed));
        Assert.Equal("alice", refreshed.FindFirst(ClaimTypes.NameIdentifier)?.Value);
    }

    [Fact]
    public async Task AnAssignmentMadeSince_IsAdded()
    {
        var user = await Transformation().TransformAsync(SignedIn());
        await Assign(Support);

        var refreshed = await Revalidator().TryRefreshAsync(user);

        Assert.True(HasRole(refreshed, Support));
        Assert.True(Marked(refreshed, Support));
        Assert.Equal(["system:c"], SystemScopes(refreshed));
    }

    [Fact]
    public async Task NothingChanged_NothingIsReplaced()
    {
        await Assign(Developer);
        var user = await Transformation().TransformAsync(SignedIn());

        Assert.Null(await Revalidator().TryRefreshAsync(user));
    }

    /// <summary>Either source grants the role, so revoking the assignment leaves the identity provider's grant, and its scopes, in place.</summary>
    [Fact]
    public async Task ARoleTheIdentityProviderGrants_StaysWhenTheAssignmentIsRevoked()
    {
        await Assign(Developer);
        var user = await Transformation().TransformAsync(SignedIn(new Claim(ClaimTypes.Role, Developer)));
        await Revoke(Developer);

        Assert.Null(await Revalidator().TryRefreshAsync(user));
        Assert.True(HasRole(user, Developer));
        Assert.Equal(["system:a", "system:b"], SystemScopes(user));
    }

    [Fact]
    public async Task AScopeAnotherRoleStillGrants_Stays()
    {
        await Assign(Developer);
        var user = await Transformation().TransformAsync(SignedIn(new Claim(ClaimTypes.Role, Ops)));
        await Revoke(Developer);

        var refreshed = await Revalidator().TryRefreshAsync(user);

        Assert.Equal(["system:a"], SystemScopes(refreshed));
    }

    [Fact]
    public async Task ASystemScopeTheEnricherAddedItself_Stays()
    {
        await Assign(Developer);
        var user = await Transformation().TransformAsync(SignedIn(new Claim(TeamClaimTypes.SystemScope, "system:own")));
        await Revoke(Developer);

        var refreshed = await Revalidator().TryRefreshAsync(user);

        Assert.Equal(["system:own"], SystemScopes(refreshed));
    }

    [Fact]
    public async Task ARevokedConsentRole_TakesTheConsentedTeamAway()
    {
        _consents = true;
        await Assign(Developer);
        TeamSelected();
        var user = await Transformation().TransformAsync(SignedIn());
        Assert.True(user.HasClaim(TeamClaimTypes.TeamKey, TeamKey));
        await Revoke(Developer);

        var refreshed = await Revalidator().TryRefreshAsync(user);

        Assert.NotNull(refreshed);
        Assert.False(refreshed.HasClaim(TeamClaimTypes.TeamKey, TeamKey));
        Assert.False(HasRole(refreshed, Developer));
    }

    [Fact]
    public async Task SwitchedOff_WithNoTeamSelected_TheRefreshDoesNothing()
    {
        var user = await Transformation(on: false).TransformAsync(SignedIn());
        await Assign(Developer);

        Assert.Null(await Revalidator(on: false).TryRefreshAsync(user));
        Assert.Equal(0, _store.Reads);
    }

    /// <summary>The service announces a change for the person; their live circuit takes the role away at once, team or no team.</summary>
    [Fact]
    public async Task ANoticeForThePerson_TakesARevokedRoleAwayFromTheirCircuitAtOnce()
    {
        await Assign(Developer);
        var user = await Transformation().TransformAsync(SignedIn());

        var services = new ServiceCollection();
        services.AddSingleton(_users.Object);
        services.AddSingleton(Revalidator());
        var notifier = new TeamEntryCache(TimeProvider.System);
        var provider = new TeamRevalidatingAuthenticationStateProvider(NullLoggerFactory.Instance,
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), Options.Create(new ThargaBlazorOptions()), notifier);
        provider.SetAuthenticationState(Task.FromResult(new AuthenticationState(user)));

        await Revoke(Developer);
        notifier.Notify(new TeamEntryInvalidatedEventArgs { UserKey = UserKey });

        var now = (await provider.GetAuthenticationStateAsync()).User;
        Assert.False(HasRole(now, Developer));
        Assert.Empty(SystemScopes(now));
    }

    // ---- Wiring ----

    [Fact]
    public async Task SwitchedOnWithoutAStore_StartupSaysSo()
    {
        var services = new ServiceCollection();
        services.AddScoped<ISystemRoleAssignmentService>(_ => Mock.Of<ISystemRoleAssignmentService>());
        await using var provider = services.BuildServiceProvider();

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => new SystemRoleAssignmentWiringCheck(provider).StartAsync(CancellationToken.None));

        Assert.Contains(nameof(ISystemRoleAssignmentStore), ex.Message);
    }

    [Fact]
    public async Task SwitchedOff_OrWithAStore_StartupIsQuiet()
    {
        await using var off = new ServiceCollection().BuildServiceProvider();
        await new SystemRoleAssignmentWiringCheck(off).StartAsync(CancellationToken.None);

        var services = new ServiceCollection();
        services.AddScoped<ISystemRoleAssignmentService>(_ => Mock.Of<ISystemRoleAssignmentService>());
        services.AddScoped<ISystemRoleAssignmentStore>(_ => new MemoryAssignments());
        await using var on = services.BuildServiceProvider();
        await new SystemRoleAssignmentWiringCheck(on).StartAsync(CancellationToken.None);
    }

    [Fact]
    public void AddThargaTeam_RegistersAssignments_OnlyWhenSwitchedOn()
    {
        Assert.DoesNotContain(Registered(o => { }), x => x.ServiceType == typeof(ISystemRoleAssignmentService));
        Assert.Contains(Registered(o => o.EnableSystemRoleAssignments = true), x => x.ServiceType == typeof(ISystemRoleAssignmentService));
    }

    private static IServiceCollection Registered(Action<ThargaTeamOptions> configure)
    {
        var builder = WebApplication.CreateBuilder();
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("""
            { "AzureAd": { "Authority": "https://test.ciamlogin.com/test", "ClientId": "test-client-id", "TenantId": "test-tenant-id", "CallbackPath": "/signin-oidc" } }
            """));
        builder.Configuration.AddJsonStream(stream);
        builder.AddThargaTeam(configure);
        return builder.Services;
    }

    private sealed class MemoryAssignments : ISystemRoleAssignmentStore
    {
        private readonly List<SystemRoleAssignment> _all = [];

        public int Reads { get; private set; }

        public Task<IReadOnlyList<string>> GetRolesAsync(string userKey, CancellationToken cancellationToken = default)
        {
            Reads++;
            return Task.FromResult<IReadOnlyList<string>>([.. _all.Where(x => x.UserKey == userKey).Select(x => x.RoleName)]);
        }

        public Task<IReadOnlyList<SystemRoleAssignment>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<SystemRoleAssignment>>([.. _all]);

        public Task<bool> AddAsync(SystemRoleAssignment assignment, CancellationToken cancellationToken = default)
        {
            if (_all.Any(x => x.UserKey == assignment.UserKey && x.RoleName == assignment.RoleName)) return Task.FromResult(false);
            _all.Add(assignment);
            return Task.FromResult(true);
        }

        public Task<bool> RemoveAsync(string userKey, string roleName, CancellationToken cancellationToken = default)
            => Task.FromResult(_all.RemoveAll(x => x.UserKey == userKey && x.RoleName == roleName) > 0);

        public Task RemoveForUserAsync(string userKey, CancellationToken cancellationToken = default)
        {
            _all.RemoveAll(x => x.UserKey == userKey);
            return Task.CompletedTask;
        }
    }
}
