using System.Security.Claims;
using Tharga.Team;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Sample.Framework;

/// <summary>
/// Demo enricher that grants the <c>Developer</c> role to a hardcoded allow-list
/// of emails. In a real app, take the role from the identity provider, or assign it
/// in the application with <c>o.EnableSystemRoleAssignments</c>, as this sample also
/// does. Here it only seats the first Developer, since nobody can assign a role that
/// grants more than they hold (Tharga/Team#607).
/// </summary>
public class DeveloperRoleEnricher : ITeamClaimsEnricher
{
    private static readonly HashSet<string> _developerEmails = new(StringComparer.OrdinalIgnoreCase)
    {
        "daniel.bohlin@thargelion.se",
    };

    public Task EnrichAsync(ClaimsIdentity identity)
    {
        var email = identity.FindFirst("preferred_username")?.Value
                    ?? identity.FindFirst(ClaimTypes.Email)?.Value;

        if (email != null && _developerEmails.Any(x => email.Contains(x, StringComparison.InvariantCulture)))
        {
            if (!identity.HasClaim(ClaimTypes.Role, Roles.Developer))
                identity.AddClaim(new Claim(ClaimTypes.Role, Roles.Developer));
        }

        return Task.CompletedTask;
    }
}
