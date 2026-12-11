using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Radzen;
using Radzen.Blazor;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// "Gravatar for this team": shown only where the host lets teams choose, for the selected team or the one given, with
/// the team's stored choice, the site's value beside "As the site", and saved as chosen.
/// </summary>
public class TeamIconSettingsViewRenderTests : BunitContext
{
    private const string SelectedTeam = "team-1";

    private readonly Mock<ITeamIconSettingsService> _service = new();
    private readonly IconSettings _settings = new() { AllowTeamOverride = true, GravatarEnabled = true, GravatarStyle = GravatarStyles.Identicon };

    private sealed class FakeAuthStateProvider(ClaimsPrincipal principal) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(principal));
    }

    private IRenderedComponent<TeamIconSettingsView> Render(TeamIconSettings stored = null, bool permitted = true, string selectedTeam = SelectedTeam, string teamKey = null)
    {
        if (permitted) _service.Setup(x => x.GetAsync(It.IsAny<string>())).ReturnsAsync(stored ?? TeamIconSettings.None);
        else _service.Setup(x => x.GetAsync(It.IsAny<string>())).ThrowsAsync(new UnauthorizedAccessException());

        var teamState = new Mock<ITeamStateService>();
        if (selectedTeam != null)
        {
            var team = new Mock<ITeam>();
            team.SetupGet(x => x.Key).Returns(selectedTeam);
            teamState.Setup(x => x.GetSelectedTeamAsync()).ReturnsAsync(team.Object);
        }

        var caller = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Email, "someone@example.com")], "Test"));

        Services.AddSingleton(_service.Object);
        Services.AddSingleton(teamState.Object);
        Services.AddSingleton(_settings);
        Services.AddSingleton<AuthenticationStateProvider>(new FakeAuthStateProvider(caller));
        Services.AddSingleton<IThargaTextProvider>(new DefaultThargaTextProvider());
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;

        return Render<TeamIconSettingsView>(p => p.Add(x => x.TeamKey, teamKey));
    }

    private static RadzenSelectBar<string> Gravatar(IRenderedComponent<TeamIconSettingsView> view)
        => view.FindComponent<RadzenSelectBar<string>>().Instance;

    [Fact]
    public void WhileTheHostDoesNotLetTeamsChoose_NothingIsShown()
    {
        _settings.AllowTeamOverride = false;

        var view = Render();

        Assert.Empty(view.FindAll("[data-team-icon-settings]"));
        _service.Verify(x => x.GetAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void TheSelectedTeamsChoice_IsShown()
    {
        var view = Render(new TeamIconSettings { GravatarEnabled = true, GravatarStyle = GravatarStyles.Retro });

        _service.Verify(x => x.GetAsync(SelectedTeam), Times.Once);
        Assert.Equal("on", Gravatar(view).Value);
        Assert.Equal(GravatarStyles.Retro, view.FindComponent<RadzenDropDown<string>>().Instance.Value);
        Assert.Contains("rz-border-primary", view.Find($"[data-style=\"{GravatarStyles.Retro}\"]").ClassName);
    }

    [Fact]
    public void ATeamFollowingTheSite_IsShownSo_WithTheSitesValue()
    {
        var view = Render();

        Assert.Equal("site", Gravatar(view).Value);
        Assert.Contains("As the site (On)", view.Markup);
        Assert.Contains($"As the site ({GravatarStyles.Identicon})", view.Markup);
        Assert.Contains("a hash of each member's e-mail address is sent to Gravatar", view.Markup);
    }

    [Fact]
    public void WithGravatarOff_NoStyleIsOffered()
    {
        var view = Render(new TeamIconSettings { GravatarEnabled = false });

        Assert.Equal("off", Gravatar(view).Value);
        Assert.Empty(view.FindComponents<RadzenDropDown<string>>());
        Assert.Empty(view.FindAll("[data-style]"));
    }

    [Fact]
    public void AGivenTeam_IsShownRatherThanTheSelectedOne()
    {
        Render(teamKey: "team-2");

        _service.Verify(x => x.GetAsync("team-2"), Times.Once);
    }

    [Fact]
    public void AReaderWithoutTeamManage_IsToldSo()
    {
        var view = Render(permitted: false);

        Assert.NotNull(view.Find("[data-not-permitted]"));
        Assert.Empty(view.FindAll("[data-save]"));
    }

    [Fact]
    public void WithNoTeamSelected_ItAsksForOne()
    {
        var view = Render(selectedTeam: null);

        Assert.Contains("Select a team to choose its Gravatar setting.", view.Markup);
        _service.Verify(x => x.GetAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Save_StoresWhatWasChosen()
    {
        var view = Render();

        await view.InvokeAsync(() => Gravatar(view).ValueChanged.InvokeAsync("on"));
        view.Find($"[data-style=\"{GravatarStyles.Wavatar}\"]").Click();
        view.Find("[data-save] button, button[data-save]").Click();

        _service.Verify(x => x.SaveAsync(SelectedTeam, new TeamIconSettings { GravatarEnabled = true, GravatarStyle = GravatarStyles.Wavatar }), Times.Once);
    }

    [Fact]
    public void Save_BackToTheSite_StoresNoChoice()
    {
        var view = Render(new TeamIconSettings { GravatarEnabled = false });

        view.InvokeAsync(() => Gravatar(view).ValueChanged.InvokeAsync("site"));
        view.Find("[data-save] button, button[data-save]").Click();

        _service.Verify(x => x.SaveAsync(SelectedTeam, TeamIconSettings.None), Times.Once);
    }
}
