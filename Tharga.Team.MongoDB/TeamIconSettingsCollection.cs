using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using Tharga.MongoDB;
using Tharga.MongoDB.Configuration;
using Tharga.MongoDB.Disk;

namespace Tharga.Team.MongoDB;

/// <summary>A team's own Gravatar choice, one document per team that made one.</summary>
public record TeamIconSettingsEntity : EntityBase
{
    /// <summary>The team's key.</summary>
    public required string TeamKey { get; init; }

    /// <summary>Whether Gravatar is used for the team's members, or null to follow the host.</summary>
    [BsonIgnoreIfNull]
    public bool? GravatarEnabled { get; init; }

    /// <summary>One of <see cref="GravatarStyles.All"/>, or null to follow the host.</summary>
    [BsonIgnoreIfNull]
    public string GravatarStyle { get; init; }

    /// <summary>When it was last changed, in UTC. Who changed it is in the audit log.</summary>
    public DateTime ChangedUtc { get; init; }
}

/// <summary>The collection of teams' own Gravatar choices.</summary>
public interface ITeamIconSettingsCollection : IDiskRepositoryCollection<TeamIconSettingsEntity>;

/// <summary>
/// Teams' own Gravatar choices, default collection name <c>TeamIconSettings</c> (override via
/// <see cref="ThargaTeamOptions.TeamIconSettingsCollectionName"/>), with a unique index on the team key.
/// </summary>
public class TeamIconSettingsCollection : DiskRepositoryCollectionBase<TeamIconSettingsEntity>, ITeamIconSettingsCollection
{
    private readonly string _collectionName;

    /// <summary>Creates the collection under the configured name.</summary>
    public TeamIconSettingsCollection(IMongoDbServiceFactory mongoDbServiceFactory, ILogger<TeamIconSettingsCollection> logger, IOptions<ThargaTeamOptions> options = null)
        : base(mongoDbServiceFactory, logger)
    {
        _collectionName = options?.Value.TeamIconSettingsCollectionName ?? ThargaTeamOptions.DefaultTeamIconSettingsCollectionName;
    }

    /// <inheritdoc />
    public override string CollectionName => _collectionName;

    /// <summary>Created on first access, so its unique index exists before anything writes to it.</summary>
    public override CreateStrategy CreateCollectionStrategy => CreateStrategy.CreateOnGet;

    /// <inheritdoc />
    public override IEnumerable<CreateIndexModel<TeamIconSettingsEntity>> Indices =>
    [
        new(Builders<TeamIconSettingsEntity>.IndexKeys.Ascending(x => x.TeamKey),
            new CreateIndexOptions { Unique = true, Name = "TeamKey" })
    ];
}
