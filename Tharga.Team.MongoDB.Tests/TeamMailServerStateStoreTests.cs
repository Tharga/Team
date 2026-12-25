using System.Reflection;
using System.Runtime.CompilerServices;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using NSubstitute;
using Tharga.MongoDB;
using Tharga.Team.Email;

namespace Tharga.Team.MongoDB.Tests;

public class TeamMailServerStateStoreTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);
    private static readonly SupportMailPosition Position = new(uint.MaxValue, 4_000_000_000);

    private readonly ITeamMailServerStateCollection _collection = Substitute.For<ITeamMailServerStateCollection>();
    private readonly List<string> _filters = [];
    private readonly List<string> _updates = [];
    private TeamMailServerStateEntity _added;

    private MongoTeamMailServerStateStore Store(bool[] isThere, bool adds = true)
    {
        var there = new Queue<bool>(isThere);
        _collection.UpdateOneAsync(Arg.Do<FilterDefinition<TeamMailServerStateEntity>>(x => _filters.Add(Rendered(x))), Arg.Do<UpdateDefinition<TeamMailServerStateEntity>>(x => _updates.Add(Rendered(x))))
            .Returns(_ => there.Dequeue() ? Changed(new TeamMailServerStateEntity { TeamKey = "team-a", Mailbox = "box" }) : null);
        _collection.TryAddAsync(Arg.Do<TeamMailServerStateEntity>(x => _added = x), Arg.Any<IClientSessionHandle>()).Returns(adds);

        return new MongoTeamMailServerStateStore(_collection);
    }

    private static EntityChangeResult<T> Changed<T>(T before)
        => (EntityChangeResult<T>)Activator.CreateInstance(typeof(EntityChangeResult<T>), BindingFlags.NonPublic | BindingFlags.Instance, null, [before, before], null);

    private static RenderArgs<TeamMailServerStateEntity> Args => new(BsonSerializer.LookupSerializer<TeamMailServerStateEntity>(), BsonSerializer.SerializerRegistry);

    private static string Rendered(FilterDefinition<TeamMailServerStateEntity> filter) => filter.Render(Args).ToString();

    private static string Rendered(UpdateDefinition<TeamMailServerStateEntity> update) => update.Render(Args).ToString();

    [Fact]
    public async Task ARead_SetsThePositionAndTheTime_AndLeavesWhatIsKnownOfFailures()
    {
        await Store([true]).RecordReadAsync("team-a", "box", Position, Now);

        Assert.Contains("\"TeamKey\" : \"team-a\"", Assert.Single(_filters));
        Assert.Contains("\"Mailbox\" : \"box\"", _filters[0]);
        Assert.Contains("4000000000", Assert.Single(_updates));
        Assert.Contains("LastReadAt", _updates[0]);
        Assert.DoesNotContain("LastFail", _updates[0]);
        Assert.Null(_added);
    }

    [Fact]
    public async Task AFailure_SetsItsKindByNameAndTheTime_AndLeavesThePosition()
    {
        await Store([true]).RecordFailureAsync("team-a", "box", MailConnectionKind.SignInRefused, Now);

        Assert.Contains("\"LastFailure\" : \"SignInRefused\"", Assert.Single(_updates));
        Assert.Contains("LastFailedAt", _updates[0]);
        Assert.DoesNotContain("Uid", _updates[0]);
        Assert.DoesNotContain("LastReadAt", _updates[0]);
    }

    [Fact]
    public async Task TheFirstTime_ItIsAdded()
    {
        await Store([false]).RecordReadAsync("team-a", "box", Position, Now);

        Assert.Equal(("team-a", "box", Position.LastUid, Now), (_added.TeamKey, _added.Mailbox, _added.LastUid, _added.LastReadAt));
    }

    [Fact]
    public async Task WhenAnotherInstanceAddedItFirst_ItIsWrittenToThatOne()
    {
        await Store([false, true], adds: false).RecordReadAsync("team-a", "box", Position, Now);

        Assert.Equal(2, _updates.Count);
    }

    [Fact]
    public async Task AWriteThatFailed_IsNotHidden()
        => await Assert.ThrowsAsync<InvalidOperationException>(() => Store([false, false], adds: false).RecordReadAsync("team-a", "box", Position, Now));

    [Fact]
    public async Task TheState_ComesBackAsItWasStored_AndIsNoneForAMailboxNotRead()
    {
        var stored = new TeamMailServerStateEntity { TeamKey = "team-a", Mailbox = "box", UidValidity = Position.UidValidity, LastUid = Position.LastUid, LastReadAt = Now, LastFailedAt = Now.AddMinutes(-1), LastFailure = MailConnectionKind.TlsFailed };
        _collection.GetOneAsync(Arg.Any<System.Linq.Expressions.Expression<Func<TeamMailServerStateEntity, bool>>>()).Returns(RoundTrip(stored), (TeamMailServerStateEntity)null);
        var store = new MongoTeamMailServerStateStore(_collection);

        var expected = new TeamMailServerState { TeamKey = "team-a", Mailbox = "box", Position = Position, LastReadAt = Now, LastFailedAt = Now.AddMinutes(-1), LastFailure = MailConnectionKind.TlsFailed };
        Assert.Equal(expected, await store.GetAsync("team-a", "box"));
        Assert.Null(await store.GetAsync("team-a", "other"));
    }

    [Fact]
    public void TheKindOfAFailure_IsStoredByName()
    {
        var document = new TeamMailServerStateEntity { TeamKey = "team-a", Mailbox = "box", LastFailure = MailConnectionKind.SignInRefused }.ToBsonDocument();

        Assert.Equal(BsonType.String, document["LastFailure"].BsonType);
    }

    [Fact]
    public async Task RemovingATeam_RemovesEveryMailboxItHasHad()
    {
        string filter = null;
        _collection.DeleteManyAsync(Arg.Do<FilterDefinition<TeamMailServerStateEntity>>(x => filter = Rendered(x))).Returns(2);

        await new MongoTeamMailServerStateStore(_collection).DeleteForTeamAsync("team-a");

        Assert.Equal("{ \"TeamKey\" : \"team-a\" }", filter);
    }

    [Fact]
    public void ATeamsMailbox_HasOneDocument()
    {
        var index = Assert.Single(((TeamMailServerStateCollection)RuntimeHelpers.GetUninitializedObject(typeof(TeamMailServerStateCollection))).Indices);

        Assert.True(index.Options.Unique);
        Assert.Equal("{ \"TeamKey\" : 1, \"Mailbox\" : 1 }", index.Keys.Render(Args).ToString());
    }

    private static TeamMailServerStateEntity RoundTrip(TeamMailServerStateEntity entity) => BsonSerializer.Deserialize<TeamMailServerStateEntity>(entity.ToBsonDocument());
}
