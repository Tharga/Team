using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tharga.Team.Email.Mailbox;

namespace Tharga.Team.Email.Tests.Mailbox;

/// <summary>
/// A team's own address prefix, <c>{teamprefix}-{key}@domain</c> (Tharga/Team#563): opt-in for the host, the same shape checked wherever it is set, and
/// routing still by the key, so changing a prefix strands no address.
/// </summary>
/// <remarks>Domains, teams and prefixes are made up.</remarks>
public class TeamMailPrefixTests
{
    private const string TeamKey = "team-a";
    private const string Key = "abc123def456";

    private static TeamMailboxOptions Allowed(string suffix = "") => new() { Domain = "example.app", Suffix = suffix, AllowTeamPrefix = true };

    // ---- the shape

    [Theory]
    [InlineData("northschool")]
    [InlineData("north-school")]
    [InlineData("a")]
    [InlineData("x2")]
    [InlineData("2x")]
    public void AWellFormedPrefix_IsAccepted(string prefix)
    {
        Assert.True(TeamMailPrefix.IsValid(prefix, TeamMailPrefix.MaxLength));
    }

    [Theory]
    [InlineData("-north")]
    [InlineData("north-")]
    [InlineData("north school")]
    [InlineData("north_school")]
    [InlineData("north.school")]
    [InlineData("north+school")]
    [InlineData("north@school")]
    [InlineData("North")]
    [InlineData("skola-åby")]
    [InlineData("")]
    [InlineData(null)]
    public void APrefixOfTheWrongShape_IsRefused(string prefix)
    {
        Assert.False(TeamMailPrefix.IsValid(prefix, TeamMailPrefix.MaxLength));
    }

    [Fact]
    public void APrefixLongerThanAllowed_IsRefused()
    {
        Assert.True(TeamMailPrefix.IsValid(new string('a', 10), 10));
        Assert.False(TeamMailPrefix.IsValid(new string('a', 11), 10));
    }

    [Theory]
    [InlineData("  NorthSchool ", "northschool")]
    [InlineData("north-school", "north-school")]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void WhatIsTyped_IsTrimmedAndLowercased_AndNothingClearsIt(string typed, string normalized)
    {
        Assert.Equal(normalized, TeamMailPrefix.Normalize(typed));
    }

    /// <summary>The local part of an address holds at most 64 characters: the prefix, its hyphen, the key and the host's suffix share them.</summary>
    [Theory]
    [InlineData(12, "", 32)]
    [InlineData(12, "-case", 32)]
    [InlineData(40, "", 23)]
    [InlineData(40, "-mailbox-suffix", 8)]
    [InlineData(63, "", 0)]
    public void TheLongestPrefix_LeavesRoomForTheKeyAndSuffix(int keyLength, string suffix, int longest)
    {
        Assert.Equal(longest, TeamMailPrefix.MaxLengthFor(keyLength, suffix));
    }

    // ---- making

    [Fact]
    public void ATeamPrefix_TakesThePlaceOfTheHostsPrefix_AndKeepsItsSuffix()
    {
        var options = new TeamMailboxOptions { Domain = "example.app", Prefix = "case-", Suffix = "-x", AllowTeamPrefix = true };

        Assert.Equal($"northschool-{Key}-x@example.app", TeamMailAddress.For(Key, options, "northschool"));
        Assert.Equal($"northschool-{Key}-x+item1@example.app", TeamMailAddress.ForItem(Key, "item1", options, "northschool"));
        Assert.Equal($"case-{Key}-x@example.app", TeamMailAddress.For(Key, options));
    }

    // ---- reading

    [Theory]
    [InlineData("northschool-abc123def456@example.app", null)]
    [InlineData("NorthSchool-ABC123DEF456@Example.App", null)]
    [InlineData("north-school-abc123def456+item1@example.app", "item1")]
    [InlineData("anything-at-all-abc123def456@example.app", null)]
    public void AnAddressWithATeamPrefix_ReadsBackItsKey_WhateverThePrefix(string address, string itemKey)
    {
        var parsed = TeamMailAddress.Parse(address, Allowed());

        Assert.NotNull(parsed);
        Assert.Equal(Key, parsed.Key);
        Assert.Equal(itemKey, parsed.ItemKey);
        Assert.True(parsed.ByTeamPrefix);
    }

    [Fact]
    public void AnAddressInTheHostsOwnFormat_IsNotFlaggedAsReadThroughATeamPrefix()
    {
        var parsed = TeamMailAddress.Parse($"{Key}@example.app", Allowed());

        Assert.Equal(Key, parsed?.Key);
        Assert.False(parsed.ByTeamPrefix);
    }

