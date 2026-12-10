namespace Tharga.Team.Service.Tests;

/// <summary>
/// <c>TeamServiceBase.AddUserAsMemberAsync</c>: the operator path that makes an existing user a member with no
/// invitation (Tharga/Team#645). Authorization is the decorator's and is tested there; these are the rules of the
/// operation itself.
/// </summary>
public class AddUserAsMemberTests
{
    private const string TeamKey = "team-1";
    private const string UserKey = "user-9";
    private const string UserEMail = "nine@example.com";

    private readonly IUserService _userService = Substitute.For<IUserService>();

    public AddUserAsMemberTests()
    {
        GivenUser(new User());
    }

    private sealed record User : IUser
    {
        public string Key { get; init; } = UserKey;
        public string Identity { get; init; } = "sub-9";
        public string Name { get; init; }
        public string EMail { get; init; } = UserEMail;
        public DateTime? DisabledAt { get; init; }
    }

    private void GivenUser(IUser user) => _userService.GetUserByKeyAsync(UserKey).Returns(user);

    private TestTeamService Service(params TestMember[] members) => Service(new InMemoryTeamCache(), members);

    private TestTeamService Service(ITeamCache cache, params TestMember[] members)
    {
        var service = new TestTeamService(_userService, cache);
        service.AddTeam(TeamKey, "Team One", [new TestMember { Key = "owner-1", AccessLevel = AccessLevel.Owner, State = MembershipState.Member }, .. members]);
        return service;
    }

    private static TestMember Invited(string email, string inviteKey = "code-1", string key = "row-1", MembershipState state = MembershipState.Invited, string name = null)
        => new()
        {
            Key = key,
            Name = name,
            State = state,
            AccessLevel = AccessLevel.Viewer,
            Invitation = new Invitation { EMail = email, InviteKey = inviteKey, InviteTime = DateTime.UtcNow }
        };

    private static TestMember Row(TestTeamService service, string key) => service.Team(TeamKey).Members.Single(x => x.Key == key);

    [Theory]
    [InlineData(AccessLevel.Administrator)]
    [InlineData(AccessLevel.User)]
    [InlineData(AccessLevel.Viewer)]
    public async Task AnExistingUser_BecomesAnAcceptedMember_AtTheLevelGiven(AccessLevel level)
    {
        var sut = Service();

        var result = await sut.AddUserAsMemberAsync(TeamKey, UserKey, level);

        Assert.Equal(new AddMemberResult(AddMemberOutcome.Added), result);
        var row = Row(sut, UserKey);
        Assert.Equal(MembershipState.Member, row.State);
        Assert.Equal(level, row.AccessLevel);
        Assert.Null(row.Invitation);
    }

    [Fact]
    public async Task TheTenantRolesGiven_AreTheMembersRoles()
    {
        var sut = Service();

        await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User, ["Editor", "Reviewer"]);

