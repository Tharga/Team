namespace Tharga.Team;

/// <summary>Whether Gravatar is used for an avatar, and in which style.</summary>
internal readonly record struct GravatarChoice(bool Enabled, string Style);

/// <summary>
/// The Gravatar choice in force for an avatar shown for a team: the team's own where the host allows teams to choose and
/// the team made one, the host's otherwise.
/// </summary>
internal sealed class GravatarChoiceReader
{
    private readonly IconSettings _settings;
    private readonly TeamIconSettingsCache _cache;
    private readonly ITeamIconSettingsStore _store;

    public GravatarChoiceReader(IconSettings settings, TeamIconSettingsCache cache = null, ITeamIconSettingsStore store = null)
    {
        _settings = settings ?? new IconSettings();
        _cache = cache;
        _store = store;
    }

    /// <param name="teamKey">The team the avatar is shown for, or null for none.</param>
    /// <param name="cancellationToken">Cancels a read of the team's stored choice.</param>
    public async Task<GravatarChoice> ForTeamAsync(string teamKey, CancellationToken cancellationToken = default)
    {
        if (!_settings.AllowTeamOverride || string.IsNullOrEmpty(teamKey) || _cache == null) return Combine(_settings, null);

        return Combine(_settings, await _cache.GetAsync(teamKey, _store, cancellationToken));
    }

    internal static GravatarChoice Combine(IconSettings host, TeamIconSettings team) => new(
        team?.GravatarEnabled ?? host.GravatarEnabled,
        Named(team?.GravatarStyle) ?? Named(host.GravatarStyle) ?? GravatarStyles.Default);

    private static string Named(string style) => string.IsNullOrWhiteSpace(style) ? null : style;
}
