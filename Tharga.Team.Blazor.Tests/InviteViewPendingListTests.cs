using Blazored.LocalStorage;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Radzen;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// With no link presented, <c>TeamInviteView</c> lists the invitations sent to the signed-in user's verified address,
/// to be answered right there (Tharga/Team#642).
/// </summary>
public class InviteViewPendingListTests : BunitContext
{
    private const string UserKey = "alice-key";

    private sealed record TestMember : ITeamMember
    {
        public string Key { get; init; }
        public string Name { get; init; }
        public Invitation Invitation { get; init; }
        public DateTime? LastSeen { get; init; }
        public MembershipState? State { get; init; }
        public AccessLevel? AccessLevel { get; init; }
        public string[] TenantRoles { get; init; }
        public string[] ScopeOverrides { get; init; }
    }

    private readonly Mock<ITeamInvitationService> _invitations = new();
    private readonly Mock<ITeamManagementService> _management = new();
    private readonly Mock<ITeamStateService> _state = new();

    private static TeamInvitation Pending(string teamKey, string teamName, InvitationStatus status = InvitationStatus.Open)
        => new(teamKey, teamName, "alice@example.com", false) { InviteKey = $"{teamKey}-code", Status = status };

    [Fact]
    public void EachPendingInvitation_IsListed_WithItsOwnAnswer()
    {
        var view = Render(showEmptyMessage: false, Pending("alpha", "Alpha"), Pending("beta", "Beta"));

        Assert.Contains(string.Format(TeamInviteViewText.Invitation.Default, "Alpha"), Text(view));
        Assert.Contains(string.Format(TeamInviteViewText.Invitation.Default, "Beta"), Text(view));
        Assert.Equal(4, view.FindAll("button").Count);
    }

    [Fact]
    public void AnExpiredInvitation_IsListedAsExpired_WithNoAnswer()
    {
        var view = Render(showEmptyMessage: true, Pending("alpha", "Alpha", InvitationStatus.Expired));

        Assert.Contains(string.Format(TeamInviteViewText.Expired.Default, "Alpha"), Text(view));
        Assert.DoesNotContain(TeamInviteViewText.NoInvitations.Default, Text(view));
        Assert.Empty(view.FindAll("button"));
    }

    [Fact]
    public void NothingPending_OnAnInvitesPage_SaysThereIsNothingWaiting()
    {
        var view = Render(showEmptyMessage: true);

        Assert.Contains(TeamInviteViewText.NoInvitations.Default, Text(view));
        Assert.Empty(view.FindAll("button"));
    }

    [Fact]
    public void Accepting_AnswersThatInvitation_SelectsItsTeam_AndLeaves()
    {
        var team = new Mock<ITeam>();
        team.SetupGet(x => x.Key).Returns("beta");
        _management.Setup(x => x.GetTeamByKeyAsync("beta")).ReturnsAsync(team.Object);
        var view = Render(showEmptyMessage: true, Pending("alpha", "Alpha"), Pending("beta", "Beta"));
        var navigation = (BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        var before = navigation.History.Count;

        view.FindAll("button")[2].Click();

        view.WaitForState(() => navigation.History.Count > before);
        _management.Verify(x => x.SetInvitationResponseAsync("beta", UserKey, "beta-code", true), Times.Once);
        _management.Verify(x => x.SetInvitationResponseAsync("alpha", It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()), Times.Never);
        _state.Verify(x => x.SetSelectedTeamAsync(It.Is<ITeam>(t => t.Key == "beta"), false), Times.Once);
    }

    [Fact]
    public void Declining_AnswersThatInvitation_AndTakesItOffTheList()
    {
        var view = Render(showEmptyMessage: true, Pending("alpha", "Alpha"), Pending("beta", "Beta"));
        var navigation = (BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        var before = navigation.History.Count;

        view.FindAll("button")[1].Click();

        view.WaitForAssertion(() => Assert.DoesNotContain(string.Format(TeamInviteViewText.Invitation.Default, "Alpha"), Text(view)));
        _management.Verify(x => x.SetInvitationResponseAsync("alpha", UserKey, "alpha-code", false), Times.Once);
        Assert.Contains(string.Format(TeamInviteViewText.Invitation.Default, "Beta"), Text(view));
        Assert.Equal(before, navigation.History.Count);
    }

    [Fact]
    public void DecliningTheLast_LeavesTheEmptyMessage()
    {
        var view = Render(showEmptyMessage: true, Pending("alpha", "Alpha"));

        view.FindAll("button")[1].Click();

        view.WaitForAssertion(() => Assert.Contains(TeamInviteViewText.NoInvitations.Default, Text(view)));
    }

    /// <summary>A link names one invitation, and the visitor came for that one.</summary>
    [Fact]
    public void APresentedLink_IsAnsweredInsteadOfTheList()
    {
        _invitations.Setup(x => x.GetInvitationAsync("a-code")).ReturnsAsync(Pending("alpha", "Alpha"));

        var view = Render(showEmptyMessage: true, code: "a-code", pending: [Pending("beta", "Beta")]);

        Assert.Contains(string.Format(TeamInviteViewText.Invitation.Default, "Alpha"), Text(view));
        Assert.DoesNotContain(string.Format(TeamInviteViewText.Invitation.Default, "Beta"), Text(view));
        _invitations.Verify(x => x.GetInvitationsForCurrentUserAsync(), Times.Never);
    }

    private static string Text(IRenderedComponent<TeamInviteView<TestMember>> view) => System.Net.WebUtility.HtmlDecode(view.Markup);

    private IRenderedComponent<TeamInviteView<TestMember>> Render(bool showEmptyMessage, params TeamInvitation[] pending)
        => Render(showEmptyMessage, code: null, pending);

    private IRenderedComponent<TeamInviteView<TestMember>> Render(bool showEmptyMessage, string code, TeamInvitation[] pending)
    {
        _invitations.Setup(x => x.GetInvitationsForCurrentUserAsync()).ReturnsAsync(pending);
        _management.Setup(x => x.SetInvitationResponseAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>())).Returns(Task.CompletedTask);

        var user = new Mock<IUser>();
        user.SetupGet(x => x.Key).Returns(UserKey);
        var users = new Mock<IUserService>();
        users.Setup(x => x.GetCurrentUserAsync(null)).ReturnsAsync(user.Object);

        Services.AddSingleton(_invitations.Object);
        Services.AddSingleton(_management.Object);
        Services.AddSingleton(_state.Object);
        Services.AddSingleton(users.Object);
        Services.AddSingleton(Mock.Of<ILocalStorageService>());
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddSingleton<IOptions<ThargaBlazorOptions>>(Options.Create(new ThargaBlazorOptions()));
        Services.AddRadzenComponents();

        JSInterop.Mode = JSRuntimeMode.Loose;
        this.AddAuthorization().SetAuthorized("alice");

        var navigation = (BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo(code == null ? "http://localhost/invitation" : $"http://localhost/invitation?{Constants.TeamInviteToken}={code}");

        return Render<TeamInviteView<TestMember>>(p => p.Add(x => x.ShowEmptyMessage, showEmptyMessage));
    }
}
