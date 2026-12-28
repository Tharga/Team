using Microsoft.AspNetCore.Http;

namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// The team a request carries (Tharga/Team#652): the one its tab names, on the requests a tab names it on, otherwise the selected-team cookie.
/// </summary>
/// <remarks>
/// <b>Every tab of a browser shares the cookie</b>, so it names the team of the tab in use, which puts it there (<c>tab-team.js</c>, Tharga/Team#685). A tab keeps its own team in session storage and names it
/// on its Blazor connection, negotiate included, and on the session activity report (<c>Tharga.Team.Blazor.lib.module.js</c>, <c>session-activity.js</c>),
/// so a reload or a reconnect of one tab is given the claims of that tab's team. Every other request follows the cookie, whatever its address says.
/// <para>
/// <b>It chooses, it grants nothing.</b> The cookie is set by the browser too; the claims for the team are issued from membership and consent either way.
/// </para>
/// </remarks>
internal static class RequestTeam
{
    /// <summary>The query parameter a tab names its team in. The browser half writes the same name.</summary>
    public const string Parameter = "tharga-team";

    /// <summary>The Blazor Server hub, where every circuit connects and reconnects.</summary>
    public const string HubPath = "/_blazor";

    /// <summary>The team <paramref name="request"/> carries, or null when it carries none.</summary>
    public static string Of(HttpRequest request)
    {
        if (request == null) return null;

        if (NamesTabTeam(request.Path) && request.Query.TryGetValue(Parameter, out var named) && named.Count == 1 && !string.IsNullOrEmpty(named[0]))
            return named[0];

        return request.Cookies.TryGetValue(Constants.SelectedTeamKeyCookie, out var team) && !string.IsNullOrEmpty(team) ? team : null;
    }

    private static bool NamesTabTeam(PathString path)
        => path.StartsWithSegments(HubPath, StringComparison.OrdinalIgnoreCase)
           || path.Equals(SessionActivityEndpoint.Route, StringComparison.OrdinalIgnoreCase);
}
