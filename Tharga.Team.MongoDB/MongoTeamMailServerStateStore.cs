using MongoDB.Driver;
using Tharga.Team.Email;

namespace Tharga.Team.MongoDB;

/// <summary><see cref="ITeamMailServerStateStore"/> on MongoDB: each write sets only the fields it is about.</summary>
internal sealed class MongoTeamMailServerStateStore(ITeamMailServerStateCollection collection) : ITeamMailServerStateStore
{
    public async Task<TeamMailServerState> GetAsync(string teamKey, string mailbox, CancellationToken cancellationToken = default)
    {
        var entity = await collection.GetOneAsync(x => x.TeamKey == teamKey && x.Mailbox == mailbox);

        return entity == null ? null : ToState(entity);
    }

    public Task RecordReadAsync(string teamKey, string mailbox, SupportMailPosition position, DateTime readAt, CancellationToken cancellationToken = default)
        => WriteAsync(
            new TeamMailServerStateEntity { TeamKey = teamKey, Mailbox = mailbox, UidValidity = position.UidValidity, LastUid = position.LastUid, LastReadAt = readAt },
            Builders<TeamMailServerStateEntity>.Update
                .Set(x => x.UidValidity, position.UidValidity)
                .Set(x => x.LastUid, position.LastUid)
                .Set(x => x.LastReadAt, readAt));

    public Task RecordFailureAsync(string teamKey, string mailbox, MailConnectionKind failure, DateTime failedAt, CancellationToken cancellationToken = default)
        => WriteAsync(
            new TeamMailServerStateEntity { TeamKey = teamKey, Mailbox = mailbox, LastFailedAt = failedAt, LastFailure = failure },
            Builders<TeamMailServerStateEntity>.Update
                .Set(x => x.LastFailedAt, failedAt)
                .Set(x => x.LastFailure, failure));

    public Task DeleteForTeamAsync(string teamKey, CancellationToken cancellationToken = default)
        => collection.DeleteManyAsync(Builders<TeamMailServerStateEntity>.Filter.Eq(x => x.TeamKey, teamKey));

    private async Task WriteAsync(TeamMailServerStateEntity added, UpdateDefinition<TeamMailServerStateEntity> update)
    {
        var filter = Builders<TeamMailServerStateEntity>.Filter.And(
            Builders<TeamMailServerStateEntity>.Filter.Eq(x => x.TeamKey, added.TeamKey),
            Builders<TeamMailServerStateEntity>.Filter.Eq(x => x.Mailbox, added.Mailbox));

        if ((await collection.UpdateOneAsync(filter, update))?.Before != null) return;
        if (await collection.TryAddAsync(added)) return;

        // Another instance added it in between; if it is still not there, the write failed.
        if ((await collection.UpdateOneAsync(filter, update))?.Before == null)
            throw new InvalidOperationException($"The state of the mailbox of team {added.TeamKey} could not be recorded.");
    }

    private static TeamMailServerState ToState(TeamMailServerStateEntity entity) => new()
    {
        TeamKey = entity.TeamKey,
        Mailbox = entity.Mailbox,
        Position = new SupportMailPosition((uint)entity.UidValidity, (uint)entity.LastUid),
        LastReadAt = entity.LastReadAt,
        LastFailedAt = entity.LastFailedAt,
        LastFailure = entity.LastFailure
    };
}
