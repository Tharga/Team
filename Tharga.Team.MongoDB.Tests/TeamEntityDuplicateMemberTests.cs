using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace Tharga.Team.MongoDB.Tests;

/// <summary>
/// A team stored with the same person twice is served with one row per key, the first (Tharga/Team#641). The duplicate
/// broke every reader keying members by key: <c>ToDictionary</c> threw, and a Blazor list keyed on the member key failed
/// to render, for every member of the team.
/// </summary>
/// <remarks>
/// The first row is the one to keep: every positional update changes the first matching element, so it is the row that
/// has been kept up to date. Removing the member already pulls every row with the key.
/// </remarks>
public class TeamEntityDuplicateMemberTests
{
    public record TestMember : TeamMemberBase;
    public record TestTeamEntity : TeamEntityBase<TestMember>;

    [Fact]
    public void RowsSharingAKey_AreServedAsTheFirst()
    {
        var team = new TestTeamEntity
        {
            Key = "T1",
            Name = "Team",
            Members =
            [
                new TestMember { Key = "u1", AccessLevel = AccessLevel.Administrator },
                new TestMember { Key = "u2", AccessLevel = AccessLevel.User },
                new TestMember { Key = "u1", AccessLevel = AccessLevel.Viewer }
            ]
        };

        Assert.Equal(["u1", "u2"], team.Members.Select(x => x.Key));
        Assert.Equal(AccessLevel.Administrator, team.Members[0].AccessLevel);
    }

    /// <summary>Rows without a key are distinct people, or none, and none of them is dropped.</summary>
    [Fact]
    public void RowsWithoutAKey_AreAllKept()
    {
        var team = new TestTeamEntity { Key = "T1", Name = "Team", Members = [new TestMember(), new TestMember { Key = "" }, new TestMember()] };

        Assert.Equal(3, team.Members.Length);
    }

    [Fact]
    public void NoMembers_StaysNull()
    {
        Assert.Null(new TestTeamEntity { Key = "T1", Name = "Team" }.Members);
    }

    /// <summary>What the database hands back, through the driver's own deserialization.</summary>
    [Fact]
    public void ADuplicateAlreadyStored_IsReadAsOneRow()
    {
        var stored = BsonDocument.Parse("""
            { "_id" : ObjectId("675800000000000000000001"), "Key" : "T1", "Name" : "Team", "Members" : [
                { "Key" : "u1", "State" : "Member", "AccessLevel" : "User" },
                { "Key" : "u1", "State" : "Member", "AccessLevel" : "Viewer", "SuspendedAt" : ISODate("2026-12-01T00:00:00Z") }
            ] }
            """);

        var team = BsonSerializer.Deserialize<TestTeamEntity>(stored);

        var member = Assert.Single(team.Members);
        Assert.Equal(AccessLevel.User, member.AccessLevel);
        Assert.Null(member.SuspendedAt);
    }
}
