using System.Net;
using Tharga.Team.Email.Users;

namespace Tharga.Team.Email.Tests.Users;

/// <summary>
/// A notice mail in a category that offers no way out still lets its recipient turn the notice off: a mail about one notice
/// carries a link that turns it off, also as the <c>List-Unsubscribe</c> address; the daily summary a link under each notice
/// and a footer, with no header. A required notice gets none, and a notice in an optional category keeps its category's link.
/// </summary>
public class UserNoticeOptOutMailTests
{
    private const string Duty = "duty";

    private static readonly UserNoticeType Waiting = new()
    {
        Key = "case.waiting",
        Name = "A case is waiting for you",
        Category = Duty,
        Audience = UserNoticeAudience.NamedOnly,
        Deliveries = [UserNoticeDelivery.AtOnce, UserNoticeDelivery.Digest],
        Subject = "{subject} is waiting"
    };

    private static readonly UserNoticeType Closed = new()
    {
        Key = "case.closed",
        Name = "A case of mine is closed",
        Category = Duty,
        Audience = UserNoticeAudience.NamedOnly,
        Deliveries = [UserNoticeDelivery.AtOnce, UserNoticeDelivery.Digest],
        DefaultDelivery = UserNoticeDelivery.Digest,
        Subject = "{subject} was closed"
    };

    private static readonly UserNoticeType Agreement = new()
    {
        Key = "terms.changed",
        Name = "The terms of use change",
        Category = UserMailCategories.AccountKey,
        Audience = UserNoticeAudience.AtLeast(AccessLevel.Owner),
        Required = true,
        Deliveries = [UserNoticeDelivery.AtOnce],
        Subject = "{subject}: the terms of use change"
    };

    private readonly UserNoticeFixture _fixture;

    public UserNoticeOptOutMailTests() : this(null) { }

    private UserNoticeOptOutMailTests(string settingsPath)
    {
        _fixture = new UserNoticeFixture(o =>
        {
            o.Add(Waiting);
            o.Add(Closed);
            o.Add(Agreement);
            o.Add(UserNoticeFixture.Assigned);
            o.PreferencesPath = settingsPath;
        }, m => m.AddCategory(new UserMailCategory { Key = Duty, Name = "Duty", Required = true }));
    }

    private static UserNoticeOptOutMailTests WithSettings(string path) => new(path);

    private async Task<OutboundMail> SendAtOnceAsync(UserNoticeType notice, string userKey = "cia", bool named = true)
    {
        await _fixture.RaiseAsync(notice, "1", recipients: named ? [userKey] : null);
        await _fixture.RunAsync();
        _fixture.Mail.Time.Advance(TimeSpan.FromMinutes(2));
        await _fixture.RunAsync();
        await _fixture.Dispatcher().RunAsync("sender", default);

        return _fixture.Mail.Mail.Sent.Single(x => x.To.Contains($"{userKey}@example.org"));
    }

    private async Task<OutboundMail> SendSummaryAsync()
    {
        _fixture.Store.Choices[("cia", Waiting.Key)] = new UserNoticeSetting { Delivery = UserNoticeDelivery.Digest };
        await _fixture.RaiseAsync(Waiting, "1", recipients: ["cia"]);
        await _fixture.RaiseAsync(Closed, "2", recipients: ["cia"]);
        await _fixture.RunAsync();
        _fixture.Mail.Time.Advance(UserNoticeFixture.DigestDue - _fixture.Mail.Time.GetUtcNow().UtcDateTime);
        await _fixture.RunAsync();
        await _fixture.Dispatcher().RunAsync("sender", default);

        return Assert.Single(_fixture.Mail.Mail.Sent);
    }

    private (string User, string Notice) NoticeOf(string url)
    {
        Assert.StartsWith("https://app.example.com/mail/unsubscribe?token=", url);
        Assert.True(_fixture.Tokens.TryRead(Uri.UnescapeDataString(url.Split("token=")[1]), out var user, out var notice));
        return (user, notice);
    }

    [Fact]
    public async Task AMailAboutOneNotice_InARequiredCategory_CarriesALinkThatTurnsThatNoticeOff_AsTheHeaderToo()
    {
        var sent = await SendAtOnceAsync(Waiting);

        Assert.Equal(("cia", Waiting.Key), NoticeOf(sent.UnsubscribeUrl));
        Assert.Contains("You are receiving this because A case is waiting for you is turned on in your notice settings.", sent.Body);
        Assert.Contains($"Turn off this notice: {sent.UnsubscribeUrl}", sent.Body);
        Assert.Contains($"<a href=\"{WebUtility.HtmlEncode(sent.UnsubscribeUrl)}\">Turn off this notice</a>", sent.BodyHtml);
    }

