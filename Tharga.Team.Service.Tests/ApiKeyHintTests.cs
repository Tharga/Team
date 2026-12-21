using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using Tharga.Toolkit.Password;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// A key keeps the last characters of its value when it is created or recycled, so it can be recognised in a list once the value is hidden or locked
/// (Tharga/Team#662, #667). The end, not the start: a key is Base64 of its team key and its secret, so every key of a team starts the same.
/// </summary>
public class ApiKeyHintTests
{
    private const string TeamKey = "acme";
    private const string FirstValue = "YWNtZTpGaXJzdFNlY3JldFZhbHVlMTIzNDU2Nzg5MA==";
    private const string SecondValue = "YWNtZTpTZWNvbmRTZWNyZXRWYWx1ZTk4NzY1NDMyMQ==";
    private const string FirstHint = "g5MA==";
    private const string SecondHint = "MyMQ==";

    private readonly IApiKeyRepository _repository = Substitute.For<IApiKeyRepository>();
    private readonly IApiKeyService _keyService = Substitute.For<IApiKeyService>();

    private ApiKeyAdministrationService Store(params string[] values)
    {
        _keyService.BuildApiKey(Arg.Any<string>(), Arg.Any<Func<string>>()).Returns(values[0], values[1..]);
        _keyService.Encrypt(Arg.Any<string>()).Returns("hash");
        _repository.AddAsync(Arg.Any<ApiKeyEntity>()).Returns(ci => Task.FromResult(ci.Arg<ApiKeyEntity>()));
        return new ApiKeyAdministrationService(_repository, _keyService);
    }

    [Fact]
    public async Task ANewTeamKey_KeepsTheEndOfItsValue()
    {
        var created = await Store(FirstValue).CreateKeyAsync(TeamKey, "Integration", AccessLevel.User);

        Assert.Equal(FirstHint, created.KeyHint);
        await _repository.Received(1).AddAsync(Arg.Is<ApiKeyEntity>(e => e.KeyHint == FirstHint));
    }

    [Fact]
    public async Task ANewSystemKey_KeepsTheEndOfItsValue()
    {
        var created = await Store(FirstValue).CreateSystemKeyAsync("Integration", ["support:read"]);

        Assert.Equal(FirstHint, created.KeyHint);
    }

    [Fact]
    public async Task ANewPersonalSystemKey_KeepsTheEndOfItsValue()
    {
        var created = await Store(FirstValue).CreatePersonalSystemKeyAsync("Mine", ["support:read"], "user-1");

        Assert.Equal(FirstHint, created.KeyHint);
    }

    [Fact]
    public async Task ARecycledTeamKey_GetsTheHintOfItsNewValue()
    {
        var store = Store(SecondValue);
        _repository.GetAsync("key-1").Returns(Task.FromResult(Existing(TeamKey)));

        var refreshed = await store.RefreshKeyAsync(TeamKey, "key-1");

        Assert.Equal(SecondHint, refreshed.KeyHint);
        await _repository.Received(1).UpdateAsync("key-1", Arg.Is<ApiKeyEntity>(e => e.KeyHint == SecondHint));
    }

    [Fact]
    public async Task ARecycledSystemKey_GetsTheHintOfItsNewValue()
    {
        var store = Store(SecondValue);
        _repository.GetAsync("key-1").Returns(Task.FromResult(Existing(null)));

        var refreshed = await store.RefreshSystemKeyAsync("key-1");

        Assert.Equal(SecondHint, refreshed.KeyHint);
    }

    [Fact]
    public async Task ChangingAKeysScopes_KeepsItsHint()
    {
        var store = Store(SecondValue);
        _repository.GetAsync("key-1").Returns(Task.FromResult(Existing(null)));

        await store.SetSystemKeyScopesAsync("key-1", ["support:read"]);

        await _repository.Received(1).UpdateAsync("key-1", Arg.Is<ApiKeyEntity>(e => e.KeyHint == FirstHint));
    }

    [Fact]
    public void TheHint_RoundTripsThroughBson()
    {
        var back = BsonSerializer.Deserialize<ApiKeyEntity>(Existing(TeamKey).ToBson());

        Assert.Equal(FirstHint, back.KeyHint);
    }

    [Fact]
    public void AKeyStoredBeforeHints_ReadsAsHavingNone()
    {
        var entity = Existing(TeamKey) with { KeyHint = null };

        var back = BsonSerializer.Deserialize<ApiKeyEntity>(entity.ToBson());

        Assert.Null(back.KeyHint);
        Assert.False(entity.ToBsonDocument().Contains(nameof(ApiKeyEntity.KeyHint)));
    }

    [Fact]
    public void AHostsOwnKeyType_HasNoHint()
    {
        IApiKey key = new HostKey();

        Assert.Null(key.KeyHint);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short-key-of-23-letters")]
    public void AKeyTooShortToHintAtSafely_GetsNoHint(string value)
    {
        Assert.Null(ApiKeyHint.Of(value));
    }

    [Fact]
    public void TheHint_IsTheLastSixCharacters_PaddingIncluded()
    {
        Assert.Equal(FirstHint, ApiKeyHint.Of(FirstValue));
        Assert.Equal(SecondHint, ApiKeyHint.Of(SecondValue));
    }

    private static ApiKeyEntity Existing(string teamKey) => new()
    {
        Id = ObjectId.GenerateNewId(),
        Key = "key-1",
        Name = "Integration",
        ApiKeyHash = "old-hash",
        TeamKey = teamKey,
        SystemScopes = teamKey == null ? ["support:read"] : null,
        KeyHint = FirstHint
    };

    private sealed record HostKey : IApiKey
    {
        public string Key => "host-1";
        public string Name => "Host key";
        public string ApiKey => null;
        public string TeamKey => ApiKeyHintTests.TeamKey;
        public string[] SystemScopes => null;
        public string CreatedBy => null;
        public string OwnerMemberKey => null;
        public IReadOnlyList<Tag> Tags => [];
        public AccessLevel? AccessLevel => null;
        public string[] Roles => null;
        public string[] ScopeOverrides => null;
        public DateTime? ExpiryDate => null;
        public DateTime? CreatedAt => null;
        public DateTime? LastUsedAt => null;
        public DateTime? DisabledAt => null;
        public string DisabledBy => null;
    }
}
