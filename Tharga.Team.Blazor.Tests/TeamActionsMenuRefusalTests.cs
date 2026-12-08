using System.Security.Claims;
using Blazored.LocalStorage;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Radzen;
using Radzen.Blazor;
using Tharga.Blazor.Framework.Buttons;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// A team action the service refuses is shown as an error notification and the menu stays usable, instead of the
/// exception leaving the click handler for the host's error boundary (Tharga/Team#629).
/// </summary>
public class TeamActionsMenuRefusalTests : BunitContext
{
    private const string Acme = "acme";
    private const string Ada = "u1";
    private const string Bob = "u2";
    private const string Refusal = "This team may hand ownership on once a month.";
    private const string TranslatedPrompt = "Ny ägare för {0}:";

    private sealed record Member : ITeamMember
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

    /// <summary>A host's translation of the transfer prompt, and English for everything else.</summary>
    private sealed class TranslatingTextProvider : IThargaTextProvider
    {
        public Task<string> GetAsync(TextKey key)
            => Task.FromResult(key.Key == TeamComponentText.TransferOwnershipPrompt.Key ? TranslatedPrompt : key.Default);
    }

    private static async IAsyncEnumerable<T> Stream<T>(IEnumerable<T> items)
    {
        foreach (var item in items) yield return item;
        await Task.CompletedTask;
    }

    /// <summary>Ada owns Acme, Bob is a user in it.</summary>
    private static Team AcmeTeam() => new()
    {
        Key = Acme, Name = "Acme",
        Members =
        [
            new Member { Key = Ada, AccessLevel = AccessLevel.Owner },
            new Member { Key = Bob, AccessLevel = AccessLevel.User }
        ]
    };

    private readonly Mock<ITeamManagementService> _management = new();
    private readonly Mock<ITeamDirectoryService> _directory = new();
    private int _changed;

    private IRenderedComponent<RadzenDialog> Setup(string caller = Ada, IThargaTextProvider text = null)
    {
        var team = AcmeTeam();
        _directory.Setup(x => x.GetTeamsAsync<Member>()).Returns(() => Stream<ITeam<Member>>([team]));
        var state = new Mock<ITeamStateService>();
        state.Setup(x => x.GetSelectedTeamAsync()).ReturnsAsync(team);

        var users = new[]
        {
            Mock.Of<IUser>(u => u.Key == Ada && u.EMail == "ada@acme.test" && u.Name == "Ada"),
            Mock.Of<IUser>(u => u.Key == Bob && u.EMail == "bob@acme.test" && u.Name == "Bob")
        };
        var userService = new Mock<IUserService>();
        userService.Setup(x => x.GetCurrentUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(users.Single(x => x.Key == caller));
        userService.Setup(x => x.GetTeamMemberUsersAsync()).ReturnsAsync(users);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, caller),
            new(TeamClaimTypes.Scope, TeamScopes.Manage),
            new(TeamClaimTypes.Scope, TeamScopes.MemberManage)
        };

        _management.Setup(x => x.GetAccessRequestsAsync(It.IsAny<string>())).ReturnsAsync((IReadOnlyList<TeamAccessRequest>)[]);
        var requests = new Mock<ITeamAccessRequestService>();
        requests.Setup(x => x.GetMyAccessRequestsAsync()).ReturnsAsync((IReadOnlyList<TeamAccessRequestItem>)[]);

        Services.AddSingleton(_directory.Object);
        Services.AddSingleton(Mock.Of<ITeamLifecycleService>());
        Services.AddSingleton(Mock.Of<ITeamOversightService>());
        Services.AddSingleton(_management.Object);
        Services.AddSingleton(requests.Object);
        Services.AddSingleton(Mock.Of<ITeamInvitationService>());
        Services.AddSingleton(state.Object);
        Services.AddSingleton(userService.Object);
        Services.AddSingleton<AuthenticationStateProvider>(new FakeAuthState(new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"))));
        Services.AddSingleton(Options.Create(new ThargaBlazorOptions()));
        Services.AddSingleton(text ?? new DefaultThargaTextProvider());
        Services.AddSingleton(Mock.Of<IIconResolver>());
        Services.AddSingleton(Mock.Of<ILocalStorageService>());
        Services.AddLogging();
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new Microsoft.AspNetCore.Components.RendererInfo("Server", true));

        return Render<RadzenDialog>();
    }

