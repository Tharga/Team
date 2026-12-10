using Tharga.Team;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// Pins what the startup guard reports for a team service. Two cases it exists for: a host deriving
/// <see cref="TeamServiceBase"/> directly grants <see cref="SystemTeamScopes.Read"/>, and every team page
/// then fails for the callers holding it; and a host whose store cannot look an invitation up by its code,
/// so every short invitation link it mints resolves to nothing (Tharga/Team#286).
/// </summary>
public class TeamServiceCompletenessTests
{
    private const string AllTeams = "GetAllTeamsInternalAsync";
    private const string InviteLookup = "GetTeamKeyByInviteKeyInternalAsync";
    private const string EmailLookup = "GetInvitationsByEmailInternalAsync";

    /// <summary>A host that overrode nothing cross-team — the reported case.</summary>
    private sealed class DirectService(IUserService userService) : TestTeamService(userService);

    private sealed class OverridesInternal(IUserService userService) : TestTeamService(userService)
    {
        protected override IAsyncEnumerable<ITeam> GetAllTeamsInternalAsync() => AsyncEnumerable.Empty<ITeam>();
    }

    /// <summary>The public member is virtual too; overriding it instead is just as complete.</summary>
    private sealed class OverridesPublic(IUserService userService) : TestTeamService(userService)
    {
        public override IAsyncEnumerable<ITeam> GetAllTeamsAsync() => AsyncEnumerable.Empty<ITeam>();
    }

    private abstract class IntermediateBase(IUserService userService) : TestTeamService(userService)
    {
        protected override IAsyncEnumerable<ITeam> GetAllTeamsInternalAsync() => AsyncEnumerable.Empty<ITeam>();
        protected override Task<string> GetTeamKeyByInviteKeyInternalAsync(string inviteKey) => Task.FromResult<string>(null);
    }

    /// <summary>A host extending its own base. The base's override counts.</summary>
    private sealed class DerivedFromIntermediate(IUserService userService) : IntermediateBase(userService);

    private sealed class OverridesInviteLookup(IUserService userService) : TestTeamService(userService)
    {
        protected override Task<string> GetTeamKeyByInviteKeyInternalAsync(string inviteKey) => Task.FromResult<string>(null);
    }

    [Fact]
    public void DirectService_WithTeamsReadReachable_ReportsTheGap()
    {
        var gaps = TeamServiceCompleteness.Find(typeof(DirectService), teamsReadReachable: true);

        var gap = Assert.Single(gaps, g => g.Member == AllTeams);
        Assert.Contains(SystemTeamScopes.Read, gap.Consequence);
    }

    /// <summary>
    /// Nobody can hold the scope, so nobody passes the authorization check to reach the store. Reporting it
    /// anyway is the noise that trains people to ignore startup output.
    /// </summary>
    [Fact]
    public void DirectService_WithTeamsReadUnreachable_DoesNotReportCrossTeamListing()
    {
        Assert.DoesNotContain(TeamServiceCompleteness.Find(typeof(DirectService), teamsReadReachable: false), g => g.Member == AllTeams);
    }

    [Theory]
    [InlineData(typeof(OverridesInternal))]
    [InlineData(typeof(OverridesPublic))]
    [InlineData(typeof(DerivedFromIntermediate))]
    public void AnOverrideAnywhereInTheChain_DoesNotReportCrossTeamListing(Type serviceType)
    {
        Assert.DoesNotContain(TeamServiceCompleteness.Find(serviceType, teamsReadReachable: true), g => g.Member == AllTeams);
    }

    /// <summary>
    /// Unconditional, unlike cross-team listing: every link the toolkit mints is the short form, so any host
    /// that invites anybody reaches the lookup.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void NoInviteLookup_ReportsTheGap_WhateverIsGranted(bool teamsReadReachable)
    {
        var gaps = TeamServiceCompleteness.Find(typeof(DirectService), teamsReadReachable);

        var gap = Assert.Single(gaps, g => g.Member == InviteLookup);
        Assert.Contains("invitation link", gap.Consequence);
    }

    [Theory]
    [InlineData(typeof(OverridesInviteLookup))]
    [InlineData(typeof(DerivedFromIntermediate))]
    public void AnInviteLookupOverrideAnywhereInTheChain_ReportsNothingForIt(Type serviceType)
    {
        Assert.DoesNotContain(TeamServiceCompleteness.Find(serviceType, teamsReadReachable: true), g => g.Member == InviteLookup);
    }

    private sealed class OverridesEmailLookup(IUserService userService) : TestTeamService(userService)
    {
        protected override Task<TeamInvitationKey[]> GetInvitationsByEmailInternalAsync(string email) => Task.FromResult<TeamInvitationKey[]>([]);
    }

    /// <summary>
    /// With <see cref="InvitationOptions.VerifiedEMail"/> set, a store that cannot find invitations by address shows
    /// every signed-in user an empty list (Tharga/Team#642).
    /// </summary>
    [Fact]
    public void DirectService_WithInvitationMatchingOn_ReportsTheEmailLookup()
    {
        var gap = Assert.Single(
            TeamServiceCompleteness.Find(typeof(DirectService), teamsReadReachable: false, invitationsByEmail: true),
            g => g.Member == EmailLookup);

        Assert.Contains(nameof(InvitationOptions.VerifiedEMail), gap.Consequence);
    }

    [Fact]
    public void DirectService_WithInvitationMatchingOff_DoesNotReportTheEmailLookup()
    {
        Assert.DoesNotContain(
            TeamServiceCompleteness.Find(typeof(DirectService), teamsReadReachable: false, invitationsByEmail: false),
            g => g.Member == EmailLookup);
    }

    [Fact]
    public void OverridingTheEmailLookup_ReportsNothingForIt()
    {
        Assert.DoesNotContain(
            TeamServiceCompleteness.Find(typeof(OverridesEmailLookup), teamsReadReachable: false, invitationsByEmail: true),
            g => g.Member == EmailLookup);
    }

    /// <summary>
    /// <see cref="TestTeamService"/> implements the direct add, as the MongoDB store does, so a host extending it has it.
    /// The reporting case needs a store without it, which the startup check's tests have.
    /// </summary>
    [Fact]
    public void AnAddAcceptedOverrideAnywhereInTheChain_ReportsNothingForIt()
    {
        Assert.DoesNotContain(
            TeamServiceCompleteness.Find(typeof(DirectService), teamsReadReachable: false, invitationsByEmail: false, addMemberReachable: true),
            g => g.Member == "AddAcceptedTeamMemberAsync");
    }

    [Fact]
    public void EverythingOverridden_ReportsNothing()
    {
        Assert.Empty(TeamServiceCompleteness.Find(typeof(DerivedFromIntermediate), teamsReadReachable: true));
    }

    /// <summary>
    /// Registration accepts any type; one that is not a <see cref="TeamServiceBase"/> has none of these
    /// extension points, so there is nothing to say about them.
    /// </summary>
    [Fact]
    public void NotATeamServiceBase_ReportsNothing()
    {
        Assert.Empty(TeamServiceCompleteness.Find(typeof(string), teamsReadReachable: true));
        Assert.Empty(TeamServiceCompleteness.Find(null, teamsReadReachable: true));
    }
}
