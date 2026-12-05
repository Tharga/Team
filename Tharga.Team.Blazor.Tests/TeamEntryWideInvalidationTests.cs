using Tharga.Team;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// Forgetting the team entry guard's answers for a whole team, or for everyone, when the answer depends on something that is not per person: a team's
/// setting, or a default every team inherits (Tharga/Team#568).
/// </summary>
/// <remarks>
/// The notice names neither a person (a team) nor anything (everyone) by leaving the fields null, so a host's relay that copies them as they are carries it
/// unchanged. A blank team is never read as everyone. Teams and users are made up.
/// </remarks>
public class TeamEntryWideInvalidationTests
{
    private const string TeamKey = "acme";
    private const string OtherTeam = "globex";
    private const string Alice = "user-1";
    private const string Bob = "user-2";

    private readonly TeamEntryCache _cache = new(new SessionClock());
    private readonly List<TeamEntryInvalidatedEventArgs> _heard = [];

    public TeamEntryWideInvalidationTests()
    {
        Notifier.Invalidated += (_, e) => _heard.Add(e);

        Remember(Alice, TeamKey);
        Remember(Bob, TeamKey);
        Remember(Alice, OtherTeam);
    }

    private ITeamEntryGuardState State => _cache;

    private ITeamEntryNotifier Notifier => _cache;

    private void Remember(string userKey, string teamKey) => _cache.Set(userKey, $"session-{userKey}", teamKey, TeamEntryDecision.Allow, TimeSpan.FromMinutes(5));

    private bool Remembered(string userKey, string teamKey) => _cache.TryGet(userKey, $"session-{userKey}", teamKey, out _);

    // ---- a team

    [Fact]
    public async Task InvalidatingATeam_ForgetsEveryUsersAnswersInIt_AndNoOtherTeams()
    {
        await State.InvalidateTeamAsync(TeamKey);

        Assert.False(Remembered(Alice, TeamKey));
        Assert.False(Remembered(Bob, TeamKey));
        Assert.True(Remembered(Alice, OtherTeam));
    }

    [Fact]
    public async Task InvalidatingATeam_AnnouncesANotice_WithNoUser_AndThatTeam()
    {
        await State.InvalidateTeamAsync(TeamKey);

        var notice = Assert.Single(_heard);
        Assert.Null(notice.UserKey);
        Assert.Equal(TeamKey, notice.TeamKey);
        Assert.False(notice.FromRemote);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task InvalidatingNoTeam_DoesNothing_AndIsNeverReadAsEveryone(string teamKey)
    {
        await State.InvalidateTeamAsync(teamKey);

        Assert.Empty(_heard);
        Assert.True(Remembered(Alice, TeamKey));
        Assert.True(Remembered(Alice, OtherTeam));
    }

    [Fact]
    public void ARelayedTeamNotice_ForgetsThatTeamsAnswers_AndIsPassedOn()
    {
        Notifier.Notify(new TeamEntryInvalidatedEventArgs { UserKey = null, TeamKey = TeamKey, FromRemote = true });

        Assert.False(Remembered(Alice, TeamKey));
        Assert.False(Remembered(Bob, TeamKey));
        Assert.True(Remembered(Alice, OtherTeam));
        Assert.True(Assert.Single(_heard).FromRemote);
    }

    [Fact]
    public void TheTeamsAnswersAreForgotten_BeforeAnyHandlerHearsOfIt()
    {
        var remembered = new List<bool>();
        Notifier.Invalidated += (_, _) => remembered.Add(Remembered(Bob, TeamKey));

        Notifier.Notify(new TeamEntryInvalidatedEventArgs { UserKey = null, TeamKey = TeamKey, FromRemote = true });

        Assert.Equal([false], remembered);
    }

    // ---- everyone

    [Fact]
    public async Task InvalidatingEveryone_ForgetsEveryAnswer()
    {
        await State.InvalidateAllAsync();

        Assert.False(Remembered(Alice, TeamKey));
        Assert.False(Remembered(Bob, TeamKey));
        Assert.False(Remembered(Alice, OtherTeam));
    }

    [Fact]
    public async Task InvalidatingEveryone_AnnouncesANotice_WithNeitherUserNorTeam()
    {
        await State.InvalidateAllAsync();

        var notice = Assert.Single(_heard);
        Assert.Null(notice.UserKey);
        Assert.Null(notice.TeamKey);
        Assert.False(notice.FromRemote);
    }

    [Fact]
    public void ARelayedNoticeForEveryone_ForgetsEveryAnswer_AndIsPassedOn()
    {
        Notifier.Notify(new TeamEntryInvalidatedEventArgs { UserKey = null, FromRemote = true });

        Assert.False(Remembered(Alice, TeamKey));
        Assert.False(Remembered(Bob, TeamKey));
        Assert.False(Remembered(Alice, OtherTeam));
        Assert.True(Assert.Single(_heard).FromRemote);
    }

    // ---- what stays as it was

    /// <summary>A user key that is there but blank is a malformed notice, not "no user": it is ignored, as it always was.</summary>
    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ANoticeWithABlankUser_IsStillIgnored(string userKey)
    {
        Notifier.Notify(new TeamEntryInvalidatedEventArgs { UserKey = userKey, FromRemote = true });

        Assert.Empty(_heard);
        Assert.True(Remembered(Alice, TeamKey));
        Assert.True(Remembered(Bob, TeamKey));
    }

    [Fact]
    public async Task InvalidatingOnePerson_StillForgetsOnlyTheirs()
    {
        await State.InvalidateAsync(Alice);

        Assert.False(Remembered(Alice, TeamKey));
        Assert.False(Remembered(Alice, OtherTeam));
        Assert.True(Remembered(Bob, TeamKey));
        Assert.Equal(Alice, Assert.Single(_heard).UserKey);
    }
}
