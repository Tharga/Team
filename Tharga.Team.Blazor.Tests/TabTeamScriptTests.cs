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

    /// <summary>Session storage is the tab's own, so the script reads the team there and never writes it; local storage is shared by every tab.</summary>
    [Fact]
    public void TheModule_ReadsTheTeamFromSessionStorage_AndNeverWritesIt()
    {
        var script = Read(TabTeamModule);

        Assert.Contains("sessionStorage.getItem", script);
        Assert.DoesNotContain("setItem", script);
        Assert.DoesNotContain("localStorage", script);
    }

    /// <summary>A plain request can only carry the cookie, so the tab in use puts its team there, under the name the server reads (Tharga/Team#685).</summary>
    [Fact]
    public void TheModule_PutsTheTeamOfTheTabInUse_InTheCookieTheServerReads()
    {
        var script = Read(TabTeamModule);

        Assert.Contains($"'{Constants.SelectedTeamKeyCookie}'", script);
        Assert.Contains("document.cookie = ", script);
        Assert.Contains("path=/", script);
        Assert.Contains("addEventListener('focus'", script);
        Assert.Contains("addEventListener('visibilitychange'", script);
    }

    /// <summary>
    /// A page without an interactive circuit makes plain requests too, and there Blazor calls only <c>beforeWebStart</c>; <c>blazor.server.js</c> calls
    /// only <c>beforeStart</c>.
    /// </summary>
    [Theory]
    [InlineData("beforeWebStart")]
    [InlineData("beforeStart")]
    public void TheInitializer_StartsTheTakeover_OnEveryKindOfPage(string hook)
    {
        var script = Read(Initializer);

        var start = script.IndexOf($"export function {hook}(", StringComparison.Ordinal);
        Assert.True(start >= 0, $"{hook} is not exported.");
        var body = script[start..script.IndexOf("\n}", start, StringComparison.Ordinal)];
        Assert.Contains("carryTabTeamInCookie()", body);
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
