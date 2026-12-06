using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Radzen;
using Radzen.Blazor;
using Tharga.Team.Blazor.Features.User;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// Assigning and revoking a user's system roles from the users list (Tharga/Team#607): every defined role with what it grants, the ones the
/// caller may not change shown disabled with the reason, and the changes made when OK is pressed.
/// </summary>
public class SystemRolesDialogRenderTests : BunitContext
{
    private const string UserKey = "user-1";

    private readonly Mock<ISystemRoleAssignmentService> _service = new();
    private Task<object> _result;

    private static AssignableSystemRole Role(string name, string[] scopes, bool consent = false, string[] missing = null, bool missingRole = false) => new()
    {
        Name = name,
        Scopes = scopes,
        Consent = consent,
        MissingScopes = missing ?? [],
        MissingConsentRole = missingRole
    };

    private IRenderedComponent<SystemRolesDialog> RenderDialog(string[] assigned, params AssignableSystemRole[] roles)
    {
        _service.Setup(x => x.GetAssignableRolesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(roles);
        _service.Setup(x => x.AssignAsync(UserKey, It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _service.Setup(x => x.RevokeAsync(UserKey, It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        Services.AddSingleton(_service.Object);
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;

        // Opened as the users list opens it, so what it closes with is what the list receives.
        var dialogs = Render<RadzenDialog>();
        var service = Services.GetRequiredService<DialogService>();
        _result = dialogs.InvokeAsync(async () => (object)await service.OpenAsync<SystemRolesDialog>("System roles",
            new Dictionary<string, object> { { nameof(SystemRolesDialog.UserKey), UserKey }, { nameof(SystemRolesDialog.Assigned), assigned } }));

        dialogs.WaitForAssertion(() => Assert.Single(dialogs.FindComponents<SystemRolesDialog>()));
        return dialogs.FindComponent<SystemRolesDialog>();
    }

    private static Task TickAsync(IRenderedComponent<SystemRolesDialog> view, string role, bool on)
    {
        var box = view.FindComponents<RadzenCheckBox<bool>>().Single(x => x.Instance.Name == SystemRolesDialog.BoxName(role));
        return view.InvokeAsync(() => box.Instance.ValueChanged.InvokeAsync(on));
    }

    private static Task OkAsync(IRenderedComponent<SystemRolesDialog> view)
        => view.InvokeAsync(() => view.FindComponents<RadzenButton>().Single(x => x.Instance.Text == SystemRolesDialogText.Ok.Default).Instance.Click.InvokeAsync(null));

    private static bool Disabled(IRenderedComponent<SystemRolesDialog> view, string role)
        => view.FindComponents<RadzenCheckBox<bool>>().Single(x => x.Instance.Name == SystemRolesDialog.BoxName(role)).Instance.Disabled;

    [Fact]
    public void EveryDefinedRole_IsListed_WithWhatItGrants()
    {
        var view = RenderDialog([], Role("Developer", ["system:a", "system:b"], consent: true), Role("Observer", []));

        var developer = view.Find("[data-role='Developer']");
        Assert.Contains("Grants system:a, system:b", developer.TextContent);
        Assert.NotNull(developer.QuerySelector("[data-role-consent]"));
        Assert.Contains("Grants no system scopes", view.Find("[data-role='Observer']").TextContent);
    }

    [Fact]
    public void ARoleTheCallerMayNotChange_IsDisabled_AndSaysWhatTheyLack()
    {
        var view = RenderDialog([], Role("Developer", ["system:a", "system:b"], consent: true, missing: ["system:b"], missingRole: true), Role("Support", ["system:a"]));

        Assert.True(Disabled(view, "Developer"));
        Assert.False(Disabled(view, "Support"));
        Assert.Contains("(system:b, the role Developer)", view.Find("[data-role='Developer'] [data-role-cannot]").TextContent);
        Assert.Empty(view.FindAll("[data-role='Support'] [data-role-cannot]"));
    }

    [Fact]
    public async Task OK_AssignsWhatWasTicked_AndRevokesWhatWasUnticked_ThenClosesWithTheRolesNowHeld()
    {
        var view = RenderDialog(["Support"], Role("Developer", ["system:a"]), Role("Support", ["system:c"]));

        await TickAsync(view, "Developer", true);
        await TickAsync(view, "Support", false);
        await OkAsync(view);

        _service.Verify(x => x.AssignAsync(UserKey, "Developer", It.IsAny<CancellationToken>()), Times.Once);
        _service.Verify(x => x.RevokeAsync(UserKey, "Support", It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(["Developer"], Assert.IsType<string[]>(await _result));
    }

    [Fact]
    public async Task OK_WithNothingChanged_ChangesNothing()
    {
        var view = RenderDialog(["Support"], Role("Support", ["system:c"]));

        await OkAsync(view);

        _service.Verify(x => x.AssignAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _service.Verify(x => x.RevokeAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        Assert.Null(await _result);
    }

    [Fact]
    public async Task ARefusal_IsShown_AndTheDialogStaysOpen()
    {
        var view = RenderDialog([], Role("Support", ["system:c"]));
        _service.Setup(x => x.AssignAsync(UserKey, "Support", It.IsAny<CancellationToken>())).ThrowsAsync(new UnauthorizedAccessException("not yours to give"));

        await TickAsync(view, "Support", true);
        await OkAsync(view);

        Assert.Contains("not yours to give", view.Find("[data-error]").TextContent);
        Assert.False(_result.IsCompleted);
    }

    [Fact]
    public void ARoleNoLongerDefined_IsShown_AndCanBeTakenAway()
    {
        var view = RenderDialog(["Retired"], Role("Support", ["system:c"]));

        Assert.Contains("No longer defined", view.Find("[data-role='Retired']").TextContent);
        Assert.False(Disabled(view, "Retired"));
    }

    [Fact]
    public void WithNoRolesDefined_ItSaysSo()
    {
        var view = RenderDialog([]);

        Assert.NotNull(view.Find("[data-no-roles]"));
    }
}

/// <summary>The users list with system role assignments switched on and off (Tharga/Team#607).</summary>
public class UsersListViewSystemRolesTests : BunitContext
{
    private sealed record TestUser(string Key, string Identity, string EMail, string Name) : IUser;

    private IRenderedComponent<UsersListView<ITeamMember>> RenderList(bool assignments)
    {
        var users = new IUser[] { new TestUser("user-1", "id-1", "anna@example.com", "Anna"), new TestUser("user-2", "id-2", "bo@example.com", "Bo") };

        var userService = new Mock<IUserService>();
        userService.Setup(x => x.GetAsync()).Returns(users.ToAsyncEnumerable());
        userService.Setup(x => x.GetCurrentUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(users[0]);

        var teams = new Mock<ITeamDirectoryService>();
        teams.Setup(x => x.GetTeamsAsync<ITeamMember>()).Returns(AsyncEnumerable.Empty<ITeam<ITeamMember>>());
        var oversight = new Mock<ITeamOversightService>();
        oversight.Setup(x => x.GetAllTeamsAsync<ITeamMember>()).Returns(AsyncEnumerable.Empty<ITeam<ITeamMember>>());

        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim(TeamClaimTypes.SystemScope, SystemUserScopes.Manage)], "Test"));
        var auth = new Mock<AuthenticationStateProvider>();
        auth.Setup(x => x.GetAuthenticationStateAsync()).ReturnsAsync(new AuthenticationState(principal));

        Services.AddSingleton(userService.Object);
        Services.AddSingleton(teams.Object);
        Services.AddSingleton(oversight.Object);
        Services.AddSingleton(Mock.Of<IUserManagementService>());
        Services.AddSingleton(auth.Object);
        Services.AddSingleton(new IconSettings());
        Services.AddSingleton(Mock.Of<IIconResolver>());
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        if (assignments)
        {
            var service = new Mock<ISystemRoleAssignmentService>();
            service.Setup(x => x.GetAssignmentsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            [
                new SystemRoleAssignment { UserKey = "user-2", RoleName = "Support" },
                new SystemRoleAssignment { UserKey = "user-2", RoleName = "Developer" }
            ]);
            service.Setup(x => x.GetAssignableRolesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(
            [
                new AssignableSystemRole { Name = "Developer", Scopes = ["system:a"] },
                new AssignableSystemRole { Name = "Support", Scopes = ["system:c"] }
            ]);
            Services.AddSingleton(service.Object);
        }
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;

        var view = Render<UsersListView<ITeamMember>>();
        view.WaitForAssertion(() => Assert.NotNull(view.Find("table")));
        return view;
    }

    private static string[] Items(IRenderedComponent<UsersListView<ITeamMember>> view)
        => [.. view.FindComponents<RadzenSplitButtonItem>().Select(x => x.Instance.Text).Distinct()];

    [Fact]
    public void SwitchedOn_EachAssignedRoleIsABadge_AndTheActionIsOffered()
    {
        var view = RenderList(assignments: true);

        Assert.Equal(["Developer", "Support"], view.FindAll("[data-system-role]").Select(x => x.GetAttribute("data-system-role")));
        Assert.Contains(UsersListViewText.ActionSystemRoles.Default, Items(view));
    }

    [Fact]
    public void SwitchedOff_NeitherBadgeNorAction()
    {
        var view = RenderList(assignments: false);

        Assert.Empty(view.FindAll("[data-system-role]"));
        Assert.DoesNotContain(UsersListViewText.ActionSystemRoles.Default, Items(view));
    }

    [Fact]
    public async Task TheAction_OpensTheDialogForThatUser_WithTheRolesTheyHold()
    {
        var view = RenderList(assignments: true);
        var dialogs = Render<RadzenDialog>();

        var row = view.FindComponents<RadzenSplitButton>()[1];
        var item = row.FindComponents<RadzenSplitButtonItem>().Single(x => x.Instance.Text == UsersListViewText.ActionSystemRoles.Default).Instance;
        _ = view.InvokeAsync(() => row.Instance.Click.InvokeAsync(item));

        dialogs.WaitForAssertion(() => Assert.Single(dialogs.FindComponents<SystemRolesDialog>()));
        var dialog = dialogs.FindComponent<SystemRolesDialog>();
        Assert.Equal("user-2", dialog.Instance.UserKey);
        Assert.Equal(["Developer", "Support"], dialog.Instance.Assigned);
    }
}
