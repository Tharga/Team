namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// Localizable strings rendered by <c>UserLanguageDialog</c>, the language choice opened from <c>LoginDisplay</c>'s
/// menu. Its title is <see cref="TeamMenuText.Language"/>.
/// </summary>
public static class UserLanguageDialogText
{
    /// <summary>The choice that clears the user's own language, when the host does not name the site's.</summary>
    public static readonly TextKey FollowSite = new("team.userLanguage.followSite", "Follow the site's language");

    /// <summary>The same choice with the site's language named. <c>{0}</c> is its name.</summary>
    public static readonly TextKey FollowSiteNamed = new("team.userLanguage.followSiteNamed", "Follow the site's language ({0})");

    /// <summary>Applies the chosen language.</summary>
    public static readonly TextKey Ok = new("team.userLanguage.ok", "OK");

    /// <summary>Every key here.</summary>
    public static readonly TextKey[] All = [FollowSite, FollowSiteNamed, Ok];
}
