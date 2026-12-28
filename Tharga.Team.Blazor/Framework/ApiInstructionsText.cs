namespace Tharga.Team.Blazor.Framework;

/// <summary>Localizable strings rendered by <c>ApiRestView</c>, <c>ApiMcpView</c> and <c>ApiCopyBlock</c> — how the application is called from code.</summary>
public static class ApiInstructionsText
{
    /// <summary>The copy button.</summary>
    public static readonly TextKey Copy = new("team.apiInstructions.copy", "Copy");

    /// <summary>After the text was copied.</summary>
    public static readonly TextKey Copied = new("team.apiInstructions.copied", "Copied.");

    /// <summary>When the browser does not allow copying.</summary>
    public static readonly TextKey CopyRefused = new("team.apiInstructions.copyRefused", "The browser refused to copy. Select the text and copy it yourself.");

    /// <summary>How a call is authenticated; <c>{0}</c> is the header and <c>{1}</c> the environment variable.</summary>
    public static readonly TextKey RestAuthentication = new("team.apiInstructions.rest.authentication", "A call is authenticated with an API key in the header {0}. Keep the key in the environment variable {1}.");

    /// <summary>Which team a call acts on; <c>{0}</c> is the selected team's name.</summary>
    public static readonly TextKey RestTeam = new("team.apiInstructions.rest.team", "A call acts on the team its key belongs to. For {0}, use a key created in that team.");

    /// <summary>Above the built-in example call.</summary>
    public static readonly TextKey RestAuditExample = new("team.apiInstructions.rest.auditExample", "This reads the team's five latest audit entries, with a key that holds audit:read:");

    /// <summary>Above an example call that the host gave no description.</summary>
    public static readonly TextKey RestExample = new("team.apiInstructions.rest.example", "For example:");

    /// <summary>The link to Swagger.</summary>
    public static readonly TextKey Swagger = new("team.apiInstructions.rest.swagger", "Swagger");

    /// <summary>What is behind the link to Swagger.</summary>
    public static readonly TextKey SwaggerDescription = new("team.apiInstructions.rest.swaggerDescription", "Every operation, which you can try with a key.");

    /// <summary>The link to the OpenAPI document.</summary>
    public static readonly TextKey OpenApi = new("team.apiInstructions.rest.openApi", "OpenAPI document");

    /// <summary>What is behind the link to the OpenAPI document.</summary>
    public static readonly TextKey OpenApiDescription = new("team.apiInstructions.rest.openApiDescription", "The API described for a machine, to generate a client from.");

    /// <summary>In place of the MCP instructions while no team is selected.</summary>
    public static readonly TextKey McpNoTeam = new("team.apiInstructions.mcp.noTeam", "Select a team to see how an agent connects to it.");

    /// <summary>How an agent reaches the team; <c>{0}</c> is the team's name and <c>{1}</c> the environment variable.</summary>
    public static readonly TextKey McpIntroduction = new("team.apiInstructions.mcp.introduction", "An AI agent reaches {0} over MCP with an API key, kept in the environment variable {1}.");

    /// <summary>Above the prompt.</summary>
    public static readonly TextKey McpPromptTitle = new("team.apiInstructions.mcp.promptTitle", "Have the agent connect itself: paste this to it");

    /// <summary>The prompt; <c>{0}</c> is the team's name, <c>{1}</c> the application's, <c>{2}</c> the server's name, <c>{3}</c> its address, <c>{4}</c> the header, <c>{5}</c> the environment variable and <c>{6}</c> where a key is created.</summary>
    public static readonly TextKey McpPrompt = new("team.apiInstructions.mcp.prompt",
        "Connect to the MCP server of the team \"{0}\" in {1}.\n"
        + "Name it {2}. It is at {3}, over HTTP.\n"
        + "Send the API key in the header {4}, read from the environment variable {5}.\n"
        + "Do not ask me for the key, and do not write it in a file. If the variable is not set, tell me to create a key at {6} and set it myself.\n"
        + "Then list the tools the server offers, and say what you can do for the team.");

    /// <summary>Above the configuration to add by hand; <c>{0}</c> is the name of the file.</summary>
    public static readonly TextKey McpConfigurationTitle = new("team.apiInstructions.mcp.configurationTitle", "Or add the server by hand, for example in {0}");

    /// <summary>Above the list of tools.</summary>
    public static readonly TextKey McpToolsTitle = new("team.apiInstructions.mcp.toolsTitle", "What the server offers");

    /// <summary>The column with the tools' names.</summary>
    public static readonly TextKey McpTool = new("team.apiInstructions.mcp.tool", "Tool");

    /// <summary>The column that says what each tool does.</summary>
    public static readonly TextKey McpToolDescription = new("team.apiInstructions.mcp.toolDescription", "What it does");

    /// <summary>When the server offers no tools.</summary>
    public static readonly TextKey McpNoTools = new("team.apiInstructions.mcp.noTools", "No tools.");

    /// <summary>Every key, for building a <see cref="TextSet"/> and for a host to check its translations.</summary>
    public static readonly TextKey[] All =
    [
        Copy, Copied, CopyRefused, RestAuthentication, RestTeam, RestAuditExample, RestExample, Swagger, SwaggerDescription, OpenApi, OpenApiDescription,
        McpNoTeam, McpIntroduction, McpPromptTitle, McpPrompt, McpConfigurationTitle, McpToolsTitle, McpTool, McpToolDescription, McpNoTools
    ];
}
