using System.Collections.Concurrent;
using System.Security.Claims;
using Microsoft.Extensions.Logging;
using Tharga.Team;

namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// What the team entry guard last said, per user, sign-in session and team, for a short time, on this instance.
/// </summary>
/// <remarks>
/// <b>Keyed by the session as well as the user and the team</b>, because the answer depends on how the person signed in: one who has stepped up in
/// one browser must not carry that to another that has not. The session is told apart by the library's own session claim when sessions are on, else by
/// the claims the sign-in left on the principal (<c>sid</c>, else <c>auth_time</c>, <c>idp</c> and <c>amr</c>), which a host's guard reads too.
/// <para>
/// Per instance, so <see cref="InvalidateAsync"/> reaches this instance's circuits at once and another instance when its answer expires. That is why the
/// evaluator never answers a step-up from here: the caller completes it on whichever instance takes the callback.
/// </para>
/// </remarks>
internal sealed class TeamEntryCache(TimeProvider timeProvider, ILogger<TeamEntryCache> logger = null) : ITeamEntryGuardState, ITeamEntryNotifier
{
    private readonly ConcurrentDictionary<Key, Entry> _entries = new();

    /// <summary>Raised after answers were forgotten for a user, a team or everyone (see <see cref="TeamEntryInvalidatedEventArgs"/>), so a live circuit can re-evaluate now.</summary>
    public event EventHandler<TeamEntryInvalidatedEventArgs> Invalidated;

    public bool TryGet(string userKey, string session, string teamKey, out TeamEntryDecision decision)
    {
        decision = null;
        var key = new Key(userKey, session, teamKey);
        if (!_entries.TryGetValue(key, out var entry)) return false;

        if (entry.Expires <= timeProvider.GetUtcNow())
        {
            _entries.TryRemove(key, out _);
            return false;
        }

        decision = entry.Decision;
        return true;
    }

    public void Set(string userKey, string session, string teamKey, TeamEntryDecision decision, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero) return;

        _entries[new Key(userKey, session, teamKey)] = new Entry(decision, timeProvider.GetUtcNow() + duration);
        if (_entries.Count > 10_000) Sweep();
    }

    /// <summary>
    /// Forgets the remembered answers the notice names (a person, a team or everyone; see <see cref="TeamEntryInvalidatedEventArgs"/>) first, so a circuit
    /// that re-evaluates because of it asks the guard again, then tells every handler in turn. A throwing handler is logged and skipped.
    /// </summary>
    /// <remarks>A user key or team key that is set but blank names nobody, so the notice is ignored rather than read as "everyone".</remarks>
    public void Notify(TeamEntryInvalidatedEventArgs args)
    {
        if (args == null || IsBlank(args.UserKey) || (args.UserKey == null && IsBlank(args.TeamKey))) return;

        Forget(args.UserKey, args.TeamKey);

        var handlers = Invalidated;
        if (handlers == null) return;

        foreach (var handler in handlers.GetInvocationList().Cast<EventHandler<TeamEntryInvalidatedEventArgs>>())
        {
            try
            {
                handler(this, args);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "A team-entry notification handler threw. The answers are forgotten; only the notification failed.");
            }
        }
    }

    public Task InvalidateAsync(string userKey, string teamKey = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userKey)) return Task.CompletedTask;

        Notify(new TeamEntryInvalidatedEventArgs { UserKey = userKey, TeamKey = teamKey });

        return Task.CompletedTask;
    }

    public Task InvalidateTeamAsync(string teamKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(teamKey)) return Task.CompletedTask;

        Notify(new TeamEntryInvalidatedEventArgs { UserKey = null, TeamKey = teamKey });

        return Task.CompletedTask;
    }

    public Task InvalidateAllAsync(CancellationToken cancellationToken = default)
    {
        Notify(new TeamEntryInvalidatedEventArgs { UserKey = null, TeamKey = null });

        return Task.CompletedTask;
    }

    /// <summary>Set, but with nothing in it.</summary>
    private static bool IsBlank(string value) => value != null && string.IsNullOrWhiteSpace(value);

    /// <summary>
    /// Tells the sign-in sessions of one person apart: the library's own session claim when there is one (Tharga/Team#471), issued by the server and unique
    /// per sign-in; else the identity provider's <c>sid</c>, which may be shared or absent; otherwise what the sign-in proved.
    /// </summary>
    public static string SessionOf(ClaimsPrincipal principal)
    {
        var session = principal?.FindFirst(TeamClaimTypes.SessionId)?.Value;
        if (!string.IsNullOrEmpty(session)) return session;

        var sid = principal?.FindFirst("sid")?.Value;
        if (!string.IsNullOrEmpty(sid)) return sid;

        return string.Join('|',
            principal?.FindFirst("auth_time")?.Value,
            principal?.FindFirst("idp")?.Value,
            string.Join(',', (principal?.FindAll("amr") ?? []).Select(x => x.Value).Order(StringComparer.Ordinal)));
    }

    /// <summary>Forgets the answers for <paramref name="userKey"/>, or everyone's when null, in <paramref name="teamKey"/>, or every team when null.</summary>
    private void Forget(string userKey, string teamKey)
    {
        foreach (var key in _entries.Keys.Where(x => (userKey == null || x.User == userKey) && (teamKey == null || x.Team == teamKey)).ToArray())
        {
            _entries.TryRemove(key, out _);
        }
    }

    private void Sweep()
    {
        var now = timeProvider.GetUtcNow();
        foreach (var pair in _entries.Where(x => x.Value.Expires <= now).ToArray()) _entries.TryRemove(pair.Key, out _);
    }

    private readonly record struct Key(string User, string Session, string Team);

    private readonly record struct Entry(TeamEntryDecision Decision, DateTimeOffset Expires);
}
