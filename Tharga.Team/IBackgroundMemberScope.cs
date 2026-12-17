using System.ComponentModel;

namespace Tharga.Team;

/// <summary>Runs background work as a member of a team; unchecked, so call it from a hosted service, message handler or scheduled job, never from a component, controller or MCP provider.</summary>
/// <remarks>
/// <b>What it is for.</b> A service registered with <c>AddTeamService</c> is checked against its caller, and background work has none, so every
/// call is refused. Inside <see cref="RunAsAsync"/> the caller is the member named, and the same services allow or refuse what they would for that
/// member in a request.
/// <para>
/// <b>What the member holds</b> is what their membership gives them in that one team: access level, tenant roles and scope overrides. System scopes
/// and application roles come with a sign-in and are not stored, so they are not included, and neither is access through a team's consent. A service
/// that goes by membership itself, such as one listing the caller's own teams, covers all of theirs, as it does in a request.
/// </para>
/// <para>
/// <b>It ends with the access.</b> The membership is read again while the work runs, at most ten seconds after it was last read, so a member who is
/// removed, suspended, downgraded or disabled is refused from the next checked call after that.
/// </para>
/// <para>
/// <b><see cref="ITeamEntryGuard"/> is not asked</b>: it judges what a sign-in proved, and there is none. A host whose guard closes a team to everyone
/// asks its own rule before starting the work.
/// </para>
/// <para>
/// <b>Who it names is the host's decision, and nothing here checks it</b>: pass a user key the application stored itself, such as who started a batch,
/// never one taken from a message somebody else can write.
/// </para>
/// </remarks>
/// <example>
/// <code>
/// await members.RunAsAsync(batch.TeamKey, batch.StartedByUserKey, async () =>
/// {
///     await cases.ContinueAsync(batch.TeamKey, batch.Id);
/// });
/// </code>
/// </example>
[EditorBrowsable(EditorBrowsableState.Never)]
public interface IBackgroundMemberScope
{
    /// <summary>Runs <paramref name="work"/> with the member as the caller, through everything it awaits, and ends when it does.</summary>
    /// <remarks>
    /// Work that is started inside and still runs afterwards has no caller from then on. The same member and team may be nested.
    /// </remarks>
    /// <param name="teamKey">The team the work is done in.</param>
    /// <param name="userKey">The member the work is done for (<see cref="IUser.Key"/>).</param>
    /// <param name="work">What to do.</param>
    /// <exception cref="UnauthorizedAccessException">The user is not a member who can act in the team; <paramref name="work"/> was not started.</exception>
    /// <exception cref="InvalidOperationException">There is already a caller here: a request, a Blazor circuit, or another member this is nested in.</exception>
    Task RunAsAsync(string teamKey, string userKey, Func<Task> work);
}
