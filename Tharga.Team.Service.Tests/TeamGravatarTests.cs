namespace Tharga.Team.Service.Tests;

/// <summary>
/// A team's own Gravatar choice: when it applies to an avatar, when the host's applies instead, and how long a stored
/// choice is trusted before it is read again.
/// </summary>
public class TeamGravatarTests
{
    private const string Email = "someone@example.com";
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    private sealed class FakeStore : ITeamIconSettingsStore
    {
        public Dictionary<string, TeamIconSettings> Stored { get; } = new();
        public int Loads { get; private set; }
        public Exception Fails { get; set; }
        public TeamAccessKind? AccessDuringLoad { get; private set; }

        public Task<TeamIconSettings> LoadAsync(string teamKey, CancellationToken cancellationToken = default)
        {
            Loads++;
            AccessDuringLoad = TeamAccess.Current?.Kind;
            if (Fails != null) return Task.FromException<TeamIconSettings>(Fails);
            return Task.FromResult(Stored.GetValueOrDefault(teamKey));
        }

        public Task SaveAsync(string teamKey, TeamIconSettings settings, CancellationToken cancellationToken = default)
        {
            Stored[teamKey] = settings;
            return Task.CompletedTask;
        }
    }

    private sealed class ManualTime(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now += by;
    }

    private static IconSubject Member(string teamKey = "team-a") => new() { Kind = IconKind.User, Key = "u1", EMail = Email, TeamKey = teamKey };

    private static IconSettings Host(bool allow = true, bool enabled = true, string style = GravatarStyles.Identicon)
        => new() { AllowTeamOverride = allow, GravatarEnabled = enabled, GravatarStyle = style };

    private static GravatarIconSource Source(IconSettings host, ITeamIconSettingsStore store, TeamIconSettingsCache cache = null)
        => new(new GravatarChoiceReader(host, cache ?? new TeamIconSettingsCache(Lifetime), store));

    [Fact]
    public async Task ATeamThatTurnedItOff_GetsNoGravatar()
    {
        var store = new FakeStore();
        store.Stored["team-a"] = new TeamIconSettings { GravatarEnabled = false };

        Assert.Null(await Source(Host(enabled: true), store).ResolveAsync(Member()));
    }

    [Fact]
    public async Task ATeamThatTurnedItOn_GetsGravatarInItsOwnStyle()
    {
        var store = new FakeStore();
        store.Stored["team-a"] = new TeamIconSettings { GravatarEnabled = true, GravatarStyle = GravatarStyles.Retro };

        var image = await Source(Host(enabled: false), store).ResolveAsync(Member());

        Assert.Equal(GravatarIconSource.AvatarUrl(Email, GravatarStyles.Retro), image?.Url);
    }

    [Fact]
    public async Task AValueTheTeamLeftOpen_FollowsTheHost()
    {
        var store = new FakeStore();
        store.Stored["team-a"] = new TeamIconSettings { GravatarEnabled = true };

        var image = await Source(Host(enabled: false, style: GravatarStyles.MonsterId), store).ResolveAsync(Member());

        Assert.Equal(GravatarIconSource.AvatarUrl(Email, GravatarStyles.MonsterId), image?.Url);
    }

    [Fact]
    public async Task WhileTheHostDoesNotAllowIt_ATeamsChoiceIsNotEvenRead()
    {
        var store = new FakeStore();
        store.Stored["team-a"] = new TeamIconSettings { GravatarEnabled = false };

        var image = await Source(Host(allow: false), store).ResolveAsync(Member());

        Assert.Equal(GravatarIconSource.AvatarUrl(Email, GravatarStyles.Identicon), image?.Url);
        Assert.Equal(0, store.Loads);
    }

    [Fact]
    public async Task AnAvatarShownForNoTeam_FollowsTheHost()
    {
        var store = new FakeStore();
        store.Stored["team-a"] = new TeamIconSettings { GravatarEnabled = false };

        var image = await Source(Host(), store).ResolveAsync(Member(teamKey: null));

        Assert.NotNull(image);
        Assert.Equal(0, store.Loads);
    }

    [Fact]
    public async Task AnotherTeamsChoice_DoesNotApply()
    {
        var store = new FakeStore();
        store.Stored["team-a"] = new TeamIconSettings { GravatarEnabled = false };

        Assert.NotNull(await Source(Host(), store).ResolveAsync(Member("team-b")));
    }

