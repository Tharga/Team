using System.Threading.Channels;
using Blazored.LocalStorage;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Radzen;
using Tharga.Team.Blazor.Features.Audit;
using Tharga.Team.Blazor.Features.User;
using Tharga.Team.Blazor.Framework;
using Tharga.Team.Service.Audit;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// A view that has not heard back yet says it is loading. It never says there is nothing, or that there are zero entries,
/// before the first answer is in.
/// </summary>
public class LoadingBeforeDataTests : BunitContext
{
    private const string TeamKey = "alpha";
    private const string GridEmptyText = "No records to display.";
    private const string TotalEntriesText = "total entries";
    private const string LoadingText = "Loading";
    private const int OpeningQueries = 2;
    private const string ChartCreateIdentifier = "Radzen.createChart";

    private readonly Mock<IAuditReadService> _audit = new();
    private readonly TaskCompletionSource<AuditGroupResult> _firstPage = new();
    private readonly List<AuditQuery> _queries = [];
    private TaskCompletionSource<AuditQueryResult> _chartAnswer = new();

    private IRenderedComponent<AuditLogView> RenderAuditLog()
    {
        _audit.Setup(x => x.QueryAsync(It.IsAny<string>(), It.IsAny<AuditQuery>()))
            .Returns((string _, AuditQuery query) =>
            {
                _queries.Add(query);
                return _queries.Count <= OpeningQueries ? Task.FromResult(new AuditQueryResult()) : _chartAnswer.Task;
            });
        _audit.Setup(x => x.QueryGroupsAsync(It.IsAny<string>(), It.IsAny<AuditQuery>())).Returns(_firstPage.Task);

        Services.AddSingleton(_audit.Object);
        Services.AddSingleton(new CompositeAuditLogger([], Microsoft.Extensions.Options.Options.Create(new AuditOptions())));
        Services.AddSingleton(Mock.Of<ITeamDirectoryService>());
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddSingleton(Mock.Of<ILocalStorageService>());
        Services.AddRadzenComponents();
        this.AddAuthorization().SetAuthorized("someone");
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.Setup<Radzen.Blazor.Rendering.Rect>(ChartCreateIdentifier, _ => true).SetResult(new Radzen.Blazor.Rendering.Rect { Width = 400, Height = 300 });
        SetRendererInfo(new RendererInfo("Server", true));

        return Render<AuditLogView>(p => p.Add(x => x.TeamKey, TeamKey));
    }

    private int ChartQueries => _queries.Count - OpeningQueries;

    private static void OpenTab(IRenderedComponent<AuditLogView> view, int index)
        => view.FindAll(".rz-tabview-nav [role='tab']")[index].Click();

    [Fact]
    public void AuditLog_BeforeTheFirstPageArrives_SaysLoadingAndNotThatThereIsNothing()
    {
        var view = RenderAuditLog();

        Assert.DoesNotContain(GridEmptyText, view.Markup);
        Assert.DoesNotContain(TotalEntriesText, view.Markup);
        Assert.NotEmpty(view.FindAll(".rz-datatable-loading"));
    }

    [Fact]
    public void AuditLog_AfterAnEmptyFirstPage_SaysThereIsNothing()
    {
        var view = RenderAuditLog();

        _firstPage.SetResult(new AuditGroupResult());

        view.WaitForAssertion(() =>
        {
            Assert.Contains(GridEmptyText, view.Markup);
            Assert.Contains($"0 {TotalEntriesText}", view.Markup);
            Assert.Empty(view.FindAll(".rz-datatable-loading"));
        });
    }

    [Fact]
    public void AuditLog_ChartTab_WhileItsQueryRuns_SaysLoadingAndNotThatThereIsNoData()
    {
        var view = RenderAuditLog();
        _firstPage.SetResult(new AuditGroupResult());

        OpenTab(view, 1);

        view.WaitForAssertion(() =>
        {
            Assert.Equal(1, ChartQueries);
            Assert.DoesNotContain(AuditLogViewText.NoDataForFilters.Default, view.Markup);
            Assert.Contains(LoadingText, view.Markup);
        });

        _chartAnswer.SetResult(new AuditQueryResult());

        view.WaitForAssertion(() => Assert.Contains(AuditLogViewText.NoDataForFilters.Default, view.Markup));
    }

    [Fact]
    public void AuditLog_ChartTab_AfterAFilterChange_LoadsItsDataAgain()
    {
        var view = RenderAuditLog();
        _firstPage.SetResult(new AuditGroupResult());
        _chartAnswer.SetResult(new AuditQueryResult { Items = [new AuditEntry { Timestamp = DateTime.UtcNow, EventType = AuditEventType.ServiceCall }], TotalCount = 1 });
        OpenTab(view, 1);
        view.WaitForAssertion(() => Assert.Equal(1, ChartQueries));

        OpenTab(view, 0);
        OpenTab(view, 1);
        Assert.Equal(1, ChartQueries);

        OpenTab(view, 0);
        view.FindAll(".rz-selectbar button")[1].Click();
        OpenTab(view, 1);

        view.WaitForAssertion(() => Assert.Equal(2, ChartQueries));
    }

    [Fact]
    public void DirectoryOnlyUsers_BeforeTheFirstUsersArrive_SaysLoadingAndNotThatThereIsNothing()
    {
        var directory = Channel.CreateUnbounded<DirectoryUser>();
        var users = new Mock<IUserManagementService>();
        users.Setup(x => x.GetDirectoryOnlyUsersAsync(It.IsAny<CancellationToken>()))
            .Returns((CancellationToken token) => directory.Reader.ReadAllAsync(token));
        Services.AddSingleton(users.Object);
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("Server", true));
        var view = Render<DirectoryOnlyUsersView>();

        view.Find("button").Click();

        Assert.DoesNotContain(GridEmptyText, view.Markup);
        Assert.Contains(LoadingText, view.Markup);

        directory.Writer.Complete();

        view.WaitForAssertion(() => Assert.Contains(GridEmptyText, view.Markup));
    }
}
