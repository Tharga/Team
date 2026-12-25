using System.Security.Claims;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// An invitation's code is all it takes to join with what the invitation gives, so a read hands it out only to a caller who may
/// share that invitation: the rule the team pages and <c>ExtendInvitationAsync</c> already follow.
/// </summary>
public class InvitationCodeReadTests
{
    private const string Team = "T1";
    private const string OtherTeam = "T2";
    private const string Me = "me";
    private const string Reader = "Reader";
    private const string RecordRead = "record:read";
    private const string Boss = "boss@acme.test";
    private const string Helper = "helper@acme.test";
    private const string Content = "content@acme.test";

    private static readonly string[] Everybody = [Boss, Content, Helper];

    public sealed record Member : ITeamMember
    {
        public string Key { get; init; }
        public string Name { get; init; }
        public Invitation Invitation { get; init; }
        public DateTime? LastSeen { get; init; }
        public MembershipState? State { get; init; }
        public AccessLevel? AccessLevel { get; init; }
        public string[] TenantRoles { get; init; } = [];
        public string[] ScopeOverrides { get; init; } = [];
    }

    private sealed record TestTeam(string Key) : ITeam<Member>
    {
        public string Name => Key;
        public string Icon => null;
        public Member[] Members { get; init; } = [];
    }

    /// <summary>Every read that returns members, or a team that carries them.</summary>
    public static TheoryData<string> Reads => ["team", "by-key", "members", "member", "own", "own-plain", "all", "all-plain"];

    private static string CodeOf(string email, string teamKey = Team) => $"code-{teamKey}-{email}";

