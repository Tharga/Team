using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Tharga.Team.Email.Tests;

/// <summary>What a read of a mailbox that is not the host's takes, and what ends it.</summary>
public class OwnedMailboxReadTests
{
    private static readonly DateTimeOffset Connected = new(2026, 12, 24, 12, 0, 0, TimeSpan.Zero);

    private static readonly OwnedMailbox TeamA = new() { Owner = "team-a", ReceivedSince = Connected, ReadTimeout = TimeSpan.FromSeconds(30) };

    private readonly MailReadHealth _health = new();
    private readonly CapturingLogger _logger = new();

    private MailClient Client(FakeMailServer server, OwnedMailbox owned = null, string password = FakeMailServer.Password)
    {
        var options = new MailOptions { Timeout = TimeSpan.FromSeconds(20) };
        server.Configure(options.Imap, password);

        return new MailClient(Options.Create(options), _logger, health: _health, owned: owned ?? TeamA);
    }

    private static Task<MailFetchResult> ReadAsync(MailClient client, MailFetchPosition? from = null, CancellationToken cancellationToken = default)
        => client.FetchAsync(from ?? MailFetchPosition.Start, true, cancellationToken).WaitAsync(TimeSpan.FromSeconds(20), CancellationToken.None);

    private static uint[] Uids(MailFetchResult result) => [.. result.Mails.Select(x => x.Uid)];

