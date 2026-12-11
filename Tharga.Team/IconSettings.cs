namespace Tharga.Team;

/// <summary>
/// Runtime-adjustable icon display/behavior settings. Registered as a singleton, so a host can configure
/// initial values at startup (via the platform options) and change them live. Distinct from
/// <see cref="IconOptions"/>, which holds the upload limits.
/// </summary>
public class IconSettings
{
    /// <summary>Whether the built-in Gravatar fallback is used for users without an uploaded icon.</summary>
    public bool GravatarEnabled { get; set; } = true;

    /// <summary>
    /// Gravatar default-image style used when the email has no Gravatar account — one of
    /// <see cref="GravatarStyles.All"/>. Null or blank resolves to <see cref="GravatarStyles.Default"/>.
    /// </summary>
    public string GravatarStyle { get; set; } = GravatarStyles.Default;

    /// <summary>
    /// A generic default image URL shown for users with no uploaded icon (used after Gravatar, or instead
    /// of it when <see cref="GravatarEnabled"/> is false). Null falls back to initials.
    /// </summary>
    public string DefaultUserIconUrl { get; set; }

    /// <summary>Whether users may upload their own icon (the profile "Change picture" action).</summary>
    public bool AllowUserUpload { get; set; } = true;

    /// <summary>Whether administrators (holders of <c>users:manage</c>) may upload an icon for a user.</summary>
    public bool AllowAdminUpload { get; set; } = true;

    /// <summary>
    /// Whether each team may choose for itself whether Gravatar is used, and in which style (<see cref="TeamIconSettings"/>).
    /// Off by default, so every avatar follows <see cref="GravatarEnabled"/> and <see cref="GravatarStyle"/>, whatever a team saved.
    /// </summary>
    /// <remarks>
    /// <b>Set in startup code only.</b> Unlike the other settings it is not stored and not offered on <c>IconSettingsView</c>:
    /// Gravatar receives a hash of each user's e-mail address, so letting teams turn it on is a decision for the host's
    /// privacy terms, made with a release rather than at runtime.
    /// <para>
    /// With it on, an avatar shown for a team follows that team's choice where it made one, and these values otherwise.
    /// An avatar shown for no team, such as in a list across teams, always follows these values.
    /// </para>
    /// </remarks>
    public bool AllowTeamOverride { get; set; }
}
