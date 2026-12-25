using System.ComponentModel;
using System.Reflection;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tharga.Team.Email.Mailbox;
using Tharga.Team.Service;

namespace Tharga.Team.Email.Tests.Mailbox;

/// <summary>What <c>AddThargaTeamMailServers</c> with a provider registers, and the status it lets a team see.</summary>
public class TeamMailServerReadingTests
{
    private const string TeamKey = "team-a";
    private static readonly DateTime Now = new(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);

    private readonly InMemoryTeamMailServerStates _states = new();

    private sealed class Provider : ITeamMailServerProvider
    {
        public static MailOptions Mail { get; } = Settings();

        private static MailOptions Settings()
        {
            var mail = new MailOptions();
            mail.Imap.Host = "127.0.0.1";
            mail.Imap.Port = 993;
            mail.Imap.UserName = "registry@example.org";
            return mail;
        }

        public Task<IReadOnlyList<string>> ListReadingTeamsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<string>>([TeamKey]);

        public Task<TeamMailServer> GetAsync(string teamKey, CancellationToken cancellationToken)
            => Task.FromResult(teamKey == TeamKey ? new TeamMailServer { Mail = Mail, ReadSince = Now } : null);
    }

    private ServiceProvider Build(Action<IServiceCollection> servers, params string[] scopes)
    {
        var claims = scopes.Select(x => new Claim(TeamClaimTypes.Scope, x)).Append(new Claim(TeamClaimTypes.TeamKey, TeamKey));
        var principal = Substitute.For<ITeamPrincipalAccessor>();
        principal.GetCurrentAsync().Returns(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(principal);
        services.AddSingleton<ITeamMailKeyStore>(new InMemoryTeamMailKeyStore());
        services.AddSingleton<ITeamMailStore>(new InMemoryTeamMailStore());
        services.AddSingleton<IInboundMailContentStore>(new InMemoryContentStore());
        services.AddSingleton<ITeamMailServerStateStore>(_states);
        services.AddThargaTeamMailbox(o => o.Domain = "contoso.app");
        servers(services);

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private static async Task<TeamMailServerReadStatus> StatusAsync(ServiceProvider provider, string teamKey = TeamKey)
    {
        using var scope = provider.CreateScope();

        return await scope.ServiceProvider.GetRequiredService<ITeamMailServerService>().GetReadStatusAsync(teamKey);
    }

    [Fact]
    public void WithAProvider_TheTeamsMailboxesAreRead_AlsoWithoutACatchAll()
    {
        using var provider = Build(x => x.AddThargaTeamMailServers<Provider>());

        Assert.IsType<TeamMailServerPoller>(Assert.Single(provider.GetServices<IHostedService>()));
    }

    [Fact]
    public void WithoutAProvider_NothingIsRead()
    {
        using var provider = Build(x => x.AddThargaTeamMailServers());

        Assert.Empty(provider.GetServices<IHostedService>());
    }

    [Fact]
    public async Task AServerOnTheHostsOwnNetwork_IsNotConnectedTo_WhenItIsRead()
    {
        await using var server = FakeMailServer.Imap();
        await using var provider = Build(x => x.AddThargaTeamMailServers<Provider>());
        var mail = new MailOptions();
        server.Configure(mail.Imap);

        var result = await provider.GetRequiredService<IOwnMailboxSource>().FetchAsync(TeamKey, new TeamMailServer { Mail = mail, ReadSince = Now }, MailFetchPosition.Start, CancellationToken.None);

        Assert.Equal(MailConnectionKind.Unreachable, result.FailureKind);
        Assert.Equal(0, server.Connections);
    }

    [Fact]
    public async Task AServerWithoutTls_IsNotSignedInTo_WhenItIsRead()
    {
        await using var server = FakeMailServer.Imap();
        await using var provider = Build(x => x.AddThargaTeamMailServers<Provider>(o => o.ConnectTeamServer = async (host, port, cancellationToken) =>
        {
            var socket = new System.Net.Sockets.Socket(System.Net.Sockets.SocketType.Stream, System.Net.Sockets.ProtocolType.Tcp);
            await socket.ConnectAsync(host, port, cancellationToken);
            return socket;
        }));
        var mail = new MailOptions();
        server.Configure(mail.Imap);

        var result = await provider.GetRequiredService<IOwnMailboxSource>().FetchAsync(TeamKey, new TeamMailServer { Mail = mail, ReadSince = Now }, MailFetchPosition.Start, CancellationToken.None);

        Assert.Equal(MailConnectionKind.TlsFailed, result.FailureKind);
        Assert.Equal(1, server.Connections);
        Assert.DoesNotContain(server.Received, x => x.Contains("AUTHENTICATE", StringComparison.Ordinal) || x.Contains("LOGIN", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheStatus_IsThatOfTheMailboxTheTeamHasNow()
    {
        await using var provider = Build(x => x.AddThargaTeamMailServers<Provider>(), MailboxScopes.Read);
        await _states.RecordFailureAsync(TeamKey, "an-earlier-mailbox", MailConnectionKind.HostNotFound, Now);

        var unread = await StatusAsync(provider);
        await _states.RecordReadAsync(TeamKey, TeamMailServerMailbox.KeyOf(Provider.Mail), new SupportMailPosition(1, 5), Now);
        var read = await StatusAsync(provider);
        await _states.RecordFailureAsync(TeamKey, TeamMailServerMailbox.KeyOf(Provider.Mail), MailConnectionKind.SignInRefused, Now.AddMinutes(1));
        var failing = await StatusAsync(provider);

        Assert.Equal(new TeamMailServerReadStatus(), unread);
        Assert.Equal((Now, false), (read.LastReadAt, read.IsFailing));
        Assert.Equal((Now, MailConnectionKind.SignInRefused, true), (failing.LastReadAt, failing.LastFailure, failing.IsFailing));
    }

    [Fact]
    public async Task ATeamWithNoMailboxOfItsOwn_HasNoStatus()
    {
        await using var without = Build(x => x.AddThargaTeamMailServers(), MailboxScopes.Read);

        Assert.Null(await StatusAsync(without));
    }

    [Fact]
    public async Task TheStatus_AsksForTheScopeToReadTheMailbox_InThatTeam()
    {
        await using var none = Build(x => x.AddThargaTeamMailServers<Provider>());
        await using var reader = Build(x => x.AddThargaTeamMailServers<Provider>(), MailboxScopes.Read);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => StatusAsync(none));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => StatusAsync(reader, "team-b"));
    }

    [Theory]
    [InlineData(typeof(ITeamMailServerProvider))]
    [InlineData(typeof(ITeamMailServerStateStore))]
    public void TheHostsContracts_AreMarkedAsInternal(Type contract)
        => Assert.Equal(EditorBrowsableState.Never, contract.GetCustomAttribute<EditorBrowsableAttribute>()?.State);

    [Fact]
    public void TheMailboxsKey_NamesNobody_AndChangesWithTheServerTheUserAndTheFolder()
    {
        string[] keys = [KeyOf("imap.example.org", "a@example.org", "INBOX"), KeyOf("mail.example.org", "a@example.org", "INBOX"), KeyOf("imap.example.org", "b@example.org", "INBOX"), KeyOf("imap.example.org", "a@example.org", "Archive")];

        Assert.Equal(4, keys.Distinct().Count());
        Assert.All(keys, x => Assert.DoesNotContain("example", x));
        Assert.Equal(keys[0], KeyOf(" IMAP.example.org ", "a@example.org", null));

        static string KeyOf(string host, string user, string folder)
        {
            var mail = new MailOptions { Folder = folder };
            mail.Imap.Host = host;
            mail.Imap.UserName = user;
            return TeamMailServerMailbox.KeyOf(mail);
        }
    }
}
