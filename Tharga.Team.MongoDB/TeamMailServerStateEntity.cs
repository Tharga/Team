using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using Tharga.MongoDB;
using Tharga.Team.Email;

namespace Tharga.Team.MongoDB;

/// <summary>The stored form of <see cref="TeamMailServerState"/>. The UIDs are <c>long</c> because BSON has no unsigned integer.</summary>
public record TeamMailServerStateEntity : EntityBase
{
    public required string TeamKey { get; init; }

    public required string Mailbox { get; init; }

    public long UidValidity { get; init; }

    public long LastUid { get; init; }

    [BsonIgnoreIfNull]
    public DateTime? LastReadAt { get; init; }

    [BsonIgnoreIfNull]
    public DateTime? LastFailedAt { get; init; }

    [BsonIgnoreIfNull]
    [BsonRepresentation(BsonType.String)]
    public MailConnectionKind? LastFailure { get; init; }
}
