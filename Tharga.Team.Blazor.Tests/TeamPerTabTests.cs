using System.Security.Claims;
using Blazored.LocalStorage;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Microsoft.JSInterop.Infrastructure;
using Moq;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// Each tab keeps its own team, and a link opens a given team (Tharga/Team#652).
/// </summary>
/// <remarks>
/// <b>A tab remembers its team in its own session storage</b> whenever its selection settles or is chosen, before any reload, so the connection the reload
/// makes names it (<c>Tharga.Team.Blazor.lib.module.js</c>). <b>A link</b> names a team in <see cref="ThargaBlazorOptions.TeamLinkParameter"/>; it is read
/// when the tab arrives, goes through the rules a choice in the selector goes through, and is taken out of the address once it is applied, so the address
/// left behind is not a link and a later reload does not apply it again.
/// </remarks>
public class TeamPerTabTests
{
    private const string TeamA = "team-a";
    private const string TeamB = "team-b";
    private const string Page = "https://localhost/orders";
    private const string SetTabTeam = "sessionStorage.setItem";

    private readonly Mock<ITeamService> _teamService = new();
    private readonly Mock<ILocalStorageService> _local = new();
    private readonly Mock<ITeamEntryService> _entry = new();
    private readonly List<string> _events = [];
    private readonly List<(string Identifier, object[] Args)> _js = [];
    private readonly ThargaBlazorOptions _options = new();
    private RecordingNavigationManager _navigation = new(Page);
    private string _claimedTeam = TeamA;
    private bool _withEntry;

