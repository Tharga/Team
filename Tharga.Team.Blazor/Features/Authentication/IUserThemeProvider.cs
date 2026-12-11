namespace Tharga.Team.Blazor.Features.Authentication;

/// <summary>
/// The host's theme, read and changed by the dark-mode switch in <c>LoginDisplay</c>'s menu.
/// </summary>
/// <remarks>
/// <b>The toolkit does not own the theme.</b> The host decides what light and dark mean (which Radzen theme, which
/// stylesheet) and where the choice is kept (a cookie, the user's profile). Registering an implementation with
/// <c>o.Blazor.AddUserThemeProvider&lt;T&gt;()</c> is what shows the switch; <c>LoginDisplay.ShowTheme</c> hides it
/// anyway.
/// <para>
/// Registered scoped, so in Blazor Server one instance serves one circuit. It acts on the signed-in user's own
/// display preference and reads no team data, so no scope applies to it.
/// </para>
/// </remarks>
public interface IUserThemeProvider
{
    /// <summary>The theme the signed-in user sees now.</summary>
    Task<UserTheme> GetAsync();

    /// <summary>Changes the signed-in user's theme to <paramref name="theme"/>.</summary>
    /// <param name="theme">The theme to show from now on.</param>
    Task SetAsync(UserTheme theme);
}
