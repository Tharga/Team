using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Radzen;
using Radzen.Blazor;
using Tharga.Team.Blazor.Features.Activity;
using Tharga.Team.Blazor.Features.Authentication;
using Tharga.Team.Blazor.Features.User;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The theme and language entries in <c>LoginDisplay</c>'s menu (Tharga/Team#648): absent without providers, the
/// switch shows and changes the host's theme, the language entry shows the current choice and applies a new one
/// through the dialog, and a failing provider hides its entry instead of breaking the menu.
/// </summary>
public class LoginDisplayUserMenuTests : BunitContext
{
    private readonly ThargaBlazorOptions _options = new();

    private sealed class FakeLanguages : IUserLanguageProvider
    {
        public UserLanguage[] Languages { get; init; } = [new("en", "English"), new("sv", "Svenska")];
        public string SiteLanguage { get; init; } = "en";
        public string Choice { get; set; }
        public List<string> Applied { get; } = [];

        public Task<UserLanguageChoices> GetAsync()
            => Task.FromResult(new UserLanguageChoices { Languages = Languages, SiteLanguage = SiteLanguage, Choice = Choice });

        public Task SetAsync(string language)
        {
            Applied.Add(language);
            Choice = language;
            return Task.CompletedTask;
        }
    }

    private IRenderedComponent<RadzenDialog> Dialogs { get; set; }

