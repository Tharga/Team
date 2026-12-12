namespace Tharga.Team.Blazor.Features.Preferences;

/// <summary>
/// The host's languages, and the visitor's own choice among them, for the language selector, whether the visitor is
/// signed in or not.
/// </summary>
/// <remarks>
/// <b>The toolkit does not own localisation.</b> The host decides which languages exist, where a visitor's choice is
/// kept (a cookie or local storage, the user's profile once signed in) and how it takes effect, for example by
/// reloading the page so a new culture applies. A visitor's choice overrides the site's language for them, even where
/// the site or the team has fixed one; choosing to follow the site again clears it.
/// <para>
/// Registering an implementation with <c>o.Blazor.AddUserLanguageProvider&lt;T&gt;()</c> is what makes a language selector
/// possible; <c>o.Blazor.Preferences.Language</c> says where it shows, and returning no languages hides it. Registered
/// scoped, so in Blazor Server one instance serves one circuit. It acts on a display preference and reads no team data,
/// so no scope applies to it.
/// </para>
/// </remarks>
public interface IUserLanguageProvider
{
    /// <summary>The languages on offer, the site's language and the visitor's choice.</summary>
    Task<UserLanguageChoices> GetAsync();

    /// <summary>Applies the visitor's choice.</summary>
    /// <param name="language">The <see cref="UserLanguage.Code"/> chosen, or null to follow the site's language.</param>
    Task SetAsync(string language);
}