    public TeamPerTabTests()
    {
        _teamService.Setup(x => x.GetTeamPageAsync(It.IsAny<TeamPageRequest>())).ReturnsAsync(() => new TeamPage([TeamSummary.Of(Team(TeamA, "Alpha")), TeamSummary.Of(Team(TeamB, "Beta"))], null));
        _local.Setup(x => x.GetItemAsStringAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((string)null);
        _entry.Setup(x => x.CheckAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(TeamEntryDecision.Allow);
        _options.TeamEntry.StepUpWhenOnlyTeam = false;
    }

    private static ITeam Team(string key, string name)
    {
        var team = new Mock<ITeam>();
        team.SetupGet(x => x.Key).Returns(key);
        team.SetupGet(x => x.Name).Returns(name);
        return team.Object;
    }

    private void ArriveAt(string address) => _navigation = new RecordingNavigationManager(address, _events);

    private TeamStateService CreateSut()
    {
        _navigation.Record(_events);

        var js = new Mock<IJSRuntime>();
#pragma warning disable BL0016 // A mock setup names the call; nothing calls the browser
        js.Setup(x => x.InvokeAsync<IJSVoidResult>(It.IsAny<string>(), It.IsAny<object[]>()))
            .Callback<string, object[]>((identifier, args) =>
            {
                _js.Add((identifier, args));
                _events.Add(identifier == SetTabTeam ? $"tab:{args[1]}" : $"js:{identifier}");
            })
            .Returns(ValueTask.FromResult<IJSVoidResult>(null));
#pragma warning restore BL0016

        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "tester"), new Claim(Constants.TeamKeyCookie, _claimedTeam)], "Test"));
        return new TeamStateService(_teamService.Object, _navigation, _local.Object, js.Object, new FixedAuthState(principal), Options.Create(_options), null, _withEntry ? _entry.Object : null);
    }

    private string[] TabTeamsWritten() => _js.Where(x => x.Identifier == SetTabTeam).Select(x => (string)x.Args[1]).ToArray();

    // ---- the tab remembers its team

    [Fact]
    public async Task ResolvingTheSelection_RemembersItForThisTab_UnderTheKeyTheBrowserReads()
    {
        await CreateSut().GetSelectedTeamAsync();

        var write = Assert.Single(_js, x => x.Identifier == SetTabTeam);
        Assert.Equal([Constants.TabTeamSessionStorageKey, TeamA], write.Args);
        Assert.Empty(_navigation.Navigations);
    }

    [Fact]
    public async Task ResolvingAgain_WhenNothingChanged_DoesNotWriteAgain()
    {
        var sut = CreateSut();

        await sut.GetSelectedTeamAsync();
        await sut.GetSelectedTeamAsync();

        Assert.Equal([TeamA], TabTeamsWritten());
    }

    /// <summary>The connection the reload makes reads the tab's team, so it is written first.</summary>
    [Fact]
    public async Task ResolvingToAnotherTeam_RemembersItForThisTab_BeforeReloading()
    {
        _claimedTeam = "gone";
        _local.Setup(x => x.GetItemAsStringAsync(Constants.SelectedTeamLocalStorageKey, It.IsAny<CancellationToken>())).ReturnsAsync(TeamB);

        await CreateSut().GetSelectedTeamAsync();

        Assert.Equal([TeamB], TabTeamsWritten());
        Assert.True(_events.IndexOf($"tab:{TeamB}") < _events.FindIndex(x => x.StartsWith("nav:")), string.Join(", ", _events));
        Assert.True(Assert.Single(_navigation.Navigations).ForceLoad);
    }

    [Fact]
    public async Task ChoosingATeam_RemembersItForThisTab_BeforeReloading()
    {
        var sut = CreateSut();
        await sut.GetSelectedTeamAsync();

        await sut.SetSelectedTeamAsync(Team(TeamB, "Beta"));

        Assert.Equal([TeamA, TeamB], TabTeamsWritten());
        Assert.True(_events.IndexOf($"tab:{TeamB}") < _events.FindIndex(x => x.StartsWith("nav:")), string.Join(", ", _events));
    }

    /// <summary>The caller asked for the team, so the tab comes back from the step-up to it.</summary>
    [Fact]
    public async Task ChoosingATeamThatWaitsForAStepUp_RemembersItForThisTab()
    {
        _withEntry = true;
        _entry.Setup(x => x.CheckAsync(TeamB, It.IsAny<CancellationToken>())).ReturnsAsync(TeamEntryDecision.StepUp("https://id.example/step-up"));
        var sut = CreateSut();
        await sut.GetSelectedTeamAsync();

        await sut.SetSelectedTeamAsync(Team(TeamB, "Beta"));

        Assert.Equal([TeamA, TeamB], TabTeamsWritten());
        _entry.Verify(x => x.StepUp(It.IsAny<TeamEntryRefusal>()), Times.Once);
    }

    [Fact]
    public async Task ATeamTheEntryGuardRefuses_IsNotRememberedForThisTab()
    {
        _withEntry = true;
        _entry.Setup(x => x.CheckAsync(TeamA, It.IsAny<CancellationToken>())).ReturnsAsync(TeamEntryDecision.Deny("Not here."));

        await CreateSut().GetSelectedTeamAsync();

        Assert.Empty(TabTeamsWritten());
    }

    [Fact]
    public async Task WhileStaticallyRendered_NothingIsWrittenToTheBrowser()
    {
        _local.Setup(x => x.GetItemAsStringAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("JavaScript interop calls cannot be issued at this time. This is because the component is being statically rendered."));

        await CreateSut().GetSelectedTeamAsync();

        Assert.Empty(_js);
    }

    // ---- a link opens a team

    [Fact]
    public async Task ALink_ToAnotherTeam_SelectsIt_RemembersIt_AndReloadsWithoutTheParameter()
    {
        ArriveAt($"{Page}?selectTeam={TeamB}&view=open");
        var sut = CreateSut();

        var team = await sut.GetSelectedTeamAsync();

        Assert.Equal(TeamB, team.Key);
        Assert.Equal([TeamB], TabTeamsWritten());
        Assert.Contains(_js, x => x.Identifier == "eval" && ((string)x.Args[0]).Contains($"selected_team_id={TeamB}"));
        var navigation = Assert.Single(_navigation.Navigations);
        Assert.Equal($"{Page}?view=open", navigation.Uri);
        Assert.True(navigation.ForceLoad);
        Assert.True(navigation.Replace);
    }

    [Fact]
    public async Task ALink_ToTheTeamTheTabIsIn_TakesTheParameterOut_WithoutReloading()
    {
        ArriveAt($"{Page}?selectTeam={TeamA}");

        var team = await CreateSut().GetSelectedTeamAsync();

        Assert.Equal(TeamA, team.Key);
        var navigation = Assert.Single(_navigation.Navigations);
        Assert.Equal(Page, navigation.Uri);
        Assert.False(navigation.ForceLoad);
        Assert.True(navigation.Replace);
    }

    /// <summary>The link chooses, it grants nothing: a team the caller may not see is not selected, and the link is spent.</summary>
    [Fact]
    public async Task ALink_ToATeamTheCallerCannotSee_ChangesNothing_AndIsTakenOut()
    {
        ArriveAt($"{Page}?selectTeam=someone-elses");

        var team = await CreateSut().GetSelectedTeamAsync();

        Assert.Equal(TeamA, team.Key);
        var navigation = Assert.Single(_navigation.Navigations);
        Assert.Equal(Page, navigation.Uri);
        Assert.False(navigation.ForceLoad);
    }

    [Fact]
    public async Task ALink_IsReadWithoutRegardToTheParametersCase()
    {
        ArriveAt($"{Page}?SELECTTEAM={TeamB}");

        var team = await CreateSut().GetSelectedTeamAsync();

        Assert.Equal(TeamB, team.Key);
        Assert.Equal(Page, Assert.Single(_navigation.Navigations).Uri);
    }

    [Fact]
    public async Task ALink_UnderANameTheHostChose_IsHonoured()
    {
        _options.TeamLinkParameter = "org";
        ArriveAt($"{Page}?org={TeamB}");

        var team = await CreateSut().GetSelectedTeamAsync();

        Assert.Equal(TeamB, team.Key);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public async Task WithLinksTurnedOff_TheParameterIsIgnored_AndLeftInTheAddress(string name)
    {
        _options.TeamLinkParameter = name;
        ArriveAt($"{Page}?selectTeam={TeamB}");

        var team = await CreateSut().GetSelectedTeamAsync();

        Assert.Equal(TeamA, team.Key);
        Assert.Empty(_navigation.Navigations);
    }

    /// <summary>The step-up comes back to the address it left, so the link still in it is applied then.</summary>
    [Fact]
    public async Task ALink_TheEntryGuardRefuses_StaysInTheAddress()
    {
        _withEntry = true;
        _entry.Setup(x => x.CheckAsync(TeamB, It.IsAny<CancellationToken>())).ReturnsAsync(TeamEntryDecision.Deny("Not here."));
        ArriveAt($"{Page}?selectTeam={TeamB}");

        var team = await CreateSut().GetSelectedTeamAsync();

        Assert.Null(team);
        Assert.Empty(_navigation.Navigations);
        Assert.Empty(TabTeamsWritten());
    }

    /// <summary>Choosing a team later reloads the page; the link left in the address must not take the tab back to the team it named.</summary>
    [Fact]
    public async Task ChoosingATeam_WithALinkStillInTheAddress_ReloadsWithoutIt()
    {
        _withEntry = true;
        _entry.Setup(x => x.CheckAsync(TeamB, It.IsAny<CancellationToken>())).ReturnsAsync(TeamEntryDecision.Deny("Not here."));
        ArriveAt($"{Page}?selectTeam={TeamB}");
        var sut = CreateSut();
        await sut.GetSelectedTeamAsync();

        await sut.SetSelectedTeamAsync(Team(TeamA, "Alpha"));

        var navigation = Assert.Single(_navigation.Navigations);
        Assert.Equal(Page, navigation.Uri);
        Assert.True(navigation.ForceLoad);
    }

    /// <summary>
    /// A link is read when the tab arrives. A resolution made later in the same tab, here because the held team went away, does not read the address
    /// again: it falls back to the caller's first team, not to the one an address names.
    /// </summary>
    [Fact]
    public async Task ALink_IsReadOnlyWhenTheTabArrives()
    {
        var sut = CreateSut();
        await sut.GetSelectedTeamAsync();
        _teamService.Setup(x => x.GetTeamPageAsync(It.IsAny<TeamPageRequest>())).ReturnsAsync(() => new TeamPage([TeamSummary.Of(Team(TeamB, "Beta")), TeamSummary.Of(Team("team-c", "Gamma"))], null));
        _navigation.MoveTo($"{Page}?selectTeam=team-c");

        var team = await sut.GetSelectedTeamAsync();

        Assert.Equal(TeamB, team.Key);
    }

    [Fact]
    public async Task BeforeThePageHasAnAddress_ResolvingDoesNotThrow()
    {
        _navigation = RecordingNavigationManager.NotInitialised();

        var exception = await Record.ExceptionAsync(() => CreateSut().GetSelectedTeamAsync());

        Assert.Null(exception);
    }

    private sealed class RecordingNavigationManager : NavigationManager
    {
        private List<string> _events;

        private RecordingNavigationManager()
        {
        }

        public RecordingNavigationManager(string uri, List<string> events = null)
        {
            _events = events;
            Initialize("https://localhost/", uri);
        }

        public static RecordingNavigationManager NotInitialised() => new();

        public List<(string Uri, bool ForceLoad, bool Replace)> Navigations { get; } = [];

        public void Record(List<string> events) => _events = events;

        public void MoveTo(string uri) => Uri = uri;

        protected override void NavigateToCore(string uri, NavigationOptions options)
        {
            var absolute = ToAbsoluteUri(uri).ToString();
            Navigations.Add((absolute, options.ForceLoad, options.ReplaceHistoryEntry));
            _events?.Add($"nav:{absolute}");
        }
    }

    private sealed class FixedAuthState(ClaimsPrincipal principal) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(principal));
    }
}