    private IRenderedComponent<TeamMembersView<Member>> RenderView()
    {
        var view = Render<TeamMembersView<Member>>(p => p.Add(x => x.Changed, () => _changed++));
        view.WaitForAssertion(() => Assert.NotEmpty(view.FindAll("[data-team-header]")));
        return view;
    }

    /// <summary>Chooses an action from the team's menu. Not awaited by the caller until its dialog is closed, since opening a dialog waits for it to close.</summary>
    private static Task ChooseAsync(IRenderedComponent<TeamMembersView<Member>> view, TextKey action)
    {
        var menu = view.FindComponent<TeamActionsMenu<Member>>();
        var split = menu.FindComponent<RadzenSplitButton>();
        var item = menu.FindComponents<RadzenSplitButtonItem>().Single(x => x.Instance.Text == action.Default).Instance;
        return view.InvokeAsync(() => split.Instance.Click.InvokeAsync(item));
    }

    private static Task PressAsync(IRenderedComponent<RadzenDialog> dialogs, string text)
    {
        dialogs.WaitForAssertion(() => Assert.Contains(dialogs.FindAll("button"), b => b.TextContent.Trim() == text));
        return dialogs.InvokeAsync(() => dialogs.FindAll("button").Last(b => b.TextContent.Trim() == text).Click());
    }

    private NotificationMessage[] Notifications(NotificationSeverity severity)
        => [.. Services.GetRequiredService<NotificationService>().Messages.Where(x => x.Severity == severity)];

    // --- transfer ownership ---