    [Fact]
    public void TheHostsSuffix_AndAnAcceptedFormatsSuffix_AreTakenOffFirst()
    {
        var options = Allowed("-case");
        options.AcceptedFormats = [new TeamMailAddressFormat { Suffix = "-old" }];

        Assert.Equal(Key, TeamMailAddress.Parse($"northschool-{Key}-case@example.app", options)?.Key);
        Assert.Equal(Key, TeamMailAddress.Parse($"northschool-{Key}-old@example.app", options)?.Key);
    }

    [Theory]
    [InlineData("-abc123def456@example.app")]
    [InlineData("northschool-@example.app")]
    [InlineData("north_school-abc123def456@example.app")]
    [InlineData("northschool-abc123def456+@example.app")]
    [InlineData("northschool-abc123def456@elsewhere.app")]
    public void AnAddressThatOnlyLooksPrefixed_ReadsAsNothing(string address)
    {
        Assert.Null(TeamMailAddress.Parse(address, Allowed()));
    }

    /// <summary>A host that has not let teams choose a prefix reads addresses exactly as before.</summary>
    [Fact]
    public void WithoutTheHostsLeave_NoTeamPrefixIsRead()
    {
        var options = new TeamMailboxOptions { Domain = "example.app" };

        Assert.Null(TeamMailAddress.Parse($"northschool-{Key}@example.app", options));
    }

    // ---- routing

    private static readonly DateTime Now = new(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc);

    private static Task<TeamMailKeyRecord> Lookup(string key) => Task.FromResult(key switch
    {
        Key => new TeamMailKeyRecord { TeamKey = TeamKey, Key = Key, Role = MailKeyRole.Primary, CreatedAt = Now.AddDays(-1) },
        "retired00001" => new TeamMailKeyRecord { TeamKey = TeamKey, Key = "retired00001", Role = MailKeyRole.Secondary, CreatedAt = Now.AddDays(-200), RetiresAt = Now.AddDays(-1) },
        _ => null
    });

    [Fact]
    public async Task MailToAnyPrefixOfALiveKey_ReachesItsTeam()
    {
        var decision = await MailRoute.DecideAsync([$"oldprefix-{Key}@example.app"], Allowed(), Lookup, Now);

        Assert.Equal(TeamKey, decision.TeamKey);
        Assert.Equal(MailRouteReason.PrimaryKey, decision.Reason);
    }

    /// <summary>Any word with a hyphen reads like a prefix, so an unknown key read that way is not taken as ours: the envelope's next address decides.</summary>
    [Fact]
    public async Task AnUnknownKeyReadThroughATeamPrefix_LeavesTheNextAddressToDecide()
    {
        var decision = await MailRoute.DecideAsync(["no-reply@example.app", $"northschool-{Key}@example.app"], Allowed(), Lookup, Now);

        Assert.Equal(TeamKey, decision.TeamKey);
    }

    [Fact]
    public async Task ARetiredKeyReadThroughATeamPrefix_StillGoesToThePostmasterAsRetired()
    {
        var decision = await MailRoute.DecideAsync(["northschool-retired00001@example.app"], Allowed(), Lookup, Now);

        Assert.Null(decision.TeamKey);
        Assert.Equal(MailRouteReason.RetiredKey, decision.Reason);
    }

    // ---- the service

    private readonly InMemoryTeamMailKeyStore _store = new();
    private readonly SteppingTimeProvider _time = new(Now);

    private TeamMailboxService Service(TeamMailboxOptions options) =>
        new(_store, new InMemoryTeamMailStore(), new TeamMailNotifier(), Substitute.For<Tharga.Team.Service.ITeamPrincipalAccessor>(), Options.Create(options), _time, null, _ => Key);

    [Fact]
    public async Task SettingAPrefix_ShapesTheTeamsAddresses_AndIsReported()
    {
        var service = Service(Allowed("-case"));

        var addresses = await service.SetPrefixAsync(TeamKey, " NorthSchool ");

        Assert.Equal("northschool", addresses.Prefix);
        Assert.Equal($"northschool-{Key}-case@example.app", addresses.Primary.Address);
        Assert.Equal($"northschool-{Key}-case+item1@example.app", await service.GetItemAddressAsync(TeamKey, "item1"));
        Assert.Equal(32, addresses.PrefixMaxLength);
    }

    [Fact]
    public async Task SettingAPrefix_IssuesTheTeamsFirstKey_WhenItHasNone()
    {
        var addresses = await Service(Allowed()).SetPrefixAsync(TeamKey, "northschool");

        Assert.Equal(Key, addresses.Primary?.Key);
        Assert.Single(_store.All);
    }

