using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Radzen;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The badge a host places in its header: how many invitations the signed-in user can answer, linking to where they
/// answer them (Tharga/Team#642).
/// </summary>
public class PendingInvitationsBadgeTests : BunitContext
{
    private readonly Mock<ITeamInvitationService> _invitations = new();

    private static TeamInvitation Pending(string teamKey, InvitationStatus status = InvitationStatus.Open)
        => new(teamKey, teamKey, "alice@example.com", false) { InviteKey = $"{teamKey}-code", Status = status };

    [Fact]
    public void NothingToAnswer_RendersNothing()
    {
        var badge = Render(invitePath: null, Pending("alpha", InvitationStatus.Expired));

        Assert.Empty(badge.Markup.Trim());
    }

    [Fact]
    public void OpenInvitations_AreCounted_LeavingExpiredOnesOut()
    {
        var badge = Render(invitePath: null, Pending("alpha"), Pending("beta"), Pending("gamma", InvitationStatus.Expired));

        Assert.Equal("2", badge.Find(".rz-badge").TextContent.Trim());
        Assert.Equal(string.Format(PendingInvitationsBadgeText.Many.Default, 2), badge.Find("a").GetAttribute("title"));
    }

    [Fact]
    public void OneInvitation_IsWordedForOne()
    {
        var badge = Render(invitePath: null, Pending("alpha"));

        Assert.Equal(PendingInvitationsBadgeText.One.Default, badge.Find("a").GetAttribute("title"));
    }

    [Theory]
    [InlineData(null, "http://localhost/team")]
    [InlineData("/invitations/", "http://localhost/invitations")]
    public void TheBadge_LinksToTheInvitePath(string invitePath, string expected)
    {
        var badge = Render(invitePath, Pending("alpha"));

        Assert.Equal(expected, badge.Find("a").GetAttribute("href"));
    }

    [Fact]
    public async Task Refreshing_ReadsTheInvitationsAgain()
    {
        var badge = Render(invitePath: null);
        _invitations.Setup(x => x.GetInvitationsForCurrentUserAsync()).ReturnsAsync([Pending("alpha")]);

        await badge.InvokeAsync(() => badge.Instance.RefreshAsync());

        badge.WaitForAssertion(() => Assert.Equal("1", badge.Find(".rz-badge").TextContent.Trim()));
    }

    private IRenderedComponent<PendingInvitationsBadge> Render(string invitePath, params TeamInvitation[] pending)
    {
        _invitations.Setup(x => x.GetInvitationsForCurrentUserAsync()).ReturnsAsync(pending);

        Services.AddSingleton(_invitations.Object);
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddSingleton<IOptions<ThargaBlazorOptions>>(Options.Create(new ThargaBlazorOptions { InvitePath = invitePath }));
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;

        return Render<PendingInvitationsBadge>();
    }
}