    [Theory]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(ArgumentException))]
    public async Task ARefusedTransfer_IsShownAsAnError_AndTheMenuStays(Type refusal)
    {
        var dialogs = Setup();
        _management.Setup(x => x.TransferOwnershipAsync(Acme, Bob)).ThrowsAsync((Exception)Activator.CreateInstance(refusal, Refusal)!);
        var view = RenderView();

        var choosing = ChooseAsync(view, TeamComponentText.ActionTransferOwnership);
        await PressAsync(dialogs, TeamComponentText.Transfer.Default);
        await choosing;

        var error = Assert.Single(Notifications(NotificationSeverity.Error));
        Assert.Equal(TeamComponentText.CouldNotTransferOwnership.Default, error.Summary);
        Assert.Equal(Refusal, error.Detail);
        Assert.Empty(Notifications(NotificationSeverity.Success));
        Assert.NotEmpty(view.FindComponents<TeamActionsMenu<Member>>());
    }

    [Fact]
    public async Task ARefusedTransfer_ReadsTheTeamsAgain_SinceTheTeamMayHaveChangedMeanwhile()
    {
        var dialogs = Setup();
        _management.Setup(x => x.TransferOwnershipAsync(Acme, Bob)).ThrowsAsync(new InvalidOperationException(Refusal));
        var view = RenderView();

        var choosing = ChooseAsync(view, TeamComponentText.ActionTransferOwnership);
        await PressAsync(dialogs, TeamComponentText.Transfer.Default);
        await choosing;

        Assert.Equal(1, _changed);
    }

    [Fact]
    public async Task ASuccessfulTransfer_StillNotifiesSuccess_AndReadsTheTeamsAgain()
    {
        var dialogs = Setup();
        var view = RenderView();

        var choosing = ChooseAsync(view, TeamComponentText.ActionTransferOwnership);
        await PressAsync(dialogs, TeamComponentText.Transfer.Default);
        await choosing;

        _management.Verify(x => x.TransferOwnershipAsync(Acme, Bob), Times.Once);
        Assert.Equal(TeamComponentText.OwnershipTransferred.Default, Assert.Single(Notifications(NotificationSeverity.Success)).Summary);
        Assert.Empty(Notifications(NotificationSeverity.Error));
        Assert.Equal(1, _changed);
    }

    [Fact]
    public async Task ACancelledTransfer_CallsNothing()
    {
        var dialogs = Setup();
        var view = RenderView();

        var choosing = ChooseAsync(view, TeamComponentText.ActionTransferOwnership);
        await dialogs.InvokeAsync(() => dialogs.FindComponent<CancelButton>().FindComponent<RadzenButton>().Instance.Click.InvokeAsync(null));
        await choosing;

        _management.Verify(x => x.TransferOwnershipAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
        Assert.Equal(0, _changed);
    }

    [Fact]
    public async Task TheTransferPrompt_IsTranslatable()
    {
        var dialogs = Setup(text: new TranslatingTextProvider());
        var view = RenderView();

        var choosing = ChooseAsync(view, TeamComponentText.ActionTransferOwnership);
        dialogs.WaitForAssertion(() => Assert.Contains(string.Format(TranslatedPrompt, "Acme"), dialogs.Find(".rz-dialog-content").TextContent));
        Assert.DoesNotContain("Select the new owner", dialogs.Find(".rz-dialog-content").TextContent);
        await PressAsync(dialogs, TeamComponentText.Transfer.Default);
        await choosing;
    }

    // --- leave team ---

    [Fact]
    public async Task ARefusedLeave_IsShownAsAnError_AndTheMenuStays()
    {
        var dialogs = Setup(caller: Bob);
        _directory.Setup(x => x.LeaveTeamAsync(Acme)).ThrowsAsync(new InvalidOperationException(Refusal));
        var view = RenderView();

        var choosing = ChooseAsync(view, TeamComponentText.ActionLeaveTeam);
        await PressAsync(dialogs, TeamComponentText.ConfirmLeaveTeamAccept.Default);
        await choosing;

        var error = Assert.Single(Notifications(NotificationSeverity.Error));
        Assert.Equal(TeamComponentText.CouldNotLeaveTeam.Default, error.Summary);
        Assert.Equal(Refusal, error.Detail);
        Assert.NotEmpty(view.FindComponents<TeamActionsMenu<Member>>());
        Assert.Equal(1, _changed);
    }

    [Fact]
    public async Task ASuccessfulLeave_RaisesNoError()
    {
        var dialogs = Setup(caller: Bob);
        var view = RenderView();

        var choosing = ChooseAsync(view, TeamComponentText.ActionLeaveTeam);
        await PressAsync(dialogs, TeamComponentText.ConfirmLeaveTeamAccept.Default);
        await choosing;

        _directory.Verify(x => x.LeaveTeamAsync(Acme), Times.Once);
        Assert.Empty(Notifications(NotificationSeverity.Error));
        Assert.Equal(1, _changed);
    }

    // --- delete team ---

    [Fact]
    public async Task ARefusedDelete_IsShownAsAnError_AndTheMenuStays()
    {
        var dialogs = Setup();
        _management.Setup(x => x.DeleteTeamAsync(Acme)).ThrowsAsync(new UnauthorizedAccessException(Refusal));
        var view = RenderView();

        var choosing = ChooseAsync(view, TeamComponentText.ActionDeleteTeam);
        await PressAsync(dialogs, TeamComponentText.ConfirmDeleteTeamAccept.Default);
        await choosing;

        var error = Assert.Single(Notifications(NotificationSeverity.Error));
        Assert.Equal(TeamComponentText.CouldNotDeleteTeam.Default, error.Summary);
        Assert.Equal(Refusal, error.Detail);
        Assert.NotEmpty(view.FindComponents<TeamActionsMenu<Member>>());
        Assert.Equal(1, _changed);
    }

    [Fact]
    public async Task ASuccessfulDelete_RaisesNoError()
    {
        var dialogs = Setup();
        var view = RenderView();

        var choosing = ChooseAsync(view, TeamComponentText.ActionDeleteTeam);
        await PressAsync(dialogs, TeamComponentText.ConfirmDeleteTeamAccept.Default);
        await choosing;

        _management.Verify(x => x.DeleteTeamAsync(Acme), Times.Once);
        Assert.Empty(Notifications(NotificationSeverity.Error));
        Assert.Equal(1, _changed);
    }
}
