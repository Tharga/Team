using System.Reflection;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using NSubstitute;
using Tharga.MongoDB;

namespace Tharga.Team.MongoDB.Tests;

public class TeamMailKeyStoreTests
{
    private static readonly DateTime Now = new(2026, 10, 15, 12, 0, 0, DateTimeKind.Utc);

    private static TeamMailKeyEntry Key(string key, MailKeyRole role, DateTime? retiresAt = null) =>
        new() { Key = key, Role = role, CreatedAt = Now.AddDays(-10), RetiresAt = retiresAt };

    [Fact]
    public void Rotating_DemotesThePrimary_RetiresTheSecondaryNow_AndAddsTheNewPrimary()
    {
        var keys = new[] { Key("primary", MailKeyRole.Primary), Key("secondary", MailKeyRole.Secondary, Now.AddDays(30)) };

        var rotated = TeamMailKeyRotation.Rotate(keys, Key("fresh", MailKeyRole.Primary), Now.AddDays(90), Now);

        Assert.Equal(MailKeyRole.Secondary, rotated.Single(x => x.Key == "primary").Role);
        Assert.Equal(Now.AddDays(90), rotated.Single(x => x.Key == "primary").RetiresAt);
        Assert.Equal(Now, rotated.Single(x => x.Key == "secondary").RetiresAt);
        Assert.Equal(MailKeyRole.Primary, rotated.Single(x => x.Key == "fresh").Role);
        Assert.Single(rotated, x => x.Role == MailKeyRole.Primary);
    }

    /// <summary>Retiring the previous address at once (Tharga/Team#563) is the same single write, with the old primary retiring now.</summary>
    [Fact]
    public void Rotating_WithTheOldPrimaryRetiringNow_LeavesNoKeyButTheNewOneAccepted()
    {
        var keys = new[] { Key("primary", MailKeyRole.Primary), Key("secondary", MailKeyRole.Secondary, Now.AddDays(30)) };

        var rotated = TeamMailKeyRotation.Rotate(keys, Key("fresh", MailKeyRole.Primary), Now, Now);

        Assert.Equal(Now, rotated.Single(x => x.Key == "primary").RetiresAt);
        Assert.Equal(Now, rotated.Single(x => x.Key == "secondary").RetiresAt);
        Assert.Equal(["fresh"], rotated.Where(x => x.RetiresAt is not { } retires || retires > Now).Select(x => x.Key));
    }

    [Fact]
    public void Rotating_KeepsRetiredKeysAsTheyWere()
    {
        var retired = Key("retired", MailKeyRole.Secondary, Now.AddDays(-5));

        var rotated = TeamMailKeyRotation.Rotate([Key("primary", MailKeyRole.Primary), retired], Key("fresh", MailKeyRole.Primary), Now.AddDays(90), Now);

        Assert.Equal(retired, rotated.Single(x => x.Key == "retired"));
        Assert.Equal(3, rotated.Length);
    }

    [Fact]
    public async Task ARotation_IsConditionalOnTheRevisionItRead()
    {
        var collection = Substitute.For<ITeamMailKeysCollection>();
        collection.GetOneAsync(Arg.Any<System.Linq.Expressions.Expression<Func<TeamMailKeysEntity, bool>>>())
            .Returns(new TeamMailKeysEntity { TeamKey = "team-a", Keys = [Key("primary", MailKeyRole.Primary)], Revision = 4 });
        FilterDefinition<TeamMailKeysEntity> sent = null;
        collection.UpdateOneAsync(Arg.Do<FilterDefinition<TeamMailKeysEntity>>(x => sent = x), Arg.Any<UpdateDefinition<TeamMailKeysEntity>>())
            .Returns((EntityChangeResult<TeamMailKeysEntity>)null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => new MongoTeamMailKeyStore(collection).RotateAsync("team-a", new TeamMailKeyRecord { TeamKey = "team-a", Key = "fresh", Role = MailKeyRole.Primary, CreatedAt = Now }, Now.AddDays(90), Now));

        var filter = sent.Render(new RenderArgs<TeamMailKeysEntity>(BsonSerializer.LookupSerializer<TeamMailKeysEntity>(), BsonSerializer.SerializerRegistry)).ToString();
        Assert.Contains("\"TeamKey\" : \"team-a\"", filter);
        Assert.Contains("\"Revision\" : 4", filter);
    }

