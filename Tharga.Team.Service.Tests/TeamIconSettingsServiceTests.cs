using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute.ExceptionExtensions;
using Tharga.Team.Service.Audit;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// A team's own Gravatar choice: what is stored and applied, what is refused, who may change it, and what the audit
/// log records.
/// </summary>
public class TeamIconSettingsServiceTests
{
    private sealed class RecordingStore : ITeamIconSettingsStore
    {
        public Dictionary<string, TeamIconSettings> Stored { get; } = new();
        public Exception Fails { get; init; }

        public Task<TeamIconSettings> LoadAsync(string teamKey, CancellationToken cancellationToken = default)
            => Task.FromResult(Stored.GetValueOrDefault(teamKey));

        public Task SaveAsync(string teamKey, TeamIconSettings settings, CancellationToken cancellationToken = default)
        {
            if (Fails != null) return Task.FromException(Fails);
            Stored[teamKey] = settings;
            return Task.CompletedTask;
        }
    }

    private static readonly IconSubject MemberOfTeamA = new() { Kind = IconKind.User, Key = "u1", EMail = "someone@example.com", TeamKey = "team-a" };

    private static IconSettings Allowing() => new() { AllowTeamOverride = true, GravatarEnabled = true };

    private static TeamIconSettingsCache Cache() => new(TimeSpan.FromMinutes(15));

    [Fact]
    public async Task Save_StoresTheChoice_AndAvatarsFollowItAtOnce()
    {
        var settings = Allowing();
        var cache = Cache();
        var store = new RecordingStore();
        var source = new GravatarIconSource(new GravatarChoiceReader(settings, cache, store));
        Assert.NotNull(await source.ResolveAsync(MemberOfTeamA));

        await new TeamIconSettingsService(settings, cache, store).SaveAsync("team-a", new TeamIconSettings { GravatarEnabled = false });

        Assert.False(store.Stored["team-a"].GravatarEnabled);
        Assert.Null(await source.ResolveAsync(MemberOfTeamA));
    }

    /// <remarks>
    /// The host decides whether teams may choose. A team that could save a choice the host never allowed would find it
    /// applied the day the host turns choices on, without having made it under the host's terms.
    /// </remarks>
    [Fact]
    public async Task Save_WhileTheHostDoesNotAllowIt_IsRefused()
    {
        var store = new RecordingStore();

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => new TeamIconSettingsService(new IconSettings(), Cache(), store).SaveAsync("team-a", new TeamIconSettings { GravatarEnabled = true }));

