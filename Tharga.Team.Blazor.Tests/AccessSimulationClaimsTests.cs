using System.Security.Claims;
using Tharga.Team.Blazor.Features.Simulation;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// Reading the access simulation, and the caller without it, from a <see cref="ClaimsPrincipal"/> (Tharga/Team#651), so a host's own services can tell a
/// simulated request from a real one, wherever they run.
/// </summary>
/// <remarks>
/// The principals here are narrowed the way the claims issuer narrows them: the marker claim stamped with the cookie value, then
/// <see cref="AccessSimulationFilter"/> applied.
/// </remarks>
public class AccessSimulationClaimsTests
{
    private const string TeamKey = "team-1";
    private const string OtherTeamKey = "team-2";
    private const string AppRole = "Developer";

    private static AccessSimulation Simulation(string teamKey = TeamKey, bool dropAppRoles = true) => new()
    {
        Kind = AccessSimulationKind.Composed,
        Label = "Viewer + Editor",
        TeamKey = teamKey,
        AccessLevel = AccessLevel.Viewer,
        Roles = ["Editor"],
        Scopes = ["orders:read"],
        DropAppRoles = dropAppRoles,
        DropSystemScopes = true
    };

    private static ClaimsIdentity Identity(string selectedTeam = TeamKey) => new(
    [
        new Claim(ClaimTypes.Name, "tester"),
        new Claim(Constants.TeamKeyCookie, selectedTeam),
        new Claim(TeamClaimTypes.TeamKey, selectedTeam),
        new Claim(ClaimTypes.Role, AppRole),
        new Claim(ClaimTypes.Role, Roles.TeamMember),
        new Claim(ClaimTypes.Role, "TeamOwner"),
        new Claim(TeamClaimTypes.AccessLevel, nameof(AccessLevel.Owner)),
        new Claim(TeamClaimTypes.Scope, "orders:read"),
        new Claim(TeamClaimTypes.Scope, "orders:write"),
        new Claim(TeamClaimTypes.SystemScope, "users:manage")
    ], "Test", ClaimTypes.Name, ClaimTypes.Role);

    private static ClaimsPrincipal Caller(AccessSimulation simulation = null, string selectedTeam = TeamKey)
    {
        var identity = Identity(selectedTeam);
        var principal = new ClaimsPrincipal(identity);
        if (simulation == null) return principal;

        identity.AddClaim(new Claim(AccessSimulationCookie.ClaimType, AccessSimulationCookie.Write(simulation)));
        AccessSimulationFilter.Apply(principal, simulation);
        return principal;
    }

    // ---- ActiveFor

    [Fact]
    public void ASimulatedCaller_ReportsTheSimulation_InItsTeam()
    {
        var simulation = AccessSimulationClaims.ActiveFor(Caller(Simulation()), TeamKey);

        Assert.NotNull(simulation);
        Assert.Equal(AccessSimulationKind.Composed, simulation.Kind);
        Assert.Equal("Viewer + Editor", simulation.Label);
        Assert.Equal(TeamKey, simulation.TeamKey);
        Assert.Equal(AccessLevel.Viewer, simulation.AccessLevel);
        Assert.Equal(["Editor"], simulation.Roles);
        Assert.True(simulation.DropAppRoles);
    }

    /// <summary>A simulation applies in the team it was started in only, as the claims and <c>ITeamGrantService</c> answer it.</summary>
    [Fact]
    public void ASimulatedCaller_ReportsNoSimulation_InAnotherTeam()
    {
        Assert.Null(AccessSimulationClaims.ActiveFor(Caller(Simulation()), OtherTeamKey));
    }

    /// <summary>
    /// A simulation is reported only where it was applied: in the team the claims were issued for. One naming another team is reported for neither,
    /// as the claims issuer would not have applied it.
    /// </summary>
    [Fact]
    public void ASimulationNamingAnotherTeamThanTheClaims_IsReportedForNeither()
    {
        var principal = Caller(Simulation(OtherTeamKey));

        Assert.Null(AccessSimulationClaims.ActiveFor(principal, TeamKey));
        Assert.Null(AccessSimulationClaims.ActiveFor(principal, OtherTeamKey));
    }

    [Fact]
    public void ACallerWhoIsNotSimulating_ReportsNoSimulation()
    {
        Assert.Null(AccessSimulationClaims.ActiveFor(Caller(), TeamKey));
    }

