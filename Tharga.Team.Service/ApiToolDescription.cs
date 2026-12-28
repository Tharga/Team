namespace Tharga.Team.Service;

/// <summary>One tool of the application's MCP server, as <see cref="IApiToolCatalog"/> describes it.</summary>
public sealed record ApiToolDescription
{
    /// <summary>The name an agent calls the tool by.</summary>
    public required string Name { get; init; }

    /// <summary>What the tool does, or null when it does not say.</summary>
    public string Description { get; init; }
}
