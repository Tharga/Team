using Microsoft.Extensions.Options;
using Tharga.Team.Email.Users;

namespace Tharga.Team.Email.Tests.Users;

/// <summary>A mail may bring the frame it goes out in, and be looked at first (Tharga/Team#674): the preview is what is sent, through the same renderer.</summary>
/// <remarks>The teams, people and addresses are made up.</remarks>
public class UserMailOwnTemplateTests
{
    private const string Claimant = "test";
    private const string TeamKey = "team-a";
    private const string HostFrame = "<html><body><h1>Example</h1>{{content}}{{footer}}</body></html>";
    private const string OwnFrame = "<html><body><h1>The Registry: {{subject}}</h1>{{content}}<small>{{footer}}</small></body></html>";

    private readonly UserMailFixture _mail = new() { Template = new MailTemplate(Options.Create(new MailTemplateOptions { Html = HostFrame })), Teams = new RecordingTeamServers() };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static UserMail Mail(string template = OwnFrame, string category = null) => new()
    {
        RecipientUserKey = UserMailFixture.UserKey,
        Category = category ?? UserMailCategories.ServiceKey,
        Subject = "Your application",
        BodyHtml = "<p>It is <b>approved</b>.</p>",
        TemplateHtml = template
    };

    private UserMailQueue Queue => new(_mail.Categories, _mail.Outbox, _mail.Wrapped, _mail.Time, _mail.Dispatcher());

    private async Task<OutboundMail> SendAsync(UserMail mail)
    {
        await _mail.Queue.QueueAsync(mail, Ct);
        Assert.Equal(UserMailStatus.Sent, await _mail.Dispatcher().SendNextAsync(Claimant, Ct));

        return _mail.Mail.Sent[^1];
    }

    // ---- the frame

    [Fact]
    public async Task AMailWithItsOwnFrame_GoesInIt_AndOthersInTheApplications()
    {
        var own = await SendAsync(Mail());
        var other = await SendAsync(Mail(template: null));

        Assert.Equal("<html><body><h1>The Registry: Your application</h1><p>It is <b>approved</b>.</p><small></small></body></html>", own.BodyHtml);
        Assert.Equal("<html><body><h1>Example</h1><p>It is <b>approved</b>.</p></body></html>", other.BodyHtml);
    }

    [Fact]
    public async Task ATextOnlyMail_IsFramedToo_AlsoWithoutATemplateOfTheApplications()
    {
        _mail.Template = null;

        var sent = await SendAsync(Mail() with { BodyHtml = null, Body = "It is <approved>." });

        Assert.Contains("<p>It is &lt;approved&gt;.</p>", sent.BodyHtml);
        Assert.StartsWith("<html><body><h1>The Registry:", sent.BodyHtml);
        Assert.Equal("It is <approved>.", sent.Body);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public async Task ABlankFrame_IsNone(string template)
    {
        Assert.Contains("<h1>Example</h1>", (await SendAsync(Mail(template))).BodyHtml);
        Assert.Null(_mail.Outbox.Single.Mail.TemplateHtml);
    }

    [Fact]
    public async Task AFrameWithoutContent_IsRefused()
    {
        var refusal = await Assert.ThrowsAsync<ArgumentException>(() => _mail.Queue.QueueAsync(Mail("<p>Nothing here</p>"), Ct));

        Assert.Contains(MailTemplateOptions.ContentPlaceholder, refusal.Message);
        Assert.True(_mail.Outbox.Single.Refused);
    }

    [Fact]
    public async Task TheFrame_CountsTowardsTheLongestBodyAllowed()
    {
        _mail.Options.MaxBodyLength = 500;

        await _mail.Queue.QueueAsync(Mail(), Ct);
        await Assert.ThrowsAsync<ArgumentException>(() => _mail.Queue.QueueAsync(Mail(OwnFrame + new string('x', 500)), Ct));
    }

    [Fact]
    public async Task ASensitiveMailsFrame_IsUsed_AndGoneOnceItIsSent()
    {
        var sent = await SendAsync(Mail() with { SensitiveBody = true });

        Assert.Contains("The Registry", sent.BodyHtml);
        Assert.Null(_mail.Outbox.Single.Mail.TemplateHtml);
    }

    // ---- the preview

    [Theory]
    [InlineData(OwnFrame, UserMailCategories.ServiceKey)]
    [InlineData(null, UserMailCategories.ServiceKey)]
    [InlineData(OwnFrame, UserMailFixture.News)]
    public async Task ThePreview_IsTheMailThatIsSent_ButForTheUnsubscribeLink(string template, string category)
    {
        var preview = await Queue.PreviewAsync(Mail(template, category), Ct);
        Assert.Empty(_mail.Outbox.Items);
        Assert.Empty(_mail.Mail.Sent);

        var sent = await SendAsync(Mail(template, category));

        Assert.Equal(WithoutToken(sent.BodyHtml), WithoutToken(preview.Html));
        Assert.Equal(WithoutToken(sent.Body), WithoutToken(preview.Text));
        Assert.Equal((sent.Subject, sent.ReplyTo), (preview.Subject, preview.ReplyTo));
        Assert.Equal("\"Example\" <hello@example.com>", preview.From);
    }

    [Fact]
    public async Task ThePreviewOfATeamsMail_ShowsTheTeamsSender_AndConnectsToNothing()
    {
        var team = _mail.Teams.Add(TeamKey, "registry@example.org", "The Registry");

        var preview = await Queue.PreviewAsync(Mail() with { TeamKey = TeamKey, SendAsTeam = true }, Ct);

        Assert.Equal(("\"The Registry\" <registry@example.org>", (string)null), (preview.From, preview.ReplyTo));
        Assert.Empty(team.Sent);
    }

    [Fact]
    public async Task ThePreviewOfATeamsMail_HasNoSender_WhenItsSettingsCannotBeRead()
    {
        _mail.Teams.Failure = new TimeoutException();

        var preview = await Queue.PreviewAsync(Mail() with { TeamKey = TeamKey, SendAsTeam = true }, Ct);

        Assert.Null(preview.From);
        Assert.Contains("The Registry", preview.Html);
    }

    [Fact]
    public async Task ADraft_IsPreviewedWithoutARecipientOrASubject_AndSanitized()
    {
        var preview = await Queue.PreviewAsync(new UserMail { Category = UserMailCategories.ServiceKey, Subject = null, BodyHtml = "<p>Hi</p><script>alert(1)</script>", TemplateHtml = OwnFrame }, Ct);

        Assert.Contains("<p>Hi</p>", preview.Html);
        Assert.DoesNotContain("script", preview.Html);
        Assert.Null(preview.To);
    }

    [Fact]
    public async Task APreview_IsRefusedForWhatAMailIsRefusedFor()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Queue.PreviewAsync(Mail("<p>Nothing here</p>"), Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => Queue.PreviewAsync(Mail(category: "unknown"), Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => Queue.PreviewAsync(Mail() with { SendAsTeam = true }, Ct));
        await Assert.ThrowsAsync<ArgumentException>(() => Queue.PreviewAsync(Mail() with { Kind = UserMailKind.Contact }, Ct));
    }

    private static string WithoutToken(string text) => System.Text.RegularExpressions.Regex.Replace(text, @"/mail/unsubscribe[^\s""<]*", "[link]");
}
