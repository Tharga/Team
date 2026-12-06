using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Tharga.Team.Service.Audit;

namespace Tharga.Team.Service;

public static class SystemRoleAssignmentRegistration
{
    /// <summary>
    /// Registers <see cref="ISystemRoleAssignmentService"/> (Tharga/Team#607): the service, the audit decorator when audit is
    /// configured, and the <c>ScopeProxy</c> that enforces the system <c>users:manage</c> grant. <c>AddThargaTeam</c> calls this for
    /// <c>o.EnableSystemRoleAssignments</c>.
    /// </summary>
    /// <remarks>
    /// Needs an <see cref="ISystemRoleAssignmentStore"/>, which <c>Tharga.Team.MongoDB</c> registers. The proxy is outermost, so an
    /// unauthorized call is refused before the decorator records it as done, as for <see cref="IconSettingsRegistration"/>.
    /// </remarks>
    public static IServiceCollection AddThargaSystemRoleAssignments(this IServiceCollection services)
    {
        ServiceScopeValidation.Validate(typeof(ISystemRoleAssignmentService), ServiceScopeKind.System);

        services.AddHttpContextAccessor();
        services.TryAddScoped<ITeamPrincipalAccessor, HttpContextTeamPrincipalAccessor>();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddScoped<SystemRoleAssignmentService>();

        services.TryAddScoped<ISystemRoleAssignmentService>(sp =>
        {
            ISystemRoleAssignmentService inner = sp.GetRequiredService<SystemRoleAssignmentService>();

            var auditLogger = sp.GetService<CompositeAuditLogger>();
            if (auditLogger != null)
                inner = new AuditingSystemRoleAssignmentServiceDecorator(inner, auditLogger, sp.GetRequiredService<IHttpContextAccessor>());

            var principalAccessor = sp.GetRequiredService<ITeamPrincipalAccessor>();
            var defaultAuditMode = sp.GetService<IOptions<AuditOptions>>()?.Value.DefaultAuditMode ?? AuditMode.Access;

            return ScopeProxy<ISystemRoleAssignmentService>.Create(inner, principalAccessor, ServiceScopeKind.System, auditLogger, defaultAuditMode);
        });

        return services;
    }
}
