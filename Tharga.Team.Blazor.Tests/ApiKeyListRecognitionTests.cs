using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Radzen;
using Radzen.Blazor;
using Tharga.Team.Blazor.Features.Api;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Framework;
using Tharga.Team.Service;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The key lists let a person tell keys apart once their values are hidden: the end of each key's value, whose personal key it is, who created every key,
/// and why a row's menu is short (Tharga/Team#662, #667).
/// </summary>
public class ApiKeyListRecognitionTests : BunitContext
{
    private const string Team = "team-1";
    private const string Value = "YWNtZTpGaXJzdFNlY3JldFZhbHVlMTIzNDU2Nzg5MA==";
    private const string Hint = "Xk3pQ2";
    private const string Mask = "**********";
    private const string Ellipsis = "…";
    private const string Anna = "Anna";
    private const string Admin = "Admin";
    private const string AnnaMember = "member-anna";
    private const string AdminMember = "member-admin";
    private const string Read = "support:all:read";
    private const string Manage = "support:all:manage";
    private const string ShowValue = "Show value";
    private const string HideValue = "Hide value";

    private static ApiKeyEntity Key(string name, string teamKey = Team, string apiKey = null, string hint = null, string owner = null, string creatorMember = null, string createdBy = null, string[] scopes = null) => new()
    {
        Key = name,
        Name = name,
        ApiKeyHash = "hash",
        TeamKey = teamKey,
        ApiKey = apiKey,
        KeyHint = hint,
        OwnerMemberKey = owner,
        CreatedByMemberKey = creatorMember,
        CreatedBy = createdBy,
        SystemScopes = scopes,
        Tags = []
    };

    private static ApiKeyEntity SystemKey(string name, string apiKey = null, string hint = null, string owner = null, string createdBy = null, string[] scopes = null)
        => Key(name, teamKey: null, apiKey: apiKey, hint: hint, owner: owner, createdBy: createdBy, scopes: scopes ?? [Read]);

    // --- the end of the value ---

    [Fact]
    public void ALockedKey_ShowsTheEndOfItsValue()
    {
        var view = RenderTeamView([Key("build", hint: Hint)]);

        view.WaitForAssertion(() => Assert.Contains(Ellipsis + Hint, view.Markup));
        Assert.DoesNotContain(Mask, view.Markup);
    }

    [Fact]
    public void AKeyFromBeforeHints_WhoseValueIsStillStored_ShowsTheEndOfThatValue()
    {
        var view = RenderTeamView([Key("build", apiKey: Value)]);

        view.WaitForAssertion(() => Assert.Contains(Ellipsis + Value[^6..], view.Markup));
        Assert.DoesNotContain(Value, view.Markup);
    }

    [Fact]
    public void AKeyWithNeitherAHintNorItsValue_IsMaskedAsBefore()
    {
        var view = RenderTeamView([Key("build")]);

        view.WaitForAssertion(() => Assert.Contains(Mask, view.Markup));
        Assert.DoesNotContain(Ellipsis, view.Markup);
    }

    [Fact]
    public async Task HidingTheValueAgain_ShowsTheEndOfItAgain()
    {
        var view = RenderTeamView([Key("build", apiKey: Value, hint: Value[^6..])]);
        view.WaitForAssertion(() => Assert.Contains(Ellipsis + Value[^6..], view.Markup));

        await ClickMenuItemAsync(view, ShowValue);
        view.WaitForAssertion(() => Assert.Contains(Value, view.Markup));
        await ClickMenuItemAsync(view, HideValue);

        view.WaitForAssertion(() => Assert.DoesNotContain(Value, view.Markup));
        Assert.Contains(Ellipsis + Value[^6..], view.Markup);
    }

    [Fact]
    public void ALockedSystemKey_ShowsTheEndOfItsValue()
    {
        var view = RenderSystemView([SystemKey("integration", hint: Hint)]);

        view.WaitForAssertion(() => Assert.Contains(Ellipsis + Hint, view.Markup));
        Assert.DoesNotContain(Mask, view.Markup);
    }

