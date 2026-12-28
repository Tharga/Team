using System.Security.Claims;

namespace Tharga.Team.Service;

/// <summary>
/// The tools the application's MCP server offers, for a page that tells users about them.
/// </summary>
/// <remarks>
/// <para>
/// <b>Filtered.</b> Holds the tools a team is offered, and leaves out those for system administrators. It only
/// describes: calling a tool goes through the MCP server, which checks the call.
/// </para>
/// <para>
/// Registered by <c>AddTeam</c> in Tharga.Team.Mcp, and not at all in an application without MCP. That is how the API
/// components know whether there is a server to tell about.
/// </para>
/// </remarks>
public interface IApiToolCatalog
{
    /// <summary>Where the MCP server is, relative to the application's address, such as <c>/mcp</c>.</summary>
    string EndpointPath { get; }

    /// <summary>The tools a key of the team <paramref name="teamKey"/> is offered, by name, for <paramref name="caller"/> to read about.</summary>
    Task<ApiToolDescription[]> GetToolsAsync(ClaimsPrincipal caller, string teamKey, CancellationToken cancellationToken = default);
}
