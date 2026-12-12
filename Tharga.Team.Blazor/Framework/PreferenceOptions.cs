namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// Where the theme and language selectors show, set through <c>o.Blazor.Preferences</c>.
/// </summary>
/// <remarks>
/// The theme works with nothing else registered, over Radzen's theme service; a host with its own theme registers
/// <c>o.Blazor.AddUserThemeProvider&lt;T&gt;()</c>. The language needs the host's
/// <c>o.Blazor.AddUserLanguageProvider&lt;T&gt;()</c> and shows nothing without it, whatever its placement.
/// </remarks>
/// <example>
/// <code>
/// o.Blazor.Preferences.Theme = PreferencePlacement.TitleBar;
/// o.Blazor.Preferences.Language = PreferencePlacement.Hidden;
/// </code>
/// </example>
public sealed record PreferenceOptions
{
    /// <summary>Where the theme selector shows. In the user menu when signed in and the title bar when not, by default.</summary>
    public PreferencePlacement Theme { get; set; } = PreferencePlacement.UserMenuOrTitleBar;

    /// <summary>Where the language selector shows. In the user menu when signed in and the title bar when not, by default.</summary>
    public PreferencePlacement Language { get; set; } = PreferencePlacement.UserMenuOrTitleBar;

    /// <summary>
    /// Whether the language choice offers "Follow the site's language" first. On by default. Turn it off where a
    /// visitor must always pick a language of their own.
    /// </summary>
    public bool OfferFollowSiteLanguage { get; set; } = true;

    /// <summary>
    /// Where the selectors sit in the user menu, relative to the items added with <c>AddMenuItem</c>. Before them by
    /// default.
    /// </summary>
    public PreferenceMenuPosition MenuPosition { get; set; } = PreferenceMenuPosition.BeforeHostItems;
}

/// <summary>
/// Where <c>LoginDisplay</c> shows the theme or the language selector.
/// </summary>
/// <remarks>
/// The title bar is where <c>LoginDisplay</c> sits: the selector shows just before the avatar, or before the Login button
/// when nobody is signed in. To place one somewhere else, set <see cref="Hidden"/> and put <c>UserThemeSelector</c> or
/// <c>UserLanguageSelector</c> where it belongs, or a selector of your own.
/// </remarks>
public enum PreferencePlacement
{
    /// <summary>Not shown. For a host that places the selector itself, or builds its own.</summary>
    Hidden,

    /// <summary>In the title bar, signed in or not.</summary>
    TitleBar,

    /// <summary>In the user menu. Not shown while nobody is signed in, since there is no menu then.</summary>
    UserMenu,

    /// <summary>In the user menu when signed in, and in the title bar when not, so a visitor can choose before signing in.</summary>
    UserMenuOrTitleBar
}

/// <summary>
/// Where the selectors sit in <c>LoginDisplay</c>'s user menu, relative to the host's own menu items.
/// </summary>
public enum PreferenceMenuPosition
{
    /// <summary>Above the host's items, below User and Team.</summary>
    BeforeHostItems,

    /// <summary>Below the host's items, above Logout.</summary>
    AfterHostItems
}

internal static class PreferencePlacementRules
{
    public static bool InTitleBar(PreferencePlacement placement, bool signedIn) => placement switch
    {
        PreferencePlacement.TitleBar => true,
        PreferencePlacement.UserMenuOrTitleBar => !signedIn,
        _ => false
    };

    public static bool InUserMenu(PreferencePlacement placement, bool signedIn)
        => signedIn && placement is PreferencePlacement.UserMenu or PreferencePlacement.UserMenuOrTitleBar;
}
