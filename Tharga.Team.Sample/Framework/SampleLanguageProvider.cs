using Microsoft.AspNetCore.Components;
using Tharga.Team.Blazor.Features.Preferences;

namespace Tharga.Team.Sample.Framework;

/// <summary>
/// Demonstrates the language selector. The site shows Swedish; a visitor, signed in or not, may choose English, or follow
/// the site again. The page reloads after a change, so every component reads its text in the new language.
/// </summary>
public sealed class SampleLanguageProvider(SampleLanguageChoice choice, NavigationManager navigation) : IUserLanguageProvider
{
    private static readonly UserLanguage[] Languages =
    [
        new(SampleLanguageChoice.English, "English"),
        new(SampleLanguageChoice.Swedish, "Svenska")
    ];

    public async Task<UserLanguageChoices> GetAsync() => new()
    {
        Languages = Languages,
        SiteLanguage = SampleLanguageChoice.SiteLanguage,
        Choice = await choice.GetAsync()
    };

    public async Task SetAsync(string language)
    {
        await choice.SetAsync(language);
        navigation.Refresh(forceReload: true);
    }
}
