using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Radzen;
using Radzen.Blazor;
using Tharga.Team.Blazor.Features.Preferences;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The language selector a host shows in the title bar (Tharga/Team#648): it names the language in use, opens the
/// language choice, shows a new choice once applied, and shows nothing where there is nothing to choose.
/// </summary>
public class UserLanguageSelectorTests : BunitContext
{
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

    private IRenderedComponent<UserLanguageSelector> RenderSelector(IUserLanguageProvider language, bool radzen = true)
    {
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddSingleton<IOptions<ThargaBlazorOptions>>(Options.Create(new ThargaBlazorOptions()));
        if (language != null) Services.AddSingleton(language);
        if (radzen) Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;

        if (radzen) Dialogs = Render<RadzenDialog>();
        return Render<UserLanguageSelector>();
    }

    [Fact]
    public void ItNamesTheSitesLanguage_WhileTheVisitorFollowsIt()
    {
        var view = RenderSelector(new FakeLanguages());

        var button = view.Find("[data-user-language-selector]");
        Assert.Contains("English", button.TextContent);
        Assert.Equal(TeamMenuText.Language.Default, button.GetAttribute("title"));
    }

    [Fact]
    public void ItNamesTheVisitorsOwnChoice()
    {
        var view = RenderSelector(new FakeLanguages { Choice = "sv" });

        Assert.Contains("Svenska", view.Find("[data-user-language-selector]").TextContent);
    }

    [Fact]
    public async Task ChoosingALanguage_AppliesItThroughTheProvider_AndTheSelectorShowsIt()
    {
        var language = new FakeLanguages();
        var view = RenderSelector(language);

        var clicking = view.InvokeAsync(() => view.Find("[data-user-language-selector]").Click());
        Dialogs.WaitForAssertion(() => Assert.Single(Dialogs.FindComponents<UserLanguageDialog>()));
        var dialog = Dialogs.FindComponent<UserLanguageDialog>();
        await dialog.InvokeAsync(() => dialog.FindComponent<RadzenRadioButtonList<string>>().Instance.ValueChanged.InvokeAsync("sv"));
        dialog.Find("[data-save-language]").Click();
        await clicking;

        Assert.Equal(["sv"], language.Applied);
        view.WaitForAssertion(() => Assert.Contains("Svenska", view.Find("[data-user-language-selector]").TextContent));
    }

    [Fact]
    public void WithoutAProvider_ItShowsNothing()
    {
        var view = RenderSelector(null);

        Assert.Empty(view.FindAll("[data-user-language-selector]"));
    }

    [Fact]
    public void NoLanguages_ShowsNothing()
    {
        var view = RenderSelector(new FakeLanguages { Languages = [] });

        Assert.Empty(view.FindAll("[data-user-language-selector]"));
    }

    [Fact]
    public void WithoutRadzensDialogService_ItShowsNothing()
    {
        var view = RenderSelector(new FakeLanguages(), radzen: false);

        Assert.Empty(view.FindAll("[data-user-language-selector]"));
    }

    [Fact]
    public void AProviderThatCannotList_ShowsNothing()
    {
        var language = new Mock<IUserLanguageProvider>();
        language.Setup(x => x.GetAsync()).ThrowsAsync(new InvalidOperationException("no languages"));

        var view = RenderSelector(language.Object);

        Assert.Empty(view.FindAll("[data-user-language-selector]"));
    }
}