    [Fact]
    public async Task ThePreviousAddress_IsShownWithTheTeamsPrefixToo()
    {
        var service = Service(Allowed());
        await service.EnsureKeyAsync(TeamKey);
        await service.SetPrefixAsync(TeamKey, "northschool");
        _store.Add(new TeamMailKeyRecord { TeamKey = TeamKey, Key = "older0000001", Role = MailKeyRole.Secondary, CreatedAt = Now.AddDays(-5), RetiresAt = Now.AddDays(30) });

        var addresses = await service.GetAddressesAsync(TeamKey);

        Assert.Equal("northschool-older0000001@example.app", addresses.Secondary.Address);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public async Task ClearingThePrefix_GivesTheTeamTheHostsFormatAgain(string cleared)
    {
        var service = Service(Allowed());
        await service.SetPrefixAsync(TeamKey, "northschool");

        var addresses = await service.SetPrefixAsync(TeamKey, cleared);

        Assert.Null(addresses.Prefix);
        Assert.Equal($"{Key}@example.app", addresses.Primary.Address);
    }

    [Theory]
    [InlineData("north school")]
    [InlineData("-north")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]
    public async Task APrefixOfTheWrongShape_IsRefused_AndNothingChanges(string prefix)
    {
        var service = Service(Allowed());

        await Assert.ThrowsAsync<ArgumentException>(() => service.SetPrefixAsync(TeamKey, prefix));

        Assert.Null((await service.GetAddressesAsync(TeamKey)).Prefix);
    }

    [Fact]
    public async Task WithoutTheHostsLeave_SettingAPrefixIsRefused_AndNoneIsReported()
    {
        var service = Service(new TeamMailboxOptions { Domain = "example.app" });

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetPrefixAsync(TeamKey, "northschool"));

        var addresses = await service.EnsureKeyAsync(TeamKey);
        Assert.Null(addresses.Prefix);
        Assert.Equal(0, addresses.PrefixMaxLength);
    }

    /// <summary>A host that turns team prefixes off again gets its own format back for every team; the prefix is kept for when it is turned on.</summary>
    [Fact]
    public async Task APrefixSetWhileAllowed_IsNotUsed_OnceTheHostTurnsThemOff()
    {
        await Service(Allowed()).SetPrefixAsync(TeamKey, "northschool");

        var addresses = await Service(new TeamMailboxOptions { Domain = "example.app" }).GetAddressesAsync(TeamKey);

        Assert.Null(addresses.Prefix);
        Assert.Equal($"{Key}@example.app", addresses.Primary.Address);
    }

    // ---- the host's switch

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TheHostsSwitch_IsKeptByTheRegistration(bool allow)
    {
        var services = new ServiceCollection();
        services.AddThargaTeamMailbox(o =>
        {
            o.Domain = "example.app";
            o.AllowTeamPrefix = allow;
        });

        using var provider = services.BuildServiceProvider();
        Assert.Equal(allow, provider.GetRequiredService<IOptions<TeamMailboxOptions>>().Value.AllowTeamPrefix);
    }

    [Fact]
    public void AFormatThatLeavesNoRoomForATeamPrefix_IsRefusedAtStartup_WhenTeamsMayChooseOne()
    {
        var services = new ServiceCollection();

        var refusal = Assert.Throws<InvalidOperationException>(() => services.AddThargaTeamMailbox(o =>
        {
            o.Domain = "example.app";
            o.KeyLength = 60;
            o.Suffix = "-xyz";
            o.AllowTeamPrefix = true;
        }));

        Assert.Contains(nameof(TeamMailboxOptions.AllowTeamPrefix), refusal.Message);
    }

    [Fact]
    public async Task AStoreThatKeepsNoPrefixes_HasNone_AndSaysSoWhenAskedToKeepOne()
    {
        ITeamMailKeyStore store = new KeysOnlyStore();

        Assert.Null(await store.GetPrefixAsync(TeamKey));
        await Assert.ThrowsAsync<NotSupportedException>(() => store.SetPrefixAsync(TeamKey, "northschool"));
    }

    /// <summary>A host's own store written before team prefixes existed: it implements only what the port had then.</summary>
    private sealed class KeysOnlyStore : ITeamMailKeyStore
    {
        public Task<TeamMailKeyRecord[]> GetForTeamAsync(string teamKey, CancellationToken cancellationToken = default) => Task.FromResult<TeamMailKeyRecord[]>([]);
        public Task<TeamMailKeyRecord> FindAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult<TeamMailKeyRecord>(null);
        public Task<bool> IssueAsync(TeamMailKeyRecord primary, CancellationToken cancellationToken = default) => Task.FromResult(true);
        public Task RotateAsync(string teamKey, TeamMailKeyRecord newPrimary, DateTime retiresAt, DateTime now, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task DeleteForTeamAsync(string teamKey, CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
