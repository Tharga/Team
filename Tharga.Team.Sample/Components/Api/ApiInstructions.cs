using Tharga.Team.Service;

namespace Tharga.Team.Sample.Components.Api;

/// <summary>
/// The instructions on the API page, filled in with the application's own address and the selected team's name.
/// </summary>
/// <remarks>They name the variable the key is kept in, and never hold the key.</remarks>
internal static class ApiInstructions
{
    /// <summary>The environment variable the instructions read the key from.</summary>
    public const string KeyVariable = "THARGA_SAMPLE_API_KEY";

    private const string ServerName = "tharga-team-sample";

    /// <summary>A call to the REST API, for a shell.</summary>
    public static string RestCommand(string baseUri)
        => $"curl -H \"{ApiKeyConstants.HeaderName}: ${KeyVariable}\" \"{baseUri}api/audit?take=5\"";

    /// <summary>The MCP server, as an agent's configuration file holds it.</summary>
    public static string McpConfiguration(string baseUri) => $$"""
        {
          "mcpServers": {
            "{{ServerName}}": {
              "type": "http",
              "url": "{{baseUri}}mcp",
              "headers": { "{{ApiKeyConstants.HeaderName}}": "${{{KeyVariable}}}" }
            }
          }
        }
        """;

    /// <summary>A prompt that has an agent connect itself.</summary>
    public static string McpPrompt(string baseUri, string teamName) => $"""
        Connect to the MCP server of the team "{teamName}" in Tharga Team Sample.
        Name it {ServerName}. It is at {baseUri}mcp, over HTTP.
        Send the API key in the header {ApiKeyConstants.HeaderName}, read from the environment variable {KeyVariable}.
        Do not ask me for the key, and do not write it in a file. If the variable is not set, tell me to create a key at {baseUri}api and set it myself.
        Then list the tools the server offers, and say what you can do for the team.
        """;
}
