using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// Fails startup when system role assignments are switched on with nowhere to keep them (Tharga/Team#607).
/// </summary>
/// <remarks>
/// Without a store the first request of every signed-in person would fail in the claims path, far from the cause. <c>Tharga.Team.MongoDB</c>
/// registers one; a host keeping assignments elsewhere registers its own.
/// </remarks>
internal sealed class SystemRoleAssignmentWiringCheck(IServiceProvider services) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        var registered = services.GetService<IServiceProviderIsService>();
        if (registered?.IsService(typeof(ISystemRoleAssignmentService)) != true || registered.IsService(typeof(ISystemRoleAssignmentStore))) return Task.CompletedTask;

        throw new InvalidOperationException(
            $"System role assignments are switched on (o.EnableSystemRoleAssignments), but no {nameof(ISystemRoleAssignmentStore)} is registered to keep them. " +
            $"Call AddThargaTeamRepository from Tharga.Team.MongoDB, or register a store of your own.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
