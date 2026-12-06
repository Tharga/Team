using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using Tharga.MongoDB;

namespace Tharga.Team.MongoDB.Tests;

/// <summary>
/// Who holds a system role, on MongoDB (Tharga/Team#607): one document per user and role, unique on both, so a second
/// assignment of the same role is refused by the index rather than by a read first.
/// </summary>
public class SystemRoleAssignmentStoreTests
{
    private static readonly DateTime Now = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

    private readonly ISystemRoleAssignmentCollection _collection = Substitute.For<ISystemRoleAssignmentCollection>();

    private MongoSystemRoleAssignmentStore Store() => new(_collection);

    private static string Render(FilterDefinition<SystemRoleAssignmentEntity> filter)
        => filter.Render(new RenderArgs<SystemRoleAssignmentEntity>(BsonSerializer.LookupSerializer<SystemRoleAssignmentEntity>(), BsonSerializer.SerializerRegistry)).ToString();

    private static SystemRoleAssignment Assignment(string role = "Developer") => new()
    {
        UserKey = "user-1",
        RoleName = role,
        AssignedAt = Now,
        AssignedBy = "user-0"
    };

    [Fact]
    public async Task AnAssignment_IsAddedAsOneDocument()
    {
        SystemRoleAssignmentEntity added = null;
        _collection.TryAddAsync(Arg.Do<SystemRoleAssignmentEntity>(x => added = x), Arg.Any<IClientSessionHandle>(), Arg.Any<CancellationToken>()).Returns(true);

        Assert.True(await Store().AddAsync(Assignment()));

        Assert.Equal(("user-1", "Developer", Now, "user-0"), (added.UserKey, added.RoleName, added.AssignedAt, added.AssignedBy));
    }

    [Fact]
    public async Task ARoleAlreadyHeld_IsNotAddedTwice()
    {
        _collection.TryAddAsync(Arg.Any<SystemRoleAssignmentEntity>(), Arg.Any<IClientSessionHandle>(), Arg.Any<CancellationToken>()).Returns(false);
        _collection.GetOneAsync(Arg.Any<FilterDefinition<SystemRoleAssignmentEntity>>(), Arg.Any<OneOption<SystemRoleAssignmentEntity>>(), Arg.Any<CancellationToken>())
            .Returns(new SystemRoleAssignmentEntity { UserKey = "user-1", RoleName = "Developer", AssignedAt = Now });

        Assert.False(await Store().AddAsync(Assignment()));
    }

    [Fact]
    public async Task AnAssignmentThatWasNotWritten_IsNotHidden()
    {
        _collection.TryAddAsync(Arg.Any<SystemRoleAssignmentEntity>(), Arg.Any<IClientSessionHandle>(), Arg.Any<CancellationToken>()).Returns(false);
        _collection.GetOneAsync(Arg.Any<FilterDefinition<SystemRoleAssignmentEntity>>(), Arg.Any<OneOption<SystemRoleAssignmentEntity>>(), Arg.Any<CancellationToken>())
            .Returns((SystemRoleAssignmentEntity)null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Store().AddAsync(Assignment()));
    }

