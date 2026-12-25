using System.Collections.Concurrent;

namespace Tharga.Team.Email.Tests.Mailbox;

internal sealed class InMemoryTeamMailServerStates : ITeamMailServerStateStore
{
    private readonly ConcurrentDictionary<(string TeamKey, string Mailbox), TeamMailServerState> _states = [];
    private int _writes;

    public int Writes => Volatile.Read(ref _writes);

    public TeamMailServerState[] All => [.. _states.Values];

    public TeamMailServerState Of(string teamKey) => _states.Values.SingleOrDefault(x => x.TeamKey == teamKey);

    public Task<TeamMailServerState> GetAsync(string teamKey, string mailbox, CancellationToken cancellationToken = default) => Task.FromResult(_states.GetValueOrDefault((teamKey, mailbox)));

    public Task RecordReadAsync(string teamKey, string mailbox, SupportMailPosition position, DateTime readAt, CancellationToken cancellationToken = default)
        => WriteAsync(teamKey, mailbox, x => x with { Position = position, LastReadAt = readAt });

    public Task RecordFailureAsync(string teamKey, string mailbox, MailConnectionKind failure, DateTime failedAt, CancellationToken cancellationToken = default)
        => WriteAsync(teamKey, mailbox, x => x with { LastFailure = failure, LastFailedAt = failedAt });

    public Task DeleteForTeamAsync(string teamKey, CancellationToken cancellationToken = default)
    {
        foreach (var key in _states.Keys.Where(x => x.TeamKey == teamKey)) _states.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    private Task WriteAsync(string teamKey, string mailbox, Func<TeamMailServerState, TeamMailServerState> change)
    {
        Interlocked.Increment(ref _writes);
        _states.AddOrUpdate((teamKey, mailbox), _ => change(new TeamMailServerState { TeamKey = teamKey, Mailbox = mailbox }), (_, x) => change(x));
        return Task.CompletedTask;
    }
}