    private IRenderedComponent<LoginDisplay> RenderMenu(IUserThemeProvider theme = null, IUserLanguageProvider language = null, bool? showTheme = null, bool? showLanguage = null, bool radzen = true)
    {
        var users = new Mock<IUserService>();
        users.Setup(x => x.GetCurrentUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync((IUser)null);

        Services.AddSingleton(users.Object);
        Services.AddSingleton(new AvatarChangeNotifier());
        Services.AddSingleton<IOptions<ThargaBlazorOptions>>(Options.Create(_options));
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        if (theme != null) Services.AddSingleton(theme);
        if (language != null) Services.AddSingleton(language);
        if (radzen) Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;

        ComponentFactories.AddStub<ActivityWatcher>();
        ComponentFactories.AddStub<SessionWatch>();
        ComponentFactories.AddStub<UserAvatar>();

        this.AddAuthorization().SetAuthorized("alice").SetClaims(new Claim(ClaimTypes.Email, "alice@example.com"));

        if (radzen) Dialogs = Render<RadzenDialog>();
        return Render<LoginDisplay>(p => p.Add(x => x.ShowTheme, showTheme).Add(x => x.ShowLanguage, showLanguage));
    }

    private static Mock<IUserThemeProvider> Theme(UserTheme current)
    {
        var theme = new Mock<IUserThemeProvider>();
        theme.Setup(x => x.GetAsync()).ReturnsAsync(current);
        return theme;
    }

    private static bool SwitchIsOn(IRenderedComponent<LoginDisplay> view) => view.FindComponent<RadzenSwitch>().Instance.Value;

    private static string[] EntryOrder(IRenderedComponent<LoginDisplay> view)
        => view.FindComponents<RadzenProfileMenuItem>().Where(x => x.Instance.Visible).Select(x => x.Instance.Value ?? x.Instance.Icon).ToArray();

    [Fact]
    public void WithoutProviders_TheMenuHasNoThemeOrLanguageEntry()
    {
        _options.AddMenuItem("help", "myapp.menu.help", "Help", "/help");

        var view = RenderMenu();

        Assert.Empty(view.FindAll("[data-user-theme]"));
        Assert.Empty(view.FindAll("[data-user-language]"));
        Assert.Equal(["account_circle", "/help", "logout"], EntryOrder(view));
    }

    [Theory]
    [InlineData(UserTheme.Dark, true)]
    [InlineData(UserTheme.Light, false)]
    public void TheSwitch_ShowsTheCurrentTheme(UserTheme current, bool on)
    {
        var view = RenderMenu(theme: Theme(current).Object);

        Assert.Single(view.FindAll("li[data-user-theme]"));
        Assert.Contains(TeamMenuText.DarkMode.Default, view.Find("li[data-user-theme]").TextContent);
        Assert.Equal(on, SwitchIsOn(view));
    }

    [Fact]
    public void AClick_ChangesTheThemeThroughTheProvider()
    {
        var theme = Theme(UserTheme.Light);
        var view = RenderMenu(theme: theme.Object);

        view.Find("li[data-user-theme]").Click();

        theme.Verify(x => x.SetAsync(UserTheme.Dark), Times.Once);
        Assert.True(SwitchIsOn(view));

        view.Find("li[data-user-theme]").Click();

        theme.Verify(x => x.SetAsync(UserTheme.Light), Times.Once);
        Assert.False(SwitchIsOn(view));
    }

    [Fact]
    public void AThemeThatCannotBeChanged_StaysAsItWas()
    {
        var theme = Theme(UserTheme.Light);
        theme.Setup(x => x.SetAsync(It.IsAny<UserTheme>())).ThrowsAsync(new InvalidOperationException("no theme"));
        var view = RenderMenu(theme: theme.Object);

        view.Find("li[data-user-theme]").Click();

        Assert.False(SwitchIsOn(view));
    }

    [Fact]
    public void ShowThemeFalse_HidesTheSwitch_AndReadsNothing()
    {
        var theme = Theme(UserTheme.Dark);

        var view = RenderMenu(theme: theme.Object, showTheme: false);

        Assert.Empty(view.FindAll("[data-user-theme]"));
        theme.Verify(x => x.GetAsync(), Times.Never);
    }

    [Fact]
    public void AThemeProviderThatFails_HidesTheSwitch_AndTheMenuStillRenders()
    {
        var theme = new Mock<IUserThemeProvider>();
        theme.Setup(x => x.GetAsync()).ThrowsAsync(new InvalidOperationException("no theme"));

        var view = RenderMenu(theme: theme.Object);

        Assert.Empty(view.FindAll("[data-user-theme]"));
        Assert.Contains("logout", EntryOrder(view));
    }

    [Fact]
    public void TheLanguageEntry_NamesTheSitesLanguage_WhileTheUserFollowsIt()
    {
        var view = RenderMenu(language: new FakeLanguages());

        Assert.Contains(TeamMenuText.Language.Default, view.Find("li[data-user-language]").TextContent);
        Assert.Equal("English", view.Find("[data-user-language-current]").TextContent);
    }

    [Fact]
    public void TheLanguageEntry_NamesTheUsersOwnChoice()
    {
        var view = RenderMenu(language: new FakeLanguages { Choice = "sv" });

        Assert.Equal("Svenska", view.Find("[data-user-language-current]").TextContent);
    }

    [Fact]
    public void NoLanguages_HidesTheLanguageEntry()
    {
        var view = RenderMenu(language: new FakeLanguages { Languages = [] });

        Assert.Empty(view.FindAll("[data-user-language]"));
    }

    [Fact]
    public void ShowLanguageFalse_HidesTheLanguageEntry()
    {
        var view = RenderMenu(language: new FakeLanguages(), showLanguage: false);

        Assert.Empty(view.FindAll("[data-user-language]"));
    }

    [Fact]
    public void WithoutRadzensDialogService_TheLanguageEntryIsHidden_AndTheMenuStillRenders()
    {
        var view = RenderMenu(language: new FakeLanguages(), radzen: false);

        Assert.Empty(view.FindAll("[data-user-language]"));
        Assert.Contains("logout", EntryOrder(view));
    }

    [Fact]
    public void ALanguageProviderThatFails_HidesTheEntry_AndTheMenuStillRenders()
    {
        var language = new Mock<IUserLanguageProvider>();
        language.Setup(x => x.GetAsync()).ThrowsAsync(new InvalidOperationException("no languages"));

        var view = RenderMenu(language: language.Object);

        Assert.Empty(view.FindAll("[data-user-language]"));
        Assert.Contains("logout", EntryOrder(view));
    }

    [Fact]
    public async Task ChoosingALanguage_AppliesItThroughTheProvider_AndTheEntryShowsIt()
    {
        var language = new FakeLanguages();
        var view = RenderMenu(language: language);

        var entry = view.FindComponents<RadzenProfileMenuItem>().Single(x => x.Instance.Value == LoginDisplay.LanguageEntryValue);
        var clicking = view.InvokeAsync(() => entry.Instance.OnClick(new MouseEventArgs()));

        Dialogs.WaitForAssertion(() => Assert.Single(Dialogs.FindComponents<UserLanguageDialog>()));
        var dialog = Dialogs.FindComponent<UserLanguageDialog>();
        await dialog.InvokeAsync(() => dialog.FindComponent<RadzenRadioButtonList<string>>().Instance.ValueChanged.InvokeAsync("sv"));
        dialog.Find("[data-save-language]").Click();
        await clicking;

        Assert.Equal(["sv"], language.Applied);
        view.WaitForAssertion(() => Assert.Equal("Svenska", view.Find("[data-user-language-current]").TextContent));
    }

    [Fact]
    public void TheEntries_SitAboveTheHostsItems_ByDefault()
    {
        _options.AddMenuItem("help", "myapp.menu.help", "Help", "/help");

        var view = RenderMenu(Theme(UserTheme.Light).Object, new FakeLanguages());

        Assert.Equal(["account_circle", LoginDisplay.ThemeEntryValue, LoginDisplay.LanguageEntryValue, "/help", "logout"], EntryOrder(view));
    }

    [Fact]
    public void TheEntries_SitBelowTheHostsItems_WhenTheHostSaysSo()
    {
        _options.AddMenuItem("help", "myapp.menu.help", "Help", "/help");
        _options.UserMenu.Placement = UserMenuPlacement.AfterHostItems;

        var view = RenderMenu(Theme(UserTheme.Light).Object, new FakeLanguages());

        Assert.Equal(["account_circle", "/help", LoginDisplay.ThemeEntryValue, LoginDisplay.LanguageEntryValue, "logout"], EntryOrder(view));
    }
}