    [Fact]
    public async Task HidingASystemKeysValueAgain_ShowsTheEndOfItAgain()
    {
        var view = RenderSystemView([SystemKey("integration", apiKey: Value, hint: Value[^6..])]);

        await ClickMenuItemAsync(view, ShowValue);
        view.WaitForAssertion(() => Assert.Contains(Value, view.Markup));
        await ClickMenuItemAsync(view, HideValue);

        view.WaitForAssertion(() => Assert.DoesNotContain(Value, view.Markup));
        Assert.Contains(Ellipsis + Value[^6..], view.Markup);
    }

    // --- whose personal key ---

    [Fact]
    public void APersonalKey_NamesItsOwner_WhenItsCreatorIsItsOwner()
    {
        var view = RenderTeamView([Key("mine", owner: AnnaMember, creatorMember: AnnaMember, createdBy: Anna)]);

        view.WaitForAssertion(() => Assert.Equal(string.Format(ApiKeyViewText.PersonalBadgeHelpOwner.Default, Anna), PersonalBadgeTitle(view)));
    }

    /// <summary>An administrator can mint a personal key for someone else through the administration service; the creator is then not the owner.</summary>
    [Fact]
    public void APersonalKeyMadeForSomeoneElse_DoesNotPassItsCreatorOffAsItsOwner()
    {
        var view = RenderTeamView([Key("theirs", owner: AnnaMember, creatorMember: AdminMember, createdBy: Admin)]);

        view.WaitForAssertion(() => Assert.Equal(ApiKeyViewText.PersonalBadgeHelp.Default, PersonalBadgeTitle(view)));
    }

    [Fact]
    public void APersonalTeamKeyWithNoRecordedCreator_NamesNobody()
    {
        var view = RenderTeamView([Key("old", owner: AnnaMember, createdBy: Admin)]);

        view.WaitForAssertion(() => Assert.Equal(ApiKeyViewText.PersonalBadgeHelp.Default, PersonalBadgeTitle(view)));
    }

    /// <summary>The toolkit makes a personal system key only for whoever asks for it, so its creator is its owner.</summary>
    [Fact]
    public void APersonalSystemKey_NamesItsCreatorAsItsOwner()
    {
        var view = RenderSystemView([SystemKey("mine", owner: "user-anna", createdBy: Anna)]);

        view.WaitForAssertion(() => Assert.Equal(string.Format(ApiKeyViewText.PersonalBadgeHelpOwner.Default, Anna), PersonalBadgeTitle(view)));
    }

    // --- who created every key ---

    [Fact]
    public void ByDefault_TheGridHasNoCreatedByColumn()
    {
        var view = RenderTeamView([Key("build", createdBy: Anna)]);

        view.WaitForAssertion(() => Assert.Contains("build", view.Markup));
        Assert.DoesNotContain(ApiKeyViewText.CreatedBy.Default, Headers(view));
    }

    [Fact]
    public void WithShowCreatedBy_EachKeyShowsWhoCreatedIt()
    {
        var view = RenderTeamView([Key("build", createdBy: Anna), Key("auto")], p => p.Add(x => x.ShowCreatedBy, true));

        view.WaitForAssertion(() => Assert.Contains(ApiKeyViewText.CreatedBy.Default, Headers(view)));
        var cells = view.FindAll("td").Select(x => x.TextContent.Trim()).ToArray();
        Assert.Contains(Anna, cells);
        Assert.Contains(ApiKeyViewText.CreatedBySystem.Default, cells);
    }