    [Fact]
    public async Task OnlyMailReceivedSinceTheMailboxWasConnected_IsTaken_AlsoOnTheSameDay()
    {
        await using var server = FakeMailServer.Mailbox([
            new FakeMail(1, Connected.AddDays(-40)),
            new FakeMail(2, Connected.AddHours(-20)),
            new FakeMail(3, Connected.AddSeconds(-1)),
            new FakeMail(4, Connected),
            new FakeMail(5, Connected.AddMinutes(1))
        ]);

        var result = await ReadAsync(Client(server));

        Assert.Null(result.Error);
        Assert.Equal([4u, 5u], Uids(result));
        Assert.Equal(new MailFetchPosition(1, 5), result.Position);
        Assert.DoesNotContain(server.Received, x => x.Contains("FETCH 3 (BODY", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(14)]
    [InlineData(-12)]
    public async Task ATimeZoneOfTheServersOwn_DoesNotHideAMail(int offset)
    {
        var received = Connected.AddMinutes(1).ToOffset(TimeSpan.FromHours(offset));
        await using var server = FakeMailServer.Mailbox([new FakeMail(1, received)]);

        var result = await ReadAsync(Client(server));

        Assert.Equal([1u], Uids(result));
    }

    [Fact]
    public async Task AMailReceivedInTheSecondTheMailboxWasConnected_IsTaken()
    {
        await using var server = FakeMailServer.Mailbox([new FakeMail(1, Connected)]);

        var result = await ReadAsync(Client(server, TeamA with { ReceivedSince = Connected.AddMilliseconds(700) }));

        Assert.Equal([1u], Uids(result));
    }

    [Fact]
    public async Task MailFromBefore_IsPassedBy_AndNotLookedAtAgain()
    {
        await using var server = FakeMailServer.Mailbox([new FakeMail(1, Connected.AddYears(-1)), new FakeMail(900, Connected.AddHours(-2))]);

        var result = await ReadAsync(Client(server));

        Assert.Empty(result.Mails);
        Assert.Equal(900u, result.Position.LastUid);
    }

    [Fact]
    public async Task AnOldMailMovedIntoTheFolderLater_IsNotTaken()
    {
        await using var server = FakeMailServer.Mailbox([new FakeMail(8, Connected.AddDays(-90)), new FakeMail(9, Connected.AddHours(-1))]);

        var result = await ReadAsync(Client(server), new MailFetchPosition(1, 7));

        Assert.Empty(result.Mails);
        Assert.Equal(9u, result.Position.LastUid);
    }

    [Fact]
    public async Task WithoutAPointInTime_EverythingIsTaken()
    {
        await using var server = FakeMailServer.Mailbox([new FakeMail(1, Connected.AddYears(-20)), new FakeMail(2, Connected)]);

        var result = await ReadAsync(Client(server, TeamA with { ReceivedSince = DateTimeOffset.MinValue }));

        Assert.Equal([1u, 2u], Uids(result));
    }

    [Fact]
    public async Task AReadThatRunsOutOfTime_KeepsWhatItHas_AndTheNextContinuesThere()
    {
        FakeMail[] mails = [new(1, Connected), new(2, Connected), new(3, Connected)];
        await using var slow = FakeMailServer.Mailbox(mails, beforeAnswering: (line, stop) => line.Contains("FETCH 3 (BODY", StringComparison.Ordinal) ? Task.Delay(Timeout.Infinite, stop) : Task.CompletedTask);
        await using var better = FakeMailServer.Mailbox(mails);

        var first = await ReadAsync(Client(slow, TeamA with { ReadTimeout = TimeSpan.FromSeconds(2) }));
        var second = await ReadAsync(Client(better), first.Position);

        Assert.Null(first.Error);
        Assert.Equal([1u, 2u], Uids(first));
        Assert.Equal(new MailFetchPosition(1, 2), first.Position);
        Assert.Equal([3u], Uids(second));
    }

    [Fact]
    public async Task AMailboxThatNeverAnswers_HasFailed_AndWasNotStopped()
    {
        await using var server = FakeMailServer.Mailbox([], beforeAnswering: (line, stop) => line.Contains("EXAMINE", StringComparison.Ordinal) ? Task.Delay(Timeout.Infinite, stop) : Task.CompletedTask);

        var result = await ReadAsync(Client(server, TeamA with { ReadTimeout = TimeSpan.FromSeconds(1) }));

        Assert.Equal(MailConnectionKind.Unreachable, result.FailureKind);
        Assert.Equal(LogLevel.Debug, Assert.Single(_logger.Entries).Level);
    }

    [Fact]
    public async Task AReadThatIsStopped_IsNotAFailureOfTheMailbox()
    {
        using var stop = new CancellationTokenSource();
        await using var server = FakeMailServer.Mailbox([], beforeAnswering: async (line, token) =>
        {
            if (!line.Contains("EXAMINE", StringComparison.Ordinal)) return;
            await stop.CancelAsync();
            await Task.Delay(Timeout.Infinite, token);
        });

        var result = await ReadAsync(Client(server), cancellationToken: stop.Token);

        Assert.Null(result.FailureKind);
        Assert.DoesNotContain(_logger.Entries, x => x.Level > LogLevel.Debug);
    }

    [Fact]
    public async Task OneRead_HoldsALimitedAmountOfMail_ButAlwaysOne()
    {
        var large = "Subject: Large\r\n\r\n" + new string('x', 700) + "\r\n";
        await using var server = FakeMailServer.Mailbox([new FakeMail(1, Connected, large), new FakeMail(2, Connected, large), new FakeMail(3, Connected, large)]);

        var two = await ReadAsync(Client(server, TeamA with { MaxReadBytes = 1500 }));
        var one = await ReadAsync(Client(server, TeamA with { MaxReadBytes = 10 }));

        Assert.Equal([1u, 2u], Uids(two));
        Assert.Equal(2u, two.Position.LastUid);
        Assert.Equal([1u], Uids(one));
    }

    [Fact]
    public async Task TheAmount_IsWhatTheServerSends_NotWhatItSays()
    {
        var large = "Subject: Large\r\n\r\n" + new string('x', 700) + "\r\n";
        await using var server = FakeMailServer.Mailbox([.. Enumerable.Range(1, 5).Select(x => new FakeMail((uint)x, Connected, large) { StatedSize = 1 })]);

        var result = await ReadAsync(Client(server, TeamA with { MaxReadBytes = 1500 }));

        Assert.Equal([1u, 2u, 3u], Uids(result));
    }

    [Fact]
    public async Task AMailLargerThanWhatIsTaken_IsPassedBy_AndSaid()
    {
        await using var server = FakeMailServer.Mailbox([new FakeMail(1, Connected) { StatedSize = 5000 }, new FakeMail(2, Connected)]);

        var result = await ReadAsync(Client(server, TeamA with { MaxMailBytes = 1000 }));

        Assert.Equal([2u], Uids(result));
        Assert.Equal(LogLevel.Warning, Assert.Single(_logger.Entries).Level);
    }

    [Fact]
    public async Task AMailThatNeverEnds_IsCutOff()
    {
        var endless = "Subject: Large\r\n\r\n" + string.Concat(Enumerable.Repeat(new string('x', 70) + "\r\n", 20_000));
        await using var server = FakeMailServer.Mailbox([new FakeMail(1, Connected, endless) { StatedSize = 10 }]);

        var result = await ReadAsync(Client(server, TeamA with { MaxMailBytes = 1000 }));

        Assert.Empty(result.Mails);
        Assert.Equal(MailConnectionKind.Failed, result.FailureKind);
    }

    [Fact]
    public async Task AMailItsOwnerDeletedMeanwhile_IsPassedBy()
    {
        await using var server = FakeMailServer.Mailbox([new FakeMail(1, Connected) { IsGone = true }, new FakeMail(2, Connected)]);

        var result = await ReadAsync(Client(server));

        Assert.Null(result.Error);
        Assert.Equal([2u], Uids(result));
    }

    [Fact]
    public async Task AMailboxRenumberedByItsServer_IsReadAgain_FromWhenItWasConnected()
    {
        await using var server = FakeMailServer.Mailbox([new FakeMail(1, Connected.AddDays(-3)), new FakeMail(2, Connected)], uidValidity: 9);

        var result = await ReadAsync(Client(server), new MailFetchPosition(4, 77));

        Assert.True(result.Rescanned);
        Assert.Equal([2u], Uids(result));
        Assert.Equal(new MailFetchPosition(9, 2), result.Position);
    }

    [Fact]
    public async Task ARefusedSignIn_IsSaidAsOne_AndIsWaitedFor_ForThatOwnerAlone()
    {
        await using var server = FakeMailServer.Mailbox([new FakeMail(1, Connected)]);

        var refused = await ReadAsync(Client(server, password: "wrong"));
        var waiting = await ReadAsync(Client(server, password: "wrong"));
        var other = await ReadAsync(Client(server, TeamA with { Owner = "team-b" }));
        var stillWaiting = await ReadAsync(Client(server, password: "wrong"));
        var corrected = await ReadAsync(Client(server));

        Assert.Equal(MailConnectionKind.SignInRefused, refused.FailureKind);
        Assert.Contains(_logger.Entries, x => x.Level == LogLevel.Warning);
        Assert.True(waiting.Deferred);
        Assert.Equal([1u], Uids(other));
        Assert.True(stillWaiting.Deferred);
        Assert.Equal([1u], Uids(corrected));
    }

    [Fact]
    public async Task ItsFailures_AreNeverErrors_AndDoNotNameItsUser()
    {
        await using var server = FakeMailServer.Mailbox([], beforeAnswering: (_, _) => throw new IOException("Dropped."));

        for (var i = 0; i < 6; i++) await ReadAsync(Client(server));

        Assert.Equal(6, _logger.Entries.Count);
        Assert.Equal(LogLevel.Warning, _logger.Entries[MailReadHealth.WarnAfter - 1].Level);
        Assert.Single(_logger.Entries, x => x.Level == LogLevel.Warning);
        Assert.DoesNotContain(_logger.Entries, x => x.Level > LogLevel.Warning);
        Assert.NotEmpty(_logger.Scopes);
        Assert.DoesNotContain(_logger.Scopes.SelectMany(x => x.Values), x => Equals(x, FakeMailServer.UserName));
    }

    private sealed class CapturingLogger : ILogger<MailClient>
    {
        public List<(LogLevel Level, string Message)> Entries { get; } = [];

        public List<Dictionary<string, object>> Scopes { get; } = [];

        public IDisposable BeginScope<TState>(TState state) where TState : notnull
        {
            if (state is Dictionary<string, object> scope) Scopes.Add(scope);
            return null;
        }

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }
}
