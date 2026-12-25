using System.Security.Claims;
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
/// The consent control's tenant roles (Tharga/Team#673): offered when the host turns them on, never lost by changing the
/// level, and never hidden while the consent has some.
/// </summary>
public class TeamConsentControlTests : BunitContext
{
    private const string Acme = "acme";
    private const string Ada = "u1";
    private const string Developer = "Developer";
    private const string Support = "Support";
    private const string Reader = "Reader";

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
        public string Key => Acme;
        public string Name => "Acme";
        public string Icon => null;
        public Member[] Members { get; init; } = [];
        public string[] ConsentedRoles { get; init; }
        public AccessLevel? ConsentAccessLevel { get; init; }
        public string[] ConsentedTenantRoles { get; init; }
        public IReadOnlyList<TenantRoleDefinition> CustomRoles { get; init; } = [new(Reader, ["record:read"])];
    }

    private sealed class FakeAuthState(ClaimsPrincipal principal) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(new AuthenticationState(principal));
    }

    private readonly Mock<ITeamManagementService> _management = new();

    /// <summary>Ada administers Acme, or only holds the role it consents to.</summary>
    private async Task<IRenderedComponent<TeamConsentControl<Member>>> RenderAsync(bool offerRoles, AccessLevel? level, string[] tenantRoles = null,
        bool administers = true, AccessLevel[] hiddenLevels = null)
    {
        var team = new Team
        {
            Members = administers ? [new Member { Key = Ada, AccessLevel = AccessLevel.Administrator }] : [],
            ConsentedRoles = level == null ? null : [Developer],
            ConsentAccessLevel = level,
            ConsentedTenantRoles = tenantRoles
        };

        var options = new ThargaBlazorOptions { HiddenAccessLevels = hiddenLevels ?? [] };
        options.Consent.ShowToggle = true;
        options.Consent.ShowTenantRoles = offerRoles;

        var user = Mock.Of<IUser>(x => x.Key == Ada);
        var users = new Mock<IUserService>();
        users.Setup(x => x.GetCurrentUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(user);
        users.Setup(x => x.GetTeamMemberUsersAsync()).ReturnsAsync([user]);

        var state = new Mock<ITeamStateService>();
        state.Setup(x => x.GetSelectedTeamAsync()).ReturnsAsync(team);

        Claim[] claims = administers ? [new Claim(TeamClaimTypes.Scope, TeamScopes.Manage)] : [new Claim(ClaimTypes.Role, Developer)];
        var roles = new TenantRoleRegistry();
        roles.Register(Support, [TeamScopes.Manage]);

        Services.AddSingleton(_management.Object);
        Services.AddSingleton(users.Object);
        Services.AddSingleton(state.Object);
        Services.AddSingleton<ITenantRoleRegistry>(roles);
        Services.AddSingleton(Mock.Of<ITenantRoleService>());
        Services.AddSingleton<AuthenticationStateProvider>(new FakeAuthState(new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"))));
        Services.AddSingleton(Options.Create(options));
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;

        var context = await TeamViewContext.LoadAsync(Services);
        await context.RefreshSelectedAsync(Services);
        await context.RefreshTeamsAsync(Services, [team]);

        return Render<TeamConsentControl<Member>>(p => p.Add(x => x.Team, team).Add(x => x.ViewContext, context));
    }

    private static RadzenDropDown<AccessLevel?> Levels(IRenderedComponent<TeamConsentControl<Member>> control)
        => control.FindComponent<RadzenDropDown<AccessLevel?>>().Instance;

    private static AccessLevel[] Offered(IRenderedComponent<TeamConsentControl<Member>> control) => [.. Levels(control).Data.Cast<AccessLevel>()];

    private static Task ChooseLevelAsync(IRenderedComponent<TeamConsentControl<Member>> control, AccessLevel? level)
        => control.InvokeAsync(() => Levels(control).Change.InvokeAsync(level));

    private void Consented(string[] roles, AccessLevel? level, params string[] tenantRoles)
        => _management.Verify(x => x.SetTeamConsentAsync(Acme, It.Is<string[]>(r => r.SequenceEqual(roles)), level, It.Is<string[]>(t => t.SequenceEqual(tenantRoles))), Times.Once);

    [Fact]
    public async Task ByDefault_ThereIsNoRolePicker_AndNoCustomLevel()
    {
        var control = await RenderAsync(offerRoles: false, AccessLevel.Viewer);

        Assert.Empty(control.FindComponents<RoleEditor>());
        Assert.Equal([AccessLevel.Viewer, AccessLevel.User, AccessLevel.Administrator], Offered(control));
    }

    [Fact]
    public async Task TurnedOn_ItOffersTheTeamsRoles_AndCustom()
    {
        var control = await RenderAsync(offerRoles: true, AccessLevel.Viewer);

        Assert.Equal([Support, Reader], control.FindComponent<RoleEditor>().Instance.Roles.Select(x => x.Name));
        Assert.Contains(TeamComponentText.ConsentTenantRoles.Default, control.Markup);
        Assert.Equal([AccessLevel.Custom, AccessLevel.Viewer, AccessLevel.User, AccessLevel.Administrator], Offered(control));
    }

    [Fact]
    public async Task AHiddenCustomLevel_IsNotOffered()
    {
        var control = await RenderAsync(offerRoles: true, AccessLevel.Viewer, hiddenLevels: [AccessLevel.Custom]);

        Assert.DoesNotContain(AccessLevel.Custom, Offered(control));
    }

    /// <summary>Roles say what consent grants, so there is nothing to add them to before there is a consent.</summary>
    [Fact]
    public async Task WithNoConsent_ThereIsNoRolePicker()
        => Assert.Empty((await RenderAsync(offerRoles: true, level: null)).FindComponents<RoleEditor>());

    [Fact]
    public async Task ChoosingRoles_KeepsTheLevel()
    {
        var control = await RenderAsync(offerRoles: true, AccessLevel.Custom);

        await control.InvokeAsync(() => control.FindComponent<RoleEditor>().Instance.SelectedChanged.InvokeAsync([Support, Reader]));

        Consented([Developer], AccessLevel.Custom, Support, Reader);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChoosingALevel_KeepsTheRoles(bool offerRoles)
    {
        var control = await RenderAsync(offerRoles, AccessLevel.Custom, [Support]);

        await ChooseLevelAsync(control, AccessLevel.Viewer);

        Consented([Developer], AccessLevel.Viewer, Support);
    }

    [Fact]
    public async Task ClearingTheLevel_TakesTheConsentAway_RolesIncluded()
    {
        var control = await RenderAsync(offerRoles: true, AccessLevel.Custom, [Support]);

        await ChooseLevelAsync(control, null);

        Consented([], null);
    }

    /// <summary>Access set through the service is still shown, and can be taken away, on a page that does not offer it.</summary>
    [Fact]
    public async Task RolesTheConsentHas_AreShown_ThoughThePickerIsOff()
    {
        var control = await RenderAsync(offerRoles: false, AccessLevel.Custom, [Support]);

        Assert.Equal([Support], control.FindComponent<RoleEditor>().Instance.Selected);
    }

    /// <summary>"No access" beside a consent that lets people in would be wrong, so a level that is not offered is still shown.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ACustomConsent_IsShownAsCustom_ThoughTheLevelIsNotOffered(bool administers)
    {
        var control = await RenderAsync(offerRoles: false, AccessLevel.Custom, [Support], administers);

        Assert.DoesNotContain(AccessLevel.Custom, Offered(control));
        Assert.Contains(nameof(AccessLevel.Custom), control.Find(".rz-dropdown").TextContent);
    }

    [Fact]
    public async Task ACallerWhoCannotChangeIt_ReadsTheRoles()
    {
        var control = await RenderAsync(offerRoles: true, AccessLevel.Custom, [Support, Reader], administers: false);

        Assert.Empty(control.FindComponents<RoleEditor>());
        Assert.True(Levels(control).ReadOnly);
        Assert.Contains("Support, Reader", control.Markup);
    }

    [Fact]
    public async Task ACallerWhoCannotChangeIt_IsNotToldOfRolesThereAreNot()
    {
        var control = await RenderAsync(offerRoles: true, AccessLevel.Viewer, administers: false);

        Assert.DoesNotContain(TeamComponentText.ConsentTenantRoles.Default, control.Markup);
    }
}
