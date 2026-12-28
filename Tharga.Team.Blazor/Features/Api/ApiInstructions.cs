using System.Text.RegularExpressions;
using Tharga.Team.Service;

namespace Tharga.Team.Blazor.Features.Api;

/// <summary>Builds the commands and configuration of the API components, and the names a host has not set. They name the variable a key is kept in, and never hold a key.</summary>
internal static partial class ApiInstructions
{
    private const string FallbackName = "application";

    /// <summary>The MCP server's name for an application, such as <c>fish-chips-2</c> for "Fish &amp; Chips 2".</summary>
    public static string ServerName(string applicationName)
    {
        var name = NotInAName().Replace((applicationName ?? string.Empty).ToLowerInvariant(), "-").Trim('-');

        return name.Length == 0 ? FallbackName : name;
    }

    /// <summary>The environment variable for an application's key, such as <c>FISH_CHIPS_2_API_KEY</c>.</summary>
    public static string KeyVariable(string applicationName)
    {
        var name = ServerName(applicationName).Replace('-', '_').ToUpperInvariant();

        return $"{(char.IsAsciiDigit(name[0]) ? "_" : string.Empty)}{name}_API_KEY";
    }

    /// <summary>The full address of <paramref name="path"/> in the application.</summary>
    public static string Address(string baseUri, string path) => $"{baseUri}{path?.TrimStart('/')}";

    /// <summary>A call to the REST API, for a shell.</summary>
    public static string RestCommand(string address, string keyVariable) => $"curl -H \"{ApiKeyConstants.HeaderName}: ${keyVariable}\" \"{address}\"";

    /// <summary>The MCP server, as an agent's configuration file holds it.</summary>
    public static string McpConfiguration(string serverName, string address, string keyVariable) => $$"""
        {
          "mcpServers": {
            "{{serverName}}": {
              "type": "http",
              "url": "{{address}}",
              "headers": { "{{ApiKeyConstants.HeaderName}}": "${{{keyVariable}}}" }
            }
          }
        }
        """;

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NotInAName();
}
