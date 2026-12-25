using System.Security.Claims;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// Whoever has an invitation's code joins with everything the invitation gives, so nobody below Administrator renews one that
/// gives more than they hold (Tharga/Team#673).
/// </summary>
public class InvitationCeilingTests
{
    private const string Team = "T1";
    private const string Reader = "Reader";
    private const string RecordRead = "record:read";
    private const string Boss = "boss@acme.test";
    private const string Helper = "helper@acme.test";
    private const string Content = "content@acme.test";

    private static ClaimsPrincipal Caller(AccessLevel level, params string[] scopes)
        => new(new ClaimsIdentity(
        [
            new Claim(TeamClaimTypes.TeamKey, Team), new Claim(TeamClaimTypes.AccessLevel, level.ToString()),
            .. scopes.Select(x => new Claim(TeamClaimTypes.Scope, x))
        ], "Test"));

    private static ClaimsPrincipal Consented() => Caller(AccessLevel.Custom, TeamScopes.MemberManage);
    private static ClaimsPrincipal Administrator() => Caller(AccessLevel.Administrator, TeamScopes.MemberManage, RecordRead);

    private static ITeamMember Invited(string email, AccessLevel level, params string[] roles)
    {
        var member = Substitute.For<ITeamMember>();
        member.Key.Returns(email);
        member.AccessLevel.Returns(level);
        member.TenantRoles.Returns(roles);
        member.State.Returns(MembershipState.Invited);
        member.Invitation.Returns(new Invitation { EMail = email, InviteKey = CodeOf(email), InviteTime = DateTime.UtcNow });
        return member;
    }

    private static string CodeOf(string email) => $"code-{email}";

    private static (AuthorizationTeamServiceDecorator Sut, ITeamService Inner) Build(ClaimsPrincipal caller)
    {
        var scopes = new ScopeRegistry();
        scopes.Register(RecordRead, AccessLevel.Viewer);
        scopes.Register(TeamScopes.MemberManage, AccessLevel.Administrator);
        var roles = new TenantRoleRegistry();
        roles.Register(Reader, [RecordRead]);
        scopes.SetRoleRegistry(roles);

        var inner = Substitute.For<ITeamService>();
        inner.GetMembersAsync(Team).Returns(_ => new[]
        {
            Invited(Boss, AccessLevel.Administrator), Invited(Helper, AccessLevel.Custom), Invited(Content, AccessLevel.Custom, Reader)
        }.ToAsyncEnumerable());

        var accessor = Substitute.For<ITeamPrincipalAccessor>();
        accessor.GetCurrentAsync().Returns(new ValueTask<ClaimsPrincipal>(caller));

        return (new AuthorizationTeamServiceDecorator(inner, new TeamAuthorizer(accessor), new TeamLifecycleOptions(), scopes, roles), inner);
    }

    private static InviteUserModel Invite(string email) => new() { Email = email, Name = "Anybody", AccessLevel = AccessLevel.Custom };

    [Theory]
    [InlineData(Boss)]
    [InlineData("BOSS@acme.test")]
    [InlineData(Content)]
    public async Task InvitingAnAddressAgain_IsRefused_WhenItsInvitationGivesMore(string email)
    {
        var (sut, inner) = Build(Consented());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.AddMemberAsync(Team, Invite(email)));

        await inner.DidNotReceiveWithAnyArgs().AddMemberAsync(default, default);
    }

    [Theory]
    [InlineData(Helper)]
    [InlineData("new@acme.test")]
    [InlineData(null)]
    public async Task InvitingAnAddress_IsAllowed_WhenNoInvitationOfItsGivesMore(string email)
    {
        var (sut, inner) = Build(Consented());

        await sut.AddMemberAsync(Team, Invite(email));

        await inner.ReceivedWithAnyArgs(1).AddMemberAsync(default, default);
    }

    [Theory]
    [InlineData(Boss)]
    [InlineData(Content)]
    public async Task ExtendingAnInvitation_IsRefused_WhenItGivesMore(string email)
    {
        var (sut, inner) = Build(Consented());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.ExtendInvitationAsync(Team, CodeOf(email)));

        await inner.DidNotReceiveWithAnyArgs().ExtendInvitationAsync(default, default);
    }

    [Fact]
    public async Task ExtendingAnInvitation_IsAllowed_WithinWhatTheCallerHolds()
    {
        var (sut, inner) = Build(Consented());

        await sut.ExtendInvitationAsync(Team, CodeOf(Helper));

        await inner.Received(1).ExtendInvitationAsync(Team, CodeOf(Helper));
    }

    [Fact]
    public async Task AnAdministrator_RenewsAnyInvitation()
    {
        var (sut, inner) = Build(Administrator());

        await sut.AddMemberAsync(Team, Invite(Boss));
        await sut.ExtendInvitationAsync(Team, CodeOf(Boss));

        await inner.ReceivedWithAnyArgs(1).AddMemberAsync(default, default);
        await inner.ReceivedWithAnyArgs(1).ExtendInvitationAsync(default, default);
    }
}
