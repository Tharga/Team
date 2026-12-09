using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Tharga.Team.Service.Audit;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// A signed-in user is shown the invitations sent to their verified address, and nothing without one (Tharga/Team#642).
/// </summary>
public class InvitationsForCurrentUserTests
{
    private const string Address = "invitee@example.com";
    private const string UserKey = "user-1";
    private const string TeamKey = "team-1";
    private const string InviteKey = "code-1";

    public sealed record FakeMember(string Key, AccessLevel? AccessLevel, Invitation Invitation) : ITeamMember
    {
        public string Name => null;
        public string[] TenantRoles => null;
        public string[] ScopeOverrides => null;
        public MembershipState? State => Invitation == null ? MembershipState.Member : MembershipState.Invited;
        public DateTime? LastSeen => null;
    }

    public sealed record FakeTeam(string Key, string Name, FakeMember[] Members) : ITeam<FakeMember>
    {
        public string Icon => null;
    }

    private sealed record FakeUser(string Key) : IUser
    {
        public string Identity => "identity";
        public string EMail => Address;
    }

    private sealed class RecordingAuditLogger : IAuditLogger
    {
        public readonly List<AuditEntry> Entries = [];
        public void Log(AuditEntry entry) => Entries.Add(entry);
        public Task<AuditQueryResult> QueryAsync(AuditQuery query) => Task.FromResult(new AuditQueryResult());
    }

    private readonly ITeamService _inner = Substitute.For<ITeamService>();
    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly ITeamPrincipalAccessor _principal = Substitute.For<ITeamPrincipalAccessor>();

    public InvitationsForCurrentUserTests()
    {
        _users.GetCurrentUserAsync(Arg.Any<ClaimsPrincipal>()).Returns(new FakeUser(UserKey));
        SignedIn(Address, verified: true);
    }

    private static InvitationOptions Trusting() => new()
    {
        VerifiedEMail = p => p.FindFirst("email_verified")?.Value == "true" ? p.FindFirst("email")?.Value : null
    };

    private void SignedIn(string address, bool verified)
    {
        var identity = new ClaimsIdentity([new Claim("email", address), new Claim("email_verified", verified ? "true" : "false")], "test");
        _principal.GetCurrentAsync().Returns(new ValueTask<ClaimsPrincipal>(new ClaimsPrincipal(identity)));
    }

    private static Invitation InvitationTo(string address, string inviteKey = InviteKey, DateTime? sent = null) => new()
    {
        EMail = address,
        InviteKey = inviteKey,
        InviteTime = sent ?? DateTime.UtcNow
    };

    private void StoreHolds(params FakeTeam[] teams)
    {
        var keys = teams
            .SelectMany(t => t.Members.Where(m => m.Invitation != null).Select(m => new TeamInvitationKey(t.Key, m.Invitation.InviteKey)))
            .ToArray();
        _inner.GetInvitationsByEmailAsync(Address).Returns(keys);

        foreach (var team in teams)
            _inner.GetTeamAsync<FakeMember>(team.Key).Returns(Task.FromResult<ITeam<FakeMember>>(team));
    }

    private static FakeTeam TeamInviting(string teamKey, string name, params FakeMember[] others)
        => new(teamKey, name, [.. others, new FakeMember($"{teamKey}-invited", AccessLevel.User, InvitationTo("Invitee@Example.com", $"{teamKey}-code"))]);

    private TeamManagementService<FakeMember> Build(InvitationOptions options)
        => new(_inner, _users, null, _principal, null, Options.Create(new ConsentOptions()), Options.Create(options));

