using System.Diagnostics;
using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Tharga.Team.Email.Tests;

/// <summary>What a failed send says: whether the server failed or it took offence at the one mail, and that a server somebody else named cannot take all day.</summary>
public class MailSendFailureTests
{
    private static readonly OutboundMail Mail = new("anna@example.org", "Hej", "Hej");

    private static readonly GuardedMailConnector Anywhere = new(async (host, port, cancellationToken) =>
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        await socket.ConnectAsync(host, port, cancellationToken);
        return socket;
    });

    private static MailOptions Options(FakeMailServer server, string password = FakeMailServer.Password)
    {
        var options = new MailOptions { Timeout = TimeSpan.FromSeconds(30), FromAddress = FakeMailServer.UserName };
        server.Configure(options.Smtp, password);

        return options;
    }

    private static MailClient Client(MailOptions options, GuardedMailConnector connector = null, TimeSpan? sendTimeout = null, ILogger<MailClient> logger = null)
        => new(Microsoft.Extensions.Options.Options.Create(options), logger, health: new MailReadHealth(), connector: connector, sendTimeout: sendTimeout);

    [Fact]
    public async Task ARefusedSignIn_IsTheServersFailure()
    {
        await using var server = FakeMailServer.Smtp("AUTH PLAIN");

        var result = await Client(Options(server, "wrong")).SendAsync(Mail, TestContext.Current.CancellationToken);

        Assert.Equal((false, true), (result.Success, result.ServerFailed));
    }

    [Fact]
    public async Task ARefusedRecipient_IsTheMailsFailure()
    {
        await using var server = FakeMailServer.Smtp("AUTH PLAIN");

        var result = await Client(Options(server)).SendAsync(Mail with { To = "unknown@example.org" }, TestContext.Current.CancellationToken);

        Assert.Equal((false, false), (result.Success, result.ServerFailed));
        Assert.Contains("no such user", result.Error);
    }

    [Fact]
    public async Task ASenderThatIsNoAddress_IsTheMailsFailure_AndNothingIsConnectedTo()
    {
        await using var server = FakeMailServer.Smtp("AUTH PLAIN");
        var options = Options(server);
        options.FromAddress = "not an address <";

        var result = await Client(options).SendAsync(Mail, TestContext.Current.CancellationToken);

        Assert.Equal((false, false, 0), (result.Success, result.ServerFailed, server.Connections));
    }

    /// <summary>The server answers every line, each well within the time one operation may take, so only a limit on the whole stops it.</summary>
    [Fact]
    public async Task AServerThatIsSlowAtEverything_IsGivenUp_WhenTheWholeSendHasTakenItsTime()
    {
        await using var server = FakeMailServer.Slow(TimeSpan.FromMilliseconds(300), "AUTH PLAIN");
        var watch = Stopwatch.StartNew();

        var result = await Client(Options(server), sendTimeout: TimeSpan.FromMilliseconds(500)).SendAsync(Mail, TestContext.Current.CancellationToken);

        Assert.Equal((false, true), (result.Success, result.ServerFailed));
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"It took {watch.Elapsed}.");
    }

    [Fact]
    public async Task AServerSomebodyElseNamed_WithoutTls_IsNotGivenThePassword()
    {
        await using var server = FakeMailServer.Smtp("AUTH PLAIN");

        var result = await Client(Options(server), Anywhere).SendAsync(Mail, TestContext.Current.CancellationToken);

        Assert.Equal((false, true), (result.Success, result.ServerFailed));
        Assert.DoesNotContain(server.Received, x => x.StartsWith("AUTH", StringComparison.Ordinal) || x.StartsWith("MAIL", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AnAddressThatIsRefused_ReadsLikeAServerThatIsSilent()
    {
        await using var server = FakeMailServer.Smtp("AUTH PLAIN");
        var refusing = new GuardedMailConnector((_, _, _) => throw new InvalidOperationException("10.0.0.7 is on the host's network"));

        var result = await Client(Options(server), refusing).SendAsync(Mail, TestContext.Current.CancellationToken);

        Assert.Equal((MailConnectionException.UnreachableMessage, true, 0), (result.Error, result.ServerFailed, server.Connections));
    }

    [Fact]
    public async Task AServerSomebodyElseNamed_ThatIsSilent_IsGivenUpInTime_AndSaysOnlyThatItWasNotReached()
    {
        await using var server = FakeMailServer.Silent();

        var result = await Client(Options(server), Anywhere, TimeSpan.FromMilliseconds(300)).SendAsync(Mail, TestContext.Current.CancellationToken);

        Assert.Equal((MailConnectionException.UnreachableMessage, true), (result.Error, result.ServerFailed));
    }

    [Theory]
    [InlineData(false, LogLevel.Error)]
    [InlineData(true, LogLevel.Warning)]
    public async Task AFailure_IsAnErrorInTheLog_OnlyForTheHostsOwnServer(bool ofSomebodyElse, LogLevel expected)
    {
        await using var server = FakeMailServer.Smtp();
        var logger = new LevelLogger();

        await Client(Options(server), ofSomebodyElse ? Anywhere : null, logger: logger).SendAsync(Mail, TestContext.Current.CancellationToken);

        Assert.Equal(expected, Assert.Single(logger.Levels));
    }

    private sealed class LevelLogger : ILogger<MailClient>
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter) => Levels.Add(logLevel);
    }
}
