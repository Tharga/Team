using System.Security.Claims;
using Blazored.LocalStorage;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Radzen;
using Radzen.Blazor;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// An invitation's link is all it takes to join with what the invitation gives, so the page hands one on only to a caller who
/// holds as much themselves, and after an invitation only the link that was just made (Tharga/Team#673).
/// </summary>
public class InvitationLinkReachTests : BunitContext
{
    private const string Acme = "acme";
    private const string Ada = "u1";
    private const string Boss = "boss@acme.test";
    private const string Helper = "helper@acme.test";
    private const string SharedName = "Kim";
    private const string RecordRead = "record:read";

    public sealed record Member : ITeamMember
    {
        public string Key { get; init; }
        public string Name { get; init; }
        public Invitation Invitation { get; init; }
        public DateTime? LastSeen { get; init; }
        public MembershipState? State { get; init; } = MembershipState.Member;
        public AccessLevel? AccessLevel { get; init; }
        public string[] TenantRoles { get; init; } = [];
        public string[] ScopeOverrides { get; init; } = [];
    }

    private sealed record Team : ITeam<Member>
    {
        public string Key { get; init; }
        public string Name { get; init; }
        public string Icon { get; init; }
        public Member[] Members { get; init; } = [];
    }

    private sealed class FakeAuthState(ClaimsPrincipal principal) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(principal));
    }

    private static async IAsyncEnumerable<T> Stream<T>(IEnumerable<T> items)
    {
        foreach (var item in items) yield return item;
        await Task.CompletedTask;
    }

    private static Member Invited(string email, AccessLevel level, params string[] overrides) => new()
    {
        Key = $"invited-{email}", Name = SharedName, AccessLevel = level, State = MembershipState.Invited, ScopeOverrides = overrides,
        Invitation = new Invitation { EMail = email, InviteKey = CodeOf(email), InviteTime = DateTime.UtcNow }
    };

    private static string CodeOf(string email) => $"code-{email?.Split('@')[0]}";

    private readonly List<TeamInviteMail> _sent = [];

    private IRenderedComponent<RadzenDialog> Setup(AccessLevel caller, params Member[] members)
    {
        var team = new Team { Key = Acme, Name = "Acme", Members = members };
        var directory = new Mock<ITeamDirectoryService>();
        directory.Setup(x => x.GetTeamsAsync<Member>()).Returns(() => Stream<ITeam<Member>>([team]));
        var state = new Mock<ITeamStateService>();
        state.Setup(x => x.GetSelectedTeamAsync()).ReturnsAsync(team);
        var userService = new Mock<IUserService>();
        userService.Setup(x => x.GetCurrentUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(Mock.Of<IUser>(u => u.Key == Ada));
        userService.Setup(x => x.GetTeamMemberUsersAsync()).ReturnsAsync([]);
        var management = new Mock<ITeamManagementService>();
        management.Setup(x => x.GetAccessRequestsAsync(It.IsAny<string>())).ReturnsAsync((IReadOnlyList<TeamAccessRequest>)[]);
        management.Setup(x => x.GetTeamAsync<Member>(Acme)).ReturnsAsync(team);
        var requests = new Mock<ITeamAccessRequestService>();
        requests.Setup(x => x.GetMyAccessRequestsAsync()).ReturnsAsync((IReadOnlyList<TeamAccessRequestItem>)[]);
        var mail = new Mock<ITeamEmailSender>();
        mail.Setup(x => x.SendInviteAsync(It.IsAny<TeamInviteMail>())).Callback<TeamInviteMail>(_sent.Add).Returns(Task.CompletedTask);

        var scopes = new ScopeRegistry();
        scopes.Register(RecordRead, AccessLevel.Viewer);
        scopes.Register(TeamScopes.MemberManage, AccessLevel.Administrator);

        var principal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, Ada), new Claim(TeamClaimTypes.TeamKey, Acme),
            new Claim(TeamClaimTypes.AccessLevel, caller.ToString()), new Claim(TeamClaimTypes.Scope, TeamScopes.MemberManage)
        ], "Test"));

        Services.AddSingleton<IScopeRegistry>(scopes);
        Services.AddSingleton(directory.Object);
        Services.AddSingleton(Mock.Of<ITeamLifecycleService>());
        Services.AddSingleton(Mock.Of<ITeamOversightService>());
        Services.AddSingleton(management.Object);
        Services.AddSingleton(requests.Object);
        Services.AddSingleton(Mock.Of<ITeamInvitationService>());
        Services.AddSingleton(state.Object);
        Services.AddSingleton(userService.Object);
        Services.AddSingleton(mail.Object);
        Services.AddSingleton<AuthenticationStateProvider>(new FakeAuthState(principal));
        Services.AddSingleton(Options.Create(new ThargaBlazorOptions()));
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddSingleton(Mock.Of<IIconResolver>());
        Services.AddSingleton(Mock.Of<ILocalStorageService>());
        Services.AddLogging();
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("Server", true));

        return Render<RadzenDialog>();
    }

    private IRenderedComponent<TeamMembersView<Member>> RenderView(int members)
    {
        var view = Render<TeamMembersView<Member>>();
        view.WaitForAssertion(() => Assert.Equal(members, view.FindAll("tbody tr").Count));
        return view;
    }

    private static int CopyActions(IRenderedComponent<TeamMembersView<Member>> view)
        => view.FindComponents<RadzenSplitButton>().Count(x => x.Instance.Text == TeamComponentText.ActionCopyInviteLink.Default);

    [Theory]
    [InlineData(AccessLevel.Administrator, AccessLevel.Administrator, true)]
    [InlineData(AccessLevel.Custom, AccessLevel.Administrator, false)]
    [InlineData(AccessLevel.Custom, AccessLevel.Viewer, false)]
    [InlineData(AccessLevel.Custom, AccessLevel.Custom, true)]
    public void TheLink_IsOffered_OnlyWithinWhatTheCallerHolds(AccessLevel caller, AccessLevel invited, bool offered)
    {
        Setup(caller, Invited(Boss, invited));

        Assert.Equal(offered ? 1 : 0, CopyActions(RenderView(1)));
    }

    [Fact]
    public void TheLink_IsNotOffered_WhenAScopeOfTheInvitationIsBeyondTheCaller()
    {
        Setup(AccessLevel.Custom, Invited(Boss, AccessLevel.Custom, RecordRead));

        Assert.Equal(0, CopyActions(RenderView(1)));
    }

    private static Member WithoutCode(Member member) => member with { Invitation = member.Invitation with { InviteKey = null } };

    /// <summary>The read leaves the code out for a caller it does not know to be allowed it, and a link made without one opens nothing.</summary>
    [Fact]
    public void TheLink_IsNotOffered_WhenTheCodeWasLeftOut()
    {
        Setup(AccessLevel.Administrator, WithoutCode(Invited(Helper, AccessLevel.Custom)));

        Assert.Equal(0, CopyActions(RenderView(1)));
    }

    [Fact]
    public async Task AfterAnInvitation_NoLinkIsSent_WhenTheCodeWasLeftOut()
    {
        var dialogs = Setup(AccessLevel.Administrator, WithoutCode(Invited(Helper, AccessLevel.Custom)));

        await InviteAsync(dialogs, 1, Helper);

        Assert.Empty(_sent);
    }

    private async Task InviteAsync(IRenderedComponent<RadzenDialog> dialogs, int members, string email)
    {
        var view = RenderView(members);
        var invite = view.FindComponent<TeamActionsMenu<Member>>().FindComponents<RadzenButton>().Single(x => x.Instance.Text == TeamComponentText.ActionInviteUser.Default);
        var choosing = view.InvokeAsync(() => invite.Instance.Click.InvokeAsync(null));
        dialogs.WaitForAssertion(() => Assert.NotEmpty(dialogs.FindComponents<InviteUserDialog>()));

        await dialogs.InvokeAsync(() => Services.GetRequiredService<DialogService>()
            .Close(new InviteUserDialog.InviteResult { Success = true, Email = email, Name = SharedName }));
        await choosing;
    }

    /// <summary>It was looked up by name, so inviting somebody under the name of a pending Administrator mailed the Administrator's link.</summary>
    [Theory]
    [InlineData(AccessLevel.Administrator)]
    [InlineData(AccessLevel.Custom)]
    public async Task AfterAnInvitation_TheLinkSent_IsTheOneForThatAddress_NotForItsName(AccessLevel caller)
    {
        var dialogs = Setup(caller, Invited(Boss, AccessLevel.Administrator), Invited(Helper, AccessLevel.Custom));

        await InviteAsync(dialogs, 2, Helper);

        var sent = Assert.Single(_sent);
        Assert.Equal(Helper, sent.RecipientEmail);
        Assert.Contains(CodeOf(Helper), sent.InviteLink);
    }

    [Fact]
    public async Task AfterAnInvitation_ALinkBeyondTheCaller_IsNotSent()
    {
        var dialogs = Setup(AccessLevel.Custom, Invited(Boss, AccessLevel.Administrator));

        await InviteAsync(dialogs, 1, Boss);

        Assert.Empty(_sent);
    }
}
