using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Tharga.Team.Email.Mailbox;

/// <summary>
/// Reads every team's own mailbox on an interval and hands each new mail to <see cref="TeamMailReceiver"/>.
/// </summary>
/// <remarks>
/// <b>Apart from the catch-all's poller</b>, so neither waits for the other, and this one runs without a catch-all.
/// <para>
/// <b>A slow mailbox delays only itself.</b> A poll starts the reads and does not wait for them; a mailbox that is still being
/// read is not started again, and a bounded number are read at once.
/// </para>
/// <para>
/// <b>Every instance polls; none needs to coordinate.</b> The position is read from the store each time, and each mail is kept
/// once whoever reads it.
/// </para>
/// </remarks>
internal sealed class TeamMailServerPoller : BackgroundService
{
    /// <summary>How often a mailbox that goes on as before is written down again.</summary>
    internal static readonly TimeSpan StatusInterval = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOwnMailboxSource _source;
    private readonly TeamMailServerOptions _options;
    private readonly TimeProvider _time;
    private readonly ILogger<TeamMailServerPoller> _logger;
    private readonly SemaphoreSlim _places;
    private readonly ConcurrentDictionary<string, Task> _reading = new(StringComparer.Ordinal);

    public TeamMailServerPoller(IServiceScopeFactory scopeFactory, IOwnMailboxSource source, IOptions<TeamMailServerOptions> options, TimeProvider time, ILogger<TeamMailServerPoller> logger = null)
    {
        _scopeFactory = scopeFactory;
        _source = source;
        _options = options.Value;
        _time = time;
        _logger = logger;

        if (_options.MaxParallelReads < 1 || _options.PollInterval <= TimeSpan.Zero || _options.ReadTimeout <= TimeSpan.Zero || _options.SendTimeout <= TimeSpan.Zero)
            throw new InvalidOperationException($"{nameof(TeamMailServerOptions)}.{nameof(TeamMailServerOptions.MaxParallelReads)}, {nameof(TeamMailServerOptions.PollInterval)}, {nameof(TeamMailServerOptions.ReadTimeout)} and {nameof(TeamMailServerOptions.SendTimeout)} must be more than zero.");

        _places = new SemaphoreSlim(_options.MaxParallelReads);
    }

    public override Task StartAsync(CancellationToken cancellationToken)
    {
        using (var scope = _scopeFactory.CreateScope())
        {
            Require<ITeamMailNotifier>(scope, $"Call {nameof(TeamMailboxRegistration.AddThargaTeamMailbox)} too.");
            Require<IInboundMailContentStore>(scope, "Register one to keep the mail in.");
            Require<ITeamMailServerStateStore>(scope, "Tharga.Team.MongoDB has one, or register your own.");
        }

        return base.StartAsync(cancellationToken);
    }

    public override void Dispose()
    {
        _places.Dispose();
        base.Dispose();
    }

    private static void Require<T>(IServiceScope scope, string remedy)
    {
        if (scope.ServiceProvider.GetService<T>() == null)
            throw new InvalidOperationException($"Teams' own mailboxes are read, but no {typeof(T).Name} is registered. {remedy}");
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            while (true)
            {
                await PollAsync(stoppingToken);
                await Task.Delay(_options.PollInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            await Task.WhenAll(_reading.Values);
        }
    }

    /// <summary>Starts a read of every mailbox that is not already being read, and returns those reads. None of them fails.</summary>
    internal async Task<Task[]> PollAsync(CancellationToken cancellationToken)
    {
        var started = new List<Task>();

        foreach (var teamKey in await ReadingTeamsAsync(cancellationToken))
        {
            if (_reading.TryGetValue(teamKey, out var running) && !running.IsCompleted) continue;

            _reading[teamKey] = Task.Run(() => ReadInTurnAsync(teamKey, cancellationToken), CancellationToken.None);
            started.Add(_reading[teamKey]);
        }

        foreach (var (teamKey, read) in _reading.Where(x => x.Value.IsCompleted)) _reading.TryRemove(KeyValuePair.Create(teamKey, read));

        return [.. started];
    }

    private async Task<string[]> ReadingTeamsAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            using var access = Unchecked();
            var teams = await scope.ServiceProvider.GetRequiredService<ITeamMailServerProvider>().ListReadingTeamsAsync(cancellationToken);

            return [.. (teams ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct(StringComparer.Ordinal)];
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested)
        {
            _logger?.LogError(e, "The teams with a mailbox of their own could not be listed. They are asked for again at the next poll.");

            return [];
        }
    }

    private async Task ReadInTurnAsync(string teamKey, CancellationToken cancellationToken)
    {
        using var logged = _logger?.BeginScope(new Dictionary<string, object> { ["TeamKey"] = teamKey });

        try
        {
            await _places.WaitAsync(cancellationToken);
            try
            {
                await ReadAsync(teamKey, cancellationToken);
            }
            finally
            {
                _places.Release();
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger?.LogDebug("The read of a team's own mailbox was stopped.");
        }
        catch (Exception e)
        {
            _logger?.LogError(e, "A team's own mailbox could not be read. The next poll tries again from the same position.");
        }
    }

    private async Task ReadAsync(string teamKey, CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        using var access = Unchecked();

        var server = await scope.ServiceProvider.GetRequiredService<ITeamMailServerProvider>().GetAsync(teamKey, cancellationToken);
        if (server?.Mail?.Imap?.IsConfigured != true) return;

        var states = scope.ServiceProvider.GetRequiredService<ITeamMailServerStateStore>();
        var mailbox = TeamMailServerMailbox.KeyOf(server.Mail);
        var state = await states.GetAsync(teamKey, mailbox, cancellationToken) ?? new TeamMailServerState { TeamKey = teamKey, Mailbox = mailbox };

        var result = await _source.FetchAsync(teamKey, server, new MailFetchPosition(state.Position.UidValidity, state.Position.LastUid), cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        if (result.Deferred) return;

        if (result.Error != null)
        {
            var failure = result.FailureKind ?? MailConnectionKind.Failed;
            if (IsNews(state, failure)) await states.RecordFailureAsync(teamKey, mailbox, failure, Now, cancellationToken);

            return;
        }

        var receiver = scope.ServiceProvider.GetRequiredService<TeamMailReceiver>();
        var (reached, _) = await FetchedMail.KeepAsync(result, state.Position, mail => receiver.ReceiveOwnAsync(mail, teamKey, server.Mail, cancellationToken), _logger);

        if (reached != state.Position || IsNews(state, null)) await states.RecordReadAsync(teamKey, mailbox, reached, Now, cancellationToken);
    }

    /// <summary>Whether what came of a read differs from what was written down last, or that is some time ago.</summary>
    private bool IsNews(TeamMailServerState state, MailConnectionKind? failure)
    {
        var failing = state.LastFailedAt != null && (state.LastReadAt == null || state.LastFailedAt > state.LastReadAt);
        var last = failing ? state.LastFailedAt : state.LastReadAt;
        var same = failure == null ? !failing : failing && state.LastFailure == failure;

        return !same || last == null || Now - last >= StatusInterval;
    }

    private DateTime Now => _time.GetUtcNow().UtcDateTime;

    private static IDisposable Unchecked()
        => Tharga.Team.Service.TeamAccess.Unchecked("Teams' own mailboxes: background reading into the teams' mail, with no caller to authorize.");
}
