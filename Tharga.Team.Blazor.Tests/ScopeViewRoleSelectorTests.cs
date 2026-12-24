using System.Security.Claims;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moq;
using Radzen;
using Radzen.Blazor;
using Tharga.Team.Blazor.Features.Scopes;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The Roles selector on <see cref="ScopeView"/> stays on one line: a bar of buttons while the roles fit, a searchable drop-down with a
/// checkbox per role once they do not, and a host can force either form (Tharga/Team#632).
/// </summary>
public class ScopeViewRoleSelectorTests : BunitContext
{
    private const string Acme = "acme";
    private const string Ada = "u1";

    private sealed class FakeAuthState(ClaimsPrincipal principal) : AuthenticationStateProvider
    {
        private readonly Task<AuthenticationState> _state = Task.FromResult(new AuthenticationState(principal));

        public override Task<AuthenticationState> GetAuthenticationStateAsync() => _state;
    }

    private static string[] Roles(int count) => [.. Enumerable.Range(1, count).Select(i => $"role-{i:00}")];

    private static string ScopeOf(string role) => $"{role}:read";

    private static string Labelled(string role) => $"Label {role}";

    /// <summary>
    /// Ada is a user of Acme; each role grants one scope of its own, which her level does not. With <paramref name="consented"/>
    /// she is no member, and Acme consents to those roles; <paramref name="entered"/> says whether she is let in by it.
    /// </summary>
    private void Setup(string[] roles, string[] held = null, string[] consented = null, bool entered = true)
    {
        var roleRegistry = new TenantRoleRegistry();
        var scopeRegistry = new ScopeRegistry();
        foreach (var role in roles)
        {
            scopeRegistry.Register(ScopeOf(role), AccessLevel.Owner);
            roleRegistry.Register(role, ScopeOf(role));
        }
        scopeRegistry.SetRoleRegistry(roleRegistry);

        var state = new Mock<ITeamStateService>();
        state.Setup(x => x.GetSelectedTeamAsync()).ReturnsAsync(Mock.Of<ITeam>(t => t.Key == Acme && t.Name == "Acme"
            && t.ConsentedRoles == new[] { "Developer" } && t.ConsentedTenantRoles == consented));
        var users = new Mock<IUserService>();
        users.Setup(x => x.GetCurrentUserAsync(It.IsAny<ClaimsPrincipal>())).ReturnsAsync(Mock.Of<IUser>(u => u.Key == Ada));
        var member = new Mock<ITeamMember>();
        member.Setup(x => x.Key).Returns(Ada);
        member.Setup(x => x.AccessLevel).Returns(AccessLevel.User);
        member.Setup(x => x.TenantRoles).Returns(held ?? []);
        member.Setup(x => x.ScopeOverrides).Returns([]);
        var management = new Mock<ITeamManagementService>();
        management.Setup(x => x.GetTeamMemberAsync(Acme, Ada)).ReturnsAsync(consented == null ? member.Object : null);

        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, Ada), new(TeamClaimTypes.AccessLevel, nameof(AccessLevel.User)) };
        if (consented != null && entered) claims.Add(new Claim(TeamClaimTypes.TeamKey, Acme));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));

        Services.AddSingleton<IScopeRegistry>(scopeRegistry);
        Services.AddSingleton<ITenantRoleRegistry>(roleRegistry);
        Services.AddSingleton(state.Object);
        Services.AddSingleton(users.Object);
        Services.AddSingleton(management.Object);
        Services.AddSingleton<AuthenticationStateProvider>(new FakeAuthState(principal));
        Services.AddSingleton<IThargaTextProvider>(new DefaultThargaTextProvider());
        Services.AddSingleton(Options.Create(new ThargaBlazorOptions()));
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<ScopeView> RenderView(RoleSelectorLayout layout = RoleSelectorLayout.Auto, Func<string, string> label = null)
        => Render<ScopeView>(p => p.Add(x => x.RoleSelector, layout).Add(x => x.RoleLabel, label));

    private static IReadOnlyList<IRenderedComponent<RadzenSelectBar<IEnumerable<string>>>> RoleBars(IRenderedComponent<ScopeView> cut)
        => cut.FindComponents<RadzenSelectBar<IEnumerable<string>>>();

    private static IReadOnlyList<IRenderedComponent<RadzenDropDown<IEnumerable<string>>>> RoleDropDowns(IRenderedComponent<ScopeView> cut)
        => cut.FindComponents<RadzenDropDown<IEnumerable<string>>>();

    private static bool GrantedBy(IRenderedComponent<ScopeView> cut, string text)
        => cut.FindComponents<RadzenBadge>().Any(b => b.Instance.Text == text);

    /// <summary>Types <paramref name="text"/> into the drop-down's search, which reads the box through the browser on a key press.</summary>
    private void Search(IRenderedComponent<RadzenDropDown<IEnumerable<string>>> dropDown, string text)
    {
        JSInterop.Setup<string>("Radzen.getInputValue", _ => true).SetResult(text);
        var box = dropDown.Find("input[role=combobox]");
        box.Input(text);
        box.KeyDown(new KeyboardEventArgs { Key = text[^1..] });
    }

    private static IReadOnlyList<string> Offered(IRenderedComponent<RadzenDropDown<IEnumerable<string>>> dropDown)
        => [.. dropDown.FindAll(".rz-multiselect-item-content").Select(x => x.TextContent)];

    private static async Task ChooseAsync(IRenderedComponent<ScopeView> cut, params string[] roles)
    {
        var dropDown = RoleDropDowns(cut).Single();
        await cut.InvokeAsync(async () =>
        {
            await dropDown.Instance.ValueChanged.InvokeAsync(roles);
            await dropDown.Instance.Change.InvokeAsync(roles);
        });
    }

    [Fact]
    public void TheBar_IsKept_WhileTheRolesFitOnOneLine()
        => Assert.False(RoleSelectorPresentation.ShowAsDropDown(["Admin", "Editor", "Viewer"]));

    [Fact]
    public void ADropDown_IsUsed_OnceTheyDoNot()
        => Assert.True(RoleSelectorPresentation.ShowAsDropDown(Roles(12)));

    /// <summary>What wraps is the width of the buttons, so a few long names switch and many short ones do not.</summary>
    [Fact]
    public void TheEstimate_IsTheWidthOfTheShownNames_NotTheirCount()
    {
        Assert.True(RoleSelectorPresentation.ShowAsDropDown([new string('x', 40), new string('y', 40)]));
        Assert.False(RoleSelectorPresentation.ShowAsDropDown([.. Enumerable.Range(0, 10).Select(i => ((char)('a' + i)).ToString())]));
    }

    [Fact]
    public void AtTheLimit_TheBarStays_AndOneCharacterMoreSwitches()
    {
        var atTheLimit = new string('x', RoleSelectorPresentation.MaxBarLength - RoleSelectorPresentation.ButtonPadding);

        Assert.False(RoleSelectorPresentation.ShowAsDropDown([atTheLimit]));
        Assert.True(RoleSelectorPresentation.ShowAsDropDown([atTheLimit + "x"]));
    }

    [Fact]
    public void AForcedForm_WinsOverTheEstimate()
    {
        Assert.False(RoleSelectorPresentation.ShowAsDropDown(Roles(30), RoleSelectorLayout.Bar));
        Assert.True(RoleSelectorPresentation.ShowAsDropDown(["Admin"], RoleSelectorLayout.DropDown));
    }

    [Fact]
    public void FewRoles_AreShownAsABar()
    {
        Setup(Roles(3));

        var cut = RenderView();

        Assert.Single(RoleBars(cut));
        Assert.Empty(RoleDropDowns(cut));
    }

    [Fact]
    public void ManyRoles_AreOneSearchableDropDown_WithACheckboxPerRole()
    {
        Setup(Roles(12));

        var cut = RenderView();

        Assert.Empty(RoleBars(cut));
        var dropDown = Assert.Single(RoleDropDowns(cut)).Instance;
        Assert.True(dropDown.Multiple);
        Assert.True(dropDown.AllowFiltering);
        Assert.Equal(FilterCaseSensitivity.CaseInsensitive, dropDown.FilterCaseSensitivity);
        Assert.Equal(StringFilterOperator.Contains, dropDown.FilterOperator);
    }

    /// <summary>The search matches what the reader sees, and what is picked is still the role's identifier.</summary>
    [Fact]
    public void TheDropDown_ShowsAndSearchesTheRolesAsLabelled_AndPicksTheirIdentifiers()
    {
        var roles = Roles(12);
        Setup(roles);

        var cut = RenderView(label: Labelled);

        var dropDown = Assert.Single(RoleDropDowns(cut)).Instance;
        var choices = dropDown.Data.Cast<RoleChoice>().ToArray();
        Assert.Equal(roles.Select(Labelled), choices.Select(c => c.Text));
        Assert.Equal(roles, choices.Select(c => c.Value));
        Assert.Equal(nameof(RoleChoice.Text), dropDown.TextProperty);
        Assert.Equal(nameof(RoleChoice.Value), dropDown.ValueProperty);
    }

    /// <summary>
    /// Typing filters on the name the reader sees, whatever its case. The identifier behind a translated name is not searched: the reader
    /// never sees it.
    /// </summary>
    [Theory]
    [InlineData("ACCOUNT", new[] { "Accountant" })]
    [InlineData("role-05", new string[0])]
    public void TypingInTheSearch_FiltersTheRolesByTheirShownName(string typed, string[] expected)
    {
        Setup(Roles(12));
        var cut = RenderView(label: role => role == "role-05" ? "Accountant" : Labelled(role));
        var dropDown = Assert.Single(RoleDropDowns(cut));
        Assert.Equal(12, Offered(dropDown).Count);

        Search(dropDown, typed);

        cut.WaitForAssertion(() => Assert.Equal(expected, Offered(dropDown)), TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void AForcedBar_StaysABar_HoweverManyRoles()
    {
        Setup(Roles(12));

        var cut = RenderView(RoleSelectorLayout.Bar);

        Assert.Single(RoleBars(cut));
        Assert.Empty(RoleDropDowns(cut));
    }

    [Fact]
    public void AForcedDropDown_IsADropDown_HoweverFewRoles()
    {
        Setup(Roles(2));

        var cut = RenderView(RoleSelectorLayout.DropDown);

        Assert.Empty(RoleBars(cut));
        Assert.Single(RoleDropDowns(cut));
    }

    [Fact]
    public void TheRolesTheMemberHolds_ArePreselected_InTheDropDown()
    {
        Setup(Roles(12), held: ["role-03", "role-07"]);

        var cut = RenderView();

        Assert.Equal(["role-03", "role-07"], Assert.Single(RoleDropDowns(cut)).Instance.Value);
        Assert.True(GrantedBy(cut, "role-03"));
    }

    /// <summary>Without them the page would tell somebody let in by consent that they lack scopes they hold (Tharga/Team#673).</summary>
    [Fact]
    public void TheRolesATeamConsentsTo_ArePreselected_ForSomebodyLetInByIt()
    {
        Setup(Roles(12), consented: ["role-03", "role-07"]);

        var cut = RenderView();

        Assert.Equal(["role-03", "role-07"], Assert.Single(RoleDropDowns(cut)).Instance.Value);
        Assert.True(GrantedBy(cut, "role-03"));
    }

    [Fact]
    public void TheRolesATeamConsentsTo_AreNotPreselected_ForSomebodyItDoesNotLetIn()
    {
        Setup(Roles(12), consented: ["role-03"], entered: false);

        Assert.False(GrantedBy(RenderView(), "role-03"));
    }

    [Fact]
    public async Task TickingAndUntickingARole_RecomputesTheGridAtOnce()
    {
        Setup(Roles(12));
        var cut = RenderView();
        Assert.False(GrantedBy(cut, "role-05"));

        await ChooseAsync(cut, "role-05");
        Assert.True(GrantedBy(cut, "role-05"));

        await ChooseAsync(cut);
        Assert.False(GrantedBy(cut, "role-05"));
    }
}
