using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Tharga.MongoDB;
using Tharga.MongoDB.Configuration;
using Tharga.MongoDB.Disk;

namespace Tharga.Team.MongoDB;

public interface ITeamMailServerStateCollection : IDiskRepositoryCollection<TeamMailServerStateEntity>;

/// <summary>How far each team's own mailbox has been read, one document per team and mailbox. Default collection name <c>TeamMailServerState</c>.</summary>
public class TeamMailServerStateCollection : DiskRepositoryCollectionBase<TeamMailServerStateEntity>, ITeamMailServerStateCollection
{
    private readonly string _collectionName;

    public TeamMailServerStateCollection(IMongoDbServiceFactory mongoDbServiceFactory, ILogger<TeamMailServerStateCollection> logger, IOptions<ThargaTeamOptions> options = null)
        : base(mongoDbServiceFactory, logger)
    {
        _collectionName = options?.Value.TeamMailServerStateCollectionName ?? "TeamMailServerState";
    }

    public override string CollectionName => _collectionName;

    /// <summary>Created on first access, so its unique index exists before anything writes to it (Tharga/Team#587).</summary>
    public override CreateStrategy CreateCollectionStrategy => CreateStrategy.CreateOnGet;

    public override IEnumerable<CreateIndexModel<TeamMailServerStateEntity>> Indices =>
    [
        new(Builders<TeamMailServerStateEntity>.IndexKeys.Ascending(x => x.TeamKey).Ascending(x => x.Mailbox),
            new CreateIndexOptions { Unique = true, Name = "TeamKey_Mailbox" })
    ];
}
