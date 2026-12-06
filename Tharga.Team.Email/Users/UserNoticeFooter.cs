namespace Tharga.Team.Email.Users;

/// <summary>What a notice mail carries so its recipient can turn the notice off: the footer of a mail about one notice, the link under each notice in the daily summary, and where the notice settings are.</summary>
internal static class UserNoticeFooter
{
    /// <summary>Where a user chooses their notices: the notices' own path, else the mail settings' path, else null.</summary>
    public static string SettingsPath(UserNoticeOptions notices, UserMailOptions mail)
    {
        var path = string.IsNullOrWhiteSpace(notices?.PreferencesPath) ? mail?.PreferencesPath : notices.PreferencesPath;

        return string.IsNullOrWhiteSpace(path) ? null : path.Trim();
    }
}
