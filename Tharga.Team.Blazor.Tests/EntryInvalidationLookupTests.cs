using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Tharga.Team;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// A notice that someone's team entry answers were forgotten reaches every circuit on the instance. Only that person's circuits act on it, so the others
/// must find out it is not for them without looking anybody up (Tharga/Team#575). A notice for a whole team, or for everyone, is decided from the circuit's
/// own claims (Tharga/Team#568).
/// </summary>
/// <remarks>
/// Each circuit remembers its user's key with the principal it was looked up for. A notice for someone else is then answered from memory; a new principal,
/// or a lookup that found nobody, is looked up again. Teams and users are made up.
/// </remarks>
public class EntryInvalidationLookupTests
{
    private const string TeamKey = "acme";
    private const string UserKey = "user-1";
    private const string OtherUser = "user-2";

    private readonly CountingUserService _users = new(UserKey);
    private readonly CountingNotifier _notifier = new();
    private readonly TeamRevalidatingAuthenticationStateProvider _provider;
    private readonly List<ClaimsPrincipal> _changes = [];

    public EntryInvalidationLookupTests()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IUserService>(_users);
        services.AddSingleton(new TeamClaimRevalidator(Builder()));

        _provider = new TeamRevalidatingAuthenticationStateProvider(
            NullLoggerFactory.Instance,
            services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new ThargaBlazorOptions()),
            _notifier);

        _provider.AuthenticationStateChanged += async task => _changes.Add((await task).User);
    }

    /// <summary>A principal in the team with none of its claims yet, so a refresh issues them and the change is visible.</summary>
    private static ClaimsPrincipal Principal(string identity = "alice")
        => new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, identity), new Claim(Constants.TeamKeyCookie, TeamKey)], "Test"));

    private void SignIn(ClaimsPrincipal principal) => _provider.SetAuthenticationState(Task.FromResult(new AuthenticationState(principal)));

    private void Notify(string userKey) => _notifier.Notify(new TeamEntryInvalidatedEventArgs { UserKey = userKey });

    [Fact]
    public void NoticesForSomeoneElse_MakeOneLookup_NotOnePerNotice()
    {
        SignIn(Principal());

        for (var i = 0; i < 10; i++) Notify(OtherUser);

        Assert.Equal(1, _users.Lookups);
        Assert.Empty(_changes.Skip(1));
    }

    [Fact]
    public void ANoticeForTheCircuitsOwnUser_StillBringsItsClaimsUpToDate()
    {
        SignIn(Principal());

        Notify(UserKey);

        var refreshed = Assert.Single(_changes.Skip(1));
        Assert.Contains(refreshed.Claims, x => x.Type == TeamClaimTypes.TeamKey && x.Value == TeamKey);
    }

    /// <summary>The refresh is the same person with new team claims, so the circuit does not look them up again because the principal changed.</summary>
    [Fact]
    public void TheKey_SurvivesTheRefreshItCausedItself()
    {
        SignIn(Principal());
        Notify(UserKey);
        Assert.Single(_changes.Skip(1));

        for (var i = 0; i < 10; i++) Notify(OtherUser);

        Assert.Equal(1, _users.Lookups);
    }

    /// <summary>A remembered key belongs to the principal it was looked up for: a circuit handed another principal never answers from it.</summary>
    [Fact]
    public void ANewPrincipal_IsLookedUpAgain()
    {
        SignIn(Principal("alice"));
        Notify(OtherUser);
        Assert.Equal(1, _users.Lookups);

        _users.Key = OtherUser;
        SignIn(Principal("bob"));
        Notify(OtherUser);

        Assert.Equal(2, _users.Lookups);
        Assert.Contains(_changes.Last().Claims, x => x.Type == TeamClaimTypes.TeamKey);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALookupThatFoundNobody_OrFailed_IsTriedAgainOnTheNextNotice(bool fails)
    {
        SignIn(Principal());
        _users.Key = null;
        _users.Fails = fails;
        Notify(UserKey);
        Assert.Empty(_changes.Skip(1));

        _users.Key = UserKey;
        _users.Fails = false;
        Notify(UserKey);

        Assert.Equal(2, _users.Lookups);
        Assert.Single(_changes.Skip(1));
    }

    [Fact]
    public void ASignedOutCircuit_LooksNobodyUp()
    {
        SignIn(new ClaimsPrincipal(new ClaimsIdentity()));

        Notify(UserKey);
        Notify(OtherUser);

        Assert.Equal(0, _users.Lookups);
    }

    // ---- a whole team, or everyone (Tharga/Team#568): decided from the circuit's own claims, so nobody is looked up

    private void NotifyTeam(string teamKey) => _notifier.Notify(new TeamEntryInvalidatedEventArgs { UserKey = null, TeamKey = teamKey });

    private void NotifyEveryone() => _notifier.Notify(new TeamEntryInvalidatedEventArgs { UserKey = null });

    [Fact]
    public void ATeamNotice_RefreshesACircuitWorkingInThatTeam_WithNoLookup()
    {
        SignIn(Principal());

        NotifyTeam(TeamKey);

        var refreshed = Assert.Single(_changes.Skip(1));
        Assert.Contains(refreshed.Claims, x => x.Type == TeamClaimTypes.TeamKey && x.Value == TeamKey);
        Assert.Equal(0, _users.Lookups);
    }

    [Fact]
    public void ATeamNotice_ForAnotherTeam_LeavesTheCircuitAlone()
    {
        SignIn(Principal());

        NotifyTeam("globex");

        Assert.Empty(_changes.Skip(1));
        Assert.Equal(0, _users.Lookups);
    }

    [Fact]
    public void ANoticeForEveryone_RefreshesASignedInCircuit_WithNoLookup()
    {
        SignIn(Principal());

        NotifyEveryone();

        Assert.Single(_changes.Skip(1));
        Assert.Equal(0, _users.Lookups);
    }

    [Fact]
    public void ASignedOutCircuit_IgnoresTeamAndEveryoneNotices()
    {
        SignIn(new ClaimsPrincipal(new ClaimsIdentity()));

        NotifyTeam(TeamKey);
        NotifyEveryone();

        Assert.Empty(_changes.Skip(1));
        Assert.Equal(0, _users.Lookups);
    }

    private TeamMembershipClaimsBuilder Builder()
    {
        var teamService = new Mock<ITeamService>();
        teamService.Setup(x => x.GetTeamMemberAsync(TeamKey, It.IsAny<string>())).ReturnsAsync(new Member());
        teamService.Setup(x => x.GetConsentedTeamsAsync(It.IsAny<string[]>())).Returns(AsyncEnumerable.Empty<ITeam>());

        // The builder's own lookup is not the circuit's, so it has a user service of its own and is not counted.
        var userService = new Mock<IUserService>();
        userService.Setup(x => x.GetCurrentUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(Mock.Of<IUser>(u => u.Key == UserKey));
        userService.Setup(x => x.GetCurrentUserAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<bool>())).ReturnsAsync(Mock.Of<IUser>(u => u.Key == UserKey));

        var scopes = new Mock<IScopeRegistry>();
        scopes.Setup(x => x.GetEffectiveScopes(It.IsAny<AccessLevel>(), It.IsAny<IEnumerable<string>>(), It.IsAny<IEnumerable<string>>())).Returns(["orders:read"]);

        return new TeamMembershipClaimsBuilder(teamService.Object, userService.Object, Options.Create(new ThargaBlazorOptions()), scopes.Object);
    }

    private sealed record Member : ITeamMember
    {
        public string Key => "member-1";
        public string Name => "Alice";
        public AccessLevel? AccessLevel => Tharga.Team.AccessLevel.Owner;
        public Invitation Invitation => null;
        public DateTime? LastSeen => null;
        public MembershipState? State => MembershipState.Member;
        public string[] TenantRoles => [];
        public string[] ScopeOverrides => [];
    }

    private sealed record FakeUser(string Key) : IUser
    {
        public string Identity => "identity";
        public string EMail => "someone@example.com";
    }

    /// <summary>The circuit's user lookups, counted. <see cref="Key"/> is whom the next lookup finds; null finds nobody.</summary>
    private sealed class CountingUserService(string key) : IUserService
    {
        public string Key { get; set; } = key;
        public bool Fails { get; set; }
        public int Lookups { get; private set; }

        public Task<IUser> GetCurrentUserAsync(ClaimsPrincipal claimsPrincipal = null) => GetCurrentUserAsync(claimsPrincipal, recordActivity: true);

        public Task<IUser> GetCurrentUserAsync(ClaimsPrincipal claimsPrincipal, bool recordActivity)
        {
            Lookups++;
            if (Fails) throw new InvalidOperationException("The user store cannot be reached.");
            return Task.FromResult<IUser>(Key == null ? null : new FakeUser(Key));
        }

        public IAsyncEnumerable<IUser> GetAsync() => throw new NotSupportedException();
        public Task SetUserNameAsync(string userKey, string name) => Task.CompletedTask;
        public Task SeedUserNameAsync(string userKey, string name) => Task.CompletedTask;
    }

    private sealed class CountingNotifier : ITeamEntryNotifier
    {
        public event EventHandler<TeamEntryInvalidatedEventArgs> Invalidated;

        public void Notify(TeamEntryInvalidatedEventArgs args) => Invalidated?.Invoke(this, args);
    }
}
