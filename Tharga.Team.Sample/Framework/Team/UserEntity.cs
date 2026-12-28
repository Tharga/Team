using Tharga.MongoDB;
using Tharga.Team;

namespace Tharga.Team.Sample.Framework.Team;

public record UserEntity : EntityBase, IUser
{
    public required string Key { get; init; }
    public required string Identity { get; init; }
    public required string EMail { get; init; }
    public string Name { get; init; }

    /// <summary>
    /// Declaring these opts the store into directory linking, activity tracking, and icons — the toolkit
    /// only writes LastSeen / DirectoryId / Icon when the entity has the property to persist them.
    /// </summary>
    public string DirectoryId { get; init; }

    public DateTime? LastSeen { get; init; }

    public string Icon { get; init; }

    /// <summary>The newest release whose notes the user has seen, or null before the first visit.</summary>
    public string LastSeenRelease { get; init; }

    /// <summary>True when the user turned off the badge for new releases.</summary>
    public bool HideReleaseBadge { get; init; }
}
