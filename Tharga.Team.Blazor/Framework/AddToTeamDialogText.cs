namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// Localizable strings rendered by <c>AddToTeamDialog</c>: an operator adding an existing user to a team directly
/// (Tharga/Team#645).
/// </summary>
public static class AddToTeamDialogText
{
    /// <summary>Placeholder: the user's name.</summary>
    public static readonly TextKey Prompt = new("team.addToTeam.prompt",
        "{0} becomes a member of the team you choose straight away. No invitation or email is sent.");

    /// <summary>Placeholder: the user's name.</summary>
    public static readonly TextKey NoTeams = new("team.addToTeam.noTeams", "{0} is already a member of every team.");

    public static readonly TextKey Team = new("team.addToTeam.team", "Team");
    public static readonly TextKey AccessLevel = new("team.addToTeam.accessLevel", "Access level");
    public static readonly TextKey Roles = new("team.addToTeam.roles", "Roles");

    public static readonly TextKey Consequence = new("team.addToTeam.consequence",
        "An invitation they already have to the team becomes this membership, and its link stops working. The action is " +
        "recorded in the audit log.");

    public static readonly TextKey Ok = new("team.addToTeam.ok", "OK");

    /// <summary>Shown when the team was deleted after the list was read.</summary>
    public static readonly TextKey TeamNotFound = new("team.addToTeam.teamNotFound", "The team no longer exists.");

    public static readonly TextKey UserNotFound = new("team.addToTeam.userNotFound", "The user no longer exists.");
    public static readonly TextKey UserDisabled = new("team.addToTeam.userDisabled", "The user is disabled. Enable them first.");

    /// <summary>Placeholder: the user's name.</summary>
    public static readonly TextKey AlreadyMember = new("team.addToTeam.alreadyMember", "{0} is already a member of this team.");

    public static readonly TextKey OwnerNotAllowed = new("team.addToTeam.ownerNotAllowed",
        "Ownership cannot be given here. Add them at another level, then make them the owner from the Teams tab.");

    /// <summary>Placeholder: the reason.</summary>
    public static readonly TextKey Failed = new("team.addToTeam.failed", "The user was not added: {0}");

    /// <summary>Every key here, for the component building its <see cref="TextSet"/>.</summary>
    public static readonly TextKey[] All =
    [
        Prompt, NoTeams, Team, AccessLevel, Roles, Consequence, Ok, TeamNotFound, UserNotFound, UserDisabled, AlreadyMember,
        OwnerNotAllowed, Failed
    ];
}
