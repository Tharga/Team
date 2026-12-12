using Microsoft.AspNetCore.Http;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// Which team a request carries (Tharga/Team#652): the one its tab names, on the requests a tab names it on, otherwise the selected-team cookie that every
/// tab of the browser shares.
/// </summary>
/// <remarks>
/// A tab names its team on the Blazor connection, negotiate included, and on the session activity report. Every other request follows the cookie whatever
/// its address says, so a link or a form elsewhere cannot pick the team a request is given.
/// </remarks>
public class RequestTeamTests
{
    private const string TabTeam = "tab-team";
    private const string CookieTeam = "cookie-team";

    private static HttpRequest Request(string path, string query = null, string cookie = CookieTeam, string pathBase = null)
    {
        var context = new DefaultHttpContext();
        if (pathBase != null) context.Request.PathBase = pathBase;
        context.Request.Path = path;
        if (query != null) context.Request.QueryString = new QueryString(query);
        if (cookie != null) context.Request.Headers.Cookie = $"selected_team_id={cookie}";
        return context.Request;
    }

    private static string Named(string team) => $"?{RequestTeam.Parameter}={team}";

    [Theory]
    [InlineData("/_blazor")]
    [InlineData("/_blazor/negotiate")]
    [InlineData("/_tharga/session/activity")]
    public void ARequestATabNamesItsTeamOn_CarriesTheTabsTeam_NotTheCookies(string path)
    {
        Assert.Equal(TabTeam, RequestTeam.Of(Request(path, Named(TabTeam))));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/orders")]
    [InlineData("/api/teams")]
    [InlineData("/_blazorx")]
    [InlineData("/_tharga/session/activity/other")]
    public void AnyOtherRequest_FollowsTheCookie_WhateverItsAddressSays(string path)
    {
        Assert.Equal(CookieTeam, RequestTeam.Of(Request(path, Named(TabTeam))));
    }

    [Fact]
    public void ThePath_IsMatchedWithoutRegardToCase()
    {
        Assert.Equal(TabTeam, RequestTeam.Of(Request("/_BLAZOR", Named(TabTeam))));
    }

    [Fact]
    public void BehindAPathBase_TheConnectionIsStillRecognised()
    {
        Assert.Equal(TabTeam, RequestTeam.Of(Request("/_blazor", Named(TabTeam), pathBase: "/app")));
    }

    [Fact]
    public void AConnectionThatNamesNoTeam_FollowsTheCookie()
    {
        Assert.Equal(CookieTeam, RequestTeam.Of(Request("/_blazor")));
    }

    [Fact]
    public void AnEmptyName_FollowsTheCookie()
    {
        Assert.Equal(CookieTeam, RequestTeam.Of(Request("/_blazor", Named(string.Empty))));
    }

    /// <summary>Two names are not guessed between.</summary>
    [Fact]
    public void TwoNames_FollowTheCookie()
    {
        Assert.Equal(CookieTeam, RequestTeam.Of(Request("/_blazor", $"{Named("a")}&{RequestTeam.Parameter}=b")));
    }

    [Fact]
    public void NoNameAndNoCookie_CarriesNoTeam()
    {
        Assert.Null(RequestTeam.Of(Request("/_blazor", cookie: null)));
    }

    [Fact]
    public void AnEmptyCookie_CarriesNoTeam()
    {
        Assert.Null(RequestTeam.Of(Request("/orders", cookie: string.Empty)));
    }

    [Fact]
    public void NoRequest_CarriesNoTeam()
    {
        Assert.Null(RequestTeam.Of(null));
    }
}
