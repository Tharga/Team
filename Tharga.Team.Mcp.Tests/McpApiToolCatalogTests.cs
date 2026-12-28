using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using Tharga.Mcp;
using Tharga.Team.Service;

namespace Tharga.Team.Mcp.Tests;

/// <summary>What the API page tells about the MCP server: where it is and the tools a team is offered, from providers and from the SDK's own tools.</summary>
public class McpApiToolCatalogTests
{
    private static readonly ClaimsPrincipal _caller = new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, "user-1"), new Claim(TeamClaimTypes.TeamKey, "another-team")], "test"));

    private static IApiToolCatalog Catalog(Action<IThargaMcpBuilder> configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddThargaMcp(mcp =>
        {
            mcp.AddTeam();
            configure?.Invoke(mcp);
        });

        return services.BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService<IApiToolCatalog>();
    }

    private static async Task<string[]> Names(IApiToolCatalog catalog) => [.. (await catalog.GetToolsAsync(_caller, "team-1", TestContext.Current.CancellationToken)).Select(x => x.Name)];

    [Fact]
    public void TheEndpoint_IsTheOneTheHostConfigured_AlsoWhenSetAfterAddTeam()
    {
        Assert.Equal("/mcp", Catalog().EndpointPath);
        Assert.Equal("/agents", Catalog(mcp => mcp.Options.EndpointBasePath = "/agents").EndpointPath);
    }

    [Fact]
    public async Task Tools_AreListedByName_WithoutTheSystemOnes()
    {
        var catalog = Catalog(mcp =>
        {
            mcp.AddToolProvider<TeamTools>();
            mcp.AddToolProvider<UserTools>();
            mcp.AddToolProvider<SystemTools>();
        });

        Assert.Equal(["a.user", "b.team"], await Names(catalog));
    }

    [Fact]
    public async Task AProvider_IsAskedForTheGivenTeam_NotTheOneTheCallersClaimsAreFor()
    {
        var tool = Assert.Single(await Catalog(mcp => mcp.AddToolProvider<TeamTools>()).GetToolsAsync(_caller, "team-1", TestContext.Current.CancellationToken));

        Assert.Equal("For team-1", tool.Description);
    }

    [Fact]
    public async Task TheSdksOwnTools_AreListed_ButNotThoseWithARequirementOfTheirOwn()
    {
        var catalog = Catalog(mcp => mcp.Services.AddMcpServer().WithTools<SdkTools>());

        Assert.Equal(["open_tool"], await Names(catalog));
    }

    [Fact]
    public async Task AProviderThatFails_LeavesTheOthers()
    {
        var catalog = Catalog(mcp =>
        {
            mcp.AddToolProvider<FailingTools>();
            mcp.AddToolProvider<TeamTools>();
        });

        Assert.Equal(["b.team"], await Names(catalog));
    }

    [Fact]
    public void AHostsOwnCatalog_IsKept()
    {
        var services = new ServiceCollection();
        services.AddSingleton<IApiToolCatalog, OwnCatalog>();
        services.AddThargaMcp(mcp => mcp.AddTeam());

        Assert.IsType<OwnCatalog>(services.BuildServiceProvider().GetRequiredService<IApiToolCatalog>());
    }

    [McpServerToolType]
    private sealed class SdkTools
    {
        [McpServerTool(Name = "open_tool")]
        public static string Open() => "";

        [McpServerTool(Name = "guarded_tool"), Authorize(Roles = "Admin")]
        public static string Guarded() => "";
    }

    private abstract class Tools(McpScope scope, string name) : IMcpToolProvider
    {
        public McpScope Scope => scope;

        public virtual Task<IReadOnlyList<McpToolDescriptor>> ListToolsAsync(IMcpContext context, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<McpToolDescriptor>>([new McpToolDescriptor { Name = name, Description = $"For {context.AsTeamContext()?.TeamId}" }]);

        public Task<McpToolResult> CallToolAsync(string toolName, JsonElement arguments, IMcpContext context, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class UserTools() : Tools(McpScope.User, "a.user");

    private sealed class TeamTools() : Tools(McpScope.Team, "b.team");

    private sealed class SystemTools() : Tools(McpScope.System, "c.system");

    private sealed class FailingTools() : Tools(McpScope.Team, "d.failing")
    {
        public override Task<IReadOnlyList<McpToolDescriptor>> ListToolsAsync(IMcpContext context, CancellationToken cancellationToken) => throw new InvalidOperationException("Not today.");
    }

    private sealed class OwnCatalog : IApiToolCatalog
    {
        public string EndpointPath => "/own";
        public Task<ApiToolDescription[]> GetToolsAsync(ClaimsPrincipal caller, string teamKey, CancellationToken cancellationToken = default) => Task.FromResult<ApiToolDescription[]>([]);
    }
}
