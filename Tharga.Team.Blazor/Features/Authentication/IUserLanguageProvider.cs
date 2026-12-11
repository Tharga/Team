namespace Tharga.Team.Blazor.Features.Authentication;

/// <summary>
/// The host's languages, and the signed-in user's own choice among them, for the language entry in
/// <c>LoginDisplay</c>'s menu.
/// </summary>
/// <remarks>
/// <b>The toolkit does not own localisation.</b> The host decides which languages exist, where a user's choice is
/// kept (a cookie, the user's profile) and how it takes effect, for example by reloading the page so a new culture
/// applies. A user's choice overrides the site's language for that user, even where the site or the team has fixed
/// one; choosing to follow the site again clears it.
/// <para>
/// Registering an implementation with <c>o.Blazor.AddUserLanguageProvider&lt;T&gt;()</c> is what shows the entry;
/// returning no languages, or <c>LoginDisplay.ShowLanguage</c>, hides it. Registered scoped, so in Blazor Server one
/// instance serves one circuit. It acts on the signed-in user's own display preference and reads no team data, so no
/// scope applies to it.
/// </para>
/// </remarks>
public interface IUserLanguageProvider
{
    /// <summary>The languages on offer, the site's language and the signed-in user's choice.</summary>
    Task<UserLanguageChoices> GetAsync();

    /// <summary>Applies the signed-in user's choice.</summary>
    /// <param name="language">The <see cref="UserLanguage.Code"/> chosen, or null to follow the site's language.</param>
    Task SetAsync(string language);
}
