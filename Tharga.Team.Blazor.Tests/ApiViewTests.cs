using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Radzen;
using Tharga.Team.Blazor.Features.Api;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Framework;
using Tharga.Team.Service;

namespace Tharga.Team.Blazor.Tests;

/// <summary>The API page in one component: which tabs it has, who sees them, and what the host puts in them.</summary>
public class ApiViewTests : BunitContext
{
    private readonly Mock<ITeamStateService> _teams = new();
    private readonly Mock<IApiToolCatalog> _catalog = new();
    private readonly CallerWithScope _caller = new();

    public ApiViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<ApiKeyView>("<p>the keys</p>");
        Services.AddSingleton(_teams.Object);
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddSingleton<AuthenticationStateProvider>(_caller);
        Services.AddSingleton(Options.Create(new ThargaBlazorOptions { Title = "My Site" }));
        Services.AddRadzenComponents();
        _teams.Setup(x => x.GetSelectedTeamAsync()).ReturnsAsync(Team("acme"));
        _catalog.SetupGet(x => x.EndpointPath).Returns("/mcp");
        _catalog.Setup(x => x.GetToolsAsync(It.IsAny<ClaimsPrincipal>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync([]);
    }

    private static ITeam Team(string key) => Mock.Of<ITeam>(x => x.Key == key && x.Name == key);

    private void AddAll()
    {
        Services.AddSingleton(Mock.Of<IApiKeyManagementService>());
        Services.AddSingleton(new ThargaControllerOptions());
        Services.AddSingleton(_catalog.Object);
    }

    private static string[] Tabs(IRenderedComponent<ApiView> view)
        => [.. view.FindAll(".rz-tabview-nav .rz-tabview-title").Select(x => x.TextContent.Trim())];

    private void OpenAt(string tab) => Services.GetRequiredService<NavigationManager>().NavigateTo($"/api?tab={tab}");

    [Fact]
    public void WithNothingSet_ATabIsShown_ForWhatTheApplicationHas()
    {
        AddAll();

        Assert.Equal(["Keys", "REST", "MCP"], Tabs(Render<ApiView>()));
    }

    [Fact]
    public void WithNothingSet_WhatTheApplicationLacks_HasNoTab()
    {
        Services.AddSingleton(new ThargaControllerOptions());

        Assert.Equal(["REST"], Tabs(Render<ApiView>()));
    }

    [Fact]
    public void ATabTurnedOff_IsNotShown()
    {
        AddAll();

        Assert.Equal(["REST"], Tabs(Render<ApiView>(p => p.Add(x => x.ShowKeys, false).Add(x => x.ShowMcp, false))));
        Assert.Equal(["Keys", "MCP"], Tabs(Render<ApiView>(p => p.Add(x => x.ShowRest, false))));
    }

    [Fact]
    public void ATabTurnedOn_IsShown_WhenTheToolkitDoesNotKnowOfIt()
        => Assert.Equal(["REST", "MCP"], Tabs(Render<ApiView>(p => p.Add(x => x.ShowRest, true).Add(x => x.ShowMcp, true))));

    [Theory]
    [InlineData(null, null)]
    [InlineData("acme", ScopeNames.Other)]
    [InlineData("beta", ApiKeyScopes.Manage)]
    public void KeysTurnedOn_IsNotShown_WithoutTheScopeOnTheSelectedTeam(string team, string scope)
    {
        AddAll();
        _caller.Become(team, scope);

        var view = Render<ApiView>(p => p.Add(x => x.ShowKeys, true).Add(x => x.Keys, "<p>the host's keys</p>"));

        Assert.Equal(["REST", "MCP"], Tabs(view));
        Assert.DoesNotContain("the host's keys", view.Markup);
    }

    [Fact]
    public void Keys_IsNotShown_WithoutATeam()
    {
        AddAll();
        _teams.Setup(x => x.GetSelectedTeamAsync()).ReturnsAsync((ITeam)null);

        Assert.Equal(["REST", "MCP"], Tabs(Render<ApiView>()));
    }

    [Fact]
    public void Keys_ComesAndGoes_WithTheSelectedTeam_AndTheCallersClaims()
    {
        AddAll();
        var view = Render<ApiView>();

        _teams.Raise(x => x.SelectedTeamChangedEvent += null, _teams.Object, new SelectedTeamChangedEventArgs(Team("beta")));
        view.WaitForAssertion(() => Assert.Equal(["REST", "MCP"], Tabs(view)));

        _caller.Become("beta", ApiKeyScopes.Manage);
        view.WaitForAssertion(() => Assert.Equal(["Keys", "REST", "MCP"], Tabs(view)));

        _caller.Become("beta", null);
        view.WaitForAssertion(() => Assert.Equal(["REST", "MCP"], Tabs(view)));
    }

    [Theory]
    [InlineData("keys", "the keys")]
    [InlineData("rest", "curl -H")]
    [InlineData("mcp", "mcpServers")]
    public void TheAddress_OpensTheTab_WithThePartInIt(string tab, string content)
    {
        AddAll();
        OpenAt(tab);

        Assert.Contains(content, Render<ApiView>().Markup);
    }

    [Theory]
    [InlineData("keys", "own keys", "the keys")]
    [InlineData("rest", "own rest", "curl -H")]
    [InlineData("mcp", "own mcp", "mcpServers")]
    public void TheHostsContent_IsShownInTheTab_InPlaceOfThePart(string tab, string content, string part)
    {
        AddAll();
        OpenAt(tab);

        var view = Render<ApiView>(p => p.Add(x => x.Keys, "own keys").Add(x => x.Rest, "own rest").Add(x => x.Mcp, "own mcp"));

        Assert.Contains(content, view.Markup);
        Assert.DoesNotContain(part, view.Markup);
    }

    [Fact]
    public void ThePrompt_SendsTheUserToThisPage_ForAKey()
    {
        AddAll();
        OpenAt("mcp");

        Assert.Contains("create a key at http://localhost/api and", Render<ApiView>().Find("pre").TextContent);
    }

    [Fact]
    public void WithoutTheKeysTab_ThePrompt_DoesNotSendTheUserHere()
    {
        AddAll();
        OpenAt("mcp");

        Assert.Contains("create a key at http://localhost/ and", Render<ApiView>(p => p.Add(x => x.ShowKeys, false)).Find("pre").TextContent);
    }

    private static class ScopeNames
    {
        public const string Other = "other:read";
    }

    private sealed class CallerWithScope : AuthenticationStateProvider
    {
        private ClaimsPrincipal _user = Holding("acme", ApiKeyScopes.Manage);

        private static ClaimsPrincipal Holding(string team, string scope)
        {
            List<Claim> claims = [new(ClaimTypes.NameIdentifier, "user-1")];
            if (team != null) claims.Add(new(TeamClaimTypes.TeamKey, team));
            if (scope != null) claims.Add(new(TeamClaimTypes.Scope, scope));

            return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        }

        private Task<AuthenticationState> State => Task.FromResult(new AuthenticationState(_user));

        public override Task<AuthenticationState> GetAuthenticationStateAsync() => State;

        public void Become(string team, string scope)
        {
            _user = Holding(team, scope);
            NotifyAuthenticationStateChanged(State);
        }
    }
}
