using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Http;
using Tharga.Team.Service;

namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// <see cref="ITeamPrincipalAccessor"/> for Blazor apps that also expose an HTTP/API surface. Uses the
/// current <c>HttpContext</c> when one exists (controllers, SSR), falls back to
/// <see cref="AuthenticationStateProvider"/> in an interactive circuit (where <c>HttpContext</c> is null),
/// then to the member background work runs as (<see cref="IBackgroundMemberScope"/>), and yields no principal
/// when there is none of them — so a single <c>[RequireScope]</c>/
/// <c>[RequireAccessLevel]</c> enforces every surface.
/// </summary>
/// <remarks>
/// The third case is the one that bites. Code with no request and no circuit — an MCP request handler, a
/// hosted service, a message handler — used to reach the circuit fallback, which calls an API valid only
/// inside a Razor component's DI scope, and every such call threw. That made every MCP resource read fail.
/// <para>
/// Returning no principal is the honest answer there: authorization refuses, which is what should happen
/// for a caller nothing can identify. Failing closed by crashing was never the intent.
/// </para>
/// </remarks>
public class BlazorTeamPrincipalAccessor(
    IHttpContextAccessor httpContextAccessor,
    AuthenticationStateProvider authenticationStateProvider) : ITeamPrincipalAccessor
{
    public async ValueTask<ClaimsPrincipal> GetCurrentAsync()
    {
        var httpContext = httpContextAccessor.HttpContext;
        if (httpContext != null)
            return httpContext.User;

        // Only where there is no circuit at all: an anonymous visitor's circuit is a caller too, and must never become the member of work that happened to call into it.
        var principal = await CircuitPrincipal.GetUserOrNullAsync(authenticationStateProvider) ?? await BackgroundMember.GetPrincipalAsync();

        // Loud rather than a refusal that reads as "no access": the claims were left out for transport and never issued again (Tharga/Team#595).
        if (TeamClaims.IsTransported(principal)) throw new InvalidOperationException(TransportedClaims.NotRebuiltMessage);

        return principal;
    }
}
