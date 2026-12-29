namespace Tharga.Team.Blazor.Features.User;

/// <summary>The tabs of <see cref="UsersView{TMember}"/>, for opening the view on one from a link.</summary>
public enum UsersViewTab
{
    Users,
    Teams,

    /// <summary>
    /// Users found in the directory only. Shown only to a caller with <c>users:manage</c> when a user
    /// directory is configured; asking for it otherwise opens <see cref="Users"/>.
    /// </summary>
    Directory
}

/// <summary>Maps <see cref="UsersViewTab"/> to what the tab is called in the address, given whether the Directory tab is shown.</summary>
internal static class UsersViewTabs
{
    internal const string UsersName = "users";
    internal const string TeamsName = "teams";
    internal const string DirectoryName = "directory";

    internal static string ToName(UsersViewTab tab, bool showDirectoryTab) => tab switch
    {
        UsersViewTab.Teams => TeamsName,
        UsersViewTab.Directory when showDirectoryTab => DirectoryName,
        _ => UsersName
    };

    internal static UsersViewTab FromName(string name) => name switch
    {
        TeamsName => UsersViewTab.Teams,
        DirectoryName => UsersViewTab.Directory,
        _ => UsersViewTab.Users
    };
}
