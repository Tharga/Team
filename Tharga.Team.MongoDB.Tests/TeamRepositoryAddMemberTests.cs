using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using Tharga.MongoDB;

namespace Tharga.Team.MongoDB.Tests;

/// <summary>
/// The invitation path's add is one write whose filter carries the rule (Tharga/Team#641). It used to be a
/// <c>$addToSet</c> of the whole member, which skips only an element identical in every field, and two adds of one
/// person are practically never identical, so two overlapping adds both landed.
/// </summary>
public class TeamRepositoryAddMemberTests
{
    public record TestMember : TeamMemberBase;
    public record TestTeamEntity : TeamEntityBase<TestMember>;

    private static RenderArgs<TestTeamEntity> Args
        => new(BsonSerializer.LookupSerializer<TestTeamEntity>(), BsonSerializer.SerializerRegistry);

    private static TestMember Invitation(string key = "row-1", string email = "a@example.com") => new()
    {
        Key = key,
        State = MembershipState.Invited,
        AccessLevel = AccessLevel.User,
        Invitation = new Invitation { EMail = email, InviteKey = "code-1", InviteTime = new DateTime(2026, 12, 10, 0, 0, 0, DateTimeKind.Utc) }
    };

    private static TestMember Member(string key) => new() { Key = key, State = MembershipState.Member, AccessLevel = AccessLevel.User };

    /// <summary>A second overlapping add of the same key matches no team, so it changes nothing.</summary>
    [Fact]
    public async Task AnAdd_OnlyMatchesALiveTeamWithNoRowForTheKey()
    {
        var run = await RunAsync(r => r.AddMemberAsync("T1", Member("u1")));

        var expected = BsonDocument.Parse("""
            { "Key" : "T1", "DeletedAt" : null, "Members" : { "$not" : { "$elemMatch" : { "Key" : "u1" } } } }
            """);
        Assert.Equal(expected.ToJson(), Assert.Single(run.Filters).ToJson());
    }

    /// <summary>A double-submitted invite leaves one invitation, not two working links for one person.</summary>
    [Fact]
    public async Task AnInvitation_AlsoRequiresNoOpenInvitationToTheSameAddress()
    {
        var run = await RunAsync(r => r.AddMemberAsync("T1", Invitation()));

        var expected = BsonDocument.Parse("""
            { "$and" : [
                { "Key" : "T1" },
                { "DeletedAt" : null },
                { "Members" : { "$not" : { "$elemMatch" : { "Key" : "row-1" } } } },
                { "Members" : { "$not" : { "$elemMatch" : { "State" : "Invited", "Invitation.EMail" : "a@example.com" } } } }
            ] }
            """);
        Assert.Equal(expected.ToJson(), Assert.Single(run.Filters).ToJson());
    }

    /// <summary>Several rows without a key would match one another, so a row without one is not conditioned on it.</summary>
    [Fact]
    public async Task AMemberWithoutAKey_IsNotConditionedOnTheKey()
    {
        var run = await RunAsync(r => r.AddMemberAsync("T1", Member(null)));

        Assert.Equal(BsonDocument.Parse("""{ "Key" : "T1", "DeletedAt" : null }""").ToJson(), Assert.Single(run.Filters).ToJson());
    }

    [Fact]
    public async Task AnAdd_PushesTheOneMember_InOneFindAndModify()
    {
        var run = await RunAsync(r => r.AddMemberAsync("T1", Member("u1")));

        var update = Assert.Single(run.Updates);
        Assert.False(update.Contains("$addToSet"));
        Assert.Equal("u1", update["$push"]["Members"]["Key"].AsString);
        Assert.Equal(EMode.FirstOrDefault, Assert.Single(run.Options)?.Mode);
    }

    private sealed record Run(List<BsonDocument> Filters, List<BsonDocument> Updates, List<OneOption<TestTeamEntity>> Options);

    private static async Task<Run> RunAsync(Func<TeamRepository<TestTeamEntity, TestMember>, Task> write)
    {
        var collection = Substitute.For<ITeamRepositoryCollection<TestTeamEntity, TestMember>>();
        var filters = new List<BsonDocument>();
        var updates = new List<BsonDocument>();
        var options = new List<OneOption<TestTeamEntity>>();
        _ = collection.UpdateOneAsync(
            Arg.Do<FilterDefinition<TestTeamEntity>>(f => filters.Add(f.Render(Args))),
            Arg.Do<UpdateDefinition<TestTeamEntity>>(u => updates.Add(u.Render(Args).AsBsonDocument)),
            Arg.Do<OneOption<TestTeamEntity>>(o => options.Add(o)),
            Arg.Any<IClientSessionHandle>());

        await write(new TeamRepository<TestTeamEntity, TestMember>(collection));
        return new Run(filters, updates, options);
    }
}
