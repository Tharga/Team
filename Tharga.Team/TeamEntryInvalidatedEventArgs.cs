namespace Tharga.Team;

/// <summary>The team entry guard's answers were forgotten: for a person, a whole team or everyone.</summary>
/// <remarks>
/// <b>What it names</b> (Tharga/Team#568): a user and a team, that person in that team; a user alone, that person in every team; a team alone, everyone in
/// that team; neither, everyone. A relay copies both fields as they are. A user key that is set but blank is not "no user": such a notice is ignored.
/// </remarks>
public sealed class TeamEntryInvalidatedEventArgs : EventArgs
{
    /// <summary>The key of the person the answers were forgotten for, or null when they were forgotten for everyone (in <see cref="TeamKey"/>, when set).</summary>
    public string UserKey { get; init; }

    /// <summary>The team only that team's answers were forgotten for, or null for every team.</summary>
    public string TeamKey { get; init; }

    /// <summary>True when the change was made on another instance and a host relayed it to this one; set by the host's relay, never by the toolkit.</summary>
    public bool FromRemote { get; init; }
}
