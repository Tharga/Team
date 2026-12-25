using MongoDB.Bson;

namespace Tharga.Team.MongoDB.Tests;

/// <summary>What a read hands out without an invitation's code is a copy of the stored types, complete but for the code.</summary>
public class InvitationCodeCopyTests
{
    private sealed record HostMember : TeamMemberBase
    {
        public string Department { get; init; }
    }

    private sealed record HostTeam : TeamEntityBase<HostMember>
    {
        public string Region { get; init; }
    }

    [Fact]
    public void AStoredTeam_IsCopiedWhole_WithoutTheCode()
    {
        var invited = new HostMember
        {
            Key = "m1", Name = "Kim", Department = "Sales", AccessLevel = AccessLevel.Administrator, State = MembershipState.Invited, TenantRoles = ["Reader"],
            Invitation = new Invitation { EMail = "kim@acme.test", InviteKey = "the-code", InviteTime = DateTime.UtcNow, ExpiresAt = DateTime.UtcNow.AddDays(1) }
        };
        var team = new HostTeam { Id = ObjectId.GenerateNewId(), Key = "T1", Name = "Acme", Region = "North", ConsentedRoles = ["Support"], Members = [invited] };

        var member = Assert.IsType<HostMember>(InvitationCodes.Without(invited));
        var copy = Assert.IsType<HostTeam>(InvitationCodes.WithMembers(team, [member]));

        Assert.Equal(invited with { Invitation = invited.Invitation with { InviteKey = null } }, member);
        Assert.Equal(team with { Members = copy.Members }, copy);
        Assert.Same(member, Assert.Single(copy.Members));
        Assert.Equal("the-code", Assert.Single(team.Members).Invitation.InviteKey);
    }

    [Fact]
    public void TheDefaultMember_LosesItsCode()
    {
        var invited = new DefaultTeamMember { Key = "m1", Invitation = new Invitation { EMail = "kim@acme.test", InviteKey = "the-code", InviteTime = DateTime.UtcNow } };

        Assert.Null(Assert.IsType<DefaultTeamMember>(InvitationCodes.Without(invited)).Invitation.InviteKey);
    }
}
