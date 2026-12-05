using Microsoft.Extensions.Options;
using Tharga.Team.Email.Mailbox;

namespace Tharga.Team.Email.Tests.Mailbox;

/// <summary>
/// Changing a team's address and stopping the current one at once, for an address that leaked or attracts spam (Tharga/Team#563): no secondary is kept,
/// and mail to the old address goes to the postmaster as retired, never dropped.
/// </summary>
/// <remarks>Domains and teams are made up.</remarks>
public class RetirePreviousAddressTests
{
    private const string TeamKey = "team-a";

    private readonly InMemoryTeamMailKeyStore _store = new();
    private readonly SteppingTimeProvider _time = new(new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc));
    private readonly TeamMailboxOptions _options = new() { Domain = "example.app", Suffix = "-case" };

    private TeamMailboxService Service() =>
        new(_store, new InMemoryTeamMailStore(), new TeamMailNotifier(), Substitute.For<Tharga.Team.Service.ITeamPrincipalAccessor>(), Options.Create(_options), _time, null, null);

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    [Fact]
    public async Task TheNewAddressIsMade_AndTheCurrentOneStopsAtOnce_WithNoSecondaryKept()
    {
        var before = await Service().EnsureKeyAsync(TeamKey);
        _time.Advance(TimeSpan.FromDays(1));

        var after = await Service().RotateKeyRetiringPreviousAsync(TeamKey);

        Assert.NotEqual(before.Primary.Key, after.Primary.Key);
        Assert.Null(after.Secondary);
        var old = _store.All.Single(x => x.Key == before.Primary.Key);
        Assert.Equal(Now, old.RetiresAt);
        Assert.True(old.HasRetired(Now));
    }

    [Fact]
    public async Task ASecondaryFromAnEarlierChange_RetiresAtOnceToo()
    {
        var first = await Service().EnsureKeyAsync(TeamKey);
        var second = await Service().RotateKeyAsync(TeamKey);
        Assert.Equal(first.Primary.Key, second.Secondary.Key);

        var after = await Service().RotateKeyRetiringPreviousAsync(TeamKey);

        Assert.Null(after.Secondary);
        Assert.All(_store.All.Where(x => x.Key != after.Primary.Key), x => Assert.True(x.HasRetired(Now)));
        Assert.Equal(3, _store.All.Count);
    }

    [Fact]
    public async Task ATeamWithNoAddress_GetsItsFirst()
    {
        var addresses = await Service().RotateKeyRetiringPreviousAsync(TeamKey);

        Assert.NotNull(addresses.Primary);
        Assert.Null(addresses.Secondary);
        Assert.Single(_store.All);
    }

    [Fact]
    public async Task MailToTheStoppedAddress_GoesToThePostmasterAsRetired_NeverDropped()
    {
        var before = await Service().EnsureKeyAsync(TeamKey);
        await Service().RotateKeyRetiringPreviousAsync(TeamKey);

        var decision = await MailRoute.DecideAsync([before.Primary.Address], _options, k => _store.FindAsync(k), Now);

        Assert.Null(decision.TeamKey);
        Assert.Equal(MailRouteReason.RetiredKey, decision.Reason);
    }

    [Fact]
    public async Task MailToTheNewAddress_ReachesTheTeam()
    {
        await Service().EnsureKeyAsync(TeamKey);
        var after = await Service().RotateKeyRetiringPreviousAsync(TeamKey);

        var decision = await MailRoute.DecideAsync([after.Primary.Address], _options, k => _store.FindAsync(k), Now);

        Assert.Equal(TeamKey, decision.TeamKey);
    }

    [Fact]
    public async Task ATeamsOwnPrefix_IsKept()
    {
        _options.AllowTeamPrefix = true;
        await Service().SetPrefixAsync(TeamKey, "northschool");

        var after = await Service().RotateKeyRetiringPreviousAsync(TeamKey);

        Assert.Equal($"northschool-{after.Primary.Key}-case@example.app", after.Primary.Address);
    }

    /// <summary>The audit records the method, not its arguments, so stopping the old address at once is a method of its own, audited as a change.</summary>
    [Fact]
    public void StoppingTheOldAddressAtOnce_IsAuditedAsItsOwnChange_UnderTheManageScope()
    {
        var method = typeof(ITeamMailboxService).GetMethod(nameof(ITeamMailboxService.RotateKeyRetiringPreviousAsync));
        var scope = (RequireScopeAttribute)Attribute.GetCustomAttribute(method!, typeof(RequireScopeAttribute));

        Assert.Equal(MailboxScopes.Manage, scope?.Scope);
        Assert.Equal(AuditMode.Change, scope.Audit);
    }
}