    [Fact]
    public async Task TheFooter_LinksToTheNoticeSettings_OnTheSitesAddress()
    {
        var test = WithSettings("/settings?tab=notices");

        var sent = await test.SendAtOnceAsync(Waiting);

        Assert.Contains("Change your notice settings: https://app.example.com/settings?tab=notices", sent.Body);
        Assert.Contains("<a href=\"https://app.example.com/settings?tab=notices\">Change your notice settings</a>", sent.BodyHtml);
    }

    [Fact]
    public async Task WithNoSettingsNamed_TheFooterHasOnlyTheTurnOffLink()
    {
        var sent = await SendAtOnceAsync(Waiting);

        Assert.DoesNotContain("Change your notice settings", sent.Body);
    }

    [Fact]
    public async Task ARequiredNoticesMail_CarriesNoWayOut()
    {
        var sent = await SendAtOnceAsync(Agreement, "anna", named: false);

        Assert.Null(sent.UnsubscribeUrl);
        Assert.DoesNotContain("Turn off this notice", sent.Body);
        Assert.DoesNotContain("notice settings", sent.Body);
    }

    [Fact]
    public async Task ANoticeInAnOptionalCategory_KeepsItsCategorysLink()
    {
        var sent = await SendAtOnceAsync(UserNoticeFixture.Assigned);

        Assert.True(_fixture.Mail.Tokens.TryRead(Uri.UnescapeDataString(sent.UnsubscribeUrl.Split("token=")[1]), out var user, out var category));
        Assert.Equal(("cia", UserNoticeFixture.Work), (user, category));
        Assert.DoesNotContain("Turn off this notice", sent.Body);
    }

    [Fact]
    public async Task TheDailySummary_HasALinkUnderEachNotice_ThatTurnsThatNoticeOff()
    {
        var sent = await SendSummaryAsync();

        var matches = System.Text.RegularExpressions.Regex.Matches(sent.BodyHtml, "<a href=\"([^\"]+)\"[^>]*>Turn off this notice</a>");
        Assert.Equal([("cia", Waiting.Key), ("cia", Closed.Key)], matches.Select(x => NoticeOf(WebUtility.HtmlDecode(x.Groups[1].Value))));
        var waiting = sent.BodyHtml.IndexOf("<h3>A case is waiting for you</h3>", StringComparison.Ordinal);
        var closed = sent.BodyHtml.IndexOf("<h3>A case of mine is closed</h3>", StringComparison.Ordinal);
        Assert.InRange(matches[0].Index, waiting, closed);
        Assert.True(matches[1].Index > closed);
    }

    [Fact]
    public async Task TheDailySummary_SaysWhyItCame_AndHasNoListUnsubscribeHeader()
    {
        var sent = await WithSettings("/settings?tab=notices").SendSummaryAsync();

        Assert.Null(sent.UnsubscribeUrl);
        Assert.Contains("You are receiving this summary because the notices in it are turned on in your notice settings.", sent.Body);
        Assert.Contains("Change your notice settings: https://app.example.com/settings?tab=notices", sent.Body);
    }

    [Fact]
    public async Task AQueuedMailAboutOneNotice_NamesThatNotice()
    {
        await SendAtOnceAsync(Waiting);

        Assert.Equal([Waiting.Key], Assert.Single(_fixture.Queued).Mail.NoticeKeys);
    }

    [Fact]
    public async Task AQueuedSummary_NamesEveryNoticeInIt()
    {
        await SendSummaryAsync();

        Assert.Equal([Closed.Key, Waiting.Key], Assert.Single(_fixture.Queued).Mail.NoticeKeys.Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task AMailThatIsNoNotice_KeepsNoNoticeKeys_AndGetsNoNoticeFooter()
    {
        await _fixture.Mail.Queue.QueueAsync(new UserMail { RecipientUserKey = "cia", Category = Duty, Subject = "S", Body = "B", NoticeKeys = [Waiting.Key] });
        await _fixture.Dispatcher().RunAsync("sender", default);

        Assert.Null(Assert.Single(_fixture.Queued).Mail.NoticeKeys);
        var sent = Assert.Single(_fixture.Mail.Mail.Sent);
        Assert.Null(sent.UnsubscribeUrl);
        Assert.DoesNotContain("Turn off this notice", sent.Body);
    }
}
