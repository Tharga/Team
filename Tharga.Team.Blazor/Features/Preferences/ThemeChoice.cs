using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Radzen;

namespace Tharga.Team.Blazor.Features.Preferences;

/// <summary>
/// The theme as one selector shows it, for <c>UserThemeSelector</c> and <c>LoginDisplay</c>'s menu entry alike: read
/// through the host's provider, changed to the next theme on a click, and read again when Radzen's theme changes.
/// </summary>
/// <remarks>
/// A provider that throws hides the selector and logs a warning, because the selector sits in the layout and must never
/// take the page down with it.
/// </remarks>
internal sealed class ThemeChoice : IDisposable
{
    private readonly IUserThemeProvider _provider;
    private readonly ThemeService _radzen;
    private readonly ILogger _logger;
    private readonly Func<Task> _changed;

    public ThemeChoice(IServiceProvider services, ILogger logger, Func<Task> changed)
    {
        _provider = services.GetService<IUserThemeProvider>();
        _radzen = services.GetService<ThemeService>();
        _logger = logger;
        _changed = changed;

        if (_provider != null && _radzen != null) _radzen.ThemeChanged += OnRadzenThemeChanged;
    }

    /// <summary>The theme shown now, or null when there is nothing to switch.</summary>
    public UserTheme? Theme { get; private set; }

    /// <summary>Whether a click cycles through Follow the system as well.</summary>
    public bool CanFollowSystem { get; private set; }

    public async Task LoadAsync()
    {
        if (_provider == null) return;

        try
        {
            CanFollowSystem = _provider.CanFollowSystem;
            Theme = await _provider.GetAsync();
        }
        catch (Exception e)
        {
            Theme = null;
            _logger.LogWarning(e, "{Provider} could not read the theme, so no theme selector shows.", _provider.GetType().Name);
        }
    }

    /// <summary>Changes to the theme after the one shown; the shown one stays when the provider refuses.</summary>
    public async Task NextAsync()
    {
        if (_provider == null || Theme is not { } current) return;

        var next = Next(current, CanFollowSystem);
        try
        {
            await _provider.SetAsync(next);
            Theme = next;
        }
        catch (Exception e)
        {
            _logger.LogWarning(e, "{Provider} could not change the theme to {Theme}.", _provider.GetType().Name, next);
        }
    }

    internal static UserTheme Next(UserTheme current, bool canFollowSystem) => current switch
    {
        UserTheme.Light => UserTheme.Dark,
        UserTheme.Dark when canFollowSystem => UserTheme.System,
        _ => UserTheme.Light
    };

    private void OnRadzenThemeChanged() => _ = ReloadAsync();

    private async Task ReloadAsync()
    {
        await LoadAsync();
        await _changed();
    }

    public void Dispose()
    {
        if (_provider != null && _radzen != null) _radzen.ThemeChanged -= OnRadzenThemeChanged;
    }
}
