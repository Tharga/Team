using Tharga.Team.Email;

namespace Tharga.Team;

/// <summary>How far a team's own mailbox has been read, and how the last reads went.</summary>
public sealed record TeamMailServerState
{
    /// <summary>The team whose mailbox it is.</summary>
    public required string TeamKey { get; init; }

    /// <summary>Which of the team's mailboxes: an opaque value that another server, user or folder changes.</summary>
    public required string Mailbox { get; init; }

    /// <summary>Where the next read starts.</summary>
    public SupportMailPosition Position { get; init; } = SupportMailPosition.Start;

    /// <summary>When the mailbox was last read, or null when it never was.</summary>
    public DateTime? LastReadAt { get; init; }

    /// <summary>When a read last failed, or null when none has.</summary>
    public DateTime? LastFailedAt { get; init; }

    /// <summary>Why the read at <see cref="LastFailedAt"/> failed.</summary>
    public MailConnectionKind? LastFailure { get; init; }
}
