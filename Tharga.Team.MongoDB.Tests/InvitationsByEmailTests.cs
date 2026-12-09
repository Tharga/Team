using System.Text.RegularExpressions;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using Tharga.MongoDB;

namespace Tharga.Team.MongoDB.Tests;

/// <summary>
/// Finding the invitations sent to an address, so a signed-in user can answer them without the link (Tharga/Team#642).
/// </summary>
/// <remarks>
/// There is no MongoDB server in this suite, so the query is checked by rendering the filter the repository sends, and
/// the index by reading its definition.
/// </remarks>
public class InvitationsByEmailTests
{
    public record TestMember : TeamMemberBase;
    public record TestTeamEntity : TeamEntityBase<TestMember>;

    private const string Address = "invitee@example.com";

    private static RenderArgs<TestTeamEntity> Args
        => new(BsonSerializer.LookupSerializer<TestTeamEntity>(), BsonSerializer.SerializerRegistry);

    private static TestMember Invited(string address, string inviteKey) => new()
    {
        Key = $"member-{inviteKey}",
        State = MembershipState.Invited,
        Invitation = new Invitation { EMail = address, InviteKey = inviteKey, InviteTime = DateTime.UtcNow }
    };

    private sealed class TestTeamService(
        IUserService userService,
        ITeamRepository<TestTeamEntity, TestMember> teamRepository,
        IMongoDbServiceFactory factory)
        : TeamServiceRepositoryBase<TestTeamEntity, TestMember>(userService, teamRepository, factory)
    {
        protected override Task<TestTeamEntity> CreateTeam(string teamKey, string name, IUser user, string displayName)
            => Task.FromResult(new TestTeamEntity { Key = teamKey, Name = name });

        protected override Task<TestMember> CreateTeamMember(InviteUserModel model)
            => Task.FromResult(new TestMember());
    }

    private static (ITeamRepositoryCollection<TestTeamEntity, TestMember> Collection, Func<FilterDefinition<TestTeamEntity>> Sent) Collection()
    {
        var collection = Substitute.For<ITeamRepositoryCollection<TestTeamEntity, TestMember>>();
        FilterDefinition<TestTeamEntity> sent = null;
        collection.GetAsync(Arg.Do<FilterDefinition<TestTeamEntity>>(f => sent = f), Arg.Any<Options<TestTeamEntity>>(), Arg.Any<CancellationToken>())
            .Returns(AsyncEnumerable.Empty<TestTeamEntity>());

        return (collection, () => sent);
    }

    [Fact]
    public async Task TheRepository_AsksForLiveTeams_HoldingAnInvitationToTheAddress()
    {
        var (collection, sent) = Collection();

        await new TeamRepository<TestTeamEntity, TestMember>(collection).GetByInvitedEMailAsync($" {Address} ");

        var rendered = sent().Render(Args);
        Assert.Equal(BsonNull.Value, rendered["DeletedAt"]);

        var pattern = rendered["Members.Invitation.EMail"].AsBsonRegularExpression;
        Assert.Equal("i", pattern.Options);
        Assert.Matches(new Regex(pattern.Pattern, RegexOptions.IgnoreCase), " Invitee@Example.COM ");
        Assert.DoesNotMatch(new Regex(pattern.Pattern, RegexOptions.IgnoreCase), "other-invitee@example.com");
        Assert.DoesNotMatch(new Regex(pattern.Pattern, RegexOptions.IgnoreCase), "invitee@example.com.evil");
    }

    /// <summary>An address is matched literally: a dot or a plus in it is not a pattern.</summary>
    [Fact]
    public async Task TheRepository_EscapesTheAddress()
    {
        var (collection, sent) = Collection();

        await new TeamRepository<TestTeamEntity, TestMember>(collection).GetByInvitedEMailAsync("a.b+c@example.com");

        var pattern = sent().Render(Args)["Members.Invitation.EMail"].AsBsonRegularExpression;
        Assert.DoesNotMatch(new Regex(pattern.Pattern, RegexOptions.IgnoreCase), "aXb+c@example.com");
        Assert.Matches(new Regex(pattern.Pattern, RegexOptions.IgnoreCase), "a.b+c@example.com");
    }

    [Fact]
    public async Task TheRepository_AsksNothing_ForAnEmptyAddress()
    {
        var (collection, _) = Collection();

        Assert.Empty(await new TeamRepository<TestTeamEntity, TestMember>(collection).GetByInvitedEMailAsync("  "));
        _ = collection.DidNotReceive().GetAsync(Arg.Any<FilterDefinition<TestTeamEntity>>(), Arg.Any<Options<TestTeamEntity>>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// The repository returns whole teams, matched on any member's invitation. Only the rows invited at this address are
    /// handed on: another invitation in the same team is someone else's code.
    /// </summary>
    [Fact]
    public async Task TheService_ReturnsOnlyTheInvitationsToTheAddress()
    {
        var repository = Substitute.For<ITeamRepository<TestTeamEntity, TestMember>>();
        repository.GetByInvitedEMailAsync(Address).Returns(
        [
            new TestTeamEntity
            {
                Key = "T1", Name = "One",
                Members = [Invited(" Invitee@Example.com ", "c1"), Invited("someone@example.com", "c2"), new TestMember { Key = "u1", State = MembershipState.Member }]
            },
            new TestTeamEntity { Key = "T2", Name = "Two", Members = [Invited(Address, "c3")] }
        ]);
        var sut = new TestTeamService(Substitute.For<IUserService>(), repository, Substitute.For<IMongoDbServiceFactory>());

        var found = await sut.GetInvitationsByEmailAsync(Address);

        Assert.Equal([new TeamInvitationKey("T1", "c1"), new TeamInvitationKey("T2", "c3")], found);
    }

    [Fact]
    public void TheIndex_CoversTheInvitationAddress_AndIsNotUnique()
    {
        var source = CollectionSource();

        var definition = Regex.Match(source, @"new\(Builders<TTeamEntity>\.IndexKeys\.Ascending\(""Members\.Invitation\.EMail""\),\s*new CreateIndexOptions \{[^}]*\}\)");

        Assert.True(definition.Success, "No index on Members.Invitation.EMail was found in TeamRepositoryCollection.");
        Assert.Contains("Name = \"TeamMemberInvitationEMail\"", definition.Value);
        Assert.DoesNotContain("Unique", definition.Value);
    }

    private static string CollectionSource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !dir.GetDirectories("Tharga.Team.MongoDB").Any()) dir = dir.Parent;

        var path = Path.Combine(dir!.FullName, "Tharga.Team.MongoDB", "TeamRepositoryCollection.cs");
        Assert.True(File.Exists(path), $"Could not find the index definitions at '{path}'.");

        return File.ReadAllText(path);
    }
}
