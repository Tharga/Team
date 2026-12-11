namespace Tharga.Team.Blazor.Framework;

/// <summary>Localizable strings rendered by <c>TeamIconSettingsView</c>, a team's own Gravatar choice.</summary>
public static class TeamIconSettingsViewText
{
    public static readonly TextKey Title = new("team.teamIconSettings.title", "Gravatar for this team");

    public static readonly TextKey Description = new(
        "team.teamIconSettings.description",
        "Whether the pictures of this team's members come from Gravatar when they have not uploaded one, and in which style. It applies in this team's member list and to each member's own picture while this team is selected.");

    public static readonly TextKey Gravatar = new("team.teamIconSettings.gravatar", "Gravatar");

    /// <summary>The choice that follows the site's setting; the site's current value is shown after it.</summary>
    public static readonly TextKey FollowSite = new("team.teamIconSettings.followSite", "As the site");

    public static readonly TextKey On = new("team.teamIconSettings.on", "On");

    public static readonly TextKey Off = new("team.teamIconSettings.off", "Off");

    /// <summary>What turning Gravatar on shares, so the person choosing knows.</summary>
    public static readonly TextKey PrivacyNote = new(
        "team.teamIconSettings.privacyNote",
        "With Gravatar on, a hash of each member's e-mail address is sent to Gravatar whenever their picture is shown.");

    public static readonly TextKey Style = new("team.teamIconSettings.style", "Gravatar style");

    public static readonly TextKey Save = new("team.teamIconSettings.save", "Save");

    public static readonly TextKey Saved = new("team.teamIconSettings.saved", "The team's Gravatar setting is saved.");

    public static readonly TextKey Failed = new("team.teamIconSettings.failed", "Could not save the team's Gravatar setting.");

    /// <summary>Shown instead of the form to a reader without team:manage on the team.</summary>
    public static readonly TextKey NotPermitted = new(
        "team.teamIconSettings.notPermitted",
        "You need permission to manage this team to change its Gravatar setting.");

    public static readonly TextKey SelectTeam = new("team.teamIconSettings.selectTeam", "Select a team to choose its Gravatar setting.");

    /// <summary>Every key here, for the component building its <see cref="TextSet"/>.</summary>
    public static readonly TextKey[] All =
    [
        Title, Description, Gravatar, FollowSite, On, Off, PrivacyNote, Style, Save, Saved, Failed, NotPermitted, SelectTeam
    ];
}
