using Quilt4Net.Toolkit.Features.ReleaseNotes;

namespace Tharga.Team.Sample.Framework;

/// <summary>
/// Example releases, so the release news can be tried without a Quilt4Net key. With a key, Quilt4Net's own service is used instead.
/// </summary>
internal sealed class SampleReleaseNoteService : IReleaseNoteService
{
    private static readonly ReleaseNoteDto[] _notes =
    [
        Note("1.3.0", 14, null, (ReleaseNoteLabels.Feature, "A page that lists what is new since you were last here."), (ReleaseNoteLabels.Feature, "A setting on your profile that turns the badge off.")),
        Note("1.2.1", 9, null, (ReleaseNoteLabels.Bugfix, "Long team names are shown on one line in the team selector.")),
        Note("1.2.0", 2, "The API pages are now **one page** with tabs.", (ReleaseNoteLabels.Feature, "A prompt that connects your agent to the team."), (ReleaseNoteLabels.Technical, "Faster start.")),
        Note("1.0.0", 1, "The first version.")
    ];

    public Task<ReleaseNoteDeltaDto> GetRangeAsync(string fromVersion, string toVersion = null, ReleaseNoteQuery query = null, CancellationToken cancellationToken = default)
    {
        if (!SemanticVersion.TryParse(fromVersion, out var from)) return Task.FromResult(ReleaseNoteDeltaDto.Empty);

        var to = SemanticVersion.TryParse(toVersion, out var parsed) ? parsed : null;
        ReleaseNoteDto[] notes = [.. _notes.Where(x => SemanticVersion.Parse(x.Version) > from && (to == null || SemanticVersion.Parse(x.Version) <= to))];

        return Task.FromResult(new ReleaseNoteDeltaDto { SinceVersion = fromVersion, ToVersion = toVersion, LatestVersion = notes.FirstOrDefault()?.Version, Notes = notes });
    }

    public Task<ReleaseNoteDto> GetVersionAsync(string version, ReleaseNoteQuery query = null, CancellationToken cancellationToken = default)
        => Task.FromResult(_notes.FirstOrDefault(x => x.Version == version));

    public Task<ReleaseNoteDeltaDto> GetDeltaAsync(string sinceVersion, bool includePreRelease = false, string application = null, CancellationToken cancellationToken = default)
        => GetRangeAsync(sinceVersion, cancellationToken: cancellationToken);

    public Task<ReleaseNoteDto> GetAsync(string version, string application = null, CancellationToken cancellationToken = default)
        => GetVersionAsync(version, cancellationToken: cancellationToken);

    private static ReleaseNoteDto Note(string version, int day, string markdown, params (string Label, string Text)[] changes) => new()
    {
        Version = version,
        PublishedUtc = new DateTime(2026, 12, day, 0, 0, 0, DateTimeKind.Utc),
        Markdown = markdown,
        Changes = [.. changes.Select(x => new ReleaseNoteChangeDto { Label = x.Label, Text = x.Text })],
        Releases = []
    };
}
