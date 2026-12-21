using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Radzen;
using Tharga.Team.Blazor.Features.Api;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Framework;
using Tharga.Team.Service;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// <c>ShowExpiry</c> puts an Expiry column in the key grid, so a user who follows an expiry mail can see which key expires, and when,
/// without hovering every row (Tharga/Team#664).
/// </summary>
public class ApiKeyViewExpiryColumnTests : BunitContext
{
    private const string Team = "team-1";
    private const string ExpiryHeader = "Expiry Date";
    private const string ExpiredStyle = "color: red";

    private static readonly DateTime Future = new(2099, 3, 4, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Past = new(2001, 2, 3, 0, 0, 0, DateTimeKind.Utc);

    private readonly Mock<IApiKeyAdministrationService> _store = new();

    private static IApiKey Key(string name, DateTime? expiry)
    {
        var key = new Mock<IApiKey>();
        key.SetupGet(x => x.Key).Returns(name);
        key.SetupGet(x => x.Name).Returns(name);
        key.SetupGet(x => x.TeamKey).Returns(Team);
        key.SetupGet(x => x.ExpiryDate).Returns(expiry);
        key.SetupGet(x => x.Tags).Returns(Array.Empty<Tag>());
        return key.Object;
    }

    private IRenderedComponent<ApiKeyView> RenderKeys(bool? showExpiry, params IApiKey[] keys)
    {
        var team = new Mock<ITeam>();
        team.SetupGet(x => x.Key).Returns(Team);
        team.SetupGet(x => x.Name).Returns("Acme");
        var teamState = new Mock<ITeamStateService>();
        teamState.Setup(x => x.GetSelectedTeamAsync()).ReturnsAsync(team.Object);

        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.Name, "alice"),
            new Claim(TeamClaimTypes.TeamKey, Team),
            new Claim(TeamClaimTypes.MemberKey, "member-1"),
            new Claim(TeamClaimTypes.AccessLevel, nameof(AccessLevel.Administrator)),
            new Claim(TeamClaimTypes.Scope, ApiKeyScopes.Manage)
        ], "circuit"));
        var auth = new Mock<AuthenticationStateProvider>();
        auth.Setup(x => x.GetAuthenticationStateAsync()).ReturnsAsync(new AuthenticationState(principal));

        _store.Setup(x => x.GetKeysAsync(Team)).Returns(keys.ToAsyncEnumerable());

        var http = new Mock<IHttpContextAccessor>();
        var options = Options.Create(new ApiKeyOptions { AdvancedMode = true });

        Services.AddSingleton(teamState.Object);
        Services.AddSingleton(auth.Object);
        Services.AddSingleton<IApiKeyManagementService>(new ApiKeyManagementService(_store.Object, http.Object, options, principalAccessor: new BlazorTeamPrincipalAccessor(http.Object, auth.Object)));
        Services.AddSingleton(Options.Create(new ThargaBlazorOptions()));
        Services.AddSingleton(options);
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("Server", true));

        return Render<ApiKeyView>(p =>
        {
            if (showExpiry.HasValue) p.Add(x => x.ShowExpiry, showExpiry.Value);
        });
    }

    private static IReadOnlyList<string> Headers(IRenderedComponent<ApiKeyView> view)
        => view.FindAll("th .rz-column-title-content").Select(x => x.TextContent.Trim()).ToArray();

    [Fact]
    public void ByDefault_TheGridHasNoExpiryColumn()
    {
        var view = RenderKeys(showExpiry: null, Key("build", Future));

        view.WaitForAssertion(() => Assert.Contains("build", view.Markup));
        Assert.DoesNotContain(ExpiryHeader, Headers(view));
    }

    [Fact]
    public void WithShowExpiry_EachKeyShowsItsExpiryDate()
    {
        var view = RenderKeys(showExpiry: true, Key("build", Future));

        view.WaitForAssertion(() => Assert.Contains(ExpiryHeader, Headers(view)));
        Assert.Contains("2099-03-04", view.Markup);
    }

    [Fact]
    public void WithShowExpiry_AKeyWithoutExpirySaysSo()
    {
        var view = RenderKeys(showExpiry: true, Key("forever", null));

        view.WaitForAssertion(() => Assert.Contains(ExpiryHeader, Headers(view)));
        Assert.Contains(ApiKeyViewText.NoExpiry.Default, view.Markup);
    }

    [Fact]
    public void WithShowExpiry_AnExpiredKeyIsShownInRed()
    {
        var view = RenderKeys(showExpiry: true, Key("old", Past), Key("new", Future));

        view.WaitForAssertion(() => Assert.Contains(ExpiryHeader, Headers(view)));
        Assert.Single(view.FindAll($"[style*='{ExpiredStyle}']"));
        Assert.Contains("2001-02-03", view.Find($"[style*='{ExpiredStyle}']").TextContent);
    }

    [Fact]
    public void WithShowExpiry_TheColumnSortsOnTheExpiryDate()
    {
        var view = RenderKeys(showExpiry: true, Key("build", Future));

        view.WaitForAssertion(() => Assert.Contains(ExpiryHeader, Headers(view)));
        var column = view.FindComponents<Radzen.Blazor.RadzenDataGridColumn<ApiKeyModel>>().Single(x => x.Instance.Title == ExpiryHeader);
        Assert.True(column.Instance.Sortable);
        Assert.Equal(nameof(ApiKeyModel.ExpiryDate), column.Instance.GetSortProperty());
    }
}
