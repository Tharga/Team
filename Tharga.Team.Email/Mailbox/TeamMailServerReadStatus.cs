namespace Tharga.Team.Email.Mailbox;

/// <summary>How reading a team's own mailbox is going, whichever instance read it.</summary>
public sealed record TeamMailServerReadStatus
{
    /// <summary>When the mailbox was last read, in UTC and up to five minutes behind while nothing new arrives; null when it never was.</summary>
    public DateTime? LastReadAt { get; init; }

    /// <summary>When a read last failed, in UTC and up to five minutes behind while it keeps failing; null when none has.</summary>
    public DateTime? LastFailedAt { get; init; }

    /// <summary>Why the read at <see cref="LastFailedAt"/> failed, for you to translate.</summary>
    public MailConnectionKind? LastFailure { get; init; }

    /// <summary>Whether the last read failed.</summary>
    public bool IsFailing => LastFailedAt != null && (LastReadAt == null || LastFailedAt > LastReadAt);
}
