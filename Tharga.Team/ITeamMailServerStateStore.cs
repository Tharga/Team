using System.ComponentModel;
using Tharga.Team.Email;

namespace Tharga.Team;

/// <summary>
/// Keeps how far each team's own mailbox has been read, and how the last reads went. <b>Internal:</b> a persistence port,
/// unchecked, that no component, controller or MCP provider injects.
/// </summary>
/// <remarks>
/// Every instance reads and writes it, so a read that worked and one that failed are written apart: neither undoes what the
/// other instance wrote. Losing a position costs a read of the same mail again, which is then recognised as already kept.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public interface ITeamMailServerStateStore
{
    /// <summary>The state of one of the team's mailboxes; null when it has not been read. Throws when it cannot be told.</summary>
    Task<TeamMailServerState> GetAsync(string teamKey, string mailbox, CancellationToken cancellationToken = default);

    /// <summary>Records a read that worked: how far it came and when. What is known of failures stays.</summary>
    Task RecordReadAsync(string teamKey, string mailbox, SupportMailPosition position, DateTime readAt, CancellationToken cancellationToken = default);

    /// <summary>Records a read that failed: why and when. The position and the last read stay.</summary>
    Task RecordFailureAsync(string teamKey, string mailbox, MailConnectionKind failure, DateTime failedAt, CancellationToken cancellationToken = default);

    /// <summary>Removes the state of every mailbox the team has had.</summary>
    Task DeleteForTeamAsync(string teamKey, CancellationToken cancellationToken = default);
}