    [Fact]
    public async Task AStoredChoice_IsReadOncePerInterval_AndAgainAfterIt()
    {
        var time = new ManualTime(new DateTimeOffset(2026, 12, 11, 8, 0, 0, TimeSpan.Zero));
        var store = new FakeStore();
        store.Stored["team-a"] = new TeamIconSettings { GravatarEnabled = false };
        var source = Source(Host(), store, new TeamIconSettingsCache(Lifetime, time));

        await source.ResolveAsync(Member());
        store.Stored["team-a"] = new TeamIconSettings { GravatarEnabled = true };
        var beforeInterval = await source.ResolveAsync(Member());
        time.Advance(Lifetime);
        var afterInterval = await source.ResolveAsync(Member());

        Assert.Null(beforeInterval);
        Assert.NotNull(afterInterval);
        Assert.Equal(2, store.Loads);
    }

    [Fact]
    public async Task AChoiceMadeOnThisInstance_AppliesAtOnce()
    {
        var store = new FakeStore();
        var cache = new TeamIconSettingsCache(Lifetime);
        var source = Source(Host(), store, cache);
        Assert.NotNull(await source.ResolveAsync(Member()));

        cache.Set("team-a", new TeamIconSettings { GravatarEnabled = false });

        Assert.Null(await source.ResolveAsync(Member()));
        Assert.Equal(1, store.Loads);
    }

    /// <remarks>
    /// A team whose choice cannot be read gets the host's setting rather than no avatar at all, which is all a fresh
    /// instance can know; a team read before keeps what was read, which is the last known good value.
    /// </remarks>
    [Fact]
    public async Task WhenTheStoreFails_TheLastKnownChoiceStands_OrElseTheHosts()
    {
        var time = new ManualTime(new DateTimeOffset(2026, 12, 11, 8, 0, 0, TimeSpan.Zero));
        var store = new FakeStore();
        store.Stored["team-a"] = new TeamIconSettings { GravatarEnabled = false };
        var source = Source(Host(), store, new TeamIconSettingsCache(Lifetime, time));
        await source.ResolveAsync(Member());

        store.Fails = new InvalidOperationException("no connection");
        time.Advance(Lifetime);

        Assert.Null(await source.ResolveAsync(Member()));
        Assert.NotNull(await source.ResolveAsync(Member("team-b")));
    }

    /// <remarks>
    /// The read has no caller to authorize: it happens while an avatar renders, for whichever team the avatar is shown
    /// for. It says so, so the database's access guard lets it through and a reviewer can find it.
    /// </remarks>
    [Fact]
    public async Task TheStoreRead_IsDeclaredAsUnchecked()
    {
        var store = new FakeStore();

        await Source(Host(), store).ResolveAsync(Member());

        Assert.Equal(TeamAccessKind.Unchecked, store.AccessDuringLoad);
        Assert.Null(TeamAccess.Current);
    }

    [Fact]
    public async Task WithoutAStore_AChoiceMadeHere_Stays()
    {
        var time = new ManualTime(new DateTimeOffset(2026, 12, 11, 8, 0, 0, TimeSpan.Zero));
        var cache = new TeamIconSettingsCache(Lifetime, time);
        cache.Set("team-a", new TeamIconSettings { GravatarEnabled = false });

        time.Advance(Lifetime * 4);

        Assert.Null(await Source(Host(), null, cache).ResolveAsync(Member()));
    }

    [Fact]
    public async Task TheSourceBuiltWithoutTeamSupport_FollowsTheHost()
    {
        var image = await new GravatarIconSource(Host(enabled: true)).ResolveAsync(Member());

        Assert.Equal(GravatarIconSource.AvatarUrl(Email, GravatarStyles.Identicon), image?.Url);
    }

    [Fact]
    public void NoChoice_IsNotSet()
    {
        Assert.False(TeamIconSettings.None.IsSet);
        Assert.False(new TeamIconSettings { GravatarStyle = " " }.IsSet);
        Assert.True(new TeamIconSettings { GravatarEnabled = false }.IsSet);
        Assert.True(new TeamIconSettings { GravatarStyle = GravatarStyles.Retro }.IsSet);
    }
}
