using System.Net.Sockets;
using System.Reflection;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using Tharga.Team.Email.Mailbox;
using Tharga.Team.Service;

namespace Tharga.Team.Email.Tests.Mailbox;

public class TeamMailServerServiceTests
{
    private const string TeamKey = "team-a";

    private static ServiceProvider Build(Action<TeamMailServerOptions> configure = null, params string[] scopes)
    {
        var claims = scopes.Select(x => new Claim(TeamClaimTypes.Scope, x)).Append(new Claim(TeamClaimTypes.TeamKey, TeamKey));
        var principal = Substitute.For<ITeamPrincipalAccessor>();
        principal.GetCurrentAsync().Returns(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(principal);
        services.AddThargaTeamMailServers(configure);

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private static MailOptions Settings(FakeMailServer server)
    {
        var options = new MailOptions { Timeout = TimeSpan.FromSeconds(5) };
        server.Configure(options.Imap);
        server.Configure(options.Smtp);

        return options;
    }

    private static async Task<T> CallAsync<T>(ServiceProvider provider, Func<ITeamMailServerService, Task<T>> call)
    {
        using var scope = provider.CreateScope();

        return await call(scope.ServiceProvider.GetRequiredService<ITeamMailServerService>());
    }

    [Fact]
    public void EveryTest_AsksForTheScopeToManageTheMailbox_AndIsAudited()
    {
        var methods = typeof(ITeamMailServerService).GetMethods().Where(x => x.Name.StartsWith("Test", StringComparison.Ordinal)).ToArray();

        Assert.NotEmpty(methods);
        Assert.All(methods, x =>
        {
            var required = x.GetCustomAttribute<RequireScopeAttribute>();
            Assert.Equal((MailboxScopes.Manage, AuditMode.Change), (required?.Scope, required?.Audit));
            Assert.Equal("teamKey", x.GetParameters()[0].Name);
        });
    }

    [Fact]
    public async Task WithoutTheScope_OrForAnotherTeam_NothingIsConnectedTo()
    {
        await using var server = FakeMailServer.Imap();
        await using var reader = Build(null, MailboxScopes.Read);
        await using var manager = Build(null, MailboxScopes.Manage);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => CallAsync(reader, x => x.TestReadAsync(TeamKey, Settings(server))));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => CallAsync(manager, x => x.TestReadAsync("team-b", Settings(server))));

        Assert.Equal(0, server.Connections);
    }

    [Fact]
    public async Task ByDefault_AServerOnTheHostsOwnNetwork_IsNotConnectedTo()
    {
        await using var server = FakeMailServer.Imap();
        await using var provider = Build(null, MailboxScopes.Manage);

        var read = await CallAsync(provider, x => x.TestReadAsync(TeamKey, Settings(server)));
        var send = await CallAsync(provider, x => x.TestSendAsync(TeamKey, Settings(server)));

        Assert.Equal((MailConnectionKind.Unreachable, MailConnectionKind.Unreachable), (read.Kind, send.Kind));
        Assert.Equal(0, server.Connections);
    }

    [Fact]
    public async Task ARefusedAddress_AndASilentServer_ReadTheSame()
    {
        await using var refusing = Build(o => o.ConnectTeamServer = (_, _, _) => throw new InvalidOperationException("inside"), MailboxScopes.Manage);
        await using var silent = Build(o => o.ConnectTeamServer = (_, _, _) => throw new SocketException((int)SocketError.ConnectionRefused), MailboxScopes.Manage);
        var settings = new MailOptions();
        settings.Imap.Host = "mail.example.org";

        var refused = await CallAsync(refusing, x => x.TestReadAsync(TeamKey, settings));
        var unanswered = await CallAsync(silent, x => x.TestReadAsync(TeamKey, settings));

        Assert.Equal((refused.Kind, refused.Error), (unanswered.Kind, unanswered.Error));
        Assert.Equal(MailConnectionKind.Unreachable, refused.Kind);
    }

    [Fact]
    public async Task TheHostsOwnConnection_IsUsed_WhenItIsSet()
    {
        await using var server = FakeMailServer.Imap();
        var asked = new List<string>();
        await using var provider = Build(o => o.ConnectTeamServer = async (host, port, cancellationToken) =>
        {
            asked.Add(host);
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            await socket.ConnectAsync(host, port, cancellationToken);
            return socket;
        }, MailboxScopes.Manage);

        var result = await CallAsync(provider, x => x.TestReadAsync(TeamKey, Settings(server)));

        Assert.Equal("127.0.0.1", Assert.Single(asked));
        Assert.Equal(1, server.Connections);
        Assert.Equal(MailConnectionKind.TlsFailed, result.Kind);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AServerThatNeverAnswers_DoesNotHoldTheTestOpen(bool useSsl)
    {
        await using var server = FakeMailServer.Silent();
        await using var provider = Build(o => o.ConnectTeamServer = async (host, port, cancellationToken) =>
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            await socket.ConnectAsync(host, port, cancellationToken);
            return socket;
        }, MailboxScopes.Manage);
        var settings = Settings(server);
        settings.Timeout = TimeSpan.FromMilliseconds(500);
        settings.Imap.UseSsl = useSsl;
        settings.Smtp.UseSsl = useSsl;

        var results = await Task.WhenAll(
            CallAsync(provider, x => x.TestReadAsync(TeamKey, settings)),
            CallAsync(provider, x => x.TestSendAsync(TeamKey, settings))).WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(2, server.Connections);
        Assert.All(results, x => Assert.Equal(MailConnectionKind.Unreachable, x.Kind));
    }

    [Fact]
    public async Task WithoutSettings_TheTestFails_AndDoesNotThrow()
    {
        await using var provider = Build(null, MailboxScopes.Manage);

        Assert.Equal(MailConnectionKind.Failed, (await CallAsync(provider, x => x.TestReadAsync(TeamKey, null))).Kind);
        Assert.Equal(MailConnectionKind.Failed, (await CallAsync(provider, x => x.TestSendAsync(TeamKey, null))).Kind);
    }
}
