using Tharga.Team.Blazor.Features.Preferences;

namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// Localizable strings for the theme selector, <c>UserThemeSelector</c> in the title bar and the theme entry in
/// <c>LoginDisplay</c>'s menu. The menu's two-way switch is labelled <see cref="TeamMenuText.DarkMode"/>.
/// </summary>
public static class UserThemeText
{
    /// <summary>The menu entry for a provider that can follow the system, where a click cycles through three themes.</summary>
    public static readonly TextKey Theme = new("team.userTheme.theme", "Theme");

    /// <summary>The name of <see cref="UserTheme.Light"/>.</summary>
    public static readonly TextKey Light = new("team.userTheme.light", "Light");

    /// <summary>The name of <see cref="UserTheme.Dark"/>.</summary>
    public static readonly TextKey Dark = new("team.userTheme.dark", "Dark");

    /// <summary>The name of <see cref="UserTheme.System"/>.</summary>
    public static readonly TextKey FollowSystem = new("team.userTheme.followSystem", "Follow the system");

    /// <summary>The title-bar selector's tooltip. <c>{0}</c> is the name of the theme shown.</summary>
    public static readonly TextKey Current = new("team.userTheme.current", "Theme: {0}");

    /// <summary>Every key here.</summary>
    public static readonly TextKey[] All = [Theme, Light, Dark, FollowSystem, Current];

    internal static TextKey NameOf(UserTheme theme) => theme switch
    {
        UserTheme.Dark => Dark,
        UserTheme.System => FollowSystem,
        _ => Light
    };

    internal static string IconOf(UserTheme theme) => theme switch
    {
        UserTheme.Dark => "dark_mode",
        UserTheme.System => "brightness_auto",
        _ => "light_mode"
    };
}
