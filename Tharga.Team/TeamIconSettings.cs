namespace Tharga.Team;

/// <summary>
/// A team's own choice of whether its members' avatars come from Gravatar, and in which style. A value left null follows
/// the host's <see cref="IconSettings"/>.
/// </summary>
/// <remarks>
/// It applies only while the host has <see cref="IconSettings.AllowTeamOverride"/> on, and only to avatars shown for that
/// team (<see cref="IconSubject.TeamKey"/>). An uploaded picture still wins over Gravatar, as it does with the host setting.
/// </remarks>
public sealed record TeamIconSettings
{
    /// <summary>No choice made: everything follows the host's settings.</summary>
    public static TeamIconSettings None { get; } = new();

    /// <summary>Whether Gravatar is used for the team's members, or null for the host's <see cref="IconSettings.GravatarEnabled"/>.</summary>
    public bool? GravatarEnabled { get; init; }

    /// <summary>
    /// One of <see cref="GravatarStyles.All"/>, or null for the host's <see cref="IconSettings.GravatarStyle"/>.
    /// </summary>
    public string GravatarStyle { get; init; }

    /// <summary>True when the team chose anything, rather than following the host in everything.</summary>
    public bool IsSet => GravatarEnabled != null || !string.IsNullOrWhiteSpace(GravatarStyle);
}
