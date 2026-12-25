using Tharga.Team.Email.Mailbox;
using Tharga.Team.Email.Users;
using Tharga.Team.Service.Email;

namespace Tharga.Team.Email.Tests.Users;

/// <summary>
/// A mail marked as the team's own (Tharga/Team#674): it goes through the team's server and from its address, and when that fails it waits and is then given up,
/// never sent from the application's address instead.
/// </summary>
/// <remarks>The teams, people and addresses are made up.</remarks>
public class UserMailSendAsTeamTests
{
    private const string Claimant = "test";
    private const string TeamKey = "team-a";
    private const string OtherTeamKey = "team-b";
    private const string TeamAddress = "registry@example.org";
    private const string TeamName = "The Registry";
    private const string Down = "The server could not be reached.";

    private readonly UserMailFixture _mail = new(o => o.MaxAttempts = 2) { Teams = new RecordingTeamServers() };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static UserMail Mail(string teamKey = TeamKey, bool sendAsTeam = true) => new()
    {
        RecipientUserKey = UserMailFixture.UserKey,
        Category = UserMailCategories.ServiceKey,
        Subject = "Your application",
        Body = "It is approved.",
        TeamKey = teamKey,
        SendAsTeam = sendAsTeam
    };

    private UserMailQueue QueueThatSends => new(_mail.Categories, _mail.Outbox, _mail.Wrapped, _mail.Time, _mail.Dispatcher());

    private static MailSendResult ServerIsDown(OutboundMail mail) => MailSendResult.Failed(Down) with { ServerFailed = true };

    private async Task<UserMailStatus?> SendAsync(UserMail mail)
    {
        await _mail.Queue.QueueAsync(mail, Ct);

        return await _mail.Dispatcher().SendNextAsync(Claimant, Ct);
    }

    // ---- the team's server and sender

    [Fact]
    public async Task ATeamsMail_GoesThroughItsServer_FromItsAddress_AndTheLogSaysSo()
    {
        var team = _mail.Teams.Add(TeamKey, TeamAddress, TeamName);

        Assert.Equal(UserMailStatus.Sent, await SendAsync(Mail()));

        Assert.Empty(_mail.Mail.Sent);
        var sent = Assert.Single(team.Sent);
        Assert.Equal($"\"{TeamName}\" <{TeamAddress}>", sent.From);
        Assert.Null(sent.ReplyTo);
        Assert.Contains(UserMailFixture.Address, sent.To);
        Assert.Equal((TeamAddress, (string)null), (_mail.Outbox.Single.FromAddress, _mail.Outbox.Single.EffectiveReplyTo));
    }

    [Theory]
    [InlineData(TeamName, "Anna at the Registry", "\"Anna at the Registry\" <registry@example.org>")]
    [InlineData(null, "Anna at the Registry", "\"Anna at the Registry\" <registry@example.org>")]
    [InlineData(null, null, TeamAddress)]
    public async Task TheMailsOwnName_ComesBeforeTheTeams(string teamName, string mailName, string expected)
    {
        var team = _mail.Teams.Add(TeamKey, TeamAddress, teamName);

        await SendAsync(Mail() with { FromName = mailName });

        Assert.Equal(expected, Assert.Single(team.Sent).From);
    }

    [Fact]
    public async Task ATeamsNameWithALineBreak_AddsNoHeader()
    {
        var team = _mail.Teams.Add(TeamKey, TeamAddress, "Registry\r\nBcc: someone@example.net");

        await SendAsync(Mail());

        var message = MailMessageFactory.Create(Assert.Single(team.Sent), _mail.Options.Mail);
        Assert.Empty(message.Bcc);
        Assert.Equal(("Registry Bcc: someone@example.net", TeamAddress), (message.From.Mailboxes.Single().Name, message.From.Mailboxes.Single().Address));
    }

    [Fact]
    public async Task ReplyTo_IsTheMailsOwnAlone()
    {
        var team = _mail.Teams.Add(TeamKey, TeamAddress);

        await SendAsync(Mail() with { ReplyTo = "anna@example.org" });

        Assert.Equal("anna@example.org", Assert.Single(team.Sent).ReplyTo);
        Assert.Equal("anna@example.org", _mail.Outbox.Single.EffectiveReplyTo);
    }

    [Fact]
    public async Task TheCategorysSender_IsNotUsed()
    {
        const string invoices = "invoices";
        var fixture = new UserMailFixture(o => o.AddCategory(new UserMailCategory { Key = invoices, Name = "Invoices", FromAddress = "invoices@example.com", FromName = "Example Invoices", ReplyTo = "billing@example.com" })) { Teams = _mail.Teams };
        var team = _mail.Teams.Add(TeamKey, TeamAddress);

        await fixture.Queue.QueueAsync(Mail() with { Category = invoices }, Ct);
        await fixture.Dispatcher().SendNextAsync(Claimant, Ct);

        var sent = Assert.Single(team.Sent);
        Assert.Equal((TeamAddress, (string)null), (sent.From, sent.ReplyTo));
    }

