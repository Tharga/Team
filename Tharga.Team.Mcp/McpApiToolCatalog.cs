using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Server;
using Tharga.Mcp;
using Tharga.Team.Service;

namespace Tharga.Team.Mcp;

/// <summary>The tools of this application's MCP server: those of the registered providers, and those registered with the SDK.</summary>
/// <remarks>A tool of the SDK's with an authorization requirement of its own is left out, since whether the caller meets it is not known here.</remarks>
internal sealed class McpApiToolCatalog(
    ThargaMcpOptions endpoint,
    IOptions<McpTeamOptions> options,
    IEnumerable<IMcpToolProvider> providers,
    IEnumerable<McpServerTool> tools,
    ILogger<McpApiToolCatalog> logger = null) : IApiToolCatalog
{
    public string EndpointPath => endpoint.EndpointBasePath;

    public async Task<ApiToolDescription[]> GetToolsAsync(ClaimsPrincipal caller, string teamKey, CancellationToken cancellationToken = default)
    {
        var context = new TeamMcpContext(caller, McpScope.Team, options.Value.DeveloperRole, teamKey);

        var offered = tools
            .Where(x => !x.Metadata.OfType<IAuthorizeData>().Any())
            .Select(x => new ApiToolDescription { Name = x.ProtocolTool.Name, Description = x.ProtocolTool.Description })
            .ToList();

        foreach (var provider in providers.Where(x => x.Scope != McpScope.System))
        {
            try
            {
                offered.AddRange((await provider.ListToolsAsync(context, cancellationToken)).Select(x => new ApiToolDescription { Name = x.Name, Description = x.Description }));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger?.LogWarning(e, "The tools of {Provider} could not be listed, and are left out of the API page.", provider.GetType().Name);
            }
        }

        return [.. offered.DistinctBy(x => x.Name).OrderBy(x => x.Name, StringComparer.Ordinal)];
    }
}
