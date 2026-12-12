using Blazored.LocalStorage;
using Microsoft.JSInterop;

namespace Tharga.Team.Sample.Framework;

/// <summary>
/// The language a visitor chose in the language selector, kept in the browser's local storage, so it works before signing
/// in too. The sample's site language is Swedish; a visitor may choose English, or follow the site again.
/// </summary>
/// <remarks>
/// Read once per circuit. Where the browser cannot be reached (a server-rendered page, a mail written in the
/// background) the site's language applies.
/// </remarks>
public sealed class SampleLanguageChoice(ILocalStorageService storage)
{
    public const string English = "en";
    public const string Swedish = "sv";
    public const string SiteLanguage = Swedish;

    private const string StorageKey = "sample.language";

    private string _choice;
    private bool _loaded;

    /// <summary>The user's own choice, or null while they follow the site's language.</summary>
    public async Task<string> GetAsync()
    {
        if (_loaded) return _choice;

        try
        {
            _choice = await storage.GetItemAsync<string>(StorageKey);
            _loaded = true;
        }
        catch (Exception e) when (e is InvalidOperationException or JSDisconnectedException)
        {
            return null;
        }

        return _choice;
    }

    /// <summary>The language to show: the user's choice, else the site's.</summary>
    public async Task<string> GetEffectiveAsync() => await GetAsync() ?? SiteLanguage;

    /// <summary>Stores <paramref name="language"/>, or clears the choice when it is null.</summary>
    public async Task SetAsync(string language)
    {
        if (language == null) await storage.RemoveItemAsync(StorageKey);
        else await storage.SetItemAsync(StorageKey, language);

        _choice = language;
        _loaded = true;
    }
}