    // ---- when it goes as the application's

    [Fact]
    public async Task AMailThatOnlyNamesATeam_GoesAsTheApplications_AndTheTeamsSettingsAreNotRead()
    {
        _mail.Teams.Add(TeamKey, TeamAddress);

        Assert.Equal(UserMailStatus.Sent, await SendAsync(Mail(sendAsTeam: false)));

        AssertSentAsTheApplication();
        Assert.Empty(_mail.Teams.Asked);
    }

    [Theory]
    [InlineData("no provider")]
    [InlineData("nothing for the team")]
    [InlineData("no SMTP server")]
    public async Task ATeamWithoutAnSmtpServer_SendsAsTheApplication(string what)
    {
        if (what == "no provider") _mail.Teams = null;
        if (what == "no SMTP server") _mail.Teams.Add(TeamKey, TeamAddress, smtpHost: null);

        Assert.Equal(UserMailStatus.Sent, await SendAsync(Mail()));

        AssertSentAsTheApplication();
    }

    private void AssertSentAsTheApplication()
    {
        var sent = Assert.Single(_mail.Mail.Sent);
        Assert.Null(sent.From);
        Assert.Equal("support@example.com", sent.ReplyTo);
        Assert.Equal("hello@example.com", _mail.Outbox.Single.FromAddress);
    }

    // ---- when the team's server fails

    [Theory]
    [InlineData("server down", Down)]
    [InlineData("mail refused", "550 no")]
    [InlineData("no address", TeamMailSending.NoAddressReason)]
    [InlineData("settings unreadable", TeamMailSending.SettingsUnreadableReason)]
    public async Task AFailure_IsTriedAgain_ThenGivenUpWithTheReason_AndNeverSentAsTheApplication(string what, string reason)
    {
        var team = _mail.Teams.Add(TeamKey, what == "no address" ? null : TeamAddress);
        if (what == "server down") team.Respond = ServerIsDown;
        if (what == "mail refused") team.Respond = _ => MailSendResult.Failed(reason);
        if (what == "settings unreadable") _mail.Teams.Failure = new TimeoutException("store-7.internal did not answer");

        Assert.Equal(UserMailStatus.Queued, await SendAsync(Mail()));
        Assert.Equal(reason, _mail.Outbox.Single.Reason);

        _mail.Time.Advance(TimeSpan.FromHours(1));
        Assert.Equal(UserMailStatus.Failed, await _mail.Dispatcher().SendNextAsync(Claimant, Ct));

        Assert.Contains(reason, _mail.Outbox.Single.Reason);
        Assert.Empty(_mail.Mail.Sent);
    }

    [Fact]
    public async Task AFailure_ThatPasses_IsSentByTheTeamsServer()
    {
        var team = _mail.Teams.Add(TeamKey, TeamAddress);
        team.Respond = ServerIsDown;
        await SendAsync(Mail());

        team.Respond = null;
        _mail.Time.Advance(TimeSpan.FromHours(1));

        Assert.Equal(UserMailStatus.Sent, await _mail.Dispatcher().SendNextAsync(Claimant, Ct));
        Assert.Equal(2, team.Sent.Count);
        Assert.Empty(_mail.Mail.Sent);
    }

    [Fact]
    public async Task AServerThatIsDown_IsTriedOncePerPass_AndEverybodyElsesMailGoes()
    {
        var down = _mail.Teams.Add(TeamKey, TeamAddress);
        var up = _mail.Teams.Add(OtherTeamKey, "other@example.org");
        down.Respond = ServerIsDown;
        foreach (var mail in new[] { Mail(), Mail(), Mail(OtherTeamKey), Mail(), Mail(sendAsTeam: false) }) await _mail.Queue.QueueAsync(mail, Ct);
        var dispatcher = _mail.Dispatcher();

        Assert.Equal(5, await dispatcher.RunAsync(Claimant, Ct));

        Assert.Single(down.Sent);
        Assert.Single(up.Sent);
        Assert.Single(_mail.Mail.Sent);
        var waiting = _mail.Outbox.Items.Where(x => x.Status == UserMailStatus.Queued).ToArray();
        Assert.Equal(3, waiting.Length);
        Assert.All(waiting, x => Assert.Equal((TeamKey, Down), (x.Mail.TeamKey, x.Reason)));

        _mail.Time.Advance(TimeSpan.FromHours(1));
        await dispatcher.RunAsync(Claimant, Ct);

        Assert.Equal(2, down.Sent.Count);
    }

