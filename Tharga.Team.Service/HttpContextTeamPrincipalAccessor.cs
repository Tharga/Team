using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace Tharga.Team.Service;

/// <summary>
/// Default <see cref="ITeamPrincipalAccessor"/> that resolves the caller from the current HTTP request
/// (<see cref="IHttpContextAccessor"/>). Used for controller/API callers; outside a request it returns the member
/// background work runs as (<see cref="IBackgroundMemberScope"/>), or null.
/// </summary>
public class HttpContextTeamPrincipalAccessor(IHttpContextAccessor httpContextAccessor) : ITeamPrincipalAccessor
{
    public ValueTask<ClaimsPrincipal> GetCurrentAsync()
        => httpContextAccessor.HttpContext is { } context ? new(context.User) : BackgroundMember.GetPrincipalAsync();
}
