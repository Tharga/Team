using Tharga.Team.Email.Mailbox;

namespace Tharga.Team.Email.Tests.Mailbox;

public class MailRouteTests
{
    private static readonly TeamMailboxOptions Options = new() { Domain = "contoso.app", Suffix = "-case" };
    private static readonly DateTime Now = new(2026, 10, 15, 12, 0, 0, DateTimeKind.Utc);

    private static readonly TeamMailKeyRecord Primary = new() { TeamKey = "team-a", Key = "primarykey01", Role = MailKeyRole.Primary, CreatedAt = Now.AddDays(-10), RetiresAt = null };
    private static readonly TeamMailKeyRecord Retiring = new() { TeamKey = "team-a", Key = "secondary001", Role = MailKeyRole.Secondary, CreatedAt = Now.AddDays(-100), RetiresAt = Now.AddDays(30) };
    private static readonly TeamMailKeyRecord Retired = new() { TeamKey = "team-a", Key = "retiredkey01", Role = MailKeyRole.Secondary, CreatedAt = Now.AddDays(-200), RetiresAt = Now.AddDays(-1) };

    private static Task<TeamMailKeyRecord> Lookup(string key) => Task.FromResult(new[] { Primary, Retiring, Retired }.FirstOrDefault(x => x.Key == key));

    private static Task<MailRouteDecision> Route(params string[] deliveredTo) => MailRoute.DecideAsync(deliveredTo, Options, Lookup, Now);

    [Fact]
    public async Task MailToThePrimaryKey_GoesToItsTeam()
    {
        var decision = await Route("primarykey01-case@contoso.app");

        Assert.Equal("team-a", decision.TeamKey);
        Assert.Equal(MailRouteReason.PrimaryKey, decision.Reason);
        Assert.Null(decision.KeyRetiresAt);
    }

    [Fact]
    public async Task MailToARetiringKey_StillGoesToItsTeam_MarkedWithTheRetirementDate()
    {
        var decision = await Route("secondary001-case@contoso.app");

        Assert.Equal("team-a", decision.TeamKey);
        Assert.Equal(MailRouteReason.RetiringKey, decision.Reason);
        Assert.Equal(Now.AddDays(30), decision.KeyRetiresAt);
    }

    [Fact]
    public async Task MailToARetiredKey_GoesToThePostmaster_NeverToTheFormerTeam()
    {
        var decision = await Route("retiredkey01-case@contoso.app");

        Assert.Null(decision.TeamKey);
        Assert.Equal(MailRouteReason.RetiredKey, decision.Reason);
    }

    [Fact]
    public async Task MailToAKeyNobodyHolds_GoesToThePostmaster()
    {
        var decision = await Route("nosuchkey000-case@contoso.app");

        Assert.Null(decision.TeamKey);
        Assert.Equal(MailRouteReason.UnknownAddress, decision.Reason);
    }

    [Fact]
    public async Task MailWithNoAddressOfOurs_GoesToThePostmaster_WithTheFirstRecipientRecorded()
    {
        var decision = await Route("someone@elsewhere.se");

        Assert.Null(decision.TeamKey);
        Assert.Equal(MailRouteReason.UnknownAddress, decision.Reason);
        Assert.Equal("someone@elsewhere.se", decision.DeliveredTo);
    }

    [Fact]
    public async Task TheFirstDeliveryAddressThatIsOurs_Decides()
    {
        var decision = await Route("forwarder@elsewhere.se", "primarykey01-case+item42@contoso.app", "secondary001-case@contoso.app");

        Assert.Equal(MailRouteReason.PrimaryKey, decision.Reason);
        Assert.Equal("item42", decision.ItemKey);
        Assert.Equal("primarykey01-case+item42@contoso.app", decision.DeliveredTo);
    }

    [Fact]
    public async Task AnItemAddress_CarriesTheItemToTheTeam()
    {
        Assert.Equal("0f8d4e2a91c7", (await Route("primarykey01-case+0f8d4e2a91c7@contoso.app")).ItemKey);
    }

    [Fact]
    public async Task ARetiringKeyOnItsLastMoment_IsAlreadyRetired()
    {
        var decision = await MailRoute.DecideAsync(["secondary001-case@contoso.app"], Options, Lookup, Now.AddDays(30));

        Assert.Equal(MailRouteReason.RetiredKey, decision.Reason);
    }

