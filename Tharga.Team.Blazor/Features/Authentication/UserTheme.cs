namespace Tharga.Team.Blazor.Features.Authentication;

/// <summary>
/// The signed-in user's light or dark theme, as the theme entry in <c>LoginDisplay</c>'s menu shows and changes it
/// through <see cref="IUserThemeProvider"/>.
/// </summary>
public enum UserTheme
{
    /// <summary>The light theme.</summary>
    Light,

    /// <summary>The dark theme.</summary>
    Dark
}
