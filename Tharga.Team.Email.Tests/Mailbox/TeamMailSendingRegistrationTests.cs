using System.Net.Sockets;
using Microsoft.Extensions.DependencyInjection;
using Tharga.Team.Email.Mailbox;
using Tharga.Team.Email.Tests.Users;
using Tharga.Team.Email.Users;

namespace Tharga.Team.Email.Tests.Mailbox;

/// <summary>That a host which registers mail to users and a provider of teams' servers sends a team's mail through them, with every connection guarded (Tharga/Team#674).</summary>
public class TeamMailSendingRegistrationTests
{
    private const string TeamKey = "team-a";

    private readonly UserMailFixture _mail = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Provider(FakeMailServer server) : ITeamMailServerProvider
    {
        public Task<IReadOnlyList<string>> ListReadingTeamsAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<string>>([]);

        public Task<TeamMailServer> GetAsync(string teamKey, CancellationToken cancellationToken)
        {
            var mail = new MailOptions { FromAddress = FakeMailServer.UserName, Timeout = TimeSpan.FromSeconds(5) };
            server.Configure(mail.Smtp);

            return Task.FromResult(new TeamMailServer { Mail = mail, ReadSince = DateTime.UtcNow });
        }
    }

    private async Task<UserMailDelivery> SendAsync(FakeMailServer host, FakeMailServer team, bool mailFirst, Action<TeamMailServerOptions> configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(team);
        services.AddSingleton<IUserMailOutbox>(_mail.Outbox);
        services.AddSingleton<IUserMailPreferenceStore>(_mail.Store);
        services.AddSingleton<IUserMailRecipientDirectory>(_mail.Recipients);
        services.AddSingleton(_mail.Policy);

        if (mailFirst) AddMail();
        services.AddThargaTeamMailServers<Provider>(configure);
        if (!mailFirst) AddMail();

        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();

        return await scope.ServiceProvider.GetRequiredService<IUserMailQueue>().SendNowAsync(new UserMail
        {
            RecipientUserKey = UserMailFixture.UserKey,
            Category = UserMailCategories.ServiceKey,
            Subject = "Your application",
            Body = "It is approved.",
            TeamKey = TeamKey,
            SendAsTeam = true
        }, Ct);

        void AddMail() => services.AddThargaUserMail(o =>
        {
            o.Mail.FromAddress = "hello@example.com";
            host.Configure(o.Mail.Smtp);
        });
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AServerOnTheHostsOwnNetwork_IsNeverConnectedTo_AndTheHostsIsNotUsedInstead(bool mailFirst)
    {
        await using var host = FakeMailServer.Smtp("AUTH PLAIN");
        await using var team = FakeMailServer.Smtp("AUTH PLAIN");

        var delivery = await SendAsync(host, team, mailFirst);

        Assert.Equal((UserMailStatus.Failed, MailConnectionException.UnreachableMessage), (delivery.Status, delivery.Reason));
        Assert.Equal((0, 0), (team.Connections, host.Connections));
    }

    [Fact]
    public async Task AServerWithoutTls_IsRefusedBeforeThePasswordIsSent()
    {
        await using var host = FakeMailServer.Smtp("AUTH PLAIN");
        await using var team = FakeMailServer.Smtp("AUTH PLAIN");

        var delivery = await SendAsync(host, team, true, o => o.ConnectTeamServer = async (name, port, cancellationToken) =>
        {
            var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            await socket.ConnectAsync(name, port, cancellationToken);
            return socket;
        });

        Assert.Equal(UserMailStatus.Failed, delivery.Status);
        Assert.Equal((1, 0), (team.Connections, host.Connections));
        Assert.DoesNotContain(team.Received, x => x.StartsWith("AUTH", StringComparison.Ordinal));
    }

    /// <summary>A mail still being sent when its lease runs out would be taken by another instance and sent twice.</summary>
    [Theory]
    [InlineData(120, 300, 120)]
    [InlineData(120, 60, 30)]
    public void OneSend_TakesAtMostHalfTheLease(int sendTimeout, int lease, int expected)
    {
        var actual = TeamMailServerRegistration.SendTimeout(new TeamMailServerOptions { SendTimeout = TimeSpan.FromSeconds(sendTimeout) }, new UserMailOptions { Lease = TimeSpan.FromSeconds(lease) });

        Assert.Equal(TimeSpan.FromSeconds(expected), actual);
    }
}
