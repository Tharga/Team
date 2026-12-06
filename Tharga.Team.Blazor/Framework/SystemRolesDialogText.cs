namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// Localizable strings rendered by <c>SystemRolesDialog</c>: assigning and revoking a user's system roles from the users list
/// (Tharga/Team#607).
/// </summary>
public static class SystemRolesDialogText
{
    public static readonly TextKey Help = new("team.systemRoles.help",
        "A system role gives its holder what the application defines for it, in every team. A role the user has from their sign-in is not shown here and stays whatever you choose.");

    /// <summary>Shown when the application defines no system roles.</summary>
    public static readonly TextKey NoRoles = new("team.systemRoles.noRoles", "The application defines no system roles to assign.");

    /// <summary><c>{0}</c> is the system scopes the role grants, comma-separated.</summary>
    public static readonly TextKey Grants = new("team.systemRoles.grants", "Grants {0}");

    public static readonly TextKey GrantsNothing = new("team.systemRoles.grantsNothing", "Grants no system scopes");

    public static readonly TextKey Consent = new("team.systemRoles.consent", "Teams can give this role access to their data.");

    /// <summary><c>{0}</c> is what the caller lacks: scopes, or the role itself.</summary>
    public static readonly TextKey CannotAssign = new("team.systemRoles.cannotAssign", "You cannot change this role: it grants what you do not hold yourself ({0}).");

    /// <summary>Stands in the list of what the caller lacks for a role teams consent to; <c>{0}</c> is the role.</summary>
    public static readonly TextKey TheRoleItself = new("team.systemRoles.theRoleItself", "the role {0}");

    /// <summary>Beside a role assigned earlier that the application no longer defines; it grants nothing and can only be removed.</summary>
    public static readonly TextKey NoLongerDefined = new("team.systemRoles.noLongerDefined", "No longer defined; it grants nothing.");

    /// <summary><c>{0}</c> is the error.</summary>
    public static readonly TextKey Failed = new("team.systemRoles.failed", "The roles could not all be changed: {0}");

    public static readonly TextKey Ok = new("team.systemRoles.ok", "OK");

    public static readonly TextKey[] All =
    [
        Help, NoRoles, Grants, GrantsNothing, Consent, CannotAssign, TheRoleItself, NoLongerDefined, Failed, Ok
    ];
}
