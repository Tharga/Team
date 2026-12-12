namespace Tharga.Team.Blazor.Features.Preferences;

/// <summary>
/// A language the host offers in the language selector.
/// </summary>
/// <param name="Code">The host's identifier for the language, e.g. <c>sv-SE</c>. Passed back to
/// <see cref="IUserLanguageProvider.SetAsync"/> when chosen.</param>
/// <param name="Name">What the visitor sees, usually in the language itself, e.g. <c>Svenska</c>.</param>
public sealed record UserLanguage(string Code, string Name);

/// <summary>
/// What the language selector offers, and what the visitor has chosen.
/// </summary>
public sealed record UserLanguageChoices
{
    /// <summary>The languages the host offers. None hides the selector.</summary>
    public UserLanguage[] Languages { get; init; } = [];

    /// <summary>
    /// Optional. The code of the language the site shows a visitor who follows it, so the choice can read "Follow the
    /// site's language (English)" and the selector can name it. Null leaves the name out.
    /// </summary>
    public string SiteLanguage { get; init; }

    /// <summary>The code of the language the visitor chose, or null while they follow the site's language.</summary>
    public string Choice { get; init; }
}
