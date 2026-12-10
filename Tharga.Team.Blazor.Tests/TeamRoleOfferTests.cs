using Moq;
using Tharga.Team;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The roles a team offers its members, shared by the team page and the users list's "Add to team" so the two cannot offer
/// different roles for one team.
/// </summary>
public class TeamRoleOfferTests
{
    private sealed record Team(string Key) : ITeam
    {
        public string Name => Key;
        public string Icon => null;
        public IReadOnlyList<TenantRoleDefinition> CustomRoles { get; init; }
    }

    private static readonly TenantRoleDefinition[] Code = [new("Editor", ["doc:write"]), new("Reader", ["doc:read"])];

    [Fact]
    public void WithoutDynamicRoles_OnlyTheCodeRolesAreOffered()
    {
        var team = new Team("T1") { CustomRoles = [new TenantRoleDefinition("Auditor", ["audit:read"])] };

        Assert.Equal(["Editor", "Reader"], TeamRoleOffer.For(team, Code, dynamicRoles: false).Select(x => x.Name));
    }

    [Fact]
    public void WithDynamicRoles_TheTeamsOwnRolesFollow_AndACodeRoleWinsOnAClash()
    {
        var team = new Team("T1") { CustomRoles = [new TenantRoleDefinition("Auditor", ["audit:read"]), new TenantRoleDefinition("Editor", ["other"])] };

        var offered = TeamRoleOffer.For(team, Code, dynamicRoles: true);

        Assert.Equal(["Editor", "Reader", "Auditor"], offered.Select(x => x.Name));
        Assert.Equal(["doc:write"], offered.Single(x => x.Name == "Editor").Scopes);
    }

    [Fact]
    public async Task ARoleTheHostHidesForTheTeam_IsLeftOut()
    {
        var visibility = new Mock<ITenantRoleVisibilityProvider>();
        visibility.Setup(x => x.IsRoleVisibleAsync("T1", It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string _, string role, CancellationToken _) => role != "Reader");

        var offered = await TeamRoleOffer.VisibleAsync(new Team("T1"), Code, dynamicRoles: false, visibility.Object);

        Assert.Equal(["Editor"], offered.Select(x => x.Name));
    }

    [Fact]
    public async Task NoTeamChosen_OffersTheCodeRoles()
    {
        Assert.Equal(["Editor", "Reader"], (await TeamRoleOffer.VisibleAsync(null, Code, dynamicRoles: true, null)).Select(x => x.Name));
    }
}
