using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Radzen;
using Radzen.Blazor;
using Tharga.Team.Blazor.Features.Preferences;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The language choice opened from <c>LoginDisplay</c>'s menu (Tharga/Team#648): Follow the site's language first
/// unless the host turned it off, then the host's languages, the current choice marked, and a change applied through
/// the host's provider.
/// </summary>
public class UserLanguageDialogRenderTests : BunitContext
{
    private readonly ThargaBlazorOptions _options = new();
    private Task<object> _result;

    private sealed class FakeLanguages : IUserLanguageProvider
    {
        public UserLanguage[] Languages { get; init; } = [new("en", "English"), new("sv", "Svenska")];
        public string SiteLanguage { get; init; } = "en";
        public string Choice { get; init; }
        public List<string> Applied { get; } = [];
        public bool Fails { get; init; }

        public Task<UserLanguageChoices> GetAsync()
            => Task.FromResult(new UserLanguageChoices { Languages = Languages, SiteLanguage = SiteLanguage, Choice = Choice });

        public Task SetAsync(string language)
        {
            if (Fails) throw new InvalidOperationException("cannot apply");
            Applied.Add(language);
            return Task.CompletedTask;
        }
    }

    private IRenderedComponent<UserLanguageDialog> Open(FakeLanguages languages)
    {
        Services.AddSingleton<IUserLanguageProvider>(languages);
        Services.AddSingleton<IOptions<ThargaBlazorOptions>>(Options.Create(_options));
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;

        var dialogs = Render<RadzenDialog>();
        var service = Services.GetRequiredService<DialogService>();
        _result = dialogs.InvokeAsync(async () => (object)await service.OpenAsync<UserLanguageDialog>(TeamMenuText.Language.Default));

        dialogs.WaitForAssertion(() => Assert.Single(dialogs.FindComponents<UserLanguageDialog>()));
        return dialogs.FindComponent<UserLanguageDialog>();
    }

    private static RadzenRadioButtonList<string> Choice(IRenderedComponent<UserLanguageDialog> view)
        => view.FindComponent<RadzenRadioButtonList<string>>().Instance;

    private static string[] Offered(IRenderedComponent<UserLanguageDialog> view)
        => view.FindComponents<RadzenRadioButtonListItem<string>>().Select(x => x.Instance.Text).ToArray();

    private static Task ChooseAsync(IRenderedComponent<UserLanguageDialog> view, string code)
        => view.InvokeAsync(() => Choice(view).ValueChanged.InvokeAsync(code));

    [Fact]
    public void FollowTheSite_IsOfferedFirst_NamingTheSitesLanguage()
    {
        var view = Open(new FakeLanguages());

        Assert.Equal(["Follow the site's language (English)", "English", "Svenska"], Offered(view));
    }

    [Fact]
    public void FollowTheSite_NamesNoLanguage_WhenTheHostDoesNotSayWhichItIs()
    {
        var view = Open(new FakeLanguages { SiteLanguage = null });

        Assert.Equal(UserLanguageDialogText.FollowSite.Default, Offered(view)[0]);
    }

    [Fact]
    public void FollowTheSite_IsNotOffered_WhenTheHostTurnsItOff()
    {
        _options.Preferences.OfferFollowSiteLanguage = false;

        var view = Open(new FakeLanguages());

        Assert.Equal(["English", "Svenska"], Offered(view));
        Assert.Equal("en", Choice(view).Value);
    }

    [Fact]
    public void FollowingTheSite_IsMarked()
    {
        var view = Open(new FakeLanguages());

        Assert.Equal("", Choice(view).Value);
    }

    [Fact]
    public void TheUsersOwnChoice_IsMarked()
    {
        var view = Open(new FakeLanguages { Choice = "sv" });

        Assert.Equal("sv", Choice(view).Value);
    }

    [Fact]
    public async Task SavingALanguage_AppliesIt_AndClosesWithTrue()
    {
        var languages = new FakeLanguages();
        var view = Open(languages);

        await ChooseAsync(view, "sv");
        view.Find("[data-save-language]").Click();

        Assert.Equal(["sv"], languages.Applied);
        Assert.Equal(true, await _result);
    }

    [Fact]
    public async Task SavingFollowTheSite_AppliesNull()
    {
        var languages = new FakeLanguages { Choice = "sv" };
        var view = Open(languages);

        await ChooseAsync(view, "");
        view.Find("[data-save-language]").Click();

        Assert.Equal([null], languages.Applied);
        Assert.Equal(true, await _result);
    }

    [Fact]
    public async Task SavingTheCurrentChoice_AppliesNothing()
    {
        var languages = new FakeLanguages { Choice = "sv" };
        var view = Open(languages);

        view.Find("[data-save-language]").Click();

        Assert.Empty(languages.Applied);
        Assert.Equal(false, await _result);
    }

    [Fact]
    public async Task Cancel_AppliesNothing()
    {
        var languages = new FakeLanguages();
        var view = Open(languages);

        await ChooseAsync(view, "sv");
        await view.InvokeAsync(() => view.FindComponent<Tharga.Blazor.Framework.Buttons.CancelButton>().Instance.Click());

        Assert.Empty(languages.Applied);
        Assert.Equal(false, await _result);
    }

    [Fact]
    public async Task AChoiceTheHostCannotApply_ClosesWithFalse()
    {
        var view = Open(new FakeLanguages { Fails = true });

        await ChooseAsync(view, "sv");
        view.Find("[data-save-language]").Click();

        Assert.Equal(false, await _result);
    }
}
