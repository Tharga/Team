using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Radzen;
using Tharga.Team.Blazor.Features.Preferences;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The theme selector a host shows in the title bar (Tharga/Team#648): it shows the theme in use, switches between light
/// and dark, cycles through Follow the system as well where the provider can follow it, follows a theme changed
/// elsewhere, and shows nothing where there is nothing to switch.
/// </summary>
public class UserThemeSelectorTests : BunitContext
{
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

    private IRenderedComponent<UserThemeSelector> RenderSelector(IUserThemeProvider theme)
    {
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddRadzenComponents();
        if (theme != null) Services.AddSingleton(theme);
        JSInterop.Mode = JSRuntimeMode.Loose;

        return Render<UserThemeSelector>();
    }

    private static string Shown(IRenderedComponent<UserThemeSelector> view)
        => view.Find("[data-user-theme-selector]").GetAttribute("data-user-theme-selector");

    [Theory]
    [InlineData(UserTheme.Light, "light_mode", "Theme: Light")]
    [InlineData(UserTheme.Dark, "dark_mode", "Theme: Dark")]
    public void ItShowsTheThemeInUse(UserTheme current, string icon, string title)
    {
        var view = RenderSelector(new FakeTheme { Current = current });

        var button = view.Find("[data-user-theme-selector]");
        Assert.Equal(current.ToString(), Shown(view));
        Assert.Contains(icon, button.TextContent);
        Assert.Equal(title, button.GetAttribute("title"));
    }

    [Fact]
    public void AClick_SwitchesBetweenLightAndDark()
    {
        var theme = new FakeTheme();
        var view = RenderSelector(theme);

        view.Find("[data-user-theme-selector]").Click();
        Assert.Equal(nameof(UserTheme.Dark), Shown(view));

        view.Find("[data-user-theme-selector]").Click();
        Assert.Equal(nameof(UserTheme.Light), Shown(view));

        Assert.Equal([UserTheme.Dark, UserTheme.Light], theme.Applied);
    }

    [Fact]
    public void WhereTheProviderCanFollowTheSystem_AClickCyclesThroughIt()
    {
        var theme = new FakeTheme { CanFollowSystem = true };
        var view = RenderSelector(theme);

        view.Find("[data-user-theme-selector]").Click();
        view.Find("[data-user-theme-selector]").Click();
        Assert.Equal(nameof(UserTheme.System), Shown(view));
        Assert.Equal("Theme: Follow the system", view.Find("[data-user-theme-selector]").GetAttribute("title"));

        view.Find("[data-user-theme-selector]").Click();

        Assert.Equal([UserTheme.Dark, UserTheme.System, UserTheme.Light], theme.Applied);
    }

    [Fact]
    public void NothingToSwitch_ShowsNothing()
    {
        var view = RenderSelector(new FakeTheme { Current = null });

        Assert.Empty(view.FindAll("[data-user-theme-selector]"));
    }

    [Fact]
    public void WithoutAProvider_ItShowsNothing()
    {
        var view = RenderSelector(null);

        Assert.Empty(view.FindAll("[data-user-theme-selector]"));
    }

    [Fact]
    public void AProviderThatCannotRead_ShowsNothing()
    {
        var theme = new Mock<IUserThemeProvider>();
        theme.Setup(x => x.GetAsync()).ThrowsAsync(new InvalidOperationException("no theme"));

        var view = RenderSelector(theme.Object);

        Assert.Empty(view.FindAll("[data-user-theme-selector]"));
    }

    [Fact]
    public void AThemeThatCannotBeChanged_StaysAsItWas()
    {
        var theme = new Mock<IUserThemeProvider>();
        theme.Setup(x => x.GetAsync()).ReturnsAsync(UserTheme.Light);
        theme.Setup(x => x.SetAsync(It.IsAny<UserTheme>())).ThrowsAsync(new InvalidOperationException("no theme"));
        var view = RenderSelector(theme.Object);

        view.Find("[data-user-theme-selector]").Click();

        Assert.Equal(nameof(UserTheme.Light), Shown(view));
    }

    /// <summary>
    /// The cookie theme service applies the stored theme a moment after the circuit starts, and a host can change the
    /// theme from elsewhere: the selector follows Radzen's change notice either way.
    /// </summary>
    [Fact]
    public void ARadzenThemeSetLater_IsShown()
    {
        Services.AddScoped<IUserThemeProvider, RadzenUserThemeProvider>();
        var view = RenderSelector(null);
        Assert.Empty(view.FindAll("[data-user-theme-selector]"));

        var themes = Services.GetRequiredService<ThemeService>();
        view.InvokeAsync(() => themes.SetTheme("material-dark"));

        view.WaitForAssertion(() => Assert.Equal(nameof(UserTheme.Dark), Shown(view)));
    }
}
