using System.Security.Claims;
using Tharga.Team;
using Tharga.Team.Service;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// Authorization for <c>AddUserAsMemberAsync</c>, the operator path that puts an existing user into any team with no
/// invitation (Tharga/Team#645).
/// </summary>
/// <remarks>
/// <b>Two system grants, and no in-team path.</b> <c>teams:add-member</c> authorizes crossing into a team the caller is
/// not in; <c>users:manage</c> authorizes reading the user being added. A team's own administrators invite through
/// <c>AddMemberAsync</c>, so <c>member:manage</c> satisfies nothing here, and team-level claims spelled like the system
/// scopes must not either.
/// </remarks>
public class AddUserAsMemberAuthorizationTests
{
    private static (AuthorizationTeamServiceDecorator sut, ITeamService inner) Build(ClaimsPrincipal principal)
    {
        var inner = Substitute.For<ITeamService>();
        inner.AddUserAsMemberAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<AccessLevel>(), Arg.Any<string[]>())
            .Returns(new AddMemberResult(AddMemberOutcome.Added));
        var accessor = Substitute.For<ITeamPrincipalAccessor>();
        accessor.GetCurrentAsync().Returns(new ValueTask<ClaimsPrincipal>(principal));
        var sut = new AuthorizationTeamServiceDecorator(inner, new TeamAuthorizer(accessor), new TeamLifecycleOptions());
        return (sut, inner);
    }

    private static ClaimsPrincipal Principal(string teamKey, string[] scopes, string[] systemScopes)
    {
        var claims = new List<Claim>();
        if (teamKey != null) claims.Add(new Claim(TeamClaimTypes.TeamKey, teamKey));
        foreach (var s in scopes) claims.Add(new Claim(TeamClaimTypes.Scope, s));
        foreach (var s in systemScopes) claims.Add(new Claim(TeamClaimTypes.SystemScope, s));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Test"));
    }

    private static readonly string[] BothGrants = [SystemTeamScopes.AddMember, SystemUserScopes.Manage];

    [Fact]
    public async Task WithBothSystemScopes_Delegates_AndReturnsTheResult()
    {
        var (sut, inner) = Build(Principal("T1", [], BothGrants));

        var result = await sut.AddUserAsMemberAsync("T2", "u1", AccessLevel.User, ["Editor"]);

        Assert.True(result.Added);
        await inner.Received(1).AddUserAsMemberAsync("T2", "u1", AccessLevel.User, Arg.Is<string[]>(x => x.SequenceEqual(new[] { "Editor" })));
    }

    /// <summary>The caller is not in the team they add someone to; that is what the grant is for.</summary>
    [Fact]
    public async Task WithBothSystemScopes_ActsOnATeamTheCallerIsNotAMemberOf()
    {
        var (sut, inner) = Build(Principal(teamKey: null, [], BothGrants));

        await sut.AddUserAsMemberAsync("T9", "u1", AccessLevel.Viewer);

        await inner.Received(1).AddUserAsMemberAsync("T9", "u1", AccessLevel.Viewer, null);
    }

    [Fact]
    public async Task WithOnlyTheAddMemberScope_Throws_NamingTheOther()
    {
        var (sut, inner) = Build(Principal("T1", [], [SystemTeamScopes.AddMember]));

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.AddUserAsMemberAsync("T2", "u1", AccessLevel.User));

        Assert.Contains(SystemUserScopes.Manage, ex.Message);
        await inner.DidNotReceiveWithAnyArgs().AddUserAsMemberAsync(default, default, default, default);
    }

    [Fact]
    public async Task WithOnlyTheUsersManageScope_Throws_NamingTheOther()
    {
        var (sut, inner) = Build(Principal("T1", [], [SystemUserScopes.Manage]));

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.AddUserAsMemberAsync("T2", "u1", AccessLevel.User));

        Assert.Contains(SystemTeamScopes.AddMember, ex.Message);
        await inner.DidNotReceiveWithAnyArgs().AddUserAsMemberAsync(default, default, default, default);
    }

    [Fact]
    public async Task WithoutAnyScope_Throws()
    {
        var (sut, inner) = Build(Principal("T1", [], []));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.AddUserAsMemberAsync("T1", "u1", AccessLevel.User));
        await inner.DidNotReceiveWithAnyArgs().AddUserAsMemberAsync(default, default, default, default);
    }

    /// <summary>
    /// <b>The escalation this guards against.</b> Team-level claims of the same names are not system grants, and a
    /// team's own administrator can hold team-level scopes.
    /// </summary>
    [Fact]
    public async Task WithInTeamClaimsOfTheSameNames_Throws()
    {
        var (sut, inner) = Build(Principal("T1", BothGrants, []));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.AddUserAsMemberAsync("T1", "u1", AccessLevel.User));
        await inner.DidNotReceiveWithAnyArgs().AddUserAsMemberAsync(default, default, default, default);
    }

    /// <summary>A team's own administrator invites; they cannot add directly, to another team or to their own.</summary>
    [Theory]
    [InlineData("T2")]
    [InlineData("T1")]
    public async Task ATeamAdministratorWithMemberManage_IsRefused(string teamKey)
    {
        var (sut, inner) = Build(Principal("T1", [TeamScopes.MemberManage, TeamScopes.Manage], []));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.AddUserAsMemberAsync(teamKey, "u1", AccessLevel.User));
        await inner.DidNotReceiveWithAnyArgs().AddUserAsMemberAsync(default, default, default, default);
    }

    /// <summary>
    /// Neighbouring operator grants are not this one. <c>teams:set-owner</c> is named because it is the closest: it
    /// chooses an owner among existing members, and must not become a way to bring someone new in.
    /// </summary>
    [Theory]
    [InlineData(SystemTeamScopes.SetOwner)]
    [InlineData(SystemTeamScopes.Delete)]
    [InlineData(SystemTeamScopes.Read)]
    [InlineData(SystemTeamScopes.Manage)]
    public async Task WithUsersManageAndADifferentTeamsScope_Throws(string otherScope)
    {
        var (sut, inner) = Build(Principal("T1", [], [SystemUserScopes.Manage, otherScope]));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.AddUserAsMemberAsync("T1", "u1", AccessLevel.User));
        await inner.DidNotReceiveWithAnyArgs().AddUserAsMemberAsync(default, default, default, default);
    }

    [Fact]
    public async Task Anonymous_Throws()
    {
        var (sut, inner) = Build(new ClaimsPrincipal(new ClaimsIdentity()));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.AddUserAsMemberAsync("T1", "u1", AccessLevel.User));
        await inner.DidNotReceiveWithAnyArgs().AddUserAsMemberAsync(default, default, default, default);
    }
}
