using System.Security.Claims;

namespace Tharga.Team;

/// <summary>The member that background work on this flow runs as, read wherever there is no request and no circuit to name the caller (Tharga/Team#655).</summary>
/// <remarks>
/// <b>Everything that asks who the caller is reads it here</b>: the principal accessors, the user service and the audit log. One that did not would let
/// a call be allowed as the member and recorded as nobody.
/// <para>
/// <b>It flows like any <see cref="AsyncLocal{T}"/>, and what flows is a <see cref="Holder"/></b> that is ended with the work, so a task or timer started
/// inside and still running afterwards finds no caller.
/// </para>
/// <para><b>Internal, so it cannot be forged.</b> Only <c>BackgroundMemberScope</c> publishes one.</para>
/// </remarks>
internal static class BackgroundMember
{
    /// <summary>How old what is known about the member may be before it is read again.</summary>
    internal static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(10);

    private static readonly AsyncLocal<Holder> _current = new();

    /// <summary>The member on this flow, or null when there is none or their work has ended.</summary>
    internal static Holder Current => _current.Value is { Ended: false } holder ? holder : null;

    /// <summary>The member's principal as their membership stands now, or null when there is no member on this flow.</summary>
    internal static async ValueTask<ClaimsPrincipal> GetPrincipalAsync() => Current is { } holder ? await holder.GetPrincipalAsync() : null;

    /// <summary>Makes <paramref name="holder"/> the one this flow reads until the returned scope is disposed, then restores what was there before.</summary>
    internal static IDisposable Use(Holder holder)
    {
        var previous = _current.Value;
        _current.Value = holder;
        return new Scope(previous);
    }

    /// <summary>One piece of work's member, shared by every flow it starts.</summary>
    internal sealed class Holder(string teamKey, string userKey, Func<Task<ClaimsPrincipal>> resolve, TimeProvider timeProvider)
    {
        private readonly SemaphoreSlim _gate = new(1, 1);
        private volatile Answer _answer;
        private volatile bool _ended;

        public bool Ended => _ended;

        /// <summary>The principal as last read, without reading it again, for an audit entry that cannot wait; null once ended.</summary>
        public ClaimsPrincipal Last => _ended ? null : _answer?.Principal;

        public bool IsFor(string team, string user) => string.Equals(teamKey, team, StringComparison.Ordinal) && string.Equals(userKey, user, StringComparison.Ordinal);

        /// <summary>The principal, read again when what is known is older than <see cref="MaxAge"/>; null once ended. A fault while reading it is thrown.</summary>
        public async ValueTask<ClaimsPrincipal> GetPrincipalAsync()
        {
            if (_ended) return null;
            if (_answer is { } known && IsFresh(known)) return known.Principal;

            await _gate.WaitAsync();
            try
            {
                if (_ended) return null;
                if (_answer is { } read && IsFresh(read)) return read.Principal;

                // No member on the flow while the membership is read: a store that asks who the caller is would otherwise wait here for its own answer.
                using var _ = Use(null);
                var principal = await resolve();
                _answer = new Answer(principal, timeProvider.GetUtcNow());

                return _ended ? null : principal;
            }
            finally
            {
                _gate.Release();
            }
        }

        /// <summary>The work is done: every flow that still carries this holder has no caller from now on.</summary>
        public void End() => _ended = true;

        private bool IsFresh(Answer answer)
        {
            var age = timeProvider.GetUtcNow() - answer.ReadAt;
            return age >= TimeSpan.Zero && age < MaxAge;
        }

        private sealed record Answer(ClaimsPrincipal Principal, DateTimeOffset ReadAt);
    }

    private sealed class Scope(Holder previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _current.Value = previous;
        }
    }
}
