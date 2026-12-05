using System.Security.Claims;
using Blazored.LocalStorage;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Moq;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// Constructing the team state where there is no circuit yet: middleware and authorization handlers resolve it on a plain request, where the
/// <see cref="NavigationManager"/> is not initialised, and it must not throw there (Tharga/Team#611).
/// </summary>
/// <remarks>
/// <b>The shape it took</b>: with a team entry guard registered and step-up on navigation on, the constructor subscribed to navigation, which asserts
/// that the navigation manager is initialised. A host whose authorization handler depended on the team state answered every request it authorized
/// with a 500, while navigation inside an open circuit kept working.
/// </remarks>
public class TeamStateServiceOutsideACircuitTests
{
    private const string TeamKey = "team-1";

    private readonly Mock<ITeamService> _teamService = new();
    private readonly Mock<ILocalStorageService> _local = new();
    private readonly Mock<ITeamEntryService> _entry = new();
    private readonly LateNavigationManager _navigation = new();
    private readonly ThargaBlazorOptions _options = new();
    private readonly ClaimsPrincipal _principal;

    public TeamStateServiceOutsideACircuitTests()
    {
        var team = new Mock<ITeam>();
        team.SetupGet(x => x.Key).Returns(TeamKey);
        team.SetupGet(x => x.Name).Returns("Acme");
        _teamService.Setup(x => x.GetTeamPageAsync(It.IsAny<TeamPageRequest>())).ReturnsAsync(() => new TeamPage([TeamSummary.Of(team.Object)], null));
        _local.Setup(x => x.GetItemAsStringAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((string)null);
        _entry.Setup(x => x.CheckAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(TeamEntryDecision.Allow);
        _options.TeamEntry.StepUpWhenOnlyTeam = false;

        _principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "tester"), new Claim(Constants.TeamKeyCookie, TeamKey)], "Test"));
    }

    private TeamStateService CreateSut()
        => new(_teamService.Object, _navigation, _local.Object, Mock.Of<IJSRuntime>(), new FixedAuthState(_principal), Options.Create(_options), null, _entry.Object);

    private void StepUpIsRequired()
        => _entry.Setup(x => x.CheckAsync(TeamKey, It.IsAny<CancellationToken>())).ReturnsAsync(TeamEntryDecision.StepUp("https://id.example/step-up"));

    [Fact]
    public void Constructing_BeforeTheNavigationManagerIsInitialised_DoesNotThrow()
    {
        var exception = Record.Exception(() => CreateSut());

        Assert.Null(exception);
    }

    [Fact]
    public void Disposing_AServiceThatNeverFollowedNavigation_DoesNotThrow()
    {
        var sut = CreateSut();

        var exception = Record.Exception(sut.Dispose);

        Assert.Null(exception);
    }

    [Fact]
    public async Task AStepUpThatWaits_BeforeThePageHasStarted_DoesNotThrow()
    {
        StepUpIsRequired();
        var sut = CreateSut();

        var exception = await Record.ExceptionAsync(sut.GetSelectedTeamAsync);

        Assert.Null(exception);
    }

    /// <summary>The service outlives the moment it was built: once the page has started, a step-up that waits is done when the caller moves on.</summary>
    [Fact]
    public async Task BuiltBeforeThePageStarted_AStepUpThatWaits_IsStillDoneOnTheNextPage()
    {
        StepUpIsRequired();
        var sut = CreateSut();
        _navigation.Start();

        await sut.GetSelectedTeamAsync();
        _navigation.GoTo("invoices");

        _entry.Verify(x => x.StepUp(It.Is<TeamEntryRefusal>(r => r.TeamKey == TeamKey)), Times.Once);
    }

    [Fact]
    public async Task WithStepUpOnNavigationOff_GoingToAnotherPage_SendsNobodyAnywhere()
    {
        StepUpIsRequired();
        _options.TeamEntry.StepUpOnNavigation = false;
        var sut = CreateSut();
        _navigation.Start();

        await sut.GetSelectedTeamAsync();
        _navigation.GoTo("invoices");

        _entry.Verify(x => x.StepUp(It.IsAny<TeamEntryRefusal>()), Times.Never);
    }

    [Fact]
    public async Task AfterDisposing_GoingToAnotherPage_SendsNobodyAnywhere()
    {
        StepUpIsRequired();
        var sut = CreateSut();
        _navigation.Start();
        await sut.GetSelectedTeamAsync();

        sut.Dispose();
        _navigation.GoTo("invoices");

        _entry.Verify(x => x.StepUp(It.IsAny<TeamEntryRefusal>()), Times.Never);
    }

    /// <summary>A navigation manager as a plain request has it: not initialised until <see cref="Start"/>, as a circuit does when it begins.</summary>
    private sealed class LateNavigationManager : NavigationManager
    {
        public void Start() => Initialize("https://localhost/", "https://localhost/");

        public void GoTo(string relative)
        {
            Uri = ToAbsoluteUri(relative).ToString();
            NotifyLocationChanged(isInterceptedLink: true);
        }

        protected override void NavigateToCore(string uri, NavigationOptions options)
        {
        }
    }

    private sealed class FixedAuthState(ClaimsPrincipal principal) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(principal));
    }
}