    [Fact]
    public async Task ARotationThatLostARace_ChangesNothing_AndSaysSo()
    {
        var collection = Substitute.For<ITeamMailKeysCollection>();
        collection.GetOneAsync(Arg.Any<System.Linq.Expressions.Expression<Func<TeamMailKeysEntity, bool>>>())
            .Returns(new TeamMailKeysEntity { TeamKey = "team-a", Keys = [Key("primary", MailKeyRole.Primary)], Revision = 4 });
        collection.UpdateOneAsync(Arg.Any<FilterDefinition<TeamMailKeysEntity>>(), Arg.Any<UpdateDefinition<TeamMailKeysEntity>>())
            .Returns((EntityChangeResult<TeamMailKeysEntity>)null);

        var store = new MongoTeamMailKeyStore(collection);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.RotateAsync("team-a", new TeamMailKeyRecord { TeamKey = "team-a", Key = "fresh", Role = MailKeyRole.Primary, CreatedAt = Now }, Now.AddDays(90), Now));
    }

    [Fact]
    public void NoKeyIsEverHeldByTwoTeams_AndATeamHasOneDocument()
    {
        var indices = ((TeamMailKeysCollection)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(TeamMailKeysCollection))).Indices.ToArray();

        Assert.True(indices.Single(x => x.Options.Name == "Keys_Key").Options.Unique);
        Assert.True(indices.Single(x => x.Options.Name == "TeamKey").Options.Unique);
    }

    // ---- a team's own prefix (Tharga/Team#563)

    private static EntityChangeResult<T> Changed<T>(T before)
        => (EntityChangeResult<T>)Activator.CreateInstance(typeof(EntityChangeResult<T>), BindingFlags.NonPublic | BindingFlags.Instance, null, [before, before], null);

    private static string Rendered(FilterDefinition<TeamMailKeysEntity> filter)
        => filter.Render(new RenderArgs<TeamMailKeysEntity>(BsonSerializer.LookupSerializer<TeamMailKeysEntity>(), BsonSerializer.SerializerRegistry)).ToString();

    private static string Rendered(UpdateDefinition<TeamMailKeysEntity> update)
        => update.Render(new RenderArgs<TeamMailKeysEntity>(BsonSerializer.LookupSerializer<TeamMailKeysEntity>(), BsonSerializer.SerializerRegistry)).ToString();

    /// <summary>A prefix is a field of its own: written without the keys or the revision, so it can neither undo a rotation nor make one fail.</summary>
    [Fact]
    public async Task APrefix_IsWrittenOnTheTeamsDocument_LeavingItsKeysAndRevisionAlone()
    {
        var collection = Substitute.For<ITeamMailKeysCollection>();
        FilterDefinition<TeamMailKeysEntity> filter = null;
        UpdateDefinition<TeamMailKeysEntity> update = null;
        collection.UpdateOneAsync(Arg.Do<FilterDefinition<TeamMailKeysEntity>>(x => filter = x), Arg.Do<UpdateDefinition<TeamMailKeysEntity>>(x => update = x))
            .Returns(Changed(new TeamMailKeysEntity { TeamKey = "team-a", Keys = [Key("primary", MailKeyRole.Primary)], Revision = 4 }));

        await new MongoTeamMailKeyStore(collection).SetPrefixAsync("team-a", "northschool");

        Assert.Contains("\"TeamKey\" : \"team-a\"", Rendered(filter));
        Assert.DoesNotContain("Revision", Rendered(filter));
        Assert.Contains("\"Prefix\" : \"northschool\"", Rendered(update));
        Assert.DoesNotContain("Keys", Rendered(update));
        Assert.DoesNotContain("Revision", Rendered(update));
    }

    [Fact]
    public async Task APrefix_ForATeamWithNoKeys_IsRefused()
    {
        var collection = Substitute.For<ITeamMailKeysCollection>();
        collection.UpdateOneAsync(Arg.Any<FilterDefinition<TeamMailKeysEntity>>(), Arg.Any<UpdateDefinition<TeamMailKeysEntity>>())
            .Returns((EntityChangeResult<TeamMailKeysEntity>)null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => new MongoTeamMailKeyStore(collection).SetPrefixAsync("team-a", "northschool"));
    }

    [Fact]
    public async Task ThePrefix_IsReadFromTheTeamsDocument_AndIsNoneForATeamWithout()
    {
        var collection = Substitute.For<ITeamMailKeysCollection>();
        collection.GetOneAsync(Arg.Any<System.Linq.Expressions.Expression<Func<TeamMailKeysEntity, bool>>>())
            .Returns(new TeamMailKeysEntity { TeamKey = "team-a", Keys = [Key("primary", MailKeyRole.Primary)], Prefix = "northschool" }, (TeamMailKeysEntity)null);
        var store = new MongoTeamMailKeyStore(collection);

        Assert.Equal("northschool", await store.GetPrefixAsync("team-a"));
        Assert.Null(await store.GetPrefixAsync("team-b"));
    }
}