        Assert.Equal(["Editor", "Reviewer"], Row(sut, UserKey).TenantRoles);
    }

    [Fact]
    public async Task NoTenantRoles_StoresAnEmptyList()
    {
        var sut = Service();

        await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.Empty(Row(sut, UserKey).TenantRoles);
    }

    /// <summary>
    /// Ownership is chosen among existing members through <c>SetOwnerAsync</c>, its own grant. Allowing it here would
    /// make one grant enough to put a stranger in charge of any team.
    /// </summary>
    [Fact]
    public async Task Owner_IsRefused_AndNothingIsWritten()
    {
        var sut = Service();

        var result = await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.Owner);

        Assert.Equal(AddMemberOutcome.OwnerNotAllowed, result.Outcome);
        Assert.False(result.Added);
        Assert.Equal(0, sut.AddAcceptedMemberCallCount);
    }

    [Fact]
    public async Task AnUnknownTeam_IsRefused()
    {
        var sut = Service();

        var result = await sut.AddUserAsMemberAsync("no-such-team", UserKey, AccessLevel.User);

        Assert.Equal(AddMemberOutcome.TeamNotFound, result.Outcome);
        Assert.Equal(0, sut.AddAcceptedMemberCallCount);
    }

    [Fact]
    public async Task ADeletedTeam_IsRefused()
    {
        var sut = Service();
        sut.MarkDeleted(TeamKey);

        var result = await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.Equal(AddMemberOutcome.TeamNotFound, result.Outcome);
        Assert.Equal(0, sut.AddAcceptedMemberCallCount);
    }

    [Fact]
    public async Task AnUnknownUser_IsRefused()
    {
        GivenUser(null);
        var sut = Service();

        var result = await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.Equal(AddMemberOutcome.UserNotFound, result.Outcome);
        Assert.Equal(0, sut.AddAcceptedMemberCallCount);
    }

    [Fact]
    public async Task ADisabledUser_IsRefused()
    {
        GivenUser(new User { DisabledAt = DateTime.UtcNow.AddDays(-1) });
        var sut = Service();

        var result = await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.Equal(AddMemberOutcome.UserDisabled, result.Outcome);
        Assert.Equal(0, sut.AddAcceptedMemberCallCount);
    }

    [Fact]
    public async Task AMember_IsRefused_AndKeepsTheirLevel()
    {
        var sut = Service(new TestMember { Key = UserKey, AccessLevel = AccessLevel.Viewer, State = MembershipState.Member });

        var result = await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.Administrator);

        Assert.Equal(AddMemberOutcome.AlreadyMember, result.Outcome);
        Assert.Equal(AccessLevel.Viewer, Row(sut, UserKey).AccessLevel);
        Assert.Equal(0, sut.AddAcceptedMemberCallCount);
    }

    /// <summary>Re-adding is not a way round a suspension: lifting one is <c>member:manage</c> inside the team.</summary>
    [Fact]
    public async Task ASuspendedMember_IsRefused()
    {
        var sut = Service(new TestMember { Key = UserKey, AccessLevel = AccessLevel.User, State = MembershipState.Member, SuspendedAt = DateTime.UtcNow });

        var result = await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.Equal(AddMemberOutcome.AlreadyMember, result.Outcome);
    }

    /// <summary>
    /// <b>One row per person.</b> Left beside the new membership, the invitation could still be accepted, and accepting
    /// writes the user's key onto it: the team would then hold the same person twice, which breaks every reader that keys
    /// members by user key (Tharga/Team#641).
    /// </summary>
    [Fact]
    public async Task AnOpenInvitationToTheUsersAddress_BecomesTheMembership()
    {
        var sut = Service(Invited(UserEMail));

        var result = await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.Administrator);

        Assert.Equal(new AddMemberResult(AddMemberOutcome.Added, FromInvitation: true), result);
        var rows = sut.Team(TeamKey).Members.Where(x => x.Key != "owner-1").ToArray();
        var row = Assert.Single(rows);
        Assert.Equal(UserKey, row.Key);
        Assert.Equal(MembershipState.Member, row.State);
        Assert.Equal(AccessLevel.Administrator, row.AccessLevel);
        Assert.Null(row.Invitation);
    }

    [Fact]
    public async Task TheInvitationsAddress_IsComparedIgnoringCaseAndSpaces()
    {
        var sut = Service(Invited("  NINE@Example.com "));

        var result = await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.True(result.FromInvitation);
    }

    /// <summary>A declined invitation carries the user's key, so a new row beside it would be the same person twice.</summary>
    [Fact]
    public async Task ADeclinedInvitation_BecomesTheMembership()
    {
        var sut = Service(Invited("someone.else@example.com", key: UserKey, state: MembershipState.Rejected));

        var result = await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.Equal(new AddMemberResult(AddMemberOutcome.Added, FromInvitation: true), result);
        var row = Row(sut, UserKey);
        Assert.Equal(MembershipState.Member, row.State);
        Assert.Null(row.Invitation);
    }

    [Fact]
    public async Task AnInvitationToSomebodyElse_IsLeftAlone()
    {
        var sut = Service(Invited("ten@example.com", inviteKey: "code-10", key: "row-10"));

        var result = await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.Equal(new AddMemberResult(AddMemberOutcome.Added), result);
        Assert.Equal("code-10", Row(sut, "row-10").Invitation.InviteKey);
        Assert.Equal(MembershipState.Member, Row(sut, UserKey).State);
    }

    /// <summary>
    /// The name an administrator typed when inviting is promoted to the user's own name when they accept; the
    /// membership made from the invitation does the same, and only where the user has none (SeedUserNameAsync's rule).
    /// </summary>
    [Fact]
    public async Task TheInvitationsName_SeedsTheUsersName()
    {
        var sut = Service(Invited(UserEMail, name: "Nine Ninesson"));

        await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        await _userService.Received(1).SeedUserNameAsync(UserKey, "Nine Ninesson");
    }

    /// <summary>
    /// The store checks the rule again in its write, so a second operator adding the same person at the same moment
    /// is told they are a member rather than adding them twice.
    /// </summary>
    [Fact]
    public async Task WhenAnotherAddLandsFirst_TheSecondIsToldTheyAreAMember()
    {
        var sut = Service();
        sut.BeforeAddAccepted = () => sut.AddTeam(TeamKey, "Team One",
            new TestMember { Key = "owner-1", AccessLevel = AccessLevel.Owner, State = MembershipState.Member },
            new TestMember { Key = UserKey, AccessLevel = AccessLevel.Viewer, State = MembershipState.Member });

        var result = await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.Equal(AddMemberOutcome.AlreadyMember, result.Outcome);
        Assert.Single(sut.Team(TeamKey).Members, x => x.Key == UserKey);
    }

    [Fact]
    public async Task WhenTheTeamIsDeletedMeanwhile_TheAddIsToldTheTeamIsGone()
    {
        var sut = Service();
        sut.BeforeAddAccepted = () => sut.MarkDeleted(TeamKey);

        var result = await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.Equal(AddMemberOutcome.TeamNotFound, result.Outcome);
    }

    /// <summary>
    /// The membership lookup caches a miss as well as a hit, so without the eviction the user would keep being told
    /// they are not in the team until the entry expired.
    /// </summary>
    [Fact]
    public async Task TheUser_IsAMemberOnTheirNextLookup()
    {
        var sut = Service(new InMemoryTeamCache());
        Assert.Null(await sut.GetTeamMemberAsync(TeamKey, UserKey));

        await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.NotNull(await sut.GetTeamMemberAsync(TeamKey, UserKey));
    }

    [Fact]
    public async Task AnAdd_RaisesTeamsListChanged()
    {
        var sut = Service();
        var raised = 0;
        sut.TeamsListChangedEvent += (_, _) => raised++;

        await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task ARefusal_RaisesNothing()
    {
        var sut = Service(new TestMember { Key = UserKey, AccessLevel = AccessLevel.User, State = MembershipState.Member });
        var raised = 0;
        sut.TeamsListChangedEvent += (_, _) => raised++;

        await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.Equal(0, raised);
    }

    /// <summary>A host store that has not implemented the write says so, rather than reporting an add that did not happen.</summary>
    [Fact]
    public async Task AStoreWithoutTheWrite_Throws()
    {
        var sut = new TestTeamService(_userService) { SimulateNoAddAcceptedHook = true };
        sut.AddTeam(TeamKey, "Team One");

        var ex = await Assert.ThrowsAsync<NotSupportedException>(() => sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User));

        Assert.Contains("AddAcceptedTeamMemberAsync", ex.Message);
    }
}
