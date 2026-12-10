using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using Tharga.MongoDB;

namespace Tharga.Team.MongoDB.Tests;

/// <summary>
/// The two writes behind an operator adding an existing user to a team directly (Tharga/Team#645). The membership rule
/// is in the filter that goes to the server, so two adds of the same person at once cannot both succeed and a team never
/// holds one person twice (Tharga/Team#641).
/// </summary>
public class TeamRepositoryDirectAddTests
{
    public record TestMember : TeamMemberBase;
    public record TestTeamEntity : TeamEntityBase<TestMember>;

    private static RenderArgs<TestTeamEntity> Args
        => new(BsonSerializer.LookupSerializer<TestTeamEntity>(), BsonSerializer.SerializerRegistry);

    private static TestMember Member => new()
    {
        Key = "u1",
        State = MembershipState.Member,
        AccessLevel = AccessLevel.User,
        TenantRoles = ["Editor"]
    };

    [Fact]
    public async Task AnAdd_OnlyMatchesALiveTeamWithNoRowForTheUser()
    {
        var run = await RunAsync(r => r.AddMemberUnlessPresentAsync("T1", Member));

        var expected = BsonDocument.Parse("""
            { "Key" : "T1", "DeletedAt" : null, "Members" : { "$not" : { "$elemMatch" : { "Key" : "u1" } } } }
            """);
        Assert.Equal(expected.ToJson(), Assert.Single(run.Filters).ToJson());
        Assert.Equal(EMode.FirstOrDefault, Assert.Single(run.Options)?.Mode);
    }

    /// <summary>A <c>$push</c> of the one member, never the roster written back (Tharga/Team#338), with enums stored by name.</summary>
    [Fact]
    public async Task AnAdd_PushesTheMember_WithItsStateAndLevelStoredByName()
    {
        var run = await RunAsync(r => r.AddMemberUnlessPresentAsync("T1", Member));

        var pushed = Assert.Single(run.Updates)["$push"]["Members"].AsBsonDocument;
        Assert.Equal("u1", pushed["Key"].AsString);
        Assert.Equal(BsonType.String, pushed["State"].BsonType);
        Assert.Equal(nameof(MembershipState.Member), pushed["State"].AsString);
        Assert.Equal(BsonType.String, pushed["AccessLevel"].BsonType);
        Assert.Equal(nameof(AccessLevel.User), pushed["AccessLevel"].AsString);
        Assert.Equal(new BsonArray(new[] { "Editor" }), pushed["TenantRoles"]);
    }

    /// <summary>
    /// The invitation's row is the one written, found by its code. Any other row with the user's key refuses the write,
    /// and the invitation's own row may already carry the key, as a declined one does. The driver puts both conditions
    /// under the one field, which the server applies as both having to hold.
    /// </summary>
    [Fact]
    public async Task TurningAnInvitation_OnlyMatchesALiveTeamHoldingIt_AndNoOtherRowForTheUser()
    {
        var run = await RunAsync(r => r.AcceptInvitationAsMemberAsync("T1", "code-1", "u1", AccessLevel.Administrator, ["Editor"]));

        var expected = BsonDocument.Parse("""
            { "Key" : "T1", "DeletedAt" : null, "Members" : {
                "$elemMatch" : { "Invitation.InviteKey" : "code-1" },
                "$not" : { "$elemMatch" : { "Key" : "u1", "Invitation.InviteKey" : { "$ne" : "code-1" } } }
            } }
            """);
        Assert.Equal(expected.ToJson(), Assert.Single(run.Filters).ToJson());
        Assert.Equal(EMode.FirstOrDefault, Assert.Single(run.Options)?.Mode);
    }

    /// <summary>What accepting writes, plus the level and roles the operator chose, in one positional update.</summary>
    [Fact]
    public async Task TurningAnInvitation_MakesItsRowTheMembership()
    {
        var run = await RunAsync(r => r.AcceptInvitationAsMemberAsync("T1", "code-1", "u1", AccessLevel.Administrator, ["Editor"]));

        var expected = BsonDocument.Parse("""
            { "$set" : {
                "Members.$.Key" : "u1",
                "Members.$.State" : "Member",
                "Members.$.AccessLevel" : "Administrator",
                "Members.$.TenantRoles" : ["Editor"],
                "Members.$.Name" : null,
                "Members.$.Invitation" : null
            } }
            """);
        Assert.Equal(expected, Assert.Single(run.Updates));
    }

    [Fact]
    public async Task AWriteThatMatchesNothing_ReportsRefused()
    {
        var added = await RunAsync(r => r.AddMemberUnlessPresentAsync("T1", Member));
        var turned = await RunAsync(r => r.AcceptInvitationAsMemberAsync("T1", "code-1", "u1", AccessLevel.User, []));

        Assert.False(added.Result);
        Assert.False(turned.Result);
    }

    private sealed record Run(List<BsonDocument> Filters, List<BsonDocument> Updates, List<OneOption<TestTeamEntity>> Options, bool Result);

    private static async Task<Run> RunAsync(Func<TeamRepository<TestTeamEntity, TestMember>, Task<bool>> write)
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

        var result = await write(new TeamRepository<TestTeamEntity, TestMember>(collection));
        return new Run(filters, updates, options, result);
    }
}