    [Fact]
    public async Task AMailTheServerRefused_DoesNotStopTheTeamsOtherMail()
    {
        var team = _mail.Teams.Add(TeamKey, TeamAddress);
        team.Respond = x => x.Subject == "Refused" ? MailSendResult.Failed("550 no") : MailSendResult.Ok("<m@example.org>");
        await _mail.Queue.QueueAsync(Mail() with { Subject = "Refused" }, Ct);
        await _mail.Queue.QueueAsync(Mail(), Ct);

        await _mail.Dispatcher().RunAsync(Claimant, Ct);

        Assert.Equal([UserMailStatus.Queued, UserMailStatus.Sent], _mail.Outbox.Items.Select(x => x.Status));
    }

    [Fact]
    public async Task SentAtOnce_ItGoesThroughTheTeamsServer_AndAFailureIsFinal()
    {
        var team = _mail.Teams.Add(TeamKey, TeamAddress);
        var sent = await QueueThatSends.SendNowAsync(Mail(), Ct);
        team.Respond = ServerIsDown;
        var failed = await QueueThatSends.SendNowAsync(Mail(), Ct);

        Assert.Equal((UserMailStatus.Sent, TeamAddress), (sent.Status, sent.FromAddress));
        Assert.Equal((UserMailStatus.Failed, Down), (failed.Status, failed.Reason));
        Assert.Empty(_mail.Mail.Sent);
    }

    // ---- what holds for every mail holds for a team's

    [Fact]
    public async Task ThePolicyThatRedirectsMail_RedirectsATeamsToo()
    {
        var team = _mail.Teams.Add(TeamKey, TeamAddress);
        _mail.Policy.Decide(Arg.Any<string>(), Arg.Any<string>()).Returns(new OutboundMailDecision(OutboundMailAction.Redirect, "developer@example.com", "[test] Your application"));

        await SendAsync(Mail());

        var sent = Assert.Single(team.Sent);
        Assert.Equal(("developer@example.com", "[test] Your application"), (sent.To, sent.Subject));
    }

    [Fact]
    public async Task ThePolicyThatWithholdsMail_WithholdsATeamsToo()
    {
        var team = _mail.Teams.Add(TeamKey, TeamAddress);
        _mail.Policy.Decide(Arg.Any<string>(), Arg.Any<string>()).Returns(x => new OutboundMailDecision(OutboundMailAction.Withhold, x.ArgAt<string>(0), x.ArgAt<string>(1)));

        Assert.Equal(UserMailStatus.Failed, await SendAsync(Mail()));

        Assert.Empty(team.Sent);
        Assert.Equal(UserMailDispatcher.WithheldReason, _mail.Outbox.Single.Reason);
    }

    [Fact]
    public async Task ARecipientWhoOptedOut_GetsNoMailFromATeamEither()
    {
        var team = _mail.Teams.Add(TeamKey, TeamAddress);
        await _mail.Store.SetChoiceAsync(UserMailFixture.UserKey, UserMailFixture.News, false, Ct);

        Assert.Equal(UserMailStatus.Skipped, await SendAsync(Mail() with { Category = UserMailFixture.News }));

        Assert.Empty(team.Sent);
    }

    // ---- what is refused when queued

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    public async Task WithoutATeam_ItIsRefused_AndRecordedAsRefused(string teamKey)
    {
        var refusal = await Assert.ThrowsAsync<ArgumentException>(() => _mail.Queue.QueueAsync(Mail(teamKey), Ct));

        Assert.Contains(nameof(UserMail.TeamKey), refusal.Message);
        Assert.True(_mail.Outbox.Single.Refused);
    }

    [Fact]
    public async Task AnOutboxThatWouldLoseTheChoice_RefusesIt_AndTakesOtherMail()
    {
        _mail.Outbox.KeepsTeamSending = false;

        var refusal = await Assert.ThrowsAsync<NotSupportedException>(() => _mail.Queue.QueueAsync(Mail(), Ct));
        await Assert.ThrowsAsync<NotSupportedException>(() => QueueThatSends.SendNowAsync(Mail(), Ct));
        await Assert.ThrowsAsync<NotSupportedException>(() => _mail.Queue.QueueAsync(Mail(sendAsTeam: false) with { TemplateHtml = "<p>{{content}}</p>" }, Ct));

        Assert.Contains(nameof(IUserMailOutbox.KeepsTeamSending), refusal.Message);
        Assert.Empty(_mail.Outbox.Items);

        await _mail.Queue.QueueAsync(Mail(sendAsTeam: false), Ct);
        Assert.Single(_mail.Outbox.Items);
    }
}