    [Fact]
    public void WithShowCreatedBy_TheColumnSortsOnTheCreator()
    {
        var view = RenderTeamView([Key("build", createdBy: Anna)], p => p.Add(x => x.ShowCreatedBy, true));

        view.WaitForAssertion(() => Assert.Contains(ApiKeyViewText.CreatedBy.Default, Headers(view)));
        var column = view.FindComponents<RadzenDataGridColumn<ApiKeyModel>>().Single(x => x.Instance.Title == ApiKeyViewText.CreatedBy.Default);
        Assert.True(column.Instance.Sortable);
        Assert.Equal(nameof(ApiKeyModel.CreatedBy), column.Instance.GetSortProperty());
    }

    [Fact]
    public void WithShowCreatedBy_TheSystemGridShowsWhoCreatedEachKey()
    {
        var view = RenderSystemView([SystemKey("integration", createdBy: Anna)], showCreatedBy: true);

        view.WaitForAssertion(() => Assert.Contains(ApiKeyViewText.CreatedBy.Default, Headers(view)));
        Assert.Contains(Anna, view.FindAll("td").Select(x => x.TextContent.Trim()));
    }

    // --- why a row's menu is short ---

    [Fact]
    public void AKeyThatHoldsMoreThanTheCaller_SaysWhyInTheMenuItself()
    {
        var view = RenderSystemView([SystemKey("integration", scopes: [Read, Manage])], held: [Read]);

        OpenMenu(view);

        var entry = MenuItem(SystemApiKeyScopes.Oversee);
        Assert.Contains(Manage, entry.TextContent);
        Assert.DoesNotContain(Read + ",", entry.TextContent);
        Assert.Contains("rz-state-disabled", entry.ClassName);
    }

    [Fact]
    public void AKeyWithinWhatTheCallerHolds_GivesNoSuchReason()
    {
        var view = RenderSystemView([SystemKey("integration", scopes: [Read])], held: [Read, Manage]);

        OpenMenu(view);

        Assert.DoesNotContain(SystemApiKeyScopes.Oversee, Menu.Markup);
    }

    [Fact]
    public void TheCreatePicker_SaysBesideAScopeThatTheCallerDoesNotHoldIt()
    {
        var view = RenderSystemView([SystemKey("integration", scopes: [Read])], held: [Read]);
        var picker = view.FindComponent<RadzenDropDown<IEnumerable<string>>>();
        picker.Find(".rz-dropdown").Click();

        AssertMarkedAsNotHeld(picker);
    }

    [Fact]
    public async Task TheEditPicker_SaysBesideAScopeThatTheCallerDoesNotHoldIt()
    {
        var view = RenderSystemView([SystemKey("integration", scopes: [Read])], held: [Read]);
        OpenMenu(view);
        var item = MenuItem(SystemApiKeyViewText.EditScopes.Default);
        await Menu.InvokeAsync(() => item.Click());
        Dialogs.WaitForAssertion(() => Assert.NotEmpty(Dialogs.FindAll("[data-edit-scopes]")));
        var picker = Dialogs.FindComponent<RadzenDropDown<IEnumerable<string>>>();
        picker.Find(".rz-dropdown").Click();

        AssertMarkedAsNotHeld(picker);
    }

    private static void AssertMarkedAsNotHeld(IRenderedComponent<RadzenDropDown<IEnumerable<string>>> picker)
    {
        var mark = SystemApiKeyViewText.NotHeldMark.Default;
        var disabled = picker.FindAll(".rz-multiselect-item.rz-state-disabled").Single();
        var enabled = picker.FindAll(".rz-multiselect-item:not(.rz-state-disabled)").Single();

        Assert.Contains(Manage, disabled.TextContent);
        Assert.Contains(mark, disabled.TextContent);
        Assert.Contains(Read, enabled.TextContent);
        Assert.DoesNotContain(mark, enabled.TextContent);
    }

    // --- rendering ---

    private IRenderedComponent<RadzenContextMenu> Menu { get; set; }
    private IRenderedComponent<RadzenDialog> Dialogs { get; set; }

