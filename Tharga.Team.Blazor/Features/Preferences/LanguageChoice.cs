using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Radzen;

namespace Tharga.Team.Blazor.Features.Preferences;

/// <summary>
/// The language as one selector shows it, for <c>UserLanguageSelector</c> and <c>LoginDisplay</c>'s menu entry alike: the
/// name of the language in use, read through the host's provider, and the choice opened as <see cref="UserLanguageDialog"/>.
/// </summary>
/// <remarks>
/// Shows nothing without a provider, without languages, or without Radzen's <see cref="DialogService"/>, which the choice
/// needs; a provider that throws hides the selector and logs a warning, so the layout it sits in keeps working.
/// </remarks>
internal sealed class LanguageChoice
{
    private readonly IUserLanguageProvider _provider;
    private readonly DialogService _dialogs;
    private readonly ILogger _logger;

    public LanguageChoice(IServiceProvider services, ILogger logger)
    {
        _provider = services.GetService<IUserLanguageProvider>();
        _dialogs = services.GetService<DialogService>();
        _logger = logger;
    }

    public bool Visible { get; private set; }

    /// <summary>The name of the language in use: the visitor's choice, else the site's, when the host names it.</summary>
    public string Name { get; private set; }

    public async Task LoadAsync()
    {
        if (_provider == null) return;

        if (_dialogs == null)
        {
            _logger.LogWarning("{Provider} is registered, but the language choice opens a Radzen dialog: call AddRadzenComponents() and place <RadzenComponents /> in the layout.", _provider.GetType().Name);
            return;
        }

        try
        {
            var choices = await _provider.GetAsync() ?? new UserLanguageChoices();
            var languages = (choices.Languages ?? []).Where(x => !string.IsNullOrWhiteSpace(x?.Code)).ToArray();
            Visible = languages.Length > 0;
            Name = languages.FirstOrDefault(x => x.Code == (choices.Choice ?? choices.SiteLanguage))?.Name;
        }
        catch (Exception e)
        {
            Visible = false;
            _logger.LogWarning(e, "{Provider} could not list the languages, so no language selector shows.", _provider.GetType().Name);
        }
    }

    /// <summary>Opens the choice titled <paramref name="title"/>; true when a new choice was applied.</summary>
    public async Task<bool> ChooseAsync(string title)
    {
        if (_dialogs == null || !Visible) return false;

        var changed = await _dialogs.OpenAsync<UserLanguageDialog>(title, options: new DialogOptions { Width = "420px", ShowClose = false });
        if (changed is not true) return false;

        await LoadAsync();
        return true;
    }
}
