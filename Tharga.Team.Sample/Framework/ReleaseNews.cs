using System.Reflection;
using MongoDB.Driver;
using Quilt4Net.Toolkit.Features.ReleaseNotes;
using Tharga.Team.MongoDB;
using Tharga.Team.Sample.Framework.Team;

namespace Tharga.Team.Sample.Framework;

/// <summary>
/// What is new for the signed-in user: the releases after the one they last saw, up to the one that is running.
/// </summary>
/// <remarks>
/// Quilt4Net keeps the release notes. What each user has seen is the application's to remember, here on the user record.
/// Every member acts on the signed-in user alone.
/// </remarks>
public sealed class ReleaseNews(IReleaseNoteService releaseNotes, IUserService userService, IUserRepositoryCollection<UserEntity> users, IHostEnvironment environment, IConfiguration configuration)
{
    /// <summary>The running version, without the commit the build adds after a plus sign.</summary>
    public static string CurrentVersion { get; } = typeof(ReleaseNews).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];

    /// <summary>Raised when the user has seen the news, or turned the badge on or off.</summary>
    public event EventHandler Changed;

    /// <summary>The releases the user has not seen, newest first; empty when there are none or nobody is signed in.</summary>
    public async Task<ReleaseNoteDeltaDto> GetUnseenAsync()
    {
        var user = await GetUserAsync();
        if (user == null) return ReleaseNoteDeltaDto.Empty;

        var lastSeen = user.LastSeenRelease;
        if (lastSeen == null)
        {
            lastSeen = configuration["ReleaseNews:NewUserStartsAt"] ?? CurrentVersion;
            await SetAsync(user, x => x.LastSeenRelease, lastSeen);
        }

        return await releaseNotes.GetRangeAsync(lastSeen, CurrentVersion, Query);
    }

    /// <summary>The notes of the running version, or null when it has none.</summary>
    public Task<ReleaseNoteDto> GetCurrentAsync() => releaseNotes.GetVersionAsync(CurrentVersion, Query);

    /// <summary>Remembers that the user has seen <paramref name="news"/>. An empty answer changes nothing, since it can also mean that the server did not answer.</summary>
    public async Task SetSeenAsync(ReleaseNoteDeltaDto news)
    {
        if (!news.HasNews) return;

        var user = await GetUserAsync();
        if (user == null) return;

        await SetAsync(user, x => x.LastSeenRelease, news.LatestVersion);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Whether the user wants the badge. On until they turn it off.</summary>
    public async Task<bool> GetShowBadgeAsync() => await GetUserAsync() is { HideReleaseBadge: false };

    /// <summary>Turns the badge on or off for the user.</summary>
    public async Task SetShowBadgeAsync(bool show)
    {
        var user = await GetUserAsync();
        if (user == null) return;

        await SetAsync(user, x => x.HideReleaseBadge, !show);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    // Nothing is released to a developer's own machine, so there every posted version counts.
    private ReleaseNoteQuery Query => new() { Environment = environment.IsDevelopment() ? null : environment.EnvironmentName };

    private async Task<UserEntity> GetUserAsync()
    {
        var key = (await userService.GetCurrentUserAsync())?.Key;
        return key == null ? null : await users.GetOneAsync(x => x.Key == key);
    }

    private Task SetAsync<T>(UserEntity user, System.Linq.Expressions.Expression<Func<UserEntity, T>> field, T value)
        => users.UpdateOneAsync(Builders<UserEntity>.Filter.Eq(x => x.Key, user.Key), Builders<UserEntity>.Update.Set(field, value));
}