    [Fact]
    public async Task Off_ByDefault_FindsNothing_AndAsksNoStore()
    {
        StoreHolds(TeamInviting(TeamKey, "Alpha"));

        var found = await Build(new InvitationOptions()).GetInvitationsForCurrentUserAsync();

        Assert.Empty(found);
        await _inner.DidNotReceive().GetInvitationsByEmailAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task AnUnverifiedAddress_FindsNothing_AndAsksNoStore()
    {
        StoreHolds(TeamInviting(TeamKey, "Alpha"));
        SignedIn(Address, verified: false);

        var found = await Build(Trusting()).GetInvitationsForCurrentUserAsync();

        Assert.Empty(found);
        await _inner.DidNotReceive().GetInvitationsByEmailAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task NobodySignedIn_FindsNothing()
    {
        StoreHolds(TeamInviting(TeamKey, "Alpha"));
        _principal.GetCurrentAsync().Returns(new ValueTask<ClaimsPrincipal>(new ClaimsPrincipal(new ClaimsIdentity([new Claim("email", Address), new Claim("email_verified", "true")]))));

        var found = await Build(Trusting()).GetInvitationsForCurrentUserAsync();

        Assert.Empty(found);
        await _inner.DidNotReceive().GetInvitationsByEmailAsync(Arg.Any<string>());
    }

    [Fact]
    public async Task WithoutAUserRecord_FindsNothing()
    {
        StoreHolds(TeamInviting(TeamKey, "Alpha"));
        _users.GetCurrentUserAsync(Arg.Any<ClaimsPrincipal>()).Returns((IUser)null);

        var found = await Build(Trusting()).GetInvitationsForCurrentUserAsync();

        Assert.Empty(found);
    }

    [Fact]
    public async Task AVerifierThatThrows_FindsNothing()
    {
        StoreHolds(TeamInviting(TeamKey, "Alpha"));
        var options = new InvitationOptions { VerifiedEMail = _ => throw new InvalidOperationException("Broken verifier.") };

        var found = await Build(options).GetInvitationsForCurrentUserAsync();

        Assert.Empty(found);
    }

    [Fact]
    public async Task AVerifiedAddress_ListsItsInvitation_WithWhatALinkWouldShow()
    {
        StoreHolds(TeamInviting(TeamKey, "Alpha"));

        var found = Assert.Single(await Build(Trusting()).GetInvitationsForCurrentUserAsync());

        Assert.Equal(TeamKey, found.TeamKey);
        Assert.Equal("Alpha", found.TeamName);
        Assert.Equal("Invitee@Example.com", found.EMail);
        Assert.Equal($"{TeamKey}-code", found.InviteKey);
        Assert.Equal(InvitationStatus.Open, found.Status);
        Assert.False(found.AlreadyMember);
    }

    [Fact]
    public async Task TheAddress_IsTrimmed_BeforeTheStoreIsAsked()
    {
        StoreHolds(TeamInviting(TeamKey, "Alpha"));
        SignedIn($"  {Address} ", verified: true);

        Assert.Single(await Build(Trusting()).GetInvitationsForCurrentUserAsync());
        await _inner.Received(1).GetInvitationsByEmailAsync(Address);
    }

    [Fact]
    public async Task ATeamAlreadyJoined_IsLeftOut()
    {
        StoreHolds(
            TeamInviting(TeamKey, "Alpha", new FakeMember(UserKey, AccessLevel.User, null)),
            TeamInviting("team-2", "Beta"));

        var found = Assert.Single(await Build(Trusting()).GetInvitationsForCurrentUserAsync());

        Assert.Equal("team-2", found.TeamKey);
    }

    [Fact]
    public async Task AnExpiredInvitation_IsListedAsExpired()
    {
        var team = new FakeTeam(TeamKey, "Alpha", [new FakeMember("invited", AccessLevel.User, InvitationTo(Address, sent: DateTime.UtcNow.AddDays(-10)))]);
        StoreHolds(team);
        var options = Trusting();
        options.Lifetime = TimeSpan.FromDays(1);

        var found = Assert.Single(await Build(options).GetInvitationsForCurrentUserAsync());

        Assert.Equal(InvitationStatus.Expired, found.Status);
    }

    [Fact]
    public async Task AnInvitationAnsweredMeanwhile_IsLeftOut()
    {
        _inner.GetInvitationsByEmailAsync(Address).Returns([new TeamInvitationKey(TeamKey, "answered"), new TeamInvitationKey("gone", "code")]);
        _inner.GetTeamAsync<FakeMember>(TeamKey).Returns(Task.FromResult<ITeam<FakeMember>>(TeamInviting(TeamKey, "Alpha")));
        _inner.GetTeamAsync<FakeMember>("gone").Returns(Task.FromResult<ITeam<FakeMember>>(null));

        Assert.Empty(await Build(Trusting()).GetInvitationsForCurrentUserAsync());
    }

    [Fact]
    public async Task SeveralTeams_AreListedByName()
    {
        StoreHolds(TeamInviting("team-c", "Charlie"), TeamInviting("team-a", "alpha"), TeamInviting("team-b", "Bravo"));

        var found = await Build(Trusting()).GetInvitationsForCurrentUserAsync();

        Assert.Equal(["alpha", "Bravo", "Charlie"], found.Select(x => x.TeamName));
    }

    [Fact]
    public async Task TheAuthorizationDecorator_AsksTheStore_ForACallerHoldingNoScope()
    {
        var inner = Substitute.For<ITeamService>();
        inner.GetInvitationsByEmailAsync(Address).Returns([new TeamInvitationKey(TeamKey, InviteKey)]);
        var accessor = Substitute.For<ITeamPrincipalAccessor>();
        accessor.GetCurrentAsync().Returns(new ValueTask<ClaimsPrincipal>(new ClaimsPrincipal(new ClaimsIdentity())));
        ITeamService sut = new AuthorizationTeamServiceDecorator(inner, new TeamAuthorizer(accessor), new TeamLifecycleOptions());

        Assert.Single(await sut.GetInvitationsByEmailAsync(Address));
    }

    [Fact]
    public async Task TheAuditingDecorator_AsksTheStore_AndRecordsNothing()
    {
        var inner = Substitute.For<ITeamService>();
        inner.GetInvitationsByEmailAsync(Address).Returns([new TeamInvitationKey(TeamKey, InviteKey)]);
        var recorder = new RecordingAuditLogger();
        ITeamService sut = new AuditingTeamServiceDecorator(inner, new CompositeAuditLogger([recorder], Options.Create(new AuditOptions())), new HttpContextAccessor());

        Assert.Single(await sut.GetInvitationsByEmailAsync(Address));
        Assert.Empty(recorder.Entries);
    }

    [Fact]
    public async Task TheThrottle_PassesTheListThrough()
    {
        var inner = Substitute.For<ITeamInvitationService>();
        inner.GetInvitationsForCurrentUserAsync().Returns([new TeamInvitation(TeamKey, "Alpha", Address, false)]);
        ITeamInvitationService sut = new ThrottledTeamInvitationService(inner, new InvitationThrottle(TimeProvider.System));

        Assert.Single(await sut.GetInvitationsForCurrentUserAsync());
    }

    [Fact]
    public async Task TheBase_TrimsTheAddress_AndAsksItsStore()
    {
        var sut = new AddressRecordingTeamService(Substitute.For<IUserService>());

        Assert.Single(await sut.GetInvitationsByEmailAsync($" {Address}  "));
        Assert.Equal(Address, sut.AskedFor);
    }

    [Fact]
    public async Task TheBase_AsksNothing_ForAnEmptyAddress()
    {
        var sut = new AddressRecordingTeamService(Substitute.For<IUserService>());

        Assert.Empty(await sut.GetInvitationsByEmailAsync("  "));
        Assert.Null(sut.AskedFor);
    }

    [Fact]
    public async Task TheBase_FindsNothing_WhenTheStoreHasNotImplementedTheLookup()
    {
        var sut = new TestTeamService(Substitute.For<IUserService>());

        Assert.Empty(await sut.GetInvitationsByEmailAsync(Address));
    }

    private sealed class AddressRecordingTeamService(IUserService userService) : TestTeamService(userService)
    {
        public string AskedFor { get; private set; }

        protected override Task<TeamInvitationKey[]> GetInvitationsByEmailInternalAsync(string email)
        {
            AskedFor = email;
            return Task.FromResult<TeamInvitationKey[]>([new TeamInvitationKey(TeamKey, InviteKey)]);
        }
    }
}