    private IRenderedComponent<ApiKeyView> RenderTeamView(IApiKey[] keys, Action<ComponentParameterCollectionBuilder<ApiKeyView>> parameters = null)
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
            new Claim(TeamClaimTypes.MemberKey, AnnaMember),
            new Claim(TeamClaimTypes.AccessLevel, nameof(AccessLevel.Administrator)),
            new Claim(TeamClaimTypes.Scope, ApiKeyScopes.Manage)
        ], "circuit"));
        var auth = new Mock<AuthenticationStateProvider>();
        auth.Setup(x => x.GetAuthenticationStateAsync()).ReturnsAsync(new AuthenticationState(principal));

        var service = new Mock<IApiKeyManagementService>();
        service.Setup(x => x.GetKeysAsync(Team, It.IsAny<PrivateKeyScope>(), It.IsAny<bool>())).Returns(() => keys.ToAsyncEnumerable());

        Services.AddSingleton(teamState.Object);
        Services.AddSingleton(auth.Object);
        Services.AddSingleton(service.Object);
        Services.AddSingleton(Options.Create(new ThargaBlazorOptions()));
        Services.AddSingleton(Options.Create(new ApiKeyOptions { AdvancedMode = true }));
        AddShared();
        RenderHosts();

        return Render<ApiKeyView>(parameters ?? (_ => { }));
    }

    private IRenderedComponent<SystemApiKeyView> RenderSystemView(IApiKey[] keys, string[] held = null, bool showCreatedBy = false)
    {
        var service = new Mock<ISystemApiKeyManagementService>();
        service.Setup(x => x.GetSystemKeysAsync(It.IsAny<PrivateKeyScope>())).Returns(() => keys.ToAsyncEnumerable());

        var registry = new SystemScopeRegistry();
        registry.Register(Read, "Read cases");
        registry.Register(Manage, "Answer cases");

        Services.AddSingleton(service.Object);
        Services.AddSingleton<ISystemScopeRegistry>(registry);
        Services.AddSingleton(Options.Create(new ApiKeyOptions()));
        AddShared();

        var authorization = this.AddAuthorization();
        authorization.SetAuthorized("alice");
        authorization.SetRoles(Roles.Developer);
        authorization.SetClaims((held ?? [Read, Manage]).Select(s => new Claim(TeamClaimTypes.SystemScope, s)).ToArray());
        RenderHosts();

        return Render<SystemApiKeyView>(p => p.Add(x => x.ShowCreatedBy, showCreatedBy));
    }

    private void AddShared()
    {
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private void RenderHosts()
    {
        SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("Server", true));
        Menu = Render<RadzenContextMenu>();
        Dialogs = Render<RadzenDialog>();
    }

    private static IReadOnlyList<string> Headers<T>(IRenderedComponent<T> view) where T : Microsoft.AspNetCore.Components.IComponent
        => view.FindAll("th .rz-column-title-content").Select(x => x.TextContent.Trim()).ToArray();

    private static string PersonalBadgeTitle<T>(IRenderedComponent<T> view) where T : Microsoft.AspNetCore.Components.IComponent
        => view.FindAll(".rz-badge").Single(x => x.TextContent.Trim() == ApiKeyViewText.Personal.Default).GetAttribute("title");

    private static void OpenMenu<T>(IRenderedComponent<T> view) where T : Microsoft.AspNetCore.Components.IComponent
        => view.FindAll("button").First(x => x.QuerySelector(".rz-button-icon-left")?.TextContent.Trim() == "more_vert").Click();

    private async Task ClickMenuItemAsync<T>(IRenderedComponent<T> view, string text) where T : Microsoft.AspNetCore.Components.IComponent
    {
        OpenMenu(view);
        var item = MenuItem(text);
        await Menu.InvokeAsync(() => item.Click());
    }

    private AngleSharp.Dom.IElement MenuItem(string text)
        => Menu.FindAll("li").SingleOrDefault(x => x.TextContent.Contains(text))
           ?? throw new Xunit.Sdk.XunitException($"No menu item with '{text}' in: {Menu.Markup}");
}
