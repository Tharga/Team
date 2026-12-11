namespace Tharga.Team;

/// <summary>
/// Reading and changing a team's own Gravatar choice (<see cref="TeamIconSettings"/>). Every member requires the team scope
/// <c>team:manage</c> on the team named first.
/// </summary>
/// <remarks>
/// <b>Gated</b>: registered behind the scope proxy as a team service, so holding <c>team:manage</c> for one team does not
/// reach another's choice. A change is audited with the values saved, against the team.
/// <para>
/// <c>team:manage</c> rather than a scope of its own: like renaming the team or setting its icon, this is reversible
/// presentation config for the team.
/// </para>
/// </remarks>
public interface ITeamIconSettingsService
{
    /// <summary>The team's stored choice; <see cref="TeamIconSettings.None"/> when it never made one.</summary>
    [RequireScope(TeamScopes.Manage)]
    Task<TeamIconSettings> GetAsync(string teamKey);

    /// <summary>
    /// Store the team's choice and apply it on this instance at once. Other instances read it again within
    /// <c>IconSettingsRefreshInterval</c>. Saving <see cref="TeamIconSettings.None"/> returns the team to the host's settings.
    /// </summary>
    /// <exception cref="InvalidOperationException">The host does not let teams choose (<see cref="IconSettings.AllowTeamOverride"/> is off).</exception>
    /// <exception cref="ArgumentException">The style is not one of <see cref="GravatarStyles.All"/>.</exception>
    [RequireScope(TeamScopes.Manage)]
    Task SaveAsync(string teamKey, TeamIconSettings settings);
}
