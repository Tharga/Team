using MongoDB.Driver;

namespace Tharga.Team.MongoDB;

/// <summary>MongoDB adapter for <see cref="ISystemRoleAssignmentStore"/>: one document per user and role (Tharga/Team#607).</summary>
internal sealed class MongoSystemRoleAssignmentStore(ISystemRoleAssignmentCollection collection) : ISystemRoleAssignmentStore
{
    public async Task<IReadOnlyList<string>> GetRolesAsync(string userKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userKey)) return [];

        var roles = new List<string>();
        await foreach (var assignment in collection.GetAsync(OfUser(userKey), cancellationToken: cancellationToken))
            roles.Add(assignment.RoleName);

        return roles;
    }

    public async Task<IReadOnlyList<SystemRoleAssignment>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var all = new List<SystemRoleAssignment>();
        await foreach (var entity in collection.GetAsync(Builders<SystemRoleAssignmentEntity>.Filter.Empty, cancellationToken: cancellationToken))
            all.Add(new SystemRoleAssignment { UserKey = entity.UserKey, RoleName = entity.RoleName, AssignedAt = entity.AssignedAt, AssignedBy = entity.AssignedBy });

        return all;
    }

    /// <remarks>An insert alone: the unique index refuses a second one, which is then told apart from a failed write by reading it back.</remarks>
    public async Task<bool> AddAsync(SystemRoleAssignment assignment, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assignment);

        var entity = new SystemRoleAssignmentEntity
        {
            UserKey = assignment.UserKey,
            RoleName = assignment.RoleName,
            AssignedAt = assignment.AssignedAt,
            AssignedBy = assignment.AssignedBy
        };
        if (await collection.TryAddAsync(entity, cancellationToken: cancellationToken)) return true;

        // Already held (not logged as an error: Tharga/Team#457); if it is not there, the write failed.
        if (await collection.GetOneAsync(Of(assignment.UserKey, assignment.RoleName), cancellationToken: cancellationToken) == null)
            throw new InvalidOperationException($"The role '{assignment.RoleName}' could not be assigned to user '{assignment.UserKey}'.");

        return false;
    }

    public async Task<bool> RemoveAsync(string userKey, string roleName, CancellationToken cancellationToken = default)
        => await collection.DeleteManyAsync(Of(userKey, roleName), cancellationToken: cancellationToken) > 0;

    public Task RemoveForUserAsync(string userKey, CancellationToken cancellationToken = default)
        => collection.DeleteManyAsync(OfUser(userKey), cancellationToken: cancellationToken);

    private static FilterDefinition<SystemRoleAssignmentEntity> OfUser(string userKey)
        => Builders<SystemRoleAssignmentEntity>.Filter.Eq(x => x.UserKey, userKey);

    private static FilterDefinition<SystemRoleAssignmentEntity> Of(string userKey, string roleName)
        => OfUser(userKey) & Builders<SystemRoleAssignmentEntity>.Filter.Eq(x => x.RoleName, roleName);
}
