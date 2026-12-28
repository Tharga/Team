namespace Tharga.Team.Blazor.Framework;

/// <summary>Localizable strings rendered by <c>ApiView</c> — the names of its tabs.</summary>
public static class ApiViewText
{
    /// <summary>The tab with the team's API keys.</summary>
    public static readonly TextKey Keys = new("team.api.tab.keys", "Keys");

    /// <summary>The tab about the REST API.</summary>
    public static readonly TextKey Rest = new("team.api.tab.rest", "REST");

    /// <summary>The tab about the MCP server.</summary>
    public static readonly TextKey Mcp = new("team.api.tab.mcp", "MCP");

    /// <summary>Every key, for building a <see cref="TextSet"/> and for a host to check its translations.</summary>
    public static readonly TextKey[] All = [Keys, Rest, Mcp];
}
