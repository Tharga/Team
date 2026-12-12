using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The browser half of a team per tab (Tharga/Team#652): the tab's team is kept in session storage, a JavaScript initializer names it on the Blazor
/// connection, and the activity report names it too. These read the files, as the other script tests do; what the server does with the name is
/// <see cref="RequestTeamTests"/>.
/// </summary>
public class TabTeamScriptTests
{
    private const string TabTeamModule = "wwwroot/tab-team.js";
    private static readonly string Initializer = $"wwwroot/{typeof(RequestTeam).Assembly.GetName().Name}.lib.module.js";

    private static string Read(string relativePath)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "Tharga.Team.Blazor"))) dir = dir.Parent;

        Assert.NotNull(dir);
        var path = Path.Combine(dir.FullName, "Tharga.Team.Blazor", relativePath.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(path), $"{relativePath} does not exist.");
        return File.ReadAllText(path);
    }

    /// <summary>The server writes the tab's team under one key and reads it back under one parameter; the browser must use the same two names.</summary>
    [Fact]
    public void TheModule_UsesTheNamesTheServerUses()
    {
        var script = Read(TabTeamModule);

        Assert.Contains($"'{Constants.TabTeamSessionStorageKey}'", script);
        Assert.Contains($"'{RequestTeam.Parameter}'", script);
    }

    /// <summary>Session storage is the tab's own; local storage and the cookie are shared by every tab, which is the problem being solved.</summary>
    [Fact]
    public void TheModule_ReadsSessionStorage_AndWritesNothing()
    {
        var script = Read(TabTeamModule);

        Assert.Contains("sessionStorage.getItem", script);
        Assert.DoesNotContain("setItem", script);
        Assert.DoesNotContain("localStorage", script);
        Assert.DoesNotContain("document.cookie", script);
    }

    [Fact]
    public void TheModule_ExportsTheTeam_AndAnAddressWithItNamed()
    {
        var script = Read(TabTeamModule);

        Assert.Contains("export function tabTeam", script);
        Assert.Contains("export function withTabTeam", script);
    }

    /// <summary>Blazor loads an initializer named after the library by itself, so the host's markup does not change.</summary>
    [Fact]
    public void TheInitializer_IsNamedAfterTheLibrary()
    {
        Assert.False(string.IsNullOrWhiteSpace(Read(Initializer)));
    }

    /// <summary>A Blazor Web App calls <c>beforeServerStart</c>; <c>blazor.server.js</c> calls <c>beforeStart</c>. Both name the team.</summary>
    [Theory]
    [InlineData("export function beforeServerStart")]
    [InlineData("export function beforeStart")]
    public void TheInitializer_HooksBothScripts(string export)
    {
        Assert.Contains(export, Read(Initializer));
    }

    /// <summary>A host that configured the connection itself keeps what it configured: the initializer runs it first, then names the team on the result.</summary>
    [Fact]
    public void TheInitializer_KeepsTheHostsOwnConfiguration_AndNamesTheTeamOnTheConnectionsAddress()
    {
        var script = Read(Initializer);

        Assert.Contains("configureSignalR", script);
        Assert.Contains("configured(builder)", script);
        Assert.Contains("withTabTeam(builder.url)", script);
        Assert.Contains("builder.withUrl(", script);
    }

    [Fact]
    public void TheActivityReport_NamesTheTabsTeam()
    {
        var script = Read("wwwroot/session-activity.js");

        Assert.Contains("from './tab-team.js'", script);
        Assert.Contains("withTabTeam(target)", script);
    }
}
