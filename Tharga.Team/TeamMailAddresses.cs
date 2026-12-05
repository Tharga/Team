namespace Tharga.Team;

/// <summary>
/// A team's mail keys: at most one primary and one secondary.
/// </summary>
/// <remarks>
/// <see cref="Primary"/> is <c>null</c> until a key has been issued, which is a state a host shows rather than
/// an error: a team that has not switched its mailbox on has no address.
/// </remarks>
public record TeamMailAddresses
{
    public required string TeamKey { get; init; }

    public TeamMailKey Primary { get; init; }

    public TeamMailKey Secondary { get; init; }

    /// <summary>The team's own prefix, written before its key in every address (Tharga/Team#563); null when the host's format is used.</summary>
    public string Prefix { get; init; }

    /// <summary>The longest prefix the team may choose (<see cref="TeamMailPrefix"/>); 0 when the host does not let teams choose one.</summary>
    public int PrefixMaxLength { get; init; }
}
