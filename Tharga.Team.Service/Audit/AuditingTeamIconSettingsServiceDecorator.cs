using System.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace Tharga.Team.Service.Audit;

/// <summary>
/// Records changes to a team's own Gravatar choice, against the team. Reads pass through unlogged.
/// </summary>
/// <remarks>
/// The metadata carries the values saved, as the host setting's entry does. A value the team left to the host is
/// recorded as empty.
/// </remarks>
internal sealed class AuditingTeamIconSettingsServiceDecorator(ITeamIconSettingsService inner, CompositeAuditLogger auditLogger, IHttpContextAccessor httpContextAccessor) : ITeamIconSettingsService
{
    internal const string Feature = "teamiconsettings";
    internal const string SaveAction = "save";

    public Task<TeamIconSettings> GetAsync(string teamKey) => inner.GetAsync(teamKey);

    public async Task SaveAsync(string teamKey, TeamIconSettings settings)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            await inner.SaveAsync(teamKey, settings);
            Log(teamKey, settings, sw.ElapsedMilliseconds, true);
        }
        catch (Exception e)
        {
            Log(teamKey, settings, sw.ElapsedMilliseconds, false, e.Message);
            throw;
        }
    }

    private void Log(string teamKey, TeamIconSettings settings, long durationMs, bool success, string errorMessage = null)
    {
        var metadata = new Dictionary<string, string>
        {
            { AuditMetadataKeys.IconGravatarEnabled, settings?.GravatarEnabled?.ToString() ?? string.Empty },
            { AuditMetadataKeys.IconGravatarStyle, settings?.GravatarStyle ?? string.Empty }
        };

        auditLogger.Log(AuditHelper.BuildEntry(httpContextAccessor, Feature, SaveAction, nameof(SaveAsync), durationMs, success, errorMessage, teamKey, metadata));
    }
}
