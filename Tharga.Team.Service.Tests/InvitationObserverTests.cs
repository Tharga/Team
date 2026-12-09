using Microsoft.Extensions.Options;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// The host is told each time someone is invited, so it can reach the invitee before the mail does (Tharga/Team#642).
/// </summary>
public class InvitationObserverTests
{
    private const string TeamKey = "team-1";
    private const string Address = "invitee@example.com";

    public sealed record TestMember(string Key) : ITeamMember
    {
        public string Name => null;
        public AccessLevel? AccessLevel => null;
        public Invitation Invitation => null;
        public string[] TenantRoles => null;
        public string[] ScopeOverrides => null;
        public MembershipState? State => MembershipState.Member;
        public DateTime? LastSeen => null;
    }

    private static readonly InviteUserModel Model = new() { Email = Address, AccessLevel = AccessLevel.User };

    private static (TeamManagementService<TestMember> Sut, ITeamService Inner, List<string> Journal) Build(params ITeamInvitationObserver[] observers)
    {
        var journal = new List<string>();
        var inner = Substitute.For<ITeamService>();
        inner.AddMemberAsync(TeamKey, Model).Returns(_ =>
        {
            journal.Add("stored");
            return Task.CompletedTask;
        });
        var team = Substitute.For<ITeam>();
        team.Key.Returns(TeamKey);
        team.Name.Returns("Alpha");
        inner.GetTeamByKeyAsync(TeamKey).Returns(team);

        var sut = new TeamManagementService<TestMember>(inner, null, null, null, null, Options.Create(new ConsentOptions()), invitationObservers: observers);
        return (sut, inner, journal);
    }

    private static ITeamInvitationObserver Recording(List<string> journal, List<TeamMemberInvited> told)
    {
        var observer = Substitute.For<ITeamInvitationObserver>();
        observer.InvitedAsync(Arg.Do<TeamMemberInvited>(x =>
        {
            journal.Add("told");
            told.Add(x);
        }), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        return observer;
    }

    [Fact]
    public async Task AnInvitation_TellsTheObserver_AfterItIsStored()
    {
        var told = new List<TeamMemberInvited>();
        var journal = new List<string>();
        var observer = Recording(journal, told);
        var (sut, _, stored) = Build(observer);

        await sut.AddMemberAsync(TeamKey, Model);

        Assert.Equal(new TeamMemberInvited(TeamKey, "Alpha", Address), Assert.Single(told));
        Assert.Equal(["stored"], stored);
        Assert.Equal(["told"], journal);
    }

    [Fact]
    public async Task AnObserverThatThrows_NeitherUndoesNorHidesTheInvitation_AndTheNextIsStillTold()
    {
        var failing = Substitute.For<ITeamInvitationObserver>();
        failing.InvitedAsync(Arg.Any<TeamMemberInvited>(), Arg.Any<CancellationToken>()).Returns(Task.FromException(new InvalidOperationException("Feed is down.")));
        var told = new List<TeamMemberInvited>();
        var (sut, inner, _) = Build(failing, Recording([], told));

        await sut.AddMemberAsync(TeamKey, Model);

        Assert.Single(told);
        await inner.DidNotReceive().RemoveMemberAsync(Arg.Any<string>(), Arg.Any<string>());
    }

    [Fact]
    public async Task AFailedInvitation_TellsNoObserver()
    {
        var told = new List<TeamMemberInvited>();
        var (sut, inner, _) = Build(Recording([], told));
        inner.AddMemberAsync(TeamKey, Model).Returns(Task.FromException(new InvalidOperationException("Refused.")));

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.AddMemberAsync(TeamKey, Model));

        Assert.Empty(told);
    }

    [Fact]
    public async Task WithoutObservers_TheTeamIsNotReadBack()
    {
        var (sut, inner, _) = Build();

        await sut.AddMemberAsync(TeamKey, Model);

        await inner.DidNotReceive().GetTeamByKeyAsync(Arg.Any<string>());
    }
}
