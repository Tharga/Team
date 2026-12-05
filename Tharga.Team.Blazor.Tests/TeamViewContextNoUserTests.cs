using Tharga.Team.Blazor.Features.Team;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// A signed-in caller whose user the host could not resolve is a member of no team and is no member's "self"
/// (Tharga/Team#605): the checks answer no instead of throwing, and a member with no key is never taken for the caller.
/// </summary>
public class TeamViewContextNoUserTests
{
    private sealed record Member : ITeamMember
    {
        public string Key { get; init; }
        public string Name { get; init; }
        public Invitation Invitation { get; init; }
        public DateTime? LastSeen { get; init; }
        public MembershipState? State { get; init; } = MembershipState.Member;
        public AccessLevel? AccessLevel { get; init; }
        public string[] TenantRoles { get; init; } = [];
        public string[] ScopeOverrides { get; init; } = [];
    }

    private sealed record Team : ITeam<Member>
    {
        public string Key { get; init; }
        public string Name { get; init; }
        public string Icon { get; init; }
        public Member[] Members { get; init; } = [];
    }

    private static Team WithMembers(params Member[] members) => new() { Key = "acme", Name = "Acme", Members = members };

    private readonly TeamViewContext _context = new();

    [Fact]
    public void IsMemberOf_IsFalse()
    {
        var team = WithMembers(new Member { Key = "u1", AccessLevel = AccessLevel.Owner });

        Assert.False(_context.IsMemberOf(team));
    }

    [Fact]
    public void HasAccessLevel_IsFalse()
    {
        var team = WithMembers(new Member { Key = "u1", AccessLevel = AccessLevel.Owner });

        Assert.False(_context.HasAccessLevel(team, AccessLevel.Viewer));
    }

    [Fact]
    public void TheActionsThatNeedMembership_AreNotOffered()
    {
        var team = WithMembers(new Member { Key = "u1", AccessLevel = AccessLevel.Owner }, new Member { Key = "u2", AccessLevel = AccessLevel.User });

        Assert.False(_context.CanLeaveTeam(team));
        Assert.False(_context.CanTransferOwnership(team));
    }

    [Theory]
    [InlineData("u1")]
    [InlineData("")]
    [InlineData(null)]
    public void NoMemberKey_IsTheCallersOwn(string memberKey)
    {
        Assert.False(_context.IsCurrentUser(memberKey));
    }

    [Fact]
    public void AMemberWithNoKey_IsNotTakenForTheCaller()
    {
        var team = WithMembers(new Member { Key = null, AccessLevel = AccessLevel.Owner });

        Assert.False(_context.IsMemberOf(team));
        Assert.False(_context.HasAccessLevel(team, AccessLevel.Viewer));
        Assert.Null(_context.MyAccessLevel(team));
    }
}
