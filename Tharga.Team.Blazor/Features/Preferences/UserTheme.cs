namespace Tharga.Team.Blazor.Features.Preferences;

/// <summary>
/// The theme a visitor sees, as the theme selector shows and changes it through <see cref="IUserThemeProvider"/>.
/// </summary>
public enum UserTheme
{
    /// <summary>The light theme.</summary>
    Light,

    /// <summary>The dark theme.</summary>
    Dark,

    /// <summary>
    /// Light or dark as the visitor's operating system is set. Offered only by a provider that can follow it
    /// (<see cref="IUserThemeProvider.CanFollowSystem"/>).
    /// </summary>
    System
}
