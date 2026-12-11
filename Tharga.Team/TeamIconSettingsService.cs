namespace Tharga.Team;

/// <summary>
/// The built-in <see cref="ITeamIconSettingsService"/>: the store is the record, the instance's cache is what avatars read.
/// </summary>
/// <remarks>
/// A read goes to the store rather than the cache, so whoever edits the choice sees what is stored even when this
/// instance's copy is older. Without a store, the choice lives in the cache until the instance restarts.
/// </remarks>
internal sealed class TeamIconSettingsService(IconSettings settings, TeamIconSettingsCache cache, ITeamIconSettingsStore store = null) : ITeamIconSettingsService
{
    public async Task<TeamIconSettings> GetAsync(string teamKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(teamKey);

        if (store == null) return await cache.GetAsync(teamKey, null);

        var stored = await store.LoadAsync(teamKey) ?? TeamIconSettings.None;
        cache.Set(teamKey, stored);
        return stored;
    }

    public async Task SaveAsync(string teamKey, TeamIconSettings value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(teamKey);
        ArgumentNullException.ThrowIfNull(value);

        if (!settings.AllowTeamOverride)
            throw new InvalidOperationException("This application does not let teams choose their own Gravatar setting.");

        var style = string.IsNullOrWhiteSpace(value.GravatarStyle) ? null : value.GravatarStyle;
        if (style != null && !GravatarStyles.IsKnown(style))
            throw new ArgumentException($"'{style}' is not a Gravatar style. One of: {string.Join(", ", GravatarStyles.All)}.", nameof(value));

        var normalized = new TeamIconSettings { GravatarEnabled = value.GravatarEnabled, GravatarStyle = style };

        if (store != null) await store.SaveAsync(teamKey, normalized);

        cache.Set(teamKey, normalized);
    }
}
