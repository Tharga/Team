namespace Tharga.Team.Service.Tests;

/// <summary>
/// The roster read serves one row per member key, the first, whatever the store holds (Tharga/Team#641). The guards that
/// read it, such as the last-administrator rule, would otherwise count one person twice.
/// </summary>
public class DuplicateMemberRosterTests
{
    private static TestTeamService Service(params TestMember[] members)
    {
        var service = new TestTeamService(Substitute.For<IUserService>());
        service.AddTeam("T1", "Team", members);
        return service;
    }

    [Fact]
    public async Task RowsSharingAKey_AreServedAsTheFirst()
    {
        var sut = Service(
            new TestMember { Key = "u1", AccessLevel = AccessLevel.Administrator, State = MembershipState.Member },
            new TestMember { Key = "u2", AccessLevel = AccessLevel.User, State = MembershipState.Member },
            new TestMember { Key = "u1", AccessLevel = AccessLevel.Viewer, State = MembershipState.Member });

        var members = await sut.GetMembersAsync("T1").ToArrayAsync();

        Assert.Equal(["u1", "u2"], members.Select(x => x.Key));
        Assert.Equal(AccessLevel.Administrator, members[0].AccessLevel);
    }

    [Fact]
    public async Task RowsWithoutAKey_AreAllServed()
    {
        var sut = Service(
            new TestMember { Name = "One", State = MembershipState.Invited },
            new TestMember { Name = "Two", State = MembershipState.Invited });

        Assert.Equal(2, (await sut.GetMembersAsync("T1").ToArrayAsync()).Length);
    }
}