    [Fact]
    public async Task AUsersRoles_AreReadForThatUser()
    {
        FilterDefinition<SystemRoleAssignmentEntity> filter = null;
        _collection.GetAsync(Arg.Do<FilterDefinition<SystemRoleAssignmentEntity>>(x => filter = x), Arg.Any<Options<SystemRoleAssignmentEntity>>(), Arg.Any<CancellationToken>())
            .Returns(new[]
            {
                new SystemRoleAssignmentEntity { UserKey = "user-1", RoleName = "Developer", AssignedAt = Now },
                new SystemRoleAssignmentEntity { UserKey = "user-1", RoleName = "Support", AssignedAt = Now }
            }.ToAsyncEnumerable());

        var roles = await Store().GetRolesAsync("user-1");

        Assert.Equal(["Developer", "Support"], roles.Order());
        Assert.Equal("{ \"UserKey\" : \"user-1\" }", Render(filter));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task NoUser_HoldsNoRole_AndNothingIsAsked(string userKey)
    {
        Assert.Empty(await Store().GetRolesAsync(userKey));

        _collection.DidNotReceiveWithAnyArgs().GetAsync(default(FilterDefinition<SystemRoleAssignmentEntity>));
    }

    [Fact]
    public async Task EveryAssignment_IsListed()
    {
        _collection.GetAsync(Arg.Any<FilterDefinition<SystemRoleAssignmentEntity>>(), Arg.Any<Options<SystemRoleAssignmentEntity>>(), Arg.Any<CancellationToken>())
            .Returns(new[]
            {
                new SystemRoleAssignmentEntity { UserKey = "user-1", RoleName = "Developer", AssignedAt = Now, AssignedBy = "user-0" },
                new SystemRoleAssignmentEntity { UserKey = "user-2", RoleName = "Support", AssignedAt = Now }
            }.ToAsyncEnumerable());

        var all = await Store().GetAllAsync();

        Assert.Equal([("user-1", "Developer", "user-0"), ("user-2", "Support", null)], all.Select(x => (x.UserKey, x.RoleName, x.AssignedBy)));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(0, false)]
    public async Task Removing_DeletesThatUsersOneRole_AndSaysWhetherItWasHeld(long deleted, bool expected)
    {
        FilterDefinition<SystemRoleAssignmentEntity> filter = null;
        _collection.DeleteManyAsync(Arg.Do<FilterDefinition<SystemRoleAssignmentEntity>>(x => filter = x), Arg.Any<IClientSessionHandle>(), Arg.Any<CancellationToken>())
            .Returns(deleted);

        Assert.Equal(expected, await Store().RemoveAsync("user-1", "Developer"));

        var rendered = Render(filter);
        Assert.Contains("\"UserKey\" : \"user-1\"", rendered);
        Assert.Contains("\"RoleName\" : \"Developer\"", rendered);
    }

    [Fact]
    public async Task RemovingAUser_DeletesEveryRoleTheyHold()
    {
        FilterDefinition<SystemRoleAssignmentEntity> filter = null;
        _collection.DeleteManyAsync(Arg.Do<FilterDefinition<SystemRoleAssignmentEntity>>(x => filter = x), Arg.Any<IClientSessionHandle>(), Arg.Any<CancellationToken>())
            .Returns(2);

        await Store().RemoveForUserAsync("user-1");

        Assert.Equal("{ \"UserKey\" : \"user-1\" }", Render(filter));
    }

    [Fact]
    public void Assignments_AreUniquePerUserAndRole()
    {
        var collection = (SystemRoleAssignmentCollection)RuntimeHelpers.GetUninitializedObject(typeof(SystemRoleAssignmentCollection));

        var index = Assert.Single(collection.Indices);
        Assert.True(index.Options.Unique);
        var keys = index.Keys.Render(new RenderArgs<SystemRoleAssignmentEntity>(BsonSerializer.LookupSerializer<SystemRoleAssignmentEntity>(), BsonSerializer.SerializerRegistry));
        Assert.Equal(["UserKey", "RoleName"], keys.Names);
    }

    [Fact]
    public void TheRepository_RegistersTheStore_AndAHostsOwnWins()
    {
        var services = new ServiceCollection();
        services.AddThargaTeamRepository();
        Assert.Contains(services, x => x.ServiceType == typeof(ISystemRoleAssignmentStore) && x.ImplementationType == typeof(MongoSystemRoleAssignmentStore));

        var own = new ServiceCollection();
        own.AddScoped<ISystemRoleAssignmentStore>(_ => Substitute.For<ISystemRoleAssignmentStore>());
        own.AddThargaTeamRepository();
        Assert.Single(own, x => x.ServiceType == typeof(ISystemRoleAssignmentStore));
    }
}
