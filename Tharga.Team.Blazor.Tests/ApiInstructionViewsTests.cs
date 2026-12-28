using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Moq;
using Radzen;
using Tharga.Team.Blazor.Features.Api;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Framework;
using Tharga.Team.Service;

namespace Tharga.Team.Blazor.Tests;

/// <summary>The parts of the API page: how REST and MCP are called, filled in for the application and the selected team, each usable on its own.</summary>
public class ApiInstructionViewsTests : BunitContext
{
    private const string ClipboardCall = "navigator.clipboard.writeText";

    private readonly Mock<ITeamStateService> _teams = new();
    private readonly Mock<IApiToolCatalog> _catalog = new();
    private readonly SwitchableAuthentication _authentication = new();

    public ApiInstructionViewsTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(_teams.Object);
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddSingleton<AuthenticationStateProvider>(_authentication);
        Services.AddSingleton(Options.Create(new ThargaBlazorOptions { Title = "Fish & Chips 2" }));
        Services.AddRadzenComponents();
        Select("Acme");
        _catalog.SetupGet(x => x.EndpointPath).Returns("/mcp");
        Offer(new ApiToolDescription { Name = "case.list", Description = "Lists the cases." });
    }

    private static ITeam Team(string name) => Mock.Of<ITeam>(x => x.Key == name && x.Name == name);

    private void Select(string name) => _teams.Setup(x => x.GetSelectedTeamAsync()).ReturnsAsync(name == null ? null : Team(name));

    private void Offer(params ApiToolDescription[] tools) => _catalog.Setup(x => x.GetToolsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(tools);

    private void OfferTo(string teamKey, params ApiToolDescription[] tools) => _catalog.Setup(x => x.GetToolsAsync(It.IsAny<ClaimsPrincipal>(), teamKey, It.IsAny<CancellationToken>())).ReturnsAsync(tools);

    private void SwitchTo(string name) => _teams.Raise(x => x.SelectedTeamChangedEvent += null, _teams.Object, new SelectedTeamChangedEventArgs(name == null ? null : Team(name)));

    private void AddRest(string swaggerPrefix = "swagger") => Services.AddSingleton(new ThargaControllerOptions { SwaggerRoutePrefix = swaggerPrefix });

    private void AddMcp() => Services.AddSingleton(_catalog.Object);

    private static string[] Blocks<T>(IRenderedComponent<T> view) where T : IComponent => [.. view.FindAll("pre").Select(x => x.TextContent)];

    [Fact]
    public void Rest_TellsHowACallIsAuthenticated_AndNamesTheVariableFromTheTitle()
    {
        AddRest();

        var view = Render<ApiRestView>();

        Assert.Contains(ApiKeyConstants.HeaderName, view.Markup);
        Assert.Contains("Acme", view.Markup);
        Assert.Equal([$"curl -H \"{ApiKeyConstants.HeaderName}: $FISH_CHIPS_2_API_KEY\" \"http://localhost/api/audit?take=5\""], Blocks(view));
    }

    [Fact]
    public void Rest_UsesWhatTheHostSets()
    {
        AddRest();

        var view = Render<ApiRestView>(p => p
            .Add(x => x.KeyVariable, "ACME_KEY")
            .Add(x => x.ExampleRequest, "/api/case")
            .Add(x => x.ExampleDescription, "This lists the cases.")
            .AddChildContent("<p id=own>Scalar</p>"));

        Assert.Equal([$"curl -H \"{ApiKeyConstants.HeaderName}: $ACME_KEY\" \"http://localhost/api/case\""], Blocks(view));
        Assert.Contains("This lists the cases.", view.Markup);
        Assert.DoesNotContain("audit", view.Markup);
        Assert.Equal("Scalar", view.Find("#own").TextContent);
    }

    [Fact]
    public void Rest_LinksLeaveTheApplicationInANewTab()
    {
        AddRest("docs");

        var view = Render<ApiRestView>();

        var links = view.FindAll("a");
        Assert.Equal(["docs", "openapi/v1.json"], links.Select(x => x.GetAttribute("href")));
        Assert.All(links, x => Assert.Equal("_blank", x.GetAttribute("target")));
        Assert.All(links, x => Assert.Contains("open_in_new", x.TextContent));
    }

    [Fact]
    public void Rest_WithoutTheToolkitsControllers_LinksOnlyWhereTheHostSays()
    {
        Assert.Empty(Render<ApiRestView>().FindAll("a"));
        Assert.Equal(["api-docs"], Render<ApiRestView>(p => p.Add(x => x.SwaggerPath, "api-docs")).FindAll("a").Select(x => x.GetAttribute("href")));
    }

    [Fact]
    public void Rest_AnEmptyPath_LeavesTheLinkOut()
    {
        AddRest();

        var view = Render<ApiRestView>(p => p.Add(x => x.SwaggerPath, "").Add(x => x.ExampleRequest, ""));

        Assert.Equal(["openapi/v1.json"], view.FindAll("a").Select(x => x.GetAttribute("href")));
        Assert.Empty(Blocks(view));
    }

    [Fact]
    public void Rest_FollowsTheSelectedTeam()
    {
        AddRest();
        var view = Render<ApiRestView>();

        SwitchTo("Beta");

        view.WaitForAssertion(() => Assert.Contains("Beta", view.Markup));
        Assert.DoesNotContain("Acme", view.Markup);
    }

    [Fact]
    public void Mcp_FillsInThePromptAndTheConfiguration()
    {
        AddMcp();

        var view = Render<ApiMcpView>();

        var blocks = Blocks(view);
        Assert.Equal(2, blocks.Length);
        Assert.Contains("team \"Acme\" in Fish & Chips 2", blocks[0]);
        Assert.Contains("http://localhost/mcp,", blocks[0]);
        Assert.Contains("FISH_CHIPS_2_API_KEY", blocks[0]);
        Assert.Contains("Do not ask me for the key", blocks[0]);
        var server = System.Text.Json.JsonDocument.Parse(blocks[1]).RootElement.GetProperty("mcpServers").GetProperty("fish-chips-2");
        Assert.Equal("http", server.GetProperty("type").GetString());
        Assert.Equal("http://localhost/mcp", server.GetProperty("url").GetString());
        Assert.Equal("${FISH_CHIPS_2_API_KEY}", server.GetProperty("headers").GetProperty(ApiKeyConstants.HeaderName).GetString());
    }

    [Fact]
    public void Mcp_UsesWhatTheHostSets()
    {
        AddMcp();

        var view = Render<ApiMcpView>(p => p
            .Add(x => x.ApplicationName, "The Case Site")
            .Add(x => x.ServerName, "cases")
            .Add(x => x.KeyVariable, "CASE_KEY")
            .Add(x => x.McpPath, "agents")
            .Add(x => x.KeysPath, "api")
            .AddChildContent("<p id=own>Skill</p>"));

        var blocks = Blocks(view);
        Assert.Contains("in The Case Site", blocks[0]);
        Assert.Contains("Name it cases. It is at http://localhost/agents,", blocks[0]);
        Assert.Contains("CASE_KEY", blocks[0]);
        Assert.Contains("create a key at http://localhost/api ", blocks[0]);
        Assert.Contains("\"cases\"", blocks[1]);
        Assert.Equal("Skill", view.Find("#own").TextContent);
    }

    [Fact]
    public void Mcp_ListsWhatTheServerOffers()
    {
        AddMcp();

        var view = Render<ApiMcpView>();

        Assert.Contains("case.list", view.Markup);
        Assert.Contains("Lists the cases.", view.Markup);
        Assert.DoesNotContain("case.list", Render<ApiMcpView>(p => p.Add(x => x.ShowTools, false)).Markup);
    }

    [Fact]
    public void Mcp_WithoutTheCatalog_StillTellsHowToConnect_AndListsNothing()
    {
        var view = Render<ApiMcpView>();

        Assert.Contains("http://localhost/mcp,", Blocks(view)[0]);
        Assert.DoesNotContain(ApiInstructionsText.McpToolsTitle.Default, view.Markup);
    }

    [Fact]
    public void Mcp_WithoutATeam_AsksForOne()
    {
        AddMcp();
        Select(null);

        var view = Render<ApiMcpView>();

        Assert.Empty(Blocks(view));
        Assert.Contains(ApiInstructionsText.McpNoTeam.Default, view.Markup);
    }

    [Fact]
    public void Mcp_FollowsTheSelectedTeam_AndTheCallersClaims()
    {
        AddMcp();
        var view = Render<ApiMcpView>();

        SwitchTo("Beta");
        view.WaitForAssertion(() => Assert.Contains("team \"Beta\"", Blocks(view)[0]));

        Offer(new ApiToolDescription { Name = "beta.only" });
        _authentication.Change();
        view.WaitForAssertion(() => Assert.Contains("beta.only", view.Markup));
        Assert.DoesNotContain("case.list", view.Markup);
    }

    [Fact]
    public void Mcp_ListsTheToolsOfTheSelectedTeam_WithoutWaitingForNewClaims()
    {
        AddMcp();
        OfferTo("Beta", new ApiToolDescription { Name = "beta.only" });
        var view = Render<ApiMcpView>();

        SwitchTo("Beta");

        view.WaitForAssertion(() => Assert.Contains("beta.only", view.Markup));
        Assert.DoesNotContain("case.list", view.Markup);
    }

    [Fact]
    public void NoPart_AsksForTheKey_OrHasAFieldForIt()
    {
        AddRest();
        AddMcp();

        Assert.Empty(Render<ApiRestView>().FindAll("input, textarea"));
        Assert.Empty(Render<ApiMcpView>().FindAll("input, textarea"));
    }

    [Fact]
    public async Task ACopyBlock_CopiesItsText_AndSaysSo()
    {
        JSInterop.SetupVoid(ClipboardCall, _ => true).SetVoidResult();
        var block = Render<ApiCopyBlock>(p => p.Add(x => x.Text, "a\nb"));

        await block.Find("button").ClickAsync(new());

        Assert.Equal("a\nb", JSInterop.Invocations[ClipboardCall].Single().Arguments.Single());
        Assert.Equal(ApiInstructionsText.Copied.Default, Services.GetRequiredService<NotificationService>().Messages.Single().Summary);
    }

    [Fact]
    public async Task ACopyBlock_SaysWhenTheBrowserRefuses()
    {
        JSInterop.SetupVoid(ClipboardCall, _ => true).SetException(new JSException("denied"));
        var block = Render<ApiCopyBlock>(p => p.Add(x => x.Text, "a"));

        await block.Find("button").ClickAsync(new());

        Assert.Equal(ApiInstructionsText.CopyRefused.Default, Services.GetRequiredService<NotificationService>().Messages.Single().Summary);
    }

    [Fact]
    public void AllText_GoesThroughTheTextProvider()
    {
        Services.AddSingleton<IThargaTextProvider>(new MarkingTextProvider());
        AddRest();
        AddMcp();

        var markup = Render<ApiRestView>().Markup + Render<ApiMcpView>().Markup;

        Assert.All([ApiInstructionsText.RestAuthentication, ApiInstructionsText.RestTeam, ApiInstructionsText.Swagger, ApiInstructionsText.OpenApiDescription, ApiInstructionsText.McpIntroduction, ApiInstructionsText.McpPrompt, ApiInstructionsText.McpToolsTitle, ApiInstructionsText.McpTool],
            key => Assert.Contains($"[{key.Key}]", markup));
    }

    private sealed class MarkingTextProvider : IThargaTextProvider
    {
        public Task<string> GetAsync(TextKey key) => Task.FromResult($"[{key.Key}]");
    }

    private sealed class SwitchableAuthentication : AuthenticationStateProvider
    {
        private static Task<AuthenticationState> State => Task.FromResult(new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "user-1")], "test"))));

        public override Task<AuthenticationState> GetAuthenticationStateAsync() => State;

        public void Change() => NotifyAuthenticationStateChanged(State);
    }
}
