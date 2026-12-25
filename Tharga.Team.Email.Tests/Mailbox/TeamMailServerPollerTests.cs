using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tharga.Team.Email.Mailbox;

namespace Tharga.Team.Email.Tests.Mailbox;

public class TeamMailServerPollerTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(20);

    private readonly InMemoryTeamMailKeyStore _keys = new();
    private readonly InMemoryTeamMailStore _mail = new();
    private readonly InMemoryContentStore _content = new();
    private readonly InMemoryTeamMailServerStates _states = new();
    private readonly FakeProvider _provider = new();
    private readonly FakeSource _source = new();
    private readonly SteppingTimeProvider _time = new(Now);

    private sealed class FakeProvider : ITeamMailServerProvider
    {
        public Dictionary<string, TeamMailServer> Servers { get; } = [];

        public string[] Listed { get; set; }

        public Exception ListFails { get; set; }

        public string GetFailsFor { get; set; }

        public Task<IReadOnlyList<string>> ListReadingTeamsAsync(CancellationToken cancellationToken)
            => ListFails == null ? Task.FromResult<IReadOnlyList<string>>(Listed ?? [.. Servers.Keys]) : throw ListFails;

        public Task<TeamMailServer> GetAsync(string teamKey, CancellationToken cancellationToken)
            => teamKey == GetFailsFor ? throw new InvalidOperationException("No key to decrypt with.") : Task.FromResult(Servers.GetValueOrDefault(teamKey));
    }

    private sealed class FakeSource : IOwnMailboxSource
    {
        public ConcurrentDictionary<string, List<InboundMail>> Mails { get; } = [];

        public ConcurrentQueue<(string TeamKey, MailFetchPosition From)> Asked { get; } = [];

        public ConcurrentDictionary<string, TaskCompletionSource> Holds { get; } = [];

        public ConcurrentDictionary<string, MailFetchResult> Answers { get; } = [];

        public int MostAtOnce;
        private int _atOnce;

        public async Task<MailFetchResult> FetchAsync(string teamKey, TeamMailServer server, MailFetchPosition position, CancellationToken cancellationToken)
        {
            Asked.Enqueue((teamKey, position));
            lock (Asked) MostAtOnce = Math.Max(MostAtOnce, ++_atOnce);
            try
            {
                if (Holds.TryGetValue(teamKey, out var hold)) await hold.Task.WaitAsync(cancellationToken);
                if (Answers.TryGetValue(teamKey, out var answer)) return answer with { Position = position };

                var fresh = Mails.GetValueOrDefault(server.Mail.Imap.UserName, []).Where(x => x.Uid > position.LastUid).ToArray();
                return new MailFetchResult(new MailFetchPosition(1, fresh.Length == 0 ? position.LastUid : fresh.Max(x => x.Uid)), fresh);
            }
            finally
            {
                lock (Asked) _atOnce--;
            }
        }
    }

    private static TeamMailServer Server(string user, string folder = "INBOX")
    {
        var mail = new MailOptions { Folder = folder };
        mail.Imap.Host = "imap.example.org";
        mail.Imap.UserName = user;

        return new TeamMailServer { Mail = mail, ReadSince = Now };
    }

    private static InboundMail Mail(uint uid, string to = "somebody@example.org") => new($"<m{uid}@example.org>", "anna@example.org", [to], "Hej", "Hej", new DateTimeOffset(Now), Uid: uid, Raw: [(byte)uid]);

    private static MailFetchResult Failure(MailConnectionKind kind) => MailFetchResult.Failed(default, "The server said no.") with { FailureKind = kind };

    private ServiceProvider Services() => new ServiceCollection()
        .AddSingleton<ITeamMailServerProvider>(_provider)
        .AddSingleton<ITeamMailServerStateStore>(_states)
        .AddSingleton<ITeamMailKeyStore>(_keys)
        .AddSingleton<ITeamMailStore>(_mail)
        .AddSingleton<IInboundMailContentStore>(_content)
        .AddSingleton<ITeamMailNotifier, TeamMailNotifier>()
        .AddSingleton<TimeProvider>(_time)
        .AddSingleton(Options.Create(new TeamMailboxOptions { Domain = "contoso.app" }))
        .AddScoped<TeamMailReceiver>()
        .BuildServiceProvider();

    private TeamMailServerPoller Poller(int parallel = 10) => new(Services().GetRequiredService<IServiceScopeFactory>(), _source, Options.Create(new TeamMailServerOptions { MaxParallelReads = parallel }), _time);

    private static async Task PollAsync(TeamMailServerPoller poller) => await Task.WhenAll(await poller.PollAsync(CancellationToken.None)).WaitAsync(Soon);

    private string[] MailOf(string teamKey) => [.. _mail.All.Where(x => x.TeamKey == teamKey).Select(x => x.Envelope.MessageId)];

    [Fact]
    public async Task EachTeam_GetsTheMailOfItsOwnMailbox_AndNoOtherTeams()
    {
        _provider.Servers["team-a"] = Server("a@example.org");
        _provider.Servers["team-b"] = Server("b@example.org");
        _source.Mails["a@example.org"] = [Mail(1), Mail(2)];
        _source.Mails["b@example.org"] = [Mail(2), Mail(3)];
        _keys.Add(new TeamMailKeyRecord { TeamKey = "team-c", Key = "primarykey01", Role = MailKeyRole.Primary, CreatedAt = Now });
        using (var scope = Services().CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<TeamMailReceiver>().ReceiveAsync(Mail(2, "primarykey01@contoso.app"), CancellationToken.None);
        }

        await PollAsync(Poller());

        Assert.Equal(["<m1@example.org>", "<m2@example.org>"], MailOf("team-a"));
        Assert.Equal(["<m2@example.org>", "<m3@example.org>"], MailOf("team-b"));
        Assert.Equal(["<m2@example.org>"], MailOf("team-c"));
        Assert.Empty(MailOf(null));
        Assert.All(_mail.All.Where(x => x.TeamKey != "team-c"), x => Assert.Equal(MailRouteReason.OwnMailbox, x.Reason));
    }

    [Fact]
    public async Task TheNextPoll_StartsWhereTheLastStopped_OnAnyInstance()
    {
        _provider.Servers["team-a"] = Server("a@example.org");
        _source.Mails["a@example.org"] = [Mail(1), Mail(2)];

        await PollAsync(Poller());
        await PollAsync(Poller());

        Assert.Equal([0u, 2u], _source.Asked.Select(x => x.From.LastUid));
        Assert.Equal(2, _mail.All.Count);
    }

    [Fact]
    public async Task ATeamPointedAtAnotherMailbox_StartsThatOneAfresh_AtTheNextPoll()
    {
        var poller = Poller();
        _source.Mails["a@example.org"] = [Mail(8)];
        foreach (var server in new[] { Server("a@example.org"), Server("other@example.org"), Server("a@example.org", "Archive"), Server("a@example.org") })
        {
            _provider.Servers["team-a"] = server;
            await PollAsync(poller);
        }

        Assert.Equal([0u, 0u, 0u, 8u], _source.Asked.Select(x => x.From.LastUid));
    }

    [Fact]
    public async Task ATeamThatDisconnects_IsNotRead_AtTheNextPoll()
    {
        var poller = Poller();
        _provider.Servers["team-a"] = Server("a@example.org");
        await PollAsync(poller);

        _provider.Servers.Clear();
        await PollAsync(poller);
        _provider.Listed = ["team-a", "", null];
        await PollAsync(poller);

        Assert.Single(_source.Asked);
    }

    [Fact]
    public async Task ASlowMailbox_DelaysOnlyItself_AndIsNotStartedTwice()
    {
        var hold = _source.Holds["team-slow"] = new TaskCompletionSource();
        _provider.Servers["team-slow"] = Server("slow@example.org");
        _provider.Servers["team-a"] = Server("a@example.org");
        _source.Mails["a@example.org"] = [Mail(1)];
        var poller = Poller();

        var first = await poller.PollAsync(CancellationToken.None);
        await first[1].WaitAsync(Soon);
        _source.Mails["a@example.org"].Add(Mail(2));
        var second = await poller.PollAsync(CancellationToken.None);
        await Task.WhenAll(second).WaitAsync(Soon);

        Assert.False(first[0].IsCompleted);
        _ = Assert.Single(second);
        Assert.Equal(2, MailOf("team-a").Length);

        hold.SetResult();
        await first[0].WaitAsync(Soon);
        Assert.Equal(2, (await poller.PollAsync(CancellationToken.None)).Length);
    }

    [Fact]
    public async Task NoMoreMailboxesThanAllowed_AreReadAtOnce_AndAllAreRead()
    {
        for (var i = 0; i < 12; i++) _provider.Servers[$"team-{i}"] = Server($"{i}@example.org");
        foreach (var teamKey in _provider.Servers.Keys) _source.Holds[teamKey] = new TaskCompletionSource();
        var poller = Poller(3);

        var reads = await poller.PollAsync(CancellationToken.None);
        Assert.True(SpinWait.SpinUntil(() => _source.Asked.Count == 3, Soon));
        foreach (var hold in _source.Holds.Values) hold.SetResult();
        await Task.WhenAll(reads).WaitAsync(Soon);

        Assert.Equal(12, _source.Asked.Count);
        Assert.Equal(3, _source.MostAtOnce);
    }

    [Fact]
    public async Task AMailboxThatFails_IsWrittenDownWithItsKind_AndTheOthersAreRead()
    {
        _provider.Servers["team-a"] = Server("a@example.org");
        _provider.Servers["team-b"] = Server("b@example.org");
        _source.Mails["b@example.org"] = [Mail(1)];
        _source.Answers["team-a"] = Failure(MailConnectionKind.SignInRefused);

        await PollAsync(Poller());

        var failed = _states.Of("team-a");
        Assert.Equal((MailConnectionKind.SignInRefused, Now, null), (failed.LastFailure, failed.LastFailedAt, failed.LastReadAt));
        Assert.Equal((null, Now), (_states.Of("team-b").LastFailure, _states.Of("team-b").LastReadAt));
        Assert.Single(MailOf("team-b"));
    }

    [Fact]
    public async Task AFailure_LeavesThePositionWhereItWas()
    {
        _provider.Servers["team-a"] = Server("a@example.org");
        _source.Mails["a@example.org"] = [Mail(1), Mail(2)];
        var poller = Poller();
        await PollAsync(poller);

        _source.Answers["team-a"] = Failure(MailConnectionKind.Unreachable);
        await PollAsync(poller);

        Assert.Equal(new SupportMailPosition(1, 2), _states.Of("team-a").Position);
    }

    [Fact]
    public async Task AMailboxThatIsWaitedFor_IsNotWrittenDownAsFailingAgain()
    {
        _provider.Servers["team-a"] = Server("a@example.org");
        _source.Answers["team-a"] = MailFetchResult.NotTried(default, "Not tried.");

        await PollAsync(Poller());

        Assert.Empty(_states.All);
    }

    [Fact]
    public async Task WhatStaysTheSame_IsWrittenDownNowAndThen_AndAChangeAtOnce()
    {
        _provider.Servers["team-a"] = Server("a@example.org");
        var poller = Poller();

        await StepAsync(null, 1);
        await StepAsync(null, 1);
        await StepAsync(MailConnectionKind.Unreachable, 2);
        await StepAsync(MailConnectionKind.Unreachable, 2);
        await StepAsync(MailConnectionKind.SignInRefused, 3);
        await StepAsync(null, 4);
        _time.Advance(TeamMailServerPoller.StatusInterval);
        await StepAsync(null, 5);

        async Task StepAsync(MailConnectionKind? failure, int writes)
        {
            _time.Advance(TimeSpan.FromMinutes(1));
            _source.Answers.Clear();
            if (failure is { } kind) _source.Answers["team-a"] = Failure(kind);

            await PollAsync(poller);

            Assert.Equal(writes, _states.Writes);
        }
    }

    [Fact]
    public async Task AMailThatCannotBeKept_IsReadAgain()
    {
        _provider.Servers["team-a"] = Server("a@example.org");
        _source.Mails["a@example.org"] = [Mail(1), Mail(2), Mail(3)];
        _content.FailSaveNumber = 2;
        var poller = Poller();

        await PollAsync(poller);
        Assert.Equal(1u, _states.Of("team-a").Position.LastUid);
        await PollAsync(poller);

        Assert.Equal(3, MailOf("team-a").Length);
    }

    [Fact]
    public async Task AProviderThatFails_IsAskedAgain_AndOneTeamsFailureIsItsOwn()
    {
        _provider.Servers["team-a"] = Server("a@example.org");
        _provider.Servers["team-b"] = Server("b@example.org");
        var poller = Poller();

        _provider.ListFails = new InvalidOperationException("The database is down.");
        Assert.Empty(await poller.PollAsync(CancellationToken.None));

        _provider.ListFails = null;
        _provider.GetFailsFor = "team-a";
        await PollAsync(poller);

        Assert.Equal(["team-b"], _source.Asked.Select(x => x.TeamKey));
    }

    [Fact]
    public async Task Stopping_EndsTheReadsUnderWay_AndWritesNoFailure()
    {
        _provider.Servers["team-a"] = Server("a@example.org");
        _source.Holds["team-a"] = new TaskCompletionSource();
        var poller = Poller();

        await poller.StartAsync(CancellationToken.None);
        Assert.True(SpinWait.SpinUntil(() => !_source.Asked.IsEmpty, Soon));
        await poller.StopAsync(CancellationToken.None).WaitAsync(Soon);

        Assert.True(poller.ExecuteTask!.IsCompletedSuccessfully);
        Assert.Empty(_states.All);
    }

    [Theory]
    [InlineData(typeof(ITeamMailNotifier), "AddThargaTeamMailbox")]
    [InlineData(typeof(IInboundMailContentStore), "Register one")]
    [InlineData(typeof(ITeamMailServerStateStore), "Tharga.Team.MongoDB")]
    public async Task WithoutWhatItNeeds_ItRefusesToStart_AndSaysWhatIsMissing(Type missing, string remedy)
    {
        var services = new ServiceCollection();
        if (missing != typeof(ITeamMailNotifier)) services.AddSingleton<ITeamMailNotifier, TeamMailNotifier>();
        if (missing != typeof(IInboundMailContentStore)) services.AddSingleton<IInboundMailContentStore>(_content);
        if (missing != typeof(ITeamMailServerStateStore)) services.AddSingleton<ITeamMailServerStateStore>(_states);
        var poller = new TeamMailServerPoller(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), _source, Options.Create(new TeamMailServerOptions()), _time);

        var refusal = await Assert.ThrowsAsync<InvalidOperationException>(() => poller.StartAsync(CancellationToken.None));

        Assert.Contains(missing.Name, refusal.Message);
        Assert.Contains(remedy, refusal.Message);
    }

    [Fact]
    public void LimitsThatWouldReadNothing_AreRefused()
    {
        TeamMailServerOptions[] options = [new() { MaxParallelReads = 0 }, new() { PollInterval = TimeSpan.Zero }, new() { ReadTimeout = TimeSpan.Zero }];

        Assert.All(options, x => Assert.Throws<InvalidOperationException>(() => new TeamMailServerPoller(Services().GetRequiredService<IServiceScopeFactory>(), _source, Options.Create(x), _time)));
    }
}
