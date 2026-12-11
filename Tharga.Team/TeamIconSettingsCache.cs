using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Tharga.Team.Service;

namespace Tharga.Team;

/// <summary>
/// Each team's <see cref="TeamIconSettings"/> as last read, shared by the whole instance so an avatar does not read the
/// store each time it renders.
/// </summary>
/// <remarks>
/// <b>Re-read after <c>lifetime</c>, like the host's settings.</b> The instance that saves a choice puts it here at once;
/// another instance picks it up once its copy is older than the lifetime. A lifetime of zero or less never re-reads.
/// <para>
/// <b>A failed read keeps the last known choice</b>, or the host's settings for a team never read, and is not kept, so
/// the next avatar tries again.
/// </para>
/// </remarks>
internal sealed class TeamIconSettingsCache
{
    internal static readonly TimeSpan DefaultLifetime = TimeSpan.FromMinutes(15);

    private sealed record Entry(TeamIconSettings Settings, DateTimeOffset ReadAt);

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.Ordinal);
    private readonly TimeSpan _lifetime;
    private readonly TimeProvider _clock;
    private readonly ILogger<TeamIconSettingsCache> _logger;

    public TeamIconSettingsCache(TimeSpan lifetime, TimeProvider clock = null, ILogger<TeamIconSettingsCache> logger = null)
    {
        _lifetime = lifetime;
        _clock = clock ?? TimeProvider.System;
        _logger = logger;
    }

    public async Task<TeamIconSettings> GetAsync(string teamKey, ITeamIconSettingsStore store, CancellationToken cancellationToken = default)
    {
        _entries.TryGetValue(teamKey, out var entry);
        if (entry != null && (store == null || IsFresh(entry))) return entry.Settings;
        if (store == null) return TeamIconSettings.None;

        try
        {
            using var access = TeamAccess.Unchecked("Team icon settings: read while an avatar is shown for the team, with no caller to authorize.");
            var loaded = await store.LoadAsync(teamKey, cancellationToken) ?? TeamIconSettings.None;
            Set(teamKey, loaded);
            return loaded;
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            _logger?.LogWarning(e, "Could not read the icon settings of team {TeamKey}; keeping the last known values.", teamKey);
            return entry?.Settings ?? TeamIconSettings.None;
        }
    }

    internal TimeSpan Lifetime => _lifetime;

    public void Set(string teamKey, TeamIconSettings settings) => _entries[teamKey] = new Entry(settings ?? TeamIconSettings.None, _clock.GetUtcNow());

    private bool IsFresh(Entry entry) => _lifetime <= TimeSpan.Zero || _clock.GetUtcNow() - entry.ReadAt < _lifetime;
}