    private static Member Invited(string teamKey, string email, AccessLevel level, params string[] roles) => new()
    {
        Key = email, Name = "Kim", AccessLevel = level, TenantRoles = roles, State = MembershipState.Invited,
        Invitation = new Invitation { EMail = email, InviteKey = CodeOf(email, teamKey), InviteTime = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc) }
    };

    private static TestTeam TeamOf(string key, AccessLevel mine) => new(key)
    {
        Members =
        [
            new Member { Key = Me, AccessLevel = mine, ScopeOverrides = mine == AccessLevel.Custom ? [TeamScopes.Read] : [], State = MembershipState.Member },
            Invited(key, Boss, AccessLevel.Administrator), Invited(key, Helper, AccessLevel.Custom), Invited(key, Content, AccessLevel.Custom, Reader)
        ]
    };

    private static ClaimsPrincipal Caller(AccessLevel level, params string[] scopes)
        => new(new ClaimsIdentity(
        [
            new Claim(TeamClaimTypes.TeamKey, Team), new Claim(TeamClaimTypes.AccessLevel, level.ToString()),
            .. scopes.Select(x => new Claim(TeamClaimTypes.Scope, x))
        ], "Test"));

    private readonly TestTeam[] _stored;
    private readonly ITeamService _inner = Substitute.For<ITeamService>();

    public InvitationCodeReadTests()
    {
        _stored = [TeamOf(Team, AccessLevel.Viewer), TeamOf(OtherTeam, AccessLevel.Administrator)];
    }

    private static async IAsyncEnumerable<T> Stream<T>(IEnumerable<T> items)
    {
        foreach (var item in items) yield return item;
        await Task.CompletedTask;
    }

    private TeamManagementService<Member> Build(ClaimsPrincipal caller, bool accessor = true)
    {
        var scopes = new ScopeRegistry();
        scopes.Register(TeamScopes.Read, AccessLevel.Viewer);
        scopes.Register(RecordRead, AccessLevel.Viewer);
        scopes.Register(TeamScopes.MemberManage, AccessLevel.Administrator);
        var roles = new TenantRoleRegistry();
        roles.Register(Reader, [RecordRead]);
        scopes.SetRoleRegistry(roles);

        _inner.GetTeamAsync<Member>(Arg.Any<string>()).Returns(x => _stored.Single(t => t.Key == x.Arg<string>()));
        _inner.GetTeamByKeyAsync(Arg.Any<string>()).Returns(x => _stored.Single(t => t.Key == x.Arg<string>()));
        _inner.GetMembersAsync(Arg.Any<string>()).Returns(x => Stream<ITeamMember>(_stored.Single(t => t.Key == x.Arg<string>()).Members));
        _inner.GetTeamMemberAsync(Arg.Any<string>(), Arg.Any<string>()).Returns(x => _stored.Single(t => t.Key == x.ArgAt<string>(0)).Members.Single(m => m.Key == x.ArgAt<string>(1)));
        _inner.GetTeamsAsync<Member>().Returns(_ => Stream<ITeam<Member>>(_stored));
        _inner.GetAllTeamsAsync<Member>().Returns(_ => Stream<ITeam<Member>>(_stored));
        _inner.GetAllTeamsAsync().Returns(_ => Stream<ITeam>(_stored));

        var user = Substitute.For<IUser>();
        user.Key.Returns(Me);
        var users = Substitute.For<IUserService>();
        users.GetCurrentUserAsync().Returns(Task.FromResult(user));
        var principal = Substitute.For<ITeamPrincipalAccessor>();
        principal.GetCurrentAsync().Returns(_ => new ValueTask<ClaimsPrincipal>(caller));

        return new TeamManagementService<Member>(_inner, users, scopes, accessor ? principal : null, null, Options.Create(new ConsentOptions()));
    }

    private static async Task<ITeamMember[]> InvitedThroughAsync(TeamManagementService<Member> sut, string read, string teamKey = Team)
    {
        IEnumerable<ITeamMember> members = read switch
        {
            "team" => (await sut.GetTeamAsync<Member>(teamKey)).Members,
            "by-key" => Roster(await sut.GetTeamByKeyAsync(teamKey)),
            "members" => await sut.GetMembersAsync(teamKey).ToArrayAsync(),
            "member" => await Everybody.ToAsyncEnumerable().Select(async (string x, CancellationToken _) => await sut.GetTeamMemberAsync(teamKey, x)).ToArrayAsync(),
            "own" => (await sut.GetTeamsAsync<Member>().SingleAsync(x => x.Key == teamKey)).Members,
            "own-plain" => Roster(await sut.GetTeamsAsync().SingleAsync(x => x.Key == teamKey)),
            "all" => (await sut.GetAllTeamsAsync<Member>().SingleAsync(x => x.Key == teamKey)).Members,
            "all-plain" => Roster(await sut.GetAllTeamsAsync().SingleAsync(x => x.Key == teamKey)),
            _ => throw new ArgumentOutOfRangeException(nameof(read), read, null)
        };

        return [.. members.Where(x => x.State == MembershipState.Invited)];
    }

    private static IEnumerable<ITeamMember> Roster(ITeam team) => Assert.IsType<ITeam<Member>>(team, exactMatch: false).Members;

    private static string[] Codes(IEnumerable<ITeamMember> members) => [.. members.Select(x => x.Invitation.InviteKey).Where(x => x != null).Order(StringComparer.Ordinal)];

    [Theory, MemberData(nameof(Reads))]
    public async Task AReader_GetsTheInvitations_WithoutTheirCodes(string read)
    {
        var invited = await InvitedThroughAsync(Build(Caller(AccessLevel.Viewer, TeamScopes.Read)), read);

        Assert.Empty(Codes(invited));
        Assert.Equal(Everybody, invited.Select(x => x.Invitation.EMail).Order(StringComparer.Ordinal));
        Assert.All(invited, x => Assert.Equal(new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc), x.Invitation.InviteTime));
        Assert.All(invited, x => Assert.Equal("Kim", x.Name));
    }

    [Theory, MemberData(nameof(Reads))]
    public async Task AnAdministrator_GetsEveryCode(string read)
    {
        var invited = await InvitedThroughAsync(Build(Caller(AccessLevel.Administrator, TeamScopes.Read, TeamScopes.MemberManage)), read);

        Assert.Equal(Everybody.Select(x => CodeOf(x)), Codes(invited));
    }

    [Theory, MemberData(nameof(Reads))]
    public async Task BelowAdministrator_OnlyTheCodesOfInvitationsGivingNoMore(string read)
    {
        var invited = await InvitedThroughAsync(Build(Caller(AccessLevel.Custom, TeamScopes.Read, TeamScopes.MemberManage)), read);

        Assert.Equal([CodeOf(Helper)], Codes(invited));
        Assert.Equal(3, invited.Length);
    }

    /// <summary>Administrator says what may be given, <c>member:manage</c> says who may give it. The pages need both.</summary>
    [Theory, MemberData(nameof(Reads))]
    public async Task WithoutMemberManage_NoCode_WhateverTheLevel(string read)
    {
        Assert.Empty(Codes(await InvitedThroughAsync(Build(Caller(AccessLevel.Administrator, TeamScopes.Read)), read)));
    }

    /// <summary>Seeing every team is discovery: it gives nothing inside one, and an Administrator's invitation least of all.</summary>
    [Theory]
    [InlineData("all")]
    [InlineData("all-plain")]
    public async Task ReadingEveryTeam_GivesNoCode(string read)
    {
        var oversight = new ClaimsPrincipal(new ClaimsIdentity([new Claim(TeamClaimTypes.SystemScope, SystemTeamScopes.Read)], "Test"));

        Assert.Empty(Codes(await InvitedThroughAsync(Build(oversight), read)));
    }

    /// <summary>The scopes are held in the selected team only, so an Administrator there gets no code of another team.</summary>
    [Theory, MemberData(nameof(Reads))]
    public async Task AnotherTeamsCodes_AreNotGiven(string read)
    {
        var sut = Build(Caller(AccessLevel.Administrator, TeamScopes.Read, TeamScopes.MemberManage));

        Assert.Empty(Codes(await InvitedThroughAsync(sut, read, OtherTeam)));
    }

    [Theory, MemberData(nameof(Reads))]
    public async Task ACallerNobodyCanIdentify_GetsNoCode(string read)
    {
        Assert.Empty(Codes(await InvitedThroughAsync(Build(null), read)));
        Assert.Empty(Codes(await InvitedThroughAsync(Build(null, accessor: false), read)));
    }

    /// <summary>The rows may be the cached ones, which acceptance and the claims are read from.</summary>
    [Theory, MemberData(nameof(Reads))]
    public async Task WhatIsStored_KeepsItsCodes(string read)
    {
        await InvitedThroughAsync(Build(Caller(AccessLevel.Viewer, TeamScopes.Read)), read);

        Assert.Equal(Everybody.Select(x => CodeOf(x)), Codes(_stored[0].Members.Where(x => x.Invitation != null)));
    }

    [Fact]
    public async Task ATeamWithNothingToLeaveOut_IsHandedOutAsItIs()
    {
        var asAdministrator = Build(Caller(AccessLevel.Administrator, TeamScopes.Read, TeamScopes.MemberManage));

        Assert.Same(_stored[0], await asAdministrator.GetTeamAsync<Member>(Team));

        _stored[0] = _stored[0] with { Members = [_stored[0].Members[0]] };

        Assert.Same(_stored[0], await Build(Caller(AccessLevel.Viewer, TeamScopes.Read)).GetTeamAsync<Member>(Team));
    }

    /// <summary>The invitee holds nothing in the team: the code they came with is the check, and still answers.</summary>
    [Fact]
    public async Task TheInvitee_StillResolvesTheirOwnCode()
    {
        _inner.GetTeamKeyByInviteKeyAsync(CodeOf(Helper)).Returns(Team);

        var invitation = await Build(null).GetInvitationAsync(CodeOf(Helper));

        Assert.Equal(CodeOf(Helper), invitation.InviteKey);
    }

    /// <summary>The reads and the renewal are two call sites of one rule, so they must answer alike for every pair of holder and invitation.</summary>
    [Theory]
    [InlineData(AccessLevel.Owner, true, true)]
    [InlineData(AccessLevel.Administrator, true, false)]
    [InlineData(AccessLevel.User, true, true)]
    [InlineData(AccessLevel.User, true, false)]
    [InlineData(AccessLevel.Custom, true, true)]
    [InlineData(AccessLevel.Custom, true, false)]
    [InlineData(AccessLevel.Administrator, false, true)]
    [InlineData(AccessLevel.Viewer, false, true)]
    public async Task ACodeIsGiven_ExactlyWhenItsInvitationMayBeRenewed(AccessLevel level, bool managesMembers, bool readsRecords)
    {
        string[] held = [TeamScopes.Read, .. managesMembers ? [TeamScopes.MemberManage] : Array.Empty<string>(), .. readsRecords ? [RecordRead] : Array.Empty<string>()];
        var caller = Caller(level, held);
        var sut = Build(caller);
        var given = Codes(await InvitedThroughAsync(sut, "members"));

        var accessor = Substitute.For<ITeamPrincipalAccessor>();
        accessor.GetCurrentAsync().Returns(_ => new ValueTask<ClaimsPrincipal>(caller));
        var scopes = new ScopeRegistry();
        scopes.Register(RecordRead, AccessLevel.Viewer);
        scopes.Register(TeamScopes.MemberManage, AccessLevel.Administrator);
        var roles = new TenantRoleRegistry();
        roles.Register(Reader, [RecordRead]);
        scopes.SetRoleRegistry(roles);
        var renewal = new AuthorizationTeamServiceDecorator(_inner, new TeamAuthorizer(accessor), new TeamLifecycleOptions(), scopes, roles);

        var renewable = new List<string>();
        foreach (var code in Everybody.Select(x => CodeOf(x)))
        {
            if (await Record.ExceptionAsync(() => renewal.ExtendInvitationAsync(Team, code)) is null) renewable.Add(code);
        }

        Assert.Equal(renewable, given);
    }
}
