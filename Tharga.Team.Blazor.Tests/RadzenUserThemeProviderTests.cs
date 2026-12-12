using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Radzen;
using Tharga.Team.Blazor.Features.Preferences;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The built-in theme provider (Tharga/Team#648): light and dark are the two versions of the current Radzen theme, as
/// Radzen's own appearance toggle pairs them, and a theme it cannot pair, or no Radzen theme at all, offers nothing.
/// </summary>
public class RadzenUserThemeProviderTests : BunitContext
{
    private ThemeService Themes()
    {
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;
        return Services.GetRequiredService<ThemeService>();
    }

    private RadzenUserThemeProvider Provider(string current)
    {
        var themes = Themes();
        if (current != null) themes.SetTheme(current);
        return new RadzenUserThemeProvider(themes);
    }

    [Theory]
    [InlineData("material", UserTheme.Light)]
    [InlineData("material-dark", UserTheme.Dark)]
    [InlineData("Material", UserTheme.Light)]
    [InlineData("default", UserTheme.Light)]
    [InlineData("dark", UserTheme.Dark)]
    [InlineData("standard", UserTheme.Light)]
    [InlineData("fluent-dark", UserTheme.Dark)]
    public async Task ARadzenThemeWithTwoVersions_ReadsAsLightOrDark(string current, UserTheme expected)
    {
        Assert.Equal(expected, await Provider(current).GetAsync());
    }

    [Theory]
    [InlineData("my-own-theme")]
    [InlineData(null)]
    public async Task AThemeItCannotPair_OrNoThemeYet_OffersNothing(string current)
    {
        Assert.Null(await Provider(current).GetAsync());
    }

    [Fact]
    public async Task WithoutRadzensThemeService_ItOffersNothing()
    {
        var provider = new RadzenUserThemeProvider();

        Assert.Null(await provider.GetAsync());
        await provider.SetAsync(UserTheme.Dark);
    }

    [Theory]
    [InlineData("material", UserTheme.Dark, "material-dark")]
    [InlineData("material-dark", UserTheme.Light, "material")]
    [InlineData("default", UserTheme.Dark, "dark")]
    [InlineData("dark", UserTheme.Light, "default")]
    [InlineData("Software", UserTheme.Dark, "software-dark")]
    public async Task Setting_SwitchesToTheOtherVersionOfTheCurrentTheme(string current, UserTheme theme, string expected)
    {
        var themes = Themes();
        themes.SetTheme(current);

        await new RadzenUserThemeProvider(themes).SetAsync(theme);

        Assert.Equal(expected, themes.Theme);
    }

    [Theory]
    [InlineData("material", UserTheme.Light)]
    [InlineData("material-dark", UserTheme.Dark)]
    [InlineData("material", UserTheme.System)]
    public async Task SettingWhatIsAlreadyShown_OrFollowingTheSystem_ChangesNothing(string current, UserTheme theme)
    {
        var themes = Themes();
        themes.SetTheme(current);
        var changes = 0;
        themes.ThemeChanged += () => changes++;

        await new RadzenUserThemeProvider(themes).SetAsync(theme);

        Assert.Equal(current, themes.Theme);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void ItCannotFollowTheSystem()
    {
        Assert.False(new RadzenUserThemeProvider(Themes()).CanFollowSystem);
    }
}
