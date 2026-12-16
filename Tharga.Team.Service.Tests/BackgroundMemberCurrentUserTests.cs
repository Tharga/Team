using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.Extensions.DependencyInjection;
using static Tharga.Team.Service.Tests.BackgroundMemberFixture;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// A service that asks who the current user is gets the member background work runs as (Tharga/Team#655), and asking leaves no trace on them: they were not there, so it is not
/// activity, and their record is not a sign-in's to write.
/// </summary>
public sealed class BackgroundMemberCurrentUserTests : IDisposable
{
    private readonly Store _users = new();
    private readonly BackgroundMemberFixture _fixture;

    public BackgroundMemberCurrentUserTests()
    {
        _fixture = new BackgroundMemberFixture(s => s.AddSingleton<IUserService>(_users));
    }

    public void Dispose() => _fixture.Dispose();

    private Task AsAnna(Func<Task> work) => _fixture.Members.RunAsAsync(Alpha, Anna, work);

    [Fact]
    public async Task TheCurrentUser_IsTheMember_InsideTheScopeOnly()
    {
        Assert.Null(await _users.GetCurrentUserAsync(null));

        await AsAnna(async () => Assert.Equal(Anna, (await _users.GetCurrentUserAsync(null)).Key));

        Assert.Null(await _users.GetCurrentUserAsync(null));
    }

    [Fact]
    public async Task ThePrincipalOfTheScope_HandedOver_ResolvesToTheMemberToo()
    {
        var accessor = _fixture.Services.GetRequiredService<ITeamPrincipalAccessor>();

        await AsAnna(async () =>
        {
            var principal = await accessor.GetCurrentAsync();

            Assert.Equal(Anna, (await _users.GetCurrentUserAsync(principal)).Key);
            Assert.Equal(Anna, (await _users.GetCurrentUserAsync(principal.Clone())).Key);
        });
    }

    [Fact]
    public async Task Asking_WritesNothing()
    {
        await AsAnna(async () =>
        {
            for (var i = 0; i < 3; i++) await _users.GetCurrentUserAsync(null);
        });

        Assert.Empty(_users.Writes);
    }

    [Fact]
    public async Task SomebodyWhoLostTheirAccess_IsNoCurrentUser()
    {
        await AsAnna(async () =>
        {
            _fixture.GivenNoMember(Alpha, Anna);
            _fixture.Time.Advance(TimeSpan.FromSeconds(10));

            Assert.Null(await _users.GetCurrentUserAsync(null));
        });
    }

    /// <summary>A circuit is a caller also when nobody is signed in to it, so a visitor never becomes the member of work that calls into their page.</summary>
    [Fact]
    public async Task InAnAnonymousVisitorsCircuit_ThereIsStillNoCurrentUser()
    {
        var visitor = new Store(new FixedState(new ClaimsPrincipal(new ClaimsIdentity())));

        await AsAnna(async () => Assert.Null(await visitor.GetCurrentUserAsync(null)));
    }

    private sealed class FixedState(ClaimsPrincipal user) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(user));
    }

    /// <summary>A store that notes every write, trusts a sign-in's name, stamps activity each time and would create a user it does not know.</summary>
    private sealed class Store(AuthenticationStateProvider state = null) : UserServiceBase(state ?? new ServerAuthenticationStateProvider())
    {
        public List<string> Writes { get; } = [];

        protected override TimeSpan? LastSeenStampInterval => TimeSpan.Zero;

        protected override bool ShouldRefreshProfile(ClaimsPrincipal claimsPrincipal) => true;

        public override Task<IUser> GetUserByKeyAsync(string userKey)
            => Task.FromResult<IUser>(new User { Key = userKey, Identity = $"{userKey}-sub", Name = "Anna Lind", EMail = "anna@example.com" });

        protected override Task<IUser> GetUserAsync(ClaimsPrincipal claimsPrincipal)
        {
            Writes.Add("create");
            return Task.FromResult<IUser>(new User { Key = "created" });
        }

        protected override IAsyncEnumerable<IUser> GetAllAsync() => AsyncEnumerable.Empty<IUser>();

        public override Task SetUserLastSeenAsync(string userKey, DateTime lastSeen) => Note("last seen");

        public override Task SetUserDirectoryIdAsync(string userKey, string directoryId) => Note("directory id");

        protected override Task SetUserProfileAsync(string userKey, string name, string email) => Note("profile");

        private Task Note(string write)
        {
            Writes.Add(write);
            return Task.CompletedTask;
        }
    }
}
