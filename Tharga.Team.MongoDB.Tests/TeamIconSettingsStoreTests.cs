using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using Tharga.MongoDB;

namespace Tharga.Team.MongoDB.Tests;

/// <summary>
/// Teams' own Gravatar choices in MongoDB: one document per team that made one, none for a team that follows the host,
/// one document even when two first saves race, and nothing left behind when the team is purged.
/// </summary>
public class TeamIconSettingsStoreTests
{
    private static readonly DateTime Now = new(2026, 12, 11, 9, 0, 0, DateTimeKind.Utc);

    private readonly ITeamIconSettingsCollection _collection = Substitute.For<ITeamIconSettingsCollection>();

    private MongoTeamIconSettingsStore Sut()
    {
        var time = Substitute.For<TimeProvider>();
        time.GetUtcNow().Returns(new DateTimeOffset(Now));
        return new MongoTeamIconSettingsStore(_collection, time);
    }

    private static string Render<T>(FilterDefinition<T> filter)
        => filter.Render(new RenderArgs<T>(BsonSerializer.LookupSerializer<T>(), BsonSerializer.SerializerRegistry)).ToString();

    private static string Render<T>(UpdateDefinition<T> update)
        => update.Render(new RenderArgs<T>(BsonSerializer.LookupSerializer<T>(), BsonSerializer.SerializerRegistry)).ToString();

    private void Updates(EntityChangeResult<TeamIconSettingsEntity> first, EntityChangeResult<TeamIconSettingsEntity> second = null)
        => _collection.UpdateOneAsync(Arg.Any<FilterDefinition<TeamIconSettingsEntity>>(), Arg.Any<UpdateDefinition<TeamIconSettingsEntity>>(), Arg.Any<OneOption<TeamIconSettingsEntity>>(), Arg.Any<IClientSessionHandle>())
            .Returns(first, second);

    private static EntityChangeResult<TeamIconSettingsEntity> Found()
        => (EntityChangeResult<TeamIconSettingsEntity>)typeof(EntityChangeResult<TeamIconSettingsEntity>)
            .GetConstructor(BindingFlags.NonPublic | BindingFlags.Instance, [typeof(TeamIconSettingsEntity), typeof(TeamIconSettingsEntity)])!
            .Invoke([new TeamIconSettingsEntity { TeamKey = "acme" }, new TeamIconSettingsEntity { TeamKey = "acme" }]);

