namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// How <c>LoginDisplay</c> shows the theme and language entries a host turns on with
/// <c>o.Blazor.AddUserThemeProvider&lt;T&gt;()</c> and <c>o.Blazor.AddUserLanguageProvider&lt;T&gt;()</c>.
/// </summary>
public sealed record UserMenuOptions
{
    /// <summary>
    /// Whether the language choice offers "Follow the site's language" first. On by default. Turn it off where a
    /// user must always pick a language of their own.
    /// </summary>
    public bool OfferFollowSiteLanguage { get; set; } = true;

    /// <summary>
    /// Where the theme and language entries sit relative to the items added with <c>AddMenuItem</c>. Before them by
    /// default.
    /// </summary>
    public UserMenuPlacement Placement { get; set; } = UserMenuPlacement.BeforeHostItems;
}

/// <summary>
/// Where <c>LoginDisplay</c>'s theme and language entries sit relative to the host's own menu items.
/// </summary>
public enum UserMenuPlacement
{
    /// <summary>Above the host's items, below User and Team.</summary>
    BeforeHostItems,

    /// <summary>Below the host's items, above Logout.</summary>
    AfterHostItems
}
