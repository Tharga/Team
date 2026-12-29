using System.Text.RegularExpressions;
using Blazored.LocalStorage;
using Bunit;
using Bunit.TestDoubles;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Radzen;
using Tharga.Team.Blazor.Features.Audit;
using Tharga.Team.Blazor.Features.Support;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Features.User;
using Tharga.Team.Blazor.Framework;
using Tharga.Team.Service.Audit;
using Tharga.Team.Support.Cases;

namespace Tharga.Team.Blazor.Tests;

/// <summary>The components with tabs of their own keep the open one in the address, unless the page does (Tharga/Team#694).</summary>
public class ComponentTabsInAddressTests : BunitContext
{
    private const string TeamKey = "acme";
    private const string Page = "http://localhost/page";

    private readonly BunitNavigationManager _navigation;
    private readonly Mock<IAuditReadService> _audit = new();
    private readonly Mock<ISupportCaseService> _cases = new();

    public ComponentTabsInAddressTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.Setup<Radzen.Blazor.Rendering.Rect>("Radzen.createChart", _ => true).SetResult(new Radzen.Blazor.Rendering.Rect { Width = 400, Height = 300 });

        _audit.Setup(x => x.QueryAsync(It.IsAny<string>(), It.IsAny<AuditQuery>())).ReturnsAsync(new AuditQueryResult());
        _audit.Setup(x => x.QueryGroupsAsync(It.IsAny<string>(), It.IsAny<AuditQuery>())).ReturnsAsync(new AuditGroupResult());

        var team = new Mock<ITeam>();
        team.SetupGet(x => x.Key).Returns(TeamKey);
        var teamState = new Mock<ITeamStateService>();
        teamState.Setup(x => x.GetSelectedTeamAsync()).ReturnsAsync(team.Object);
        var usage = new Mock<ISupportAssistantUsageService>();
        usage.Setup(x => x.GetUsageAsync(It.IsAny<DateTime>(), It.IsAny<DateTime>(), null, default)).ReturnsAsync([]);
        var catalogue = new Mock<IPlatformAiCatalogueService>();
        catalogue.Setup(x => x.GetCatalogueAsync(default)).ReturnsAsync(new PlatformAiCatalogue());

