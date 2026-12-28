using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Radzen;
using Tharga.Team;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Framework;
using Tharga.Team.MongoDB;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The open list of the selector is as wide as its widest team (Tharga/Team#684). Radzen moves an open list out of the
/// selector to the end of the body, so the rule is tried on the list there.
/// </summary>
public partial class TeamSelectorListWidthTests : BunitContext
{
    private const string Panel = ".rz-dropdown-panel";

    [Fact]
    public void TheWidthRule_ReachesTheList_MovedToTheBody()
    {
        RegisterServices();
        var selector = Render<TeamSelector>();

        var body = BodyWith(selector.Find(Panel));

        Assert.Single(body.QuerySelectorAll(WidthRuleSelector(selector)));
    }

    [Fact]
    public void TheWidthRule_LeavesOtherListsAlone()
    {
        RegisterServices();
        var selector = Render<TeamSelector>();
        var other = Render<TeamSelector>();

        var body = BodyWith(other.Find(Panel));

        Assert.Empty(body.QuerySelectorAll(WidthRuleSelector(selector)));
    }

    [Fact]
    public void TheWidthRule_StillReachesTheList_AfterARender()
    {
        RegisterServices();
        var selector = Render<TeamSelector>();
        var before = selector.Find(Panel).Id;

        selector.Render();

        Assert.Equal(before, selector.Find(Panel).Id);
        Assert.Single(BodyWith(selector.Find(Panel)).QuerySelectorAll(WidthRuleSelector(selector)));
    }

    private static string WidthRuleSelector(IRenderedComponent<TeamSelector> selector)
    {
        var css = Comment().Replace(string.Concat(selector.FindAll("style").Select(x => x.TextContent)), "");
        return Assert.Single(WidthRule().Matches(css)).Groups["selector"].Value.Trim();
    }

    private static IElement BodyWith(IElement panel)
        => new HtmlParser().ParseDocument($"<body><main></main>{panel.OuterHtml}</body>").Body;

    private void RegisterServices()
    {
        ITeam[] teams =
        [
            new DefaultTeamEntity { Key = "alpha", Name = "Alpha", Members = [] },
            new DefaultTeamEntity { Key = "beta", Name = "Beta", Members = [] }
        ];

        var directory = new Mock<ITeamDirectoryService>();
        directory.Setup(x => x.GetTeamPageAsync(It.IsAny<TeamPageRequest>())).ReturnsAsync(new TeamPage([.. teams.Select(TeamSummary.Of)], null));
        directory.Setup(x => x.IsSuspendedAsync(It.IsAny<string>())).ReturnsAsync(false);

        var state = new Mock<ITeamStateService>();
        state.Setup(x => x.GetSelectedTeamAsync()).ReturnsAsync(teams[0]);

        Services.AddSingleton(directory.Object);
        Services.AddSingleton(state.Object);
        Services.AddSingleton(Mock.Of<ITeamOversightService>());
        Services.AddSingleton(Mock.Of<IIconResolver>());
        Services.AddSingleton<IThargaTextProvider>(new DefaultThargaTextProvider());
        Services.AddSingleton<IOptions<ThargaBlazorOptions>>(Options.Create(new ThargaBlazorOptions()));
        Services.AddRadzenComponents();

        // Radzen's dropdown calls Radzen.preventArrows on first render; strict mode throws on it.
        JSInterop.Mode = JSRuntimeMode.Loose;
        this.AddAuthorization().SetAuthorized("alice");
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"(?<selector>[^{}]+)\{[^{}]*width:\s*max-content[^{}]*\}")]
    private static partial Regex WidthRule();
}
