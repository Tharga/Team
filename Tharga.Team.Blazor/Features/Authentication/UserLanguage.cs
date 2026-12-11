namespace Tharga.Team.Blazor.Features.Authentication;

/// <summary>
/// A language the host offers in the language entry of <c>LoginDisplay</c>'s menu.
/// </summary>
/// <param name="Code">The host's identifier for the language, e.g. <c>sv-SE</c>. Passed back to
/// <see cref="IUserLanguageProvider.SetAsync"/> when chosen.</param>
/// <param name="Name">What the user sees, usually in the language itself, e.g. <c>Svenska</c>.</param>
public sealed record UserLanguage(string Code, string Name);

/// <summary>
/// What the language entry of <c>LoginDisplay</c>'s menu offers, and what the signed-in user has chosen.
/// </summary>
public sealed record UserLanguageChoices
{
    /// <summary>The languages the host offers. None hides the entry.</summary>
    public UserLanguage[] Languages { get; init; } = [];

    /// <summary>
    /// Optional. The code of the language the site shows a user who follows it, so the choice can read "Follow the
    /// site's language (English)". Null leaves the name out.
    /// </summary>
    public string SiteLanguage { get; init; }

    /// <summary>The code of the language the user chose, or null while they follow the site's language.</summary>
    public string Choice { get; init; }
}