    [Fact]
    public async Task ACatchAllNamesItsOwnMailboxFirst_SoThePostmasterRecordsTheAddressTheSenderWrote()
    {
        var options = new TeamMailboxOptions { Domain = "contoso.app", Suffix = "-case" };
        options.Mail.Imap.UserName = "inkorg@contoso.app";

        var decision = await MailRoute.DecideAsync(["inkorg@contoso.app", "random123@contoso.app", "kund@example.org"], options, Lookup, Now);

        Assert.Null(decision.TeamKey);
        Assert.Equal("random123@contoso.app", decision.DeliveredTo);
    }

    [Fact]
    public async Task ACatchAllsOwnMailbox_NeverHidesAnOrganisationsAddressBehindIt()
    {
        var options = new TeamMailboxOptions { Domain = "contoso.app", Suffix = "-case" };
        options.Mail.Imap.UserName = "inkorg@contoso.app";

        var decision = await MailRoute.DecideAsync(["inkorg@contoso.app", "primarykey01-case@contoso.app"], options, Lookup, Now);

        Assert.Equal("team-a", decision.TeamKey);
        Assert.Equal("primarykey01-case@contoso.app", decision.DeliveredTo);
    }

    [Fact]
    public async Task ACatchAllsOwnMailbox_IsNeverReadAsAKey_WhenAddressesHaveNoPrefixOrSuffix()
    {
        var options = new TeamMailboxOptions { Domain = "contoso.app" };
        options.Mail.Imap.UserName = "inkorg@contoso.app";

        var decision = await MailRoute.DecideAsync(["<Inkorg@Contoso.app>", "primarykey01@contoso.app"], options, Lookup, Now);

        Assert.Equal("team-a", decision.TeamKey);
        Assert.Equal(MailRouteReason.PrimaryKey, decision.Reason);
        Assert.Equal("primarykey01@contoso.app", decision.DeliveredTo);
    }

    [Fact]
    public async Task MailOnlyToTheCatchAllsOwnMailbox_GoesToThePostmaster_WhenAddressesHaveNoPrefixOrSuffix()
    {
        var options = new TeamMailboxOptions { Domain = "contoso.app" };
        options.Mail.Imap.UserName = "inkorg@contoso.app";

        var decision = await MailRoute.DecideAsync(["inkorg@contoso.app"], options, Lookup, Now);

        Assert.Null(decision.TeamKey);
        Assert.Equal(MailRouteReason.UnknownAddress, decision.Reason);
        Assert.Equal("inkorg@contoso.app", decision.DeliveredTo);
    }

    // ---- a host that changed its address format ----

    private static readonly TeamMailboxOptions Changed = new()
    {
        Domain = "contoso.app",
        Prefix = "case-",
        AcceptedFormats = [new TeamMailAddressFormat { Suffix = "-case" }]
    };

    [Fact]
    public async Task MailToAnAddressInAnEarlierFormat_StillGoesToItsTeam()
    {
        var decision = await MailRoute.DecideAsync(["primarykey01-case+item42@contoso.app"], Changed, Lookup, Now);

        Assert.Equal("team-a", decision.TeamKey);
        Assert.Equal(MailRouteReason.PrimaryKey, decision.Reason);
        Assert.Equal("item42", decision.ItemKey);
    }

    [Fact]
    public async Task ARetiringKey_KeepsWorkingThroughItsRetirement_InAnyFormat()
    {
        var earlier = await MailRoute.DecideAsync(["secondary001-case@contoso.app"], Changed, Lookup, Now);
        var current = await MailRoute.DecideAsync(["case-secondary001@contoso.app"], Changed, Lookup, Now);

        Assert.Equal(MailRouteReason.RetiringKey, earlier.Reason);
        Assert.Equal(MailRouteReason.RetiringKey, current.Reason);
        Assert.Equal(Now.AddDays(30), earlier.KeyRetiresAt);
    }

    [Fact]
    public async Task ARetiredKey_IsStillRetired_InAnEarlierFormat()
    {
        var decision = await MailRoute.DecideAsync(["retiredkey01-case@contoso.app"], Changed, Lookup, Now);

        Assert.Null(decision.TeamKey);
        Assert.Equal(MailRouteReason.RetiredKey, decision.Reason);
    }

    [Fact]
    public async Task NoRecipientAtAll_GoesToThePostmaster()
    {
        var decision = await Route();

        Assert.Null(decision.TeamKey);
        Assert.Equal(MailRouteReason.UnknownAddress, decision.Reason);
        Assert.Null(decision.DeliveredTo);
    }
}