        Services.AddSingleton(_audit.Object);
        Services.AddSingleton(new CompositeAuditLogger([], Microsoft.Extensions.Options.Options.Create(new AuditOptions())));
        Services.AddSingleton(Mock.Of<ITeamDirectoryService>());
        Services.AddSingleton(_cases.Object);
        Services.AddSingleton(Mock.Of<ISupportCaseNotifier>());
        Services.AddSingleton(teamState.Object);
        Services.AddSingleton(Mock.Of<IIconResolver>());
        Services.AddSingleton(usage.Object);
        Services.AddSingleton(catalogue.Object);
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddSingleton(Mock.Of<ILocalStorageService>());
        Services.AddRadzenComponents();
        this.AddAuthorization().SetAuthorized("someone");
        ComponentFactories.AddStub<UsersListView<TestMember>>();
        ComponentFactories.AddStub<TeamsListView<TestMember>>();
        SetRendererInfo(new RendererInfo("Server", true));
        _navigation = Services.GetRequiredService<BunitNavigationManager>();
        WithCases(1);
    }

    private void WithCases(int count)
        => _cases.Setup(x => x.GetMyCasesAsync(TeamKey, null, It.IsAny<int>(), default)).ReturnsAsync(new SupportCasePage
        {
            Items = [.. Enumerable.Range(1, count).Select(x => new SupportCase { Id = $"case-{x}", TeamKey = TeamKey, AuthorIdentity = "alice", AuthorName = "Alice", Subject = "Export is empty", Status = SupportCaseStatus.Open, CreatedAt = DateTime.UtcNow, MessageCount = 1 })]
        });

    private IRenderedComponent<T> At<T>(string address, Action<ComponentParameterCollectionBuilder<T>> parameters = null) where T : IComponent
    {
        _navigation.NavigateTo(address);
        return Render<T>(p => parameters?.Invoke(p));
    }

    private IRenderedComponent<UsersView<TestMember>> UsersAt(string address, Action<ComponentParameterCollectionBuilder<UsersView<TestMember>>> parameters = null)
        => At(address, parameters);

    private static int Open(IRenderedComponent<IComponent> view)
        => view.FindAll("[role=tab]").ToList().FindIndex(x => x.GetAttribute("aria-selected") == "true");

    private static void Click(IRenderedComponent<IComponent> view, int index) => view.FindAll("[role=tab]")[index].Click();

    private static void OpensAndFollows(IRenderedComponent<IComponent> view, BunitNavigationManager navigation, int linked, int next, string nextAddress)
    {
        view.WaitForAssertion(() => Assert.Equal(linked, Open(view)));

        Click(view, 0);
        view.WaitForAssertion(() => Assert.Equal(Page, navigation.Uri));
        Assert.Equal(0, Open(view));

        Click(view, next);
        view.WaitForAssertion(() => Assert.Equal(nextAddress, navigation.Uri));
        Assert.Equal(next, Open(view));
        Assert.True(navigation.History.First().Options.ReplaceHistoryEntry);
    }

    [Fact]
    public void UsersView_KeepsItsTabInTheAddress()
        => OpensAndFollows(UsersAt("/page?tab=teams"), _navigation, linked: 1, next: 1, $"{Page}?tab=teams");

    [Fact]
    public void AuditLogView_KeepsItsTabInTheAddress()
        => OpensAndFollows(At<AuditLogView>("/page?tab=performance", p => p.Add(x => x.TeamKey, TeamKey)), _navigation, linked: 2, next: 1, $"{Page}?tab=usage");

    [Fact]
    public void SupportCasesView_KeepsItsTabInTheAddress()
        => OpensAndFollows(At<SupportCasesView>("/page?tab=new"), _navigation, linked: 1, next: 1, $"{Page}?tab=new");

    [Fact]
    public void SupportAssistantAdminView_KeepsItsTabInTheAddress()
        => OpensAndFollows(At<SupportAssistantAdminView>("/page?tab=configuration"), _navigation, linked: 1, next: 1, $"{Page}?tab=configuration");

    [Fact]
    public void AnOldLinkToTheUsageOfTheAssistant_StillOpensIt()
        => Assert.Equal(0, Open(At<SupportAssistantAdminView>("/page?tab=usage")));

    [Theory]
    [InlineData("view", 1, "http://localhost/page?tab=mine&view=")]
    [InlineData("", 0, "http://localhost/page?tab=mine&view=")]
    public void ThePage_CanNameTheQueryParameter_OrTurnItOff(string name, int linked, string start)
    {
        void Check(IRenderedComponent<IComponent> view, string second)
        {
            view.WaitForAssertion(() => Assert.Equal(linked, Open(view)));
            Click(view, 1);
            view.WaitForAssertion(() => Assert.Equal(1, Open(view)));
            Assert.Equal(start + second, _navigation.Uri);
        }

        Check(UsersAt("/page?tab=mine&view=teams", p => p.Add(x => x.TabQueryParameter, name)), "teams");
        Check(At<AuditLogView>("/page?tab=mine&view=usage", p => p.Add(x => x.TeamKey, TeamKey).Add(x => x.TabQueryParameter, name)), "usage");
        Check(At<SupportCasesView>("/page?tab=mine&view=new", p => p.Add(x => x.TabQueryParameter, name)), "new");
        Check(At<SupportAssistantAdminView>("/page?tab=mine&view=configuration", p => p.Add(x => x.TabQueryParameter, name)), "configuration");
    }

    [Fact]
    public void ALinkToAChart_LoadsItsData()
    {
        _audit.Setup(x => x.QueryAsync(It.IsAny<string>(), It.IsAny<AuditQuery>()))
            .ReturnsAsync(new AuditQueryResult { Items = [new AuditEntry { Timestamp = DateTime.UtcNow, EventType = AuditEventType.ServiceCall }], TotalCount = 1 });

        var view = At<AuditLogView>("/page?tab=usage", p => p.Add(x => x.TeamKey, TeamKey));

        view.WaitForAssertion(() => Assert.NotEmpty(view.FindAll(".rz-chart")));
        Assert.DoesNotContain(AuditLogViewText.NoDataForFilters.Default, view.Markup);
    }

    [Fact]
    public void TheLog_IsLoaded_WhenItIsOpenedAfterAChart()
    {
        var view = At<AuditLogView>("/page?tab=usage", p => p.Add(x => x.TeamKey, TeamKey));

        Click(view, 0);

        view.WaitForAssertion(() => _audit.Verify(x => x.QueryGroupsAsync(It.IsAny<string>(), It.IsAny<AuditQuery>()), Times.AtLeastOnce));
    }

    [Fact]
    public void UsersView_LeavesTheAddressToAPageThatKeepsTheTab()
    {
        var reported = new List<UsersViewTab>();
        var view = UsersAt("/page?tab=mine", p => p
            .Add(x => x.SelectedTab, UsersViewTab.Teams)
            .Add(x => x.SelectedTabChanged, EventCallback.Factory.Create<UsersViewTab>(this, reported.Add)));
        Assert.Equal(1, Open(view));
        Assert.Empty(reported);

        Click(view, 0);

        Assert.Equal([UsersViewTab.Users], reported);
        Assert.Equal($"{Page}?tab=mine", _navigation.Uri);

        view.Render(p => p.Add(x => x.SelectedTab, UsersViewTab.Teams));
        Assert.Equal(0, Open(view));

        view.Render(p => p.Add(x => x.SelectedTab, UsersViewTab.Users));
        view.Render(p => p.Add(x => x.SelectedTab, UsersViewTab.Teams));
        Assert.Equal(1, Open(view));
    }

    [Fact]
    public void AskingForADirectoryTabThatIsNotShown_OpensUsers_WithoutReportingIt()
    {
        var reported = new List<UsersViewTab>();

        var view = UsersAt("/page", p => p
            .Add(x => x.SelectedTab, UsersViewTab.Directory)
            .Add(x => x.SelectedTabChanged, EventCallback.Factory.Create<UsersViewTab>(this, reported.Add)));

        Assert.Equal(0, Open(view));
        Assert.Empty(reported);
    }

    [Fact]
    public void FollowingATeamLink_OpensTheTeams_AndTheAddressFollows()
    {
        var view = UsersAt("/page");
        var users = view.FindComponent<Stub<UsersListView<TestMember>>>();

        view.InvokeAsync(() => users.Instance.Parameters.Get(x => x.TeamSelected).InvokeAsync("team-1"));

        Assert.Equal(1, Open(view));
        Assert.Equal($"{Page}?tab=teams", _navigation.Uri);
        Assert.Equal("team-1", view.FindComponent<Stub<TeamsListView<TestMember>>>().Instance.Parameters.Get(x => x.FocusTeamKey));
    }

    [Fact]
    public void FollowingATeamLink_IsReportedOnce_ToAPageThatKeepsTheTab()
    {
        var reported = new List<UsersViewTab>();
        var view = UsersAt("/page", p => p.Add(x => x.SelectedTabChanged, EventCallback.Factory.Create<UsersViewTab>(this, reported.Add)));
        var users = view.FindComponent<Stub<UsersListView<TestMember>>>();

        view.InvokeAsync(() => users.Instance.Parameters.Get(x => x.TeamSelected).InvokeAsync("team-1"));

        Assert.Equal([UsersViewTab.Teams], reported);
        Assert.Equal(Page, _navigation.Uri);
    }

    [Fact]
    public void WithNoCases_TheNewCaseIsOpen_AndTheCasesAreNamedInTheAddress()
    {
        WithCases(0);
        var view = At<SupportCasesView>("/page");
        Assert.Equal(1, Open(view));
        Assert.Equal(Page, _navigation.Uri);

        Click(view, 0);

        Assert.Equal(0, Open(view));
        Assert.Equal($"{Page}?tab=cases", _navigation.Uri);
    }

    [Fact]
    public void ALinkToATabTheHostAdded_OpensIt()
    {
        var view = At<SupportCasesView>("/page?tab=queue", p => p.Add(x => x.ExtraTabs, ExtraTab("queue")));

        Assert.Equal(2, Open(view));
        Assert.Equal($"{Page}?tab=queue", _navigation.Uri);
    }

    [Fact]
    public void DrawingTheViewAgain_KeepsWhatItsTabsHold()
    {
        var view = At<SupportCasesView>("/page", p => p.Add(x => x.ExtraTabs, ExtraTab("queue")));
        var filter = view.FindComponent<SupportCaseFilter>().Instance;

        view.Render();
        view.Render(p => p.Add(x => x.ExtraTabs, ExtraTab("queue")));

        Assert.Same(filter, view.FindComponent<SupportCaseFilter>().Instance);
    }

    [Fact]
    public void ATabTheHostAddsOrTakesAwayLater_ComesAndGoes()
    {
        var view = At<SupportCasesView>("/page?tab=queue");
        Assert.Equal(0, Open(view));

        view.Render(p => p.Add(x => x.ExtraTabs, ExtraTab("queue")));
        Assert.Equal(2, Open(view));

        view.Render(p => p.Add(x => x.ExtraTabs, ExtraTab("queue", "Kö")));
        Assert.Equal("Kö", view.FindAll("[role=tab]").Last().TextContent.Trim());

        view.Render(p => p.Add(x => x.ExtraTabs, (RenderFragment)null));
        Assert.Equal(2, view.FindAll("[role=tab]").Count);
        Assert.Equal(0, Open(view));
    }

    [Theory]
    [InlineData(SupportCasesView.CasesTab, 0)]
    [InlineData(SupportCasesView.NewCaseTab, 1)]
    [InlineData("queue", 2)]
    [InlineData("gone", 0)]
    [InlineData(null, 0)]
    public void SupportCasesView_LeavesTheAddressToAPageThatKeepsTheTab(string tab, int expected)
    {
        var reported = new List<string>();
        var view = At<SupportCasesView>("/page?tab=mine", p => p
            .Add(x => x.Tab, tab)
            .Add(x => x.TabChanged, EventCallback.Factory.Create<string>(this, reported.Add))
            .Add(x => x.ExtraTabs, ExtraTab("queue")));
        Assert.Equal(expected, Open(view));
        Assert.Empty(reported);

        Click(view, expected == 1 ? 0 : 1);

        Assert.Equal([expected == 1 ? SupportCasesView.CasesTab : SupportCasesView.NewCaseTab], reported);
        Assert.Equal($"{Page}?tab=mine", _navigation.Uri);
    }

    [Fact]
    public void AnAuditLogInADialog_LeavesTheAddressAlone()
    {
        var uses = Directory.GetFiles(LibraryFolder(), "*.razor", SearchOption.AllDirectories)
            .SelectMany(File.ReadAllLines)
            .Where(x => Regex.IsMatch(x, @"@<[\w.]*AuditLogView\b"))
            .ToArray();

        Assert.Equal(8, uses.Length);
        Assert.All(uses, x => Assert.Contains($"{nameof(AuditLogView.TabQueryParameter)}=\"\"", x));
    }

    private static string LibraryFolder()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "Tharga.Team.sln"))) folder = folder.Parent;

        return Path.Combine(folder!.FullName, "Tharga.Team.Blazor", "Features");
    }

    private static RenderFragment ExtraTab(string name, string text = null) => builder =>
    {
        builder.OpenComponent<SupportCasesExtraTab>(0);
        builder.AddAttribute(1, nameof(SupportCasesExtraTab.Name), name);
        builder.AddAttribute(2, nameof(SupportCasesExtraTab.Text), text ?? name);
        builder.AddAttribute(3, nameof(SupportCasesExtraTab.ChildContent), (RenderFragment)(content => content.AddContent(0, name)));
        builder.CloseComponent();
    };

    public sealed record TestMember(string Key) : ITeamMember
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
