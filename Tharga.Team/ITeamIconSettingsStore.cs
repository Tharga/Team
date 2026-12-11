namespace Tharga.Team;

/// <summary>
/// Where each team's <see cref="TeamIconSettings"/> are kept. The built-in default (<c>MongoTeamIconSettingsStore</c> in
/// <c>Tharga.Team.MongoDB</c>) keeps them in a collection of their own, one document per team that made a choice, and
/// removes a team's when the team is purged. A host can replace it to keep them somewhere else.
/// </summary>
/// <remarks>
/// Without a store, a team's choice still applies on the instance where it was made, until that instance restarts.
/// </remarks>
public interface ITeamIconSettingsStore
{
    /// <summary>The team's stored choice, or null when it never made one.</summary>
    Task<TeamIconSettings> LoadAsync(string teamKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replace the team's stored choice. A value that chooses nothing (<see cref="TeamIconSettings.IsSet"/> false) may be
    /// stored as the absence of one.
    /// </summary>
    Task SaveAsync(string teamKey, TeamIconSettings settings, CancellationToken cancellationToken = default);
}
