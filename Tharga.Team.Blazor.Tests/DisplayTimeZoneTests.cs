using System.Text.RegularExpressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Radzen;
using Tharga.Team.Blazor.Features.Audit;
using Tharga.Team.Blazor.Features.Messages;
using Tharga.Team.Blazor.Features.Team;
using Tharga.Team.Blazor.Features.User;
using Tharga.Team.Blazor.Framework;
using Tharga.Toolkit;

namespace Tharga.Team.Blazor.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class DisplayTimeZoneCollection
{
    public const string Name = "DisplayTimeZone";
}

/// <summary>
/// Every view shows clock times in <see cref="DisplayTimeZone"/>, so a host running in UTC can show its users' own clock (Tharga/Team#666).
/// Day boundaries follow the same zone.
/// </summary>
[Collection(DisplayTimeZoneCollection.Name)]
public class DisplayTimeZoneTests : BunitContext
{
    private const string NewYork = "America/New_York";
    private static readonly Regex ServerClock = new(@"\.ToLocalTime\(\)|\bDateTime\.(Now|Today)\b|\bDateTimeOffset\.Now\b|\bTimeZoneInfo\.Local\b", RegexOptions.Compiled);

    private static readonly DateTime WinterHour = new(2026, 11, 17, 13, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime SummerHour = new(2026, 7, 1, 13, 0, 0, DateTimeKind.Utc);

    private static TimeZoneInfo Zone => TimeZoneInfo.FindSystemTimeZoneById(NewYork);

    public DisplayTimeZoneTests()
    {
        DisplayTimeZone.Current = Zone;
    }

    protected override void Dispose(bool disposing)
    {
        DisplayTimeZone.Current = null;
        base.Dispose(disposing);
    }

    [Theory]
    [InlineData(false, "2026-11-17 08:00")]
    [InlineData(true, "2026-07-01 09:00")]
    public void TheTemporaryConsentNotice_GivesTheExpiryInTheDisplayZone(bool summer, string expected)
    {
        var expiresAt = summer ? SummerHour : WinterHour;
        var team = new Mock<ITeam>();
        team.SetupGet(x => x.ConsentedRoles).Returns(["Developer"]);
        team.SetupGet(x => x.ConsentAccessLevel).Returns(AccessLevel.Administrator);
        team.SetupGet(x => x.TemporaryConsent).Returns(new TemporaryConsent { ExpiresAt = expiresAt });

        var notice = TeamAccessRequestGate.TemporaryConsentNotice(team.Object, AccessLevel.Viewer, expiresAt.AddHours(-1), TextSet.Empty);

        Assert.Contains(expected, notice);
    }

    [Fact]
    public void TheAuditTodayPeriod_StartsAtMidnightInTheDisplayZone()
    {
        var from = AuditPeriod.ResolveFrom(AuditPeriod.Today, WinterHour, Zone);

        Assert.Equal(new DateTime(2026, 11, 17, 5, 0, 0, DateTimeKind.Utc), from);
    }

    [Fact]
    public void TheAuditTodayPeriod_AfterMidnightInTheDisplayZone_IsAlreadyTheNextDay()
    {
        var justAfterMidnightInNewYork = new DateTime(2026, 11, 18, 5, 30, 0, DateTimeKind.Utc);

        var from = AuditPeriod.ResolveFrom(AuditPeriod.Today, justAfterMidnightInNewYork, Zone);

        Assert.Equal(new DateTime(2026, 11, 18, 5, 0, 0, DateTimeKind.Utc), from);
    }

    [Theory]
    [InlineData(false, "2026-11-16")]
    [InlineData(true, "11-16 22:00")]
    public void TheAuditChartBuckets_FollowTheDisplayZone(bool hourly, string expected)
    {
        var earlyInTheUtcDay = new DateTime(2026, 11, 17, 3, 30, 0, DateTimeKind.Utc);

        Assert.Equal(expected, AuditLogView.ChartBucket(earlyInTheUtcDay, hourly));
    }

    [Fact]
    public void TheMailLogFilter_ReadsItsDaysInTheDisplayZone_WhenNoZoneIsGiven()
    {
        var filter = UserMailLogQuery.Build(null, null, null, new DateTime(2026, 11, 17), null, null, null);

        Assert.Equal(new DateTime(2026, 11, 17, 5, 0, 0, DateTimeKind.Utc), filter.From);
    }

    [Fact]
    public void AViewWithoutATimeTemplate_ShowsTheTimeInTheDisplayZone()
    {
        var messages = new Mock<IUserMessageService>();
        messages.Setup(x => x.GetChoicesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new UserMessageChoices
        {
            Teams = [], Categories = [], Limits = new UserMessageLimits { MaxAttachmentCount = 1, MaxAttachmentBytes = 1, MaxBodyLength = 1 }
        });
        messages.Setup(x => x.GetSentAsync(It.IsAny<string>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ReturnsAsync(new SentUserMessagePage
        {
            Items = [new SentUserMessage { Id = "m-1", Subject = "Maintenance", Category = "news", RecipientCount = 1, SentAt = WinterHour, Recipients = new UserMessageRecipients(), Outcomes = new UserMailOutcomes() }]
        });
        Services.AddSingleton(messages.Object);
        Services.AddSingleton<IThargaTextProvider, DefaultThargaTextProvider>();
        Services.AddSingleton(Mock.Of<Blazored.LocalStorage.ILocalStorageService>());
        Services.AddRadzenComponents();
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("Server", true));

        var view = Render<UserMessageLogView>();

        view.WaitForAssertion(() => Assert.Contains(WinterHour.ToDisplayTime().ToString("g"), view.Find("[data-time='m-1']").TextContent));
        Assert.DoesNotContain(WinterHour.ToString("g"), view.Find("[data-time='m-1']").TextContent);
    }

    [Fact]
    public void TheRegistrationOption_SetsTheDisplayZone()
    {
        DisplayTimeZone.Current = null;
        var services = new ServiceCollection();

        services.AddThargaTeamBlazor(o => o.DisplayTimeZone = Zone);

        Assert.Equal(NewYork, DisplayTimeZone.Current.Id);
    }

    [Fact]
    public void WithoutTheRegistrationOption_TheDisplayZoneIsLeftAlone()
    {
        DisplayTimeZone.Current = null;
        var services = new ServiceCollection();

        services.AddThargaTeamBlazor();

        Assert.Equal(TimeZoneInfo.Local.Id, DisplayTimeZone.Current.Id);
    }

    [Fact]
    public void NoCodeInThePackageReadsTheServerClockOrZone()
    {
        var root = PackageRoot();
        var files = Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
            .Where(x => x.EndsWith(".razor", StringComparison.Ordinal) || x.EndsWith(".cs", StringComparison.Ordinal))
            .Where(x => !x.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !x.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .ToArray();

        var offenders = files
            .SelectMany(file => File.ReadLines(file).Select((line, index) => (file, line, number: index + 1)))
            .Where(x => ServerClock.IsMatch(x.line))
            .Select(x => $"{Path.GetRelativePath(root, x.file)}:{x.number}: {x.line.Trim()}")
            .ToArray();

        Assert.NotEmpty(files);
        Assert.Empty(offenders);
    }

    private static string PackageRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Tharga.Team.Blazor")))
            dir = dir.Parent;

        Assert.NotNull(dir);
        return Path.Combine(dir.FullName, "Tharga.Team.Blazor");
    }
}
