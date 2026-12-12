namespace Tharga.Team.Blazor.Features.Preferences;

/// <summary>
/// The site's theme as the theme selector reads and changes it, for the visitor whether signed in or not.
/// </summary>
/// <remarks>
/// <b>The toolkit does not own the theme.</b> The built-in provider switches Radzen's current theme between its light and
/// dark versions, which is enough for a site using Radzen's own themes. Register your own with
/// <c>o.Blazor.AddUserThemeProvider&lt;T&gt;()</c> where light and dark mean something else, where the choice is kept with
/// the user, or to offer following the operating system.
/// <para>
/// Registered scoped, so in Blazor Server one instance serves one circuit. A provider changing Radzen's theme needs no
/// more: the selectors follow Radzen's change notice, also for a change made elsewhere. It acts on a display preference
/// and reads no team data, so no scope applies to it.
/// </para>
/// </remarks>
public interface IUserThemeProvider
{
    /// <summary>
    /// Whether the provider can follow the operating system's light or dark setting. When true the selector offers
    /// Light, Dark and Follow the system; when false it switches between light and dark.
    /// </summary>
    bool CanFollowSystem { get; }

    /// <summary>The theme the visitor sees now, or null when there is nothing to switch, which hides the selector.</summary>
    Task<UserTheme?> GetAsync();

    /// <summary>Changes the visitor's theme to <paramref name="theme"/>.</summary>
    /// <param name="theme">The theme to show from now on.</param>
    Task SetAsync(UserTheme theme);
}