        Assert.Empty(store.Stored);
    }

    [Fact]
    public async Task Save_UnknownStyle_IsRefused()
    {
        var store = new RecordingStore();

        var e = await Assert.ThrowsAsync<ArgumentException>(
            () => new TeamIconSettingsService(Allowing(), Cache(), store).SaveAsync("team-a", new TeamIconSettings { GravatarStyle = "identicorn" }));

        Assert.Contains("identicorn", e.Message);
        Assert.Empty(store.Stored);
    }

    [Fact]
    public async Task Save_ABlankStyle_IsStoredAsFollowingTheHost()
    {
        var store = new RecordingStore();

        await new TeamIconSettingsService(Allowing(), Cache(), store).SaveAsync("team-a", new TeamIconSettings { GravatarEnabled = true, GravatarStyle = " " });

        Assert.Null(store.Stored["team-a"].GravatarStyle);
    }

    [Fact]
    public async Task Save_WhenTheStoreFails_AvatarsKeepTheOldChoice()
    {
        var settings = Allowing();
        var cache = Cache();
        var store = new RecordingStore { Fails = new InvalidOperationException("no connection") };

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => new TeamIconSettingsService(settings, cache, store).SaveAsync("team-a", new TeamIconSettings { GravatarEnabled = false }));

        Assert.NotNull(await new GravatarIconSource(new GravatarChoiceReader(settings, cache, store)).ResolveAsync(MemberOfTeamA));
    }

    [Fact]
    public async Task Get_ReadsTheStore_NotThisInstancesCopy()
    {
        var cache = Cache();
        cache.Set("team-a", new TeamIconSettings { GravatarEnabled = true });
        var store = new RecordingStore();
        store.Stored["team-a"] = new TeamIconSettings { GravatarEnabled = false, GravatarStyle = GravatarStyles.Retro };

        var read = await new TeamIconSettingsService(Allowing(), cache, store).GetAsync("team-a");

        Assert.Equal(new TeamIconSettings { GravatarEnabled = false, GravatarStyle = GravatarStyles.Retro }, read);
    }

    [Fact]
    public async Task Get_ATeamThatNeverChose_FollowsTheHost()
    {
        var read = await new TeamIconSettingsService(Allowing(), Cache(), new RecordingStore()).GetAsync("team-a");

        Assert.False(read.IsSet);
    }

    [Fact]
    public async Task WithoutAStore_TheChoiceStillApplies()
    {
        var settings = Allowing();
        var cache = Cache();
        var service = new TeamIconSettingsService(settings, cache);

        await service.SaveAsync("team-a", new TeamIconSettings { GravatarEnabled = false });

        Assert.False((await service.GetAsync("team-a")).GravatarEnabled);
        Assert.Null(await new GravatarIconSource(new GravatarChoiceReader(settings, cache)).ResolveAsync(MemberOfTeamA));
    }

    [Fact]
    public void EveryMember_RequiresTeamManage_OnTheTeamNamedFirst()
    {
        var members = typeof(ITeamIconSettingsService).GetMethods();

        Assert.NotEmpty(members);
        Assert.All(members, m =>
        {
            var attribute = m.GetCustomAttributes(typeof(RequireScopeAttribute), true).Cast<RequireScopeAttribute>().SingleOrDefault();
            Assert.NotNull(attribute);
            Assert.Equal(TeamScopes.Manage, attribute.Scope);
        });
        ServiceScopeValidation.Validate(typeof(ITeamIconSettingsService), ServiceScopeKind.Team);
    }

    [Fact]
    public async Task Registered_AManagerOfTheTeam_MayChangeIt()
    {
        var (service, store, _) = Registered(teamKey: "team-a", TeamScopes.Manage);

        await service.SaveAsync("team-a", new TeamIconSettings { GravatarEnabled = false });

        Assert.False(store.Stored["team-a"].GravatarEnabled);
    }

    [Fact]
    public async Task Registered_AManagerOfAnotherTeam_IsRefused()
    {
        var (service, store, _) = Registered(teamKey: "team-a", TeamScopes.Manage);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveAsync("team-b", new TeamIconSettings { GravatarEnabled = false }));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.GetAsync("team-b"));

        Assert.Empty(store.Stored);
    }

    [Fact]
    public async Task Registered_AMemberWithoutTeamManage_IsRefused()
    {
        var (service, store, _) = Registered(teamKey: "team-a", TeamScopes.Read);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => service.SaveAsync("team-a", new TeamIconSettings { GravatarEnabled = false }));

        Assert.Empty(store.Stored);
    }

    [Fact]
    public async Task Registered_ASave_IsAuditedAgainstTheTeam_WithTheValuesSaved()
    {
        var (service, _, audit) = Registered(teamKey: "team-a", TeamScopes.Manage);

        await service.SaveAsync("team-a", new TeamIconSettings { GravatarEnabled = true, GravatarStyle = GravatarStyles.Wavatar });

        var entry = Assert.Single(audit.Entries, x => x.Feature == AuditingTeamIconSettingsServiceDecorator.Feature);
        Assert.Equal(AuditingTeamIconSettingsServiceDecorator.SaveAction, entry.Action);
        Assert.Equal("team-a", entry.TeamKey);
        Assert.True(entry.Success);
        Assert.Equal("True", entry.Metadata[AuditMetadataKeys.IconGravatarEnabled]);
        Assert.Equal(GravatarStyles.Wavatar, entry.Metadata[AuditMetadataKeys.IconGravatarStyle]);
    }

    [Fact]
    public async Task Audit_AValueLeftToTheHost_IsRecordedEmpty_AndAFailureIsRecordedToo()
    {
        var inner = Substitute.For<ITeamIconSettingsService>();
        inner.SaveAsync("team-a", Arg.Any<TeamIconSettings>()).ThrowsAsync(new InvalidOperationException("not allowed"));
        var (logger, backend) = FakeAuditLoggerFactory.Create();
        var sut = new AuditingTeamIconSettingsServiceDecorator(inner, logger, Substitute.For<IHttpContextAccessor>());

        await Assert.ThrowsAsync<InvalidOperationException>(() => sut.SaveAsync("team-a", TeamIconSettings.None));
        await sut.GetAsync("team-a");

        var entry = Assert.Single(backend.Entries);
        Assert.False(entry.Success);
        Assert.Contains("not allowed", entry.ErrorMessage);
        Assert.Equal(string.Empty, entry.Metadata[AuditMetadataKeys.IconGravatarEnabled]);
        Assert.Equal(string.Empty, entry.Metadata[AuditMetadataKeys.IconGravatarStyle]);
    }

    private static (ITeamIconSettingsService Service, RecordingStore Store, FakeAuditBackend Audit) Registered(string teamKey, params string[] scopes)
    {
        var claims = new List<Claim> { new(TeamClaimTypes.TeamKey, teamKey) };
        claims.AddRange(scopes.Select(x => new Claim(TeamClaimTypes.Scope, x)));
        var accessor = Substitute.For<IHttpContextAccessor>();
        accessor.HttpContext.Returns(new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Test")) });

        var store = new RecordingStore();
        var (logger, backend) = FakeAuditLoggerFactory.Create();
        var services = new ServiceCollection();
        services.AddSingleton(accessor);
        services.AddSingleton(Allowing());
        services.AddSingleton<ITeamIconSettingsStore>(store);
        services.AddSingleton(logger);
        services.AddLogging();
        services.AddThargaIconSettings();

        return (services.BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<ITeamIconSettingsService>(), store, backend);
    }
}