    /// <summary>A value that does not parse means no simulation, as it does where claims are issued.</summary>
    [Fact]
    public void AMalformedMarker_ReportsNoSimulation()
    {
        var principal = Caller();
        ((ClaimsIdentity)principal.Identity!).AddClaim(new Claim(AccessSimulationCookie.ClaimType, "not a simulation"));

        Assert.Null(AccessSimulationClaims.ActiveFor(principal, TeamKey));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void NoTeam_ReportsNoSimulation(string teamKey)
    {
        Assert.Null(AccessSimulationClaims.ActiveFor(Caller(Simulation()), teamKey));
    }

    [Fact]
    public void NoCaller_ReportsNoSimulation()
    {
        Assert.Null(AccessSimulationClaims.ActiveFor(null, TeamKey));
    }

    // ---- WithoutSimulation

    [Fact]
    public void WithoutTheSimulation_TheAppRolesItRemovedAreBack()
    {
        var simulated = Caller(Simulation());

        var real = AccessSimulationClaims.WithoutSimulation(simulated);

        Assert.False(simulated.IsInRole(AppRole));
        Assert.True(real.IsInRole(AppRole));
        Assert.DoesNotContain(real.Claims, c => c.Type == AccessSimulationFilter.RemovedRoleClaimType);
    }

    [Fact]
    public void WithoutTheSimulation_TheCallerReportsNone()
    {
        var real = AccessSimulationClaims.WithoutSimulation(Caller(Simulation()));

        Assert.Null(AccessSimulationClaims.ActiveFor(real, TeamKey));
        Assert.DoesNotContain(real.Claims, c => c.Type == AccessSimulationCookie.ClaimType);
    }

    /// <summary>Only what the claims carry can come back. The team scopes, the access level and the team roles were issued under the simulation and stay so.</summary>
    [Fact]
    public void WithoutTheSimulation_TheTeamAccessIsStillTheSimulatedOne()
    {
        var real = AccessSimulationClaims.WithoutSimulation(Caller(Simulation()));

        Assert.Equal(["orders:read"], real.FindAll(TeamClaimTypes.Scope).Select(c => c.Value));
        Assert.Equal(nameof(AccessLevel.Viewer), real.FindFirst(TeamClaimTypes.AccessLevel)?.Value);
        Assert.True(real.IsInRole("TeamViewer"));
        Assert.False(real.IsInRole("TeamOwner"));
        Assert.DoesNotContain(real.Claims, c => c.Type == TeamClaimTypes.SystemScope);
    }

    [Fact]
    public void WithoutTheSimulation_TheIdentityIsTheCallers()
    {
        var real = AccessSimulationClaims.WithoutSimulation(Caller(Simulation()));

        Assert.True(real.Identity?.IsAuthenticated);
        Assert.Equal("tester", real.Identity?.Name);
        Assert.Equal("Test", real.Identity?.AuthenticationType);
        Assert.Equal(TeamKey, real.FindFirst(Constants.TeamKeyCookie)?.Value);
        Assert.Equal(TeamKey, real.FindFirst(TeamClaimTypes.TeamKey)?.Value);
    }

    [Fact]
    public void WithoutTheSimulation_ThePrincipalItWasGivenIsUnchanged()
    {
        var simulated = Caller(Simulation());

        AccessSimulationClaims.WithoutSimulation(simulated);

        Assert.False(simulated.IsInRole(AppRole));
        Assert.NotNull(AccessSimulationClaims.ActiveFor(simulated, TeamKey));
    }

    /// <summary>A simulation that kept the app roles still has its marker taken off.</summary>
    [Fact]
    public void WithoutASimulationThatKeptTheAppRoles_OnlyTheMarkerGoes()
    {
        var simulated = Caller(Simulation(dropAppRoles: false));

        var real = AccessSimulationClaims.WithoutSimulation(simulated);

        Assert.NotSame(simulated, real);
        Assert.True(real.IsInRole(AppRole));
        Assert.Null(AccessSimulationClaims.ActiveFor(real, TeamKey));
    }

    /// <summary>Authorization reads every identity on a principal, so every one is put back.</summary>
    [Fact]
    public void WithoutTheSimulation_EveryIdentityHasItsRolesBack()
    {
        var simulated = Caller(Simulation());
        simulated.AddIdentity(new ClaimsIdentity([new Claim(AccessSimulationFilter.RemovedRoleClaimType, "Support")], "Second", ClaimTypes.Name, ClaimTypes.Role));

        var real = AccessSimulationClaims.WithoutSimulation(simulated);

        Assert.Equal(2, real.Identities.Count());
        Assert.True(real.IsInRole("Support"));
        Assert.True(real.IsInRole(AppRole));
    }

    [Fact]
    public void ACallerWhoIsNotSimulating_IsReturnedAsTheyAre()
    {
        var caller = Caller();

        Assert.Same(caller, AccessSimulationClaims.WithoutSimulation(caller));
    }

    [Fact]
    public void NoCaller_IsNone()
    {
        Assert.Null(AccessSimulationClaims.WithoutSimulation(null));
    }
}
