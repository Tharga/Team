using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Tharga.Team.Email.Users;
using Tharga.Team.Service;
using Tharga.Team.Service.Audit;

namespace Tharga.Team.Email.Tests.Users;

/// <summary>
/// A notice's unsubscribe link, at the same path as a category's: GET asks and changes nothing, POST and a mail provider's
/// one-click POST turn that one notice off with no sign-in. The page names the notice, says it turns off only that, and
/// links to where notices are chosen; a required notice's link is refused.
/// </summary>
public sealed class UserNoticeUnsubscribeEndpointTests : IAsyncLifetime
{
    private const string Path = "/mail/unsubscribe";

    private static readonly UserNoticeType Agreement = new()
    {
        Key = "terms.changed",
        Name = "The terms of use change",
        Category = UserMailCategories.AccountKey,
        Audience = UserNoticeAudience.AtLeast(AccessLevel.Administrator),
        Required = true,
        Deliveries = [UserNoticeDelivery.AtOnce],
        Subject = "{subject}: the terms of use change"
    };

    private readonly UserNoticeFixture _fixture = new(o =>
    {
        o.Add(UserNoticeFixture.Assigned);
        o.Add(UserNoticeFixture.Opened);
        o.Add(Agreement);
    });

    private Action<UserMailOptions> _configureMail;
    private Action<UserNoticeOptions> _configureNotices;
    private WebApplication _app;
    private HttpClient _client;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        _client?.Dispose();
        if (_app != null) await _app.DisposeAsync();
    }

    private async Task<HttpClient> ClientAsync()
    {
        if (_client != null) return _client;

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddSingleton(_fixture.Mail.DataProtection);
        builder.Services.AddSingleton<TimeProvider>(_fixture.Mail.Time);
        builder.Services.AddSingleton<IUserMailPreferenceStore>(_fixture.Mail.Store);
        builder.Services.AddSingleton<IUserMailOutbox>(_fixture.Mail.Outbox);
        builder.Services.AddSingleton<IUserMailRecipientDirectory>(_fixture.Mail.Recipients);
        builder.Services.AddSingleton<IUserNoticeOutbox>(_fixture.Outbox);
        builder.Services.AddSingleton<IUserNoticePreferenceStore>(_fixture.Store);
        builder.Services.AddSingleton<IUserMessageMemberDirectory>(_fixture.Directory);
        builder.Services.AddSingleton(Substitute.For<IUserService>());
        builder.Services.AddSingleton(Substitute.For<ITeamPrincipalAccessor>());
        builder.Services.AddScoped(sp => new TeamAuthorizer(sp.GetRequiredService<ITeamPrincipalAccessor>()));
        builder.Services.AddSingleton(new CompositeAuditLogger([_fixture.Mail.Audit], Options.Create(new AuditOptions())));
        builder.Services.AddSingleton<IAuditEntryFactory>(new AuditEntryFactory(null));
        builder.Services.AddAntiforgery();
        builder.Services.AddAuthorization(o => o.FallbackPolicy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        builder.Services.AddThargaUserMail(o =>
        {
            o.BaseUrl = "https://app.example.com";
            o.Mail.FromName = "Example";
            foreach (var category in _fixture.Mail.Options.Categories) o.AddCategory(category);
            _configureMail?.Invoke(o);
        });
        builder.Services.AddThargaUserNotices(o =>
        {
            foreach (var notice in _fixture.Options.Notices) o.Add(notice);
            _configureNotices?.Invoke(o);
        });

        _app = builder.Build();
        _app.UseAuthorization();
        _app.UseAntiforgery();
        _app.MapThargaMailUnsubscribe();
        await _app.StartAsync();

        return _client = _app.GetTestClient();
    }

    private string Link(string userKey = "cia", string noticeKey = "case.assigned")
        => $"{Path}?token={Uri.EscapeDataString(_fixture.Tokens.Create(userKey, noticeKey))}";

    private async Task<UserNoticeChoice> ChoiceAsync(string userKey, UserNoticeType notice)
        => (await _fixture.Preferences(userKey).GetChoicesAsync(userKey)).Single(x => x.Notice.Key == notice.Key);

    private async Task<string> PageAsync(HttpMethod method, string link = null, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var client = await ClientAsync();
        var request = new HttpRequestMessage(method, link ?? Link()) { Content = method == HttpMethod.Post ? new FormUrlEncodedContent([]) : null };
        var response = await client.SendAsync(request);

        Assert.Equal(expected, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    [Fact]
    public async Task Get_AsksFirst_NamingTheNotice_AndChangesNothing()
    {
        var page = await PageAsync(HttpMethod.Get);

        Assert.Contains("<h1>Stop mail about A case is assigned to me?</h1>", page);
        Assert.Contains("<form method=\"post\"><button type=\"submit\">Stop mail about A case is assigned to me</button></form>", page);
        Assert.Empty(_fixture.Store.Choices);
        Assert.Empty(_fixture.Mail.Audit.Entries);
    }

    [Fact]
    public async Task Get_SaysItTurnsOffOnlyThisNotice_AndWhatTheNoticeIs()
    {
        var page = await PageAsync(HttpMethod.Get);

        Assert.Contains("<p class=\"scope\">This only turns off this notice. Your other notices, and other mail from Example, are not affected.</p>", page);
        Assert.Contains("<p class=\"description\">When someone makes you responsible for a case.</p>", page);
    }

    [Fact]
    public async Task Post_TurnsTheNoticeOff_ForThatUserOnly_AndSaysHowToTurnItBackOn()
    {
        var page = await PageAsync(HttpMethod.Post);

        Assert.Contains("<h1>You will no longer get mail about A case is assigned to me.</h1>", page);
        Assert.Contains("<p class=\"turn-back-on\">You can turn it back on at any time in your notice settings.</p>", page);
        Assert.False((await ChoiceAsync("cia", UserNoticeFixture.Assigned)).Enabled);
        Assert.True((await ChoiceAsync("cia", UserNoticeFixture.Opened)).Enabled);
        Assert.True((await ChoiceAsync("bo", UserNoticeFixture.Assigned)).Enabled);
        var entry = Assert.Single(_fixture.Mail.Audit.Entries);
        Assert.Equal(UserNoticeAudit.UnsubscribeAction, entry.Action);
    }

    [Fact]
    public async Task AOneClickPost_TurnsTheNoticeOff_WithNoSignIn()
    {
        var client = await ClientAsync();

        var response = await client.PostAsync(Link(), new FormUrlEncodedContent([new KeyValuePair<string, string>("List-Unsubscribe", "One-Click")]));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False((await ChoiceAsync("cia", UserNoticeFixture.Assigned)).Enabled);
    }

    [Fact]
    public async Task ThePage_LinksToTheNoticeSettings_WhenTheHostNamesThem()
    {
        _configureMail = o => o.PreferencesPath = "/settings?tab=mail";
        _configureNotices = o => o.PreferencesPath = "/settings?tab=notices";

        var page = await PageAsync(HttpMethod.Get);

        Assert.Contains("<p class=\"settings\"><a href=\"/settings?tab=notices\">Change your notice settings</a></p>", page);
    }

    [Fact]
    public async Task ThePage_LinksToTheMailSettings_WhenTheHostNamesNoNoticeSettings()
    {
        _configureMail = o => o.PreferencesPath = "/settings?tab=mail";

        var page = await PageAsync(HttpMethod.Post);

        Assert.Contains("<a href=\"/settings?tab=mail\">Change your notice settings</a>", page);
    }

    [Fact]
    public async Task ThePage_HasNoSettingsLink_WhenTheHostNamesNone()
    {
        var page = await PageAsync(HttpMethod.Get);

        Assert.DoesNotContain("class=\"settings\"", page);
    }

    [Fact]
    public async Task ARequiredNoticesLink_IsRefused_AndChangesNothing()
    {
        await PageAsync(HttpMethod.Get, Link("anna", Agreement.Key), HttpStatusCode.BadRequest);
        await PageAsync(HttpMethod.Post, Link("anna", Agreement.Key), HttpStatusCode.BadRequest);

        Assert.Empty(_fixture.Store.Choices);
        Assert.Empty(_fixture.Mail.Audit.Entries);
    }

    [Fact]
    public async Task ACategorysLink_StillTurnsOffItsCategory_AtTheSamePath()
    {
        var token = _fixture.Mail.Tokens.Create("cia", UserNoticeFixture.Work);

        var page = await PageAsync(HttpMethod.Get, $"{Path}?token={Uri.EscapeDataString(token)}");

        Assert.Contains("Stop receiving", page);
    }
}
