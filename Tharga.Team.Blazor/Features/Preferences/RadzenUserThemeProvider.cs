using Radzen;

namespace Tharga.Team.Blazor.Features.Preferences;

/// <summary>
/// The theme provider used when the host registers none: light and dark are the two versions of the current Radzen
/// theme, paired as Radzen's own appearance toggle pairs them.
/// </summary>
/// <remarks>
/// Offers nothing, so no selector shows, where there is no <see cref="ThemeService"/> (a host without
/// <c>AddRadzenComponents</c>), no theme has been set yet, or the theme is not one of Radzen's pairs. A theme set later,
/// such as the one the cookie theme service restores, reaches the selectors through Radzen's change notice.
/// </remarks>
internal sealed class RadzenUserThemeProvider(ThemeService themes = null) : IUserThemeProvider
{
    private static readonly Dictionary<string, string> DarkOf = new(StringComparer.OrdinalIgnoreCase)
    {
        ["default"] = "dark",
        ["material"] = "material-dark",
        ["fluent"] = "fluent-dark",
        ["material3"] = "material3-dark",
        ["material3expressive"] = "material3expressive-dark",
        ["zen"] = "zen-dark",
        ["software"] = "software-dark",
        ["humanistic"] = "humanistic-dark",
        ["standard"] = "standard-dark"
    };

    private static readonly Dictionary<string, string> LightOf = DarkOf.ToDictionary(x => x.Value, x => x.Key, StringComparer.OrdinalIgnoreCase);

    public bool CanFollowSystem => false;

    public Task<UserTheme?> GetAsync()
    {
        var current = themes?.Theme;
        UserTheme? theme = current == null ? null
            : DarkOf.ContainsKey(current) ? UserTheme.Light
            : LightOf.ContainsKey(current) ? UserTheme.Dark
            : null;

        return Task.FromResult(theme);
    }

    public Task SetAsync(UserTheme theme)
    {
        var current = themes?.Theme;
        if (current == null) return Task.CompletedTask;

        var target = theme switch
        {
            UserTheme.Dark => DarkOf.GetValueOrDefault(current),
            UserTheme.Light => LightOf.GetValueOrDefault(current),
            _ => null
        };

        if (target != null) themes.SetTheme(target);
        return Task.CompletedTask;
    }
}
