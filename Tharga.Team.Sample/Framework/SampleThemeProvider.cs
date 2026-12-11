using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Radzen;
using Tharga.Team.Blazor.Features.Authentication;

namespace Tharga.Team.Sample.Framework;

/// <summary>
/// Demonstrates the dark-mode switch in the profile menu: light and dark are Radzen's material themes, and Radzen's
/// cookie theme service keeps the choice between visits.
/// </summary>
/// <remarks>
/// The theme is read from the cookie rather than only from <see cref="ThemeService.Theme"/>, because the cookie
/// service applies the stored theme a moment after the circuit starts, which can be after the menu has asked.
/// </remarks>
public sealed class SampleThemeProvider(ThemeService themes, IJSRuntime js, IOptions<CookieThemeServiceOptions> cookie) : IUserThemeProvider
{
    private const string LightTheme = "material";
    private const string DarkTheme = "material-dark";

    public async Task<UserTheme> GetAsync()
    {
        var theme = await StoredThemeAsync() ?? themes.Theme;
        return theme?.EndsWith("-dark", StringComparison.OrdinalIgnoreCase) == true ? UserTheme.Dark : UserTheme.Light;
    }

    public Task SetAsync(UserTheme theme)
    {
        themes.SetTheme(theme == UserTheme.Dark ? DarkTheme : LightTheme);
        return Task.CompletedTask;
    }

    private async Task<string> StoredThemeAsync()
    {
        try
        {
            var cookies = await js.InvokeAsync<string>("Radzen.getCookies");
            return cookies?.Split("; ")
                .Select(x => x.Split('=', 2))
                .FirstOrDefault(x => x.Length == 2 && x[0] == cookie.Value.Name)?[1];
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }
}
