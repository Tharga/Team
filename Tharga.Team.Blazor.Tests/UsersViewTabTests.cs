using System.Reflection;
using Microsoft.AspNetCore.Components;
using Tharga.Team;
using Tharga.Team.Blazor.Features.User;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// Opening <c>UsersView</c> on a given tab and row from a link (Tharga/Team#330).
/// </summary>
public class UsersViewTabTests
{
    [Theory]
    [InlineData(UsersViewTab.Users, true, "users")]
    [InlineData(UsersViewTab.Teams, true, "teams")]
    [InlineData(UsersViewTab.Directory, true, "directory")]
    [InlineData(UsersViewTab.Teams, false, "teams")]
    [InlineData(UsersViewTab.Directory, false, "users")] // no Directory tab: fall back to Users
    public void ToName_MapsTheTab(UsersViewTab tab, bool showDirectoryTab, string expected)
    {
        Assert.Equal(expected, UsersViewTabs.ToName(tab, showDirectoryTab));
    }

    [Theory]
    [InlineData("users", UsersViewTab.Users)]
    [InlineData("teams", UsersViewTab.Teams)]
    [InlineData("directory", UsersViewTab.Directory)]
    [InlineData(null, UsersViewTab.Users)]
    public void FromName_MapsTheName(string name, UsersViewTab expected)
    {
        Assert.Equal(expected, UsersViewTabs.FromName(name));
    }

    [Theory]
    [InlineData("SelectedTab", typeof(UsersViewTab))]
    [InlineData("SelectedTabChanged", typeof(EventCallback<UsersViewTab>))]
    [InlineData("FocusTeamKey", typeof(string))]
    [InlineData("FocusUserKey", typeof(string))]
    public void UsersView_ExposesTheLinkParameters(string name, Type type)
    {
        var view = typeof(UsersView<>).MakeGenericType(typeof(FakeMember));
        var prop = view.GetProperty(name);

        Assert.NotNull(prop);
        Assert.Equal(type, prop.PropertyType);
        Assert.NotNull(prop.GetCustomAttribute<ParameterAttribute>());
    }

    [Fact]
    public void UsersView_OpensOnUsers_ByDefault()
    {
        var view = Activator.CreateInstance(typeof(UsersView<>).MakeGenericType(typeof(FakeMember)));

        Assert.Equal(UsersViewTab.Users, view.GetType().GetProperty("SelectedTab").GetValue(view));
    }

    private sealed record FakeMember(string Key) : ITeamMember
    {
        public string Name { get; init; }
        public AccessLevel? AccessLevel => Tharga.Team.AccessLevel.Viewer;
        public string[] TenantRoles => [];
        public string[] ScopeOverrides => [];
        public Invitation Invitation => null;
        public DateTime? LastSeen => null;
        public MembershipState? State => MembershipState.Member;
    }
}
