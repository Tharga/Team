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
using Tharga.Team.Blazor.Features.Preferences;
using Tharga.Team.Blazor.Features.User;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The theme and language selectors in <c>LoginDisplay</c> (Tharga/Team#648): each shows in the title bar or the user
/// menu as <c>o.Blazor.Preferences</c> places it, signed in and signed out; the menu entries show and change the theme and
/// the language; and a failing provider hides its entry instead of breaking the menu.
/// </summary>
public class LoginDisplayPreferenceTests : BunitContext
{
    private readonly ThargaBlazorOptions _options = new();

    private sealed class FakeTheme : IUserThemeProvider
    {
        public bool CanFollowSystem { get; init; }
        public UserTheme? Current { get; set; } = UserTheme.Light;
        public List<UserTheme> Applied { get; } = [];

        public Task<UserTheme?> GetAsync() => Task.FromResult(Current);

        public Task SetAsync(UserTheme theme)
        {
            Applied.Add(theme);
            Current = theme;
            return Task.CompletedTask;
        }
    }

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

    private IRenderedComponent<LoginDisplay> RenderMenu(IUserThemeProvider theme = null, IUserLanguageProvider language = null, bool signedIn = true, bool radzen = true)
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

        var authorization = this.AddAuthorization();
        if (signedIn) authorization.SetAuthorized("alice").SetClaims(new Claim(ClaimTypes.Email, "alice@example.com"));
        else authorization.SetNotAuthorized();

        if (radzen) Dialogs = Render<RadzenDialog>();
        return Render<LoginDisplay>();
    }

    private static string ShownTheme(IRenderedComponent<LoginDisplay> view) => view.Find("[data-user-theme-current]").TextContent;

    private static string ThemeIcon(IRenderedComponent<LoginDisplay> view)
        => view.FindComponents<RadzenProfileMenuItem>().Single(x => x.Instance.Value == LoginDisplay.ThemeEntryValue).Instance.Icon;

    private static string[] EntryOrder(IRenderedComponent<LoginDisplay> view)
        => view.FindComponents<RadzenProfileMenuItem>().Where(x => x.Instance.Visible).Select(x => x.Instance.Value ?? x.Instance.Icon).ToArray();

    private static bool ThemeInTitleBar(IRenderedComponent<LoginDisplay> view) => view.FindAll("[data-user-theme-selector]").Count == 1;
    private static bool ThemeInMenu(IRenderedComponent<LoginDisplay> view) => view.FindAll("li[data-user-theme]").Count == 1;
    private static bool LanguageInTitleBar(IRenderedComponent<LoginDisplay> view) => view.FindAll("[data-user-language-selector]").Count == 1;
    private static bool LanguageInMenu(IRenderedComponent<LoginDisplay> view) => view.FindAll("li[data-user-language]").Count == 1;

    [Fact]
    public void WithNothingToSwitchAndNoLanguages_TheMenuIsAsBefore()
    {
        _options.AddMenuItem("help", "myapp.menu.help", "Help", "/help");

        var view = RenderMenu();

        Assert.False(ThemeInTitleBar(view) || ThemeInMenu(view) || LanguageInTitleBar(view) || LanguageInMenu(view));
        Assert.Equal(["account_circle", "/help", "logout"], EntryOrder(view));
    }

    [Theory]
    [InlineData(PreferencePlacement.Hidden, true, false, false)]
    [InlineData(PreferencePlacement.Hidden, false, false, false)]
    [InlineData(PreferencePlacement.TitleBar, true, true, false)]
    [InlineData(PreferencePlacement.TitleBar, false, true, false)]
    [InlineData(PreferencePlacement.UserMenu, true, false, true)]
    [InlineData(PreferencePlacement.UserMenu, false, false, false)]
    [InlineData(PreferencePlacement.UserMenuOrTitleBar, true, false, true)]
    [InlineData(PreferencePlacement.UserMenuOrTitleBar, false, true, false)]
    public void TheThemeSelector_ShowsWhereItIsPlaced(PreferencePlacement placement, bool signedIn, bool titleBar, bool menu)
    {
        _options.Preferences.Theme = placement;

        var view = RenderMenu(theme: new FakeTheme(), signedIn: signedIn);

        Assert.Equal(titleBar, ThemeInTitleBar(view));
        Assert.Equal(menu, ThemeInMenu(view));
    }

    [Theory]
    [InlineData(PreferencePlacement.Hidden, true, false, false)]
    [InlineData(PreferencePlacement.Hidden, false, false, false)]
    [InlineData(PreferencePlacement.TitleBar, true, true, false)]
    [InlineData(PreferencePlacement.TitleBar, false, true, false)]
    [InlineData(PreferencePlacement.UserMenu, true, false, true)]
    [InlineData(PreferencePlacement.UserMenu, false, false, false)]
    [InlineData(PreferencePlacement.UserMenuOrTitleBar, true, false, true)]
    [InlineData(PreferencePlacement.UserMenuOrTitleBar, false, true, false)]
    public void TheLanguageSelector_ShowsWhereItIsPlaced(PreferencePlacement placement, bool signedIn, bool titleBar, bool menu)
    {
        _options.Preferences.Language = placement;

        var view = RenderMenu(language: new FakeLanguages(), signedIn: signedIn);

        Assert.Equal(titleBar, LanguageInTitleBar(view));
        Assert.Equal(menu, LanguageInMenu(view));
    }

    [Fact]
    public void SignedOut_TheSelectorsSitBeforeTheLoginButton()
    {
        var view = RenderMenu(new FakeTheme(), new FakeLanguages(), signedIn: false);

        var markup = view.Markup;
        var theme = markup.IndexOf("data-user-theme-selector", StringComparison.Ordinal);
        var language = markup.IndexOf("data-user-language-selector", StringComparison.Ordinal);
        var login = markup.IndexOf(TeamMenuText.Login.Default, StringComparison.Ordinal);
        Assert.True(theme >= 0 && theme < language && language < login, markup);
    }

    [Theory]
    [InlineData(UserTheme.Dark, "Dark", "dark_mode")]
    [InlineData(UserTheme.Light, "Light", "light_mode")]
    public void TheMenuEntry_ShowsTheCurrentTheme_ByIconAndName_AndNoSwitch(UserTheme current, string name, string icon)
    {
        var view = RenderMenu(theme: new FakeTheme { Current = current });

        Assert.Contains(UserThemeText.Theme.Default, view.Find("li[data-user-theme]").TextContent);
        Assert.Equal(name, ShownTheme(view));
        Assert.Equal(icon, ThemeIcon(view));
        Assert.Empty(view.FindComponents<RadzenSwitch>());
    }

    [Fact]
    public void WhereTheProviderHasTwoThemes_AClickOnTheMenuEntry_ChangesToTheOther()
    {
        var theme = new FakeTheme();
        var view = RenderMenu(theme: theme);

        view.Find("li[data-user-theme]").Click();
        Assert.Equal((UserThemeText.Dark.Default, "dark_mode"), (ShownTheme(view), ThemeIcon(view)));

        view.Find("li[data-user-theme]").Click();
        Assert.Equal((UserThemeText.Light.Default, "light_mode"), (ShownTheme(view), ThemeIcon(view)));

        Assert.Equal([UserTheme.Dark, UserTheme.Light], theme.Applied);
    }

    [Fact]
    public void WhereTheProviderCanFollowTheSystem_TheMenuEntryNamesTheTheme_AndAClickCyclesThroughThree()
    {
        var theme = new FakeTheme { CanFollowSystem = true, Current = UserTheme.Dark };
        var view = RenderMenu(theme: theme);

        var entry = view.Find("li[data-user-theme]");
        Assert.Contains(UserThemeText.Theme.Default, entry.TextContent);
        Assert.Equal(UserThemeText.Dark.Default, view.Find("[data-user-theme-current]").TextContent);
        Assert.Empty(view.FindComponents<RadzenSwitch>());

        view.Find("li[data-user-theme]").Click();
        Assert.Equal(UserThemeText.FollowSystem.Default, view.Find("[data-user-theme-current]").TextContent);

        view.Find("li[data-user-theme]").Click();
        Assert.Equal([UserTheme.System, UserTheme.Light], theme.Applied);
    }

    [Fact]
    public void AThemeThatCannotBeChanged_StaysAsItWas()
    {
        var theme = new Mock<IUserThemeProvider>();
        theme.Setup(x => x.GetAsync()).ReturnsAsync(UserTheme.Light);
        theme.Setup(x => x.SetAsync(It.IsAny<UserTheme>())).ThrowsAsync(new InvalidOperationException("no theme"));
        var view = RenderMenu(theme: theme.Object);

        view.Find("li[data-user-theme]").Click();

        Assert.Equal(UserThemeText.Light.Default, ShownTheme(view));
    }

    [Fact]
    public void AThemeProviderThatFails_HidesTheEntry_AndTheMenuStillRenders()
    {
        var theme = new Mock<IUserThemeProvider>();
        theme.Setup(x => x.GetAsync()).ThrowsAsync(new InvalidOperationException("no theme"));

        var view = RenderMenu(theme: theme.Object);

        Assert.False(ThemeInMenu(view));
        Assert.Contains("logout", EntryOrder(view));
    }

    [Fact]
    public void ARadzenThemeSetLater_ReachesTheMenuEntry()
    {
        Services.AddScoped<IUserThemeProvider, RadzenUserThemeProvider>();
        var view = RenderMenu();
        Assert.False(ThemeInMenu(view));

        var themes = Services.GetRequiredService<ThemeService>();
        view.InvokeAsync(() => themes.SetTheme("material-dark"));

        view.WaitForAssertion(() => Assert.Equal(UserThemeText.Dark.Default, ShownTheme(view)));
    }

    [Fact]
    public void TheLanguageEntry_NamesTheSitesLanguage_WhileTheVisitorFollowsIt()
    {
        var view = RenderMenu(language: new FakeLanguages());

        Assert.Contains(TeamMenuText.Language.Default, view.Find("li[data-user-language]").TextContent);
        Assert.Equal("English", view.Find("[data-user-language-current]").TextContent);
    }

    [Fact]
    public void TheLanguageEntry_NamesTheVisitorsOwnChoice()
    {
        var view = RenderMenu(language: new FakeLanguages { Choice = "sv" });

        Assert.Equal("Svenska", view.Find("[data-user-language-current]").TextContent);
    }

    [Fact]
    public void NoLanguages_HidesTheLanguageEntry()
    {
        var view = RenderMenu(language: new FakeLanguages { Languages = [] });

        Assert.False(LanguageInMenu(view));
    }

    [Fact]
    public void WithoutRadzensDialogService_TheLanguageEntryIsHidden_AndTheMenuStillRenders()
    {
        var view = RenderMenu(language: new FakeLanguages(), radzen: false);

        Assert.False(LanguageInMenu(view));
        Assert.Contains("logout", EntryOrder(view));
    }

    [Fact]
    public void ALanguageProviderThatFails_HidesTheEntry_AndTheMenuStillRenders()
    {
        var language = new Mock<IUserLanguageProvider>();
        language.Setup(x => x.GetAsync()).ThrowsAsync(new InvalidOperationException("no languages"));

        var view = RenderMenu(language: language.Object);

        Assert.False(LanguageInMenu(view));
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

        var view = RenderMenu(new FakeTheme(), new FakeLanguages());

        Assert.Equal(["account_circle", LoginDisplay.ThemeEntryValue, LoginDisplay.LanguageEntryValue, "/help", "logout"], EntryOrder(view));
    }

    [Fact]
    public void TheEntries_SitBelowTheHostsItems_WhenTheHostSaysSo()
    {
        _options.AddMenuItem("help", "myapp.menu.help", "Help", "/help");
        _options.Preferences.MenuPosition = PreferenceMenuPosition.AfterHostItems;

        var view = RenderMenu(new FakeTheme(), new FakeLanguages());

        Assert.Equal(["account_circle", "/help", LoginDisplay.ThemeEntryValue, LoginDisplay.LanguageEntryValue, "logout"], EntryOrder(view));
    }
}