    [Fact]
    public async Task Load_ATeamThatNeverChose_ReadsNothing()
    {
        Assert.Null(await Sut().LoadAsync("acme", TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Load_ReadsTheTeamsChoice()
    {
        _collection.GetOneAsync(Arg.Any<Expression<Func<TeamIconSettingsEntity, bool>>>(), Arg.Any<OneOption<TeamIconSettingsEntity>>(), Arg.Any<CancellationToken>())
            .Returns(new TeamIconSettingsEntity { TeamKey = "acme", GravatarEnabled = false, GravatarStyle = GravatarStyles.Retro });

        var loaded = await Sut().LoadAsync("acme", TestContext.Current.CancellationToken);

        Assert.Equal(new TeamIconSettings { GravatarEnabled = false, GravatarStyle = GravatarStyles.Retro }, loaded);
    }

    [Fact]
    public async Task Save_AnExistingChoice_IsOneTargetedUpdate()
    {
        FilterDefinition<TeamIconSettingsEntity> filter = null;
        UpdateDefinition<TeamIconSettingsEntity> update = null;
        _collection.UpdateOneAsync(Arg.Do<FilterDefinition<TeamIconSettingsEntity>>(x => filter = x), Arg.Do<UpdateDefinition<TeamIconSettingsEntity>>(x => update = x), Arg.Any<OneOption<TeamIconSettingsEntity>>(), Arg.Any<IClientSessionHandle>())
            .Returns(Found());

        await Sut().SaveAsync("acme", new TeamIconSettings { GravatarEnabled = true, GravatarStyle = GravatarStyles.Wavatar }, TestContext.Current.CancellationToken);

        Assert.Equal("{ \"TeamKey\" : \"acme\" }", Render(filter));
        Assert.Equal($"{{ \"$set\" : {{ \"GravatarEnabled\" : true, \"GravatarStyle\" : \"wavatar\", \"ChangedUtc\" : {Now.ToBsonDateTimeJson()} }} }}", Render(update));
        await _collection.DidNotReceiveWithAnyArgs().TryAddAsync(default, default);
    }

    [Fact]
    public async Task Save_AFirstChoice_IsInserted()
    {
        Updates(null);
        TeamIconSettingsEntity added = null;
        _collection.TryAddAsync(Arg.Do<TeamIconSettingsEntity>(x => added = x), Arg.Any<IClientSessionHandle>()).Returns(true);

        await Sut().SaveAsync("acme", new TeamIconSettings { GravatarEnabled = false, GravatarStyle = " " }, TestContext.Current.CancellationToken);

        Assert.Equal("acme", added.TeamKey);
        Assert.False(added.GravatarEnabled);
        Assert.Null(added.GravatarStyle);
        Assert.Equal(Now, added.ChangedUtc);
    }

    /// <remarks>Two first saves for the same team: the unique index refuses the second insert, which then updates the first.</remarks>
    [Fact]
    public async Task Save_WhenARacingInsertWon_UpdatesIt()
    {
        Updates(null, Found());
        _collection.TryAddAsync(Arg.Any<TeamIconSettingsEntity>(), Arg.Any<IClientSessionHandle>()).Returns(false);

        await Sut().SaveAsync("acme", new TeamIconSettings { GravatarEnabled = false }, TestContext.Current.CancellationToken);

        await _collection.Received(2).UpdateOneAsync(Arg.Any<FilterDefinition<TeamIconSettingsEntity>>(), Arg.Any<UpdateDefinition<TeamIconSettingsEntity>>(), Arg.Any<OneOption<TeamIconSettingsEntity>>(), Arg.Any<IClientSessionHandle>());
    }

    [Fact]
    public async Task Save_WhenNeitherInsertNorUpdateLands_Throws()
    {
        Updates(null, null);
        _collection.TryAddAsync(Arg.Any<TeamIconSettingsEntity>(), Arg.Any<IClientSessionHandle>()).Returns(false);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Sut().SaveAsync("acme", new TeamIconSettings { GravatarEnabled = false }, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Save_NoChoice_RemovesTheTeamsDocument()
    {
        FilterDefinition<TeamIconSettingsEntity> filter = null;
        _collection.DeleteManyAsync(Arg.Do<FilterDefinition<TeamIconSettingsEntity>>(x => filter = x), Arg.Any<IClientSessionHandle>()).Returns(1);

        await Sut().SaveAsync("acme", TeamIconSettings.None, TestContext.Current.CancellationToken);

        Assert.Equal("{ \"TeamKey\" : \"acme\" }", Render(filter));
        await _collection.DidNotReceiveWithAnyArgs().UpdateOneAsync(default(FilterDefinition<TeamIconSettingsEntity>), default, default, default);
        await _collection.DidNotReceiveWithAnyArgs().TryAddAsync(default, default);
    }

    [Fact]
    public async Task Purge_RemovesTheTeamsChoice()
    {
        FilterDefinition<TeamIconSettingsEntity> filter = null;
        _collection.DeleteManyAsync(Arg.Do<FilterDefinition<TeamIconSettingsEntity>>(x => filter = x), Arg.Any<IClientSessionHandle>()).Returns(1);

        var removed = await new TeamIconSettingsPurgeParticipant(_collection).PurgeTeamDataAsync("acme", TestContext.Current.CancellationToken);

        Assert.Equal(1, removed);
        Assert.Equal("{ \"TeamKey\" : \"acme\" }", Render(filter));
    }

    [Fact]
    public void TheEntity_StoresAChoiceLeftToTheHost_AsNoField()
    {
        var document = new TeamIconSettingsEntity { Id = ObjectId.GenerateNewId(), TeamKey = "acme", GravatarEnabled = false }.ToBsonDocument();

        Assert.False(document["GravatarEnabled"].AsBoolean);
        Assert.False(document.Contains("GravatarStyle"));
    }

    [Fact]
    public void TheCollection_KeepsOneDocumentPerTeam()
    {
        var collection = (TeamIconSettingsCollection)RuntimeHelpers.GetUninitializedObject(typeof(TeamIconSettingsCollection));

        var index = Assert.Single(collection.Indices);
        var keys = index.Keys.Render(new RenderArgs<TeamIconSettingsEntity>(BsonSerializer.LookupSerializer<TeamIconSettingsEntity>(), BsonSerializer.SerializerRegistry));

        Assert.True(index.Options.Unique);
        Assert.Equal(["TeamKey"], keys.Names);
        Assert.Equal("TeamIconSettings", new ThargaTeamOptions().TeamIconSettingsCollectionName);
    }
}

internal static class BsonDateJson
{
    internal static string ToBsonDateTimeJson(this DateTime value) => new BsonDocument("d", value)["d"].ToJson();
}
