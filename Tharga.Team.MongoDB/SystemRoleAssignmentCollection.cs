using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MongoDB.Driver;
using Tharga.MongoDB;
using Tharga.MongoDB.Configuration;
using Tharga.MongoDB.Disk;

namespace Tharga.Team.MongoDB;

/// <summary>That one user holds one system role (Tharga/Team#607).</summary>
public record SystemRoleAssignmentEntity : EntityBase
{
    /// <summary>The user's key.</summary>
    public required string UserKey { get; init; }

    /// <summary>The role's name, as <c>ConfigureSystemRoles</c> defines it.</summary>
    public required string RoleName { get; init; }

    /// <summary>When the role was assigned, in UTC.</summary>
    public required DateTime AssignedAt { get; init; }

    /// <summary>The key of the user who assigned it, or null when not known.</summary>
    public string AssignedBy { get; init; }
}

/// <summary>The collection of system role assignments.</summary>
public interface ISystemRoleAssignmentCollection : IDiskRepositoryCollection<SystemRoleAssignmentEntity>;

/// <summary>Who holds which system role, one document per user and role, default collection name <c>SystemRoleAssignment</c>.</summary>
/// <remarks>The unique index is what keeps one assignment per user and role when two grants race.</remarks>
public class SystemRoleAssignmentCollection : DiskRepositoryCollectionBase<SystemRoleAssignmentEntity>, ISystemRoleAssignmentCollection
{
    private readonly string _collectionName;

    /// <summary>Creates the collection under the configured name.</summary>
    public SystemRoleAssignmentCollection(IMongoDbServiceFactory mongoDbServiceFactory, ILogger<SystemRoleAssignmentCollection> logger, IOptions<ThargaTeamOptions> options = null)
        : base(mongoDbServiceFactory, logger)
    {
        _collectionName = options?.Value.SystemRoleAssignmentCollectionName ?? ThargaTeamOptions.DefaultSystemRoleAssignmentCollectionName;
    }

    /// <inheritdoc />
    public override string CollectionName => _collectionName;

    /// <summary>Created on first access, so its unique index exists before anything writes to it (Tharga/Team#587).</summary>
    public override CreateStrategy CreateCollectionStrategy => CreateStrategy.CreateOnGet;

    /// <inheritdoc />
    public override IEnumerable<CreateIndexModel<SystemRoleAssignmentEntity>> Indices =>
    [
        new(Builders<SystemRoleAssignmentEntity>.IndexKeys.Ascending(x => x.UserKey).Ascending(x => x.RoleName),
            new CreateIndexOptions { Unique = true, Name = "UserKey_RoleName" })
    ];
}
