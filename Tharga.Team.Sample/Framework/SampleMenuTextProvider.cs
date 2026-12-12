using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Sample.Framework;

/// <summary>
/// Demonstrates localizing the Tharga.Team menu strings via <see cref="IThargaTextProvider"/> — here a
/// small in-memory Swedish dictionary keyed by <see cref="TextKey.Key"/>. A real app would delegate to
/// its own content/localization system instead. Keys not in the map fall back to the bundled English
/// default (<see cref="TextKey.Default"/>), and so does every key for a user who chose English in the
/// profile menu (<see cref="SampleLanguageProvider"/>).
/// </summary>
public sealed class SampleMenuTextProvider(SampleLanguageChoice language) : IThargaTextProvider
{
    private static readonly IReadOnlyDictionary<string, string> Translations = new Dictionary<string, string>
    {
        [TeamMenuText.User.Key] = "Användare",
        [TeamMenuText.Team.Key] = "Lag",
        [TeamMenuText.Logout.Key] = "Logga ut",
        [TeamMenuText.Login.Key] = "Logga in",
        [TeamMenuText.CreateTeam.Key] = "Skapa lag",
        [TeamMenuText.Loading.Key] = "Laddar…",
        [TeamMenuText.DarkMode.Key] = "Mörkt läge",
        [TeamMenuText.Language.Key] = "Språk",
        [UserLanguageDialogText.FollowSite.Key] = "Följ webbplatsens språk",
        [UserLanguageDialogText.FollowSiteNamed.Key] = "Följ webbplatsens språk ({0})",
        [UserLanguageDialogText.Ok.Key] = "OK",
        [UserThemeText.Theme.Key] = "Tema",
        [UserThemeText.Light.Key] = "Ljust",
        [UserThemeText.Dark.Key] = "Mörkt",
        [UserThemeText.FollowSystem.Key] = "Följ systemet",
        [UserThemeText.Current.Key] = "Tema: {0}",
        [SampleTeamEntryGuard.StepUpBadgeKey] = "Starkare inloggning krävs",
        [SampleTeamEntryGuard.StepUpReasonKey] = "Det här laget kräver en starkare inloggning. Fortsätt för att bekräfta att det är du.",
    };

    public async Task<string> GetAsync(TextKey key)
    {
        if (await language.GetEffectiveAsync() != SampleLanguageChoice.Swedish) return key.Default;
        return Translations.TryGetValue(key.Key, out var value) ? value : key.Default;
    }
}
