using System.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace Tharga.Team.Service.Audit;

/// <summary>
/// Decorator that records every assignment and revoke of a system role, refused ones included, with the user and the role
/// (Tharga/Team#607). Reads pass through unlogged.
/// </summary>
/// <remarks>
/// <b>Who and which role are the point.</b> The scope proxy records that the method was called, not on whom or what; "somebody
/// changed a role" answers nothing when the question, asked later, is how a person came to hold it.
/// </remarks>
public class AuditingSystemRoleAssignmentServiceDecorator : ISystemRoleAssignmentService
{
    private readonly ISystemRoleAssignmentService _inner;
    private readonly CompositeAuditLogger _auditLogger;
    private readonly IHttpContextAccessor _httpContextAccessor;

    private const string Feature = "systemrole";

    public AuditingSystemRoleAssignmentServiceDecorator(ISystemRoleAssignmentService inner, CompositeAuditLogger auditLogger, IHttpContextAccessor httpContextAccessor)
    {
        _inner = inner;
        _auditLogger = auditLogger;
        _httpContextAccessor = httpContextAccessor;
    }

    public Task<IReadOnlyList<SystemRoleAssignment>> GetAssignmentsAsync(CancellationToken cancellationToken = default) => _inner.GetAssignmentsAsync(cancellationToken);

    public Task<IReadOnlyList<AssignableSystemRole>> GetAssignableRolesAsync(CancellationToken cancellationToken = default) => _inner.GetAssignableRolesAsync(cancellationToken);

    public Task<bool> AssignAsync(string userKey, string roleName, CancellationToken cancellationToken = default)
        => AuditAsync("assign", nameof(AssignAsync), userKey, roleName, () => _inner.AssignAsync(userKey, roleName, cancellationToken));

    public Task<bool> RevokeAsync(string userKey, string roleName, CancellationToken cancellationToken = default)
        => AuditAsync("revoke", nameof(RevokeAsync), userKey, roleName, () => _inner.RevokeAsync(userKey, roleName, cancellationToken));

    private async Task<bool> AuditAsync(string action, string methodName, string userKey, string roleName, Func<Task<bool>> change)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            var changed = await change();
            sw.Stop();
            Log(action, methodName, sw.ElapsedMilliseconds, true, userKey, roleName, changed);
            return changed;
        }
        catch (Exception e)
        {
            sw.Stop();
            Log(action, methodName, sw.ElapsedMilliseconds, false, userKey, roleName, changed: null, e.Message);
            throw;
        }
    }

    private void Log(string action, string methodName, long durationMs, bool success, string userKey, string roleName, bool? changed, string errorMessage = null)
    {
        var metadata = new Dictionary<string, string>
        {
            [AuditMetadataKeys.UserKey] = userKey,
            [AuditMetadataKeys.SystemRoleName] = roleName
        };
        if (changed != null) metadata[AuditMetadataKeys.SystemRoleChanged] = changed.Value.ToString();

        _auditLogger.Log(AuditHelper.BuildEntry(_httpContextAccessor, Feature, action, methodName, durationMs, success, errorMessage, teamKey: null, metadata,
            targetKind: AuditTargetKinds.User, targetKey: userKey));
    }
}
