using MongoDB.Driver;
using Tharga.MongoDB;

namespace Tharga.Team.MongoDB;

/// <summary>
/// MongoDB adapter for <see cref="ITeamIconSettingsStore"/>: one document per team that made a choice, and none for a team
/// that follows the host in everything.
/// </summary>
internal sealed class MongoTeamIconSettingsStore(ITeamIconSettingsCollection collection, TimeProvider timeProvider) : ITeamIconSettingsStore
{
    public async Task<TeamIconSettings> LoadAsync(string teamKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(teamKey)) return null;

        var entity = await collection.GetOneAsync(x => x.TeamKey == teamKey, cancellationToken: cancellationToken);
        return entity == null ? null : new TeamIconSettings { GravatarEnabled = entity.GravatarEnabled, GravatarStyle = entity.GravatarStyle };
    }

    /// <remarks>
    /// An update first, then an insert when there was nothing to update, then the update again when a racing insert won: the
    /// unique index on the team key keeps it to one document either way.
    /// </remarks>
    public async Task SaveAsync(string teamKey, TeamIconSettings settings, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(teamKey);

        if (settings == null || !settings.IsSet)
        {
            await RemoveAsync(teamKey);
            return;
        }

        var style = string.IsNullOrWhiteSpace(settings.GravatarStyle) ? null : settings.GravatarStyle;
        var now = timeProvider.GetUtcNow().UtcDateTime;
        var update = Builders<TeamIconSettingsEntity>.Update
            .Set(x => x.GravatarEnabled, settings.GravatarEnabled)
            .Set(x => x.GravatarStyle, style)
            .Set(x => x.ChangedUtc, now);

        if ((await collection.UpdateOneAsync(OfTeam(teamKey), update, OneOption<TeamIconSettingsEntity>.FirstOrDefault))?.Before != null) return;

        if (await collection.TryAddAsync(new TeamIconSettingsEntity { TeamKey = teamKey, GravatarEnabled = settings.GravatarEnabled, GravatarStyle = style, ChangedUtc = now })) return;

        if ((await collection.UpdateOneAsync(OfTeam(teamKey), update, OneOption<TeamIconSettingsEntity>.FirstOrDefault))?.Before == null)
            throw new InvalidOperationException($"The icon settings of team '{teamKey}' could not be saved.");
    }

    private Task<long> RemoveAsync(string teamKey) => collection.DeleteManyAsync(OfTeam(teamKey));

    internal static FilterDefinition<TeamIconSettingsEntity> OfTeam(string teamKey)
        => Builders<TeamIconSettingsEntity>.Filter.Eq(x => x.TeamKey, teamKey);
}

/// <summary>Removes a team's own Gravatar choice when the team is purged.</summary>
internal sealed class TeamIconSettingsPurgeParticipant(ITeamIconSettingsCollection collection) : ITeamPurgeParticipant
{
    public string Name => "team-icon-settings";

    public async Task<int> PurgeTeamDataAsync(string teamKey, CancellationToken cancellationToken = default)
        => string.IsNullOrWhiteSpace(teamKey) ? 0 : (int)await collection.DeleteManyAsync(MongoTeamIconSettingsStore.OfTeam(teamKey));
}
