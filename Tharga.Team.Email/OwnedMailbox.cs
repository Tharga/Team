namespace Tharga.Team.Email;

/// <summary>That a mailbox is somebody else's than the host's, and what bounds a read of it.</summary>
/// <remarks>
/// Its server is not one the host trusts, so a read is limited in time and in how much it holds in memory, and what was read
/// before a limit is kept: a large mailbox on a slow server still moves on. Its failures are its owner's to fix, so they
/// are never logged as errors.
/// </remarks>
internal sealed record OwnedMailbox
{
    private const long Megabyte = 1024 * 1024;

    /// <summary>Whose it is. Two owners of one mailbox are waited for apart, so neither ends the other's wait after a refused sign-in.</summary>
    public required string Owner { get; init; }

    /// <summary>Only mail the server received from then on is taken.</summary>
    public required DateTimeOffset ReceivedSince { get; init; }

    /// <summary>How long one read may take in all.</summary>
    public required TimeSpan ReadTimeout { get; init; }

    /// <summary>How much mail one read takes, by the sizes the server states; the first mail is always taken.</summary>
    public long MaxReadBytes { get; init; } = 25 * Megabyte;

    /// <summary>The largest mail that is taken. A larger one is left in the mailbox and passed by.</summary>
    public long MaxMailBytes { get; init; } = 100 * Megabyte;
}
