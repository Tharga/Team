using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Tharga.Team.Service;

namespace Tharga.Team.Email.Mailbox;

/// <summary>Registers what lets a team use a mail server of its own.</summary>
public static class TeamMailServerRegistration
{
    /// <summary>Registers <see cref="ITeamMailServerService"/>, and how teams' servers are connected to.</summary>
    /// <remarks>Used with <see cref="TeamMailboxRegistration.AddThargaTeamMailbox"/>, which registers the scope the service asks for; without it nobody holds that scope and every test is refused.</remarks>
    public static IServiceCollection AddThargaTeamMailServers(this IServiceCollection services, Action<TeamMailServerOptions> configure = null)
    {
        services.AddOptions();
        if (configure != null) services.Configure(configure);

        services.TryAddSingleton(sp => new GuardedMailConnector(sp.GetRequiredService<IOptions<TeamMailServerOptions>>().Value.ConnectTeamServer ?? PublicMailServerConnector.ConnectAsync));
        services.AddTeamService<ITeamMailServerService, TeamMailServerService>();

        return services;
    }
}
