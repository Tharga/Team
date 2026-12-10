using Tharga.MongoDB;

namespace Tharga.Team.MongoDB.Tests;

/// <summary>
/// How <c>TeamServiceRepositoryBase</c> stores a direct add (Tharga/Team#645): a new row built by the host's own member
/// factory, or an existing invitation turned into the membership.
/// </summary>
public class DirectAddStoreTests
{
    public record TestTeamEntity : TeamEntityBase<TestMember>;

    public record TestMember : TeamMemberBase
    {
        public string HostField { get; init; }
    }

    private sealed class HostTeamService(ITeamRepository<TestTeamEntity, TestMember> repository)
        : TeamServiceRepositoryBase<TestTeamEntity, TestMember>(Substitute.For<IUserService>(), repository, Substitute.For<IMongoDbServiceFactory>())
    {
        protected override Task<TestTeamEntity> CreateTeam(string teamKey, string name, IUser user, string displayName)
            => Task.FromResult(new TestTeamEntity { Key = teamKey, Name = name });

        /// <summary>A factory written for invitations, as every host's is, plus a field of the host's own.</summary>
        protected override Task<TestMember> CreateTeamMember(InviteUserModel model)
            => Task.FromResult(new TestMember
            {
                Name = model.Name,
                State = MembershipState.Invited,
                AccessLevel = model.AccessLevel,
                Invitation = new Invitation { EMail = model.Email, InviteKey = "minted-by-the-factory", InviteTime = DateTime.UtcNow },
                HostField = "set by the host"
            });

        public Task<bool> AddAsync(string teamKey, string userKey, AccessLevel level, string[] roles, string inviteKey)
            => AddAcceptedTeamMemberAsync(teamKey, userKey, level, roles, inviteKey);
    }

    private readonly ITeamRepository<TestTeamEntity, TestMember> _repository = Substitute.For<ITeamRepository<TestTeamEntity, TestMember>>();

    /// <summary>
    /// The host's factory builds the row, so a host's own member fields are filled as they are for an invitation; what
    /// makes it a membership rather than an invitation is then set over it.
    /// </summary>
    [Fact]
    public async Task ANewRow_IsBuiltByTheHostsFactory_AsAnAcceptedMemberWithNoInvitation()
    {
        _repository.AddMemberUnlessPresentAsync(default, default).ReturnsForAnyArgs(true);
        var sut = new HostTeamService(_repository);

        var added = await sut.AddAsync("T1", "u1", AccessLevel.User, ["Editor"], inviteKey: null);

        Assert.True(added);
        await _repository.Received(1).AddMemberUnlessPresentAsync("T1", Arg.Is<TestMember>(x =>
            x.Key == "u1" &&
            x.State == MembershipState.Member &&
            x.AccessLevel == AccessLevel.User &&
            x.TenantRoles.SequenceEqual(new[] { "Editor" }) &&
            x.Invitation == null &&
            x.Name == null &&
            x.HostField == "set by the host"));
        await _repository.DidNotReceiveWithAnyArgs().AcceptInvitationAsMemberAsync(default, default, default, default, default);
    }

    [Fact]
    public async Task AnInvitation_IsTurnedIntoTheMembership_ByItsCode()
    {
        _repository.AcceptInvitationAsMemberAsync(default, default, default, default, default).ReturnsForAnyArgs(true);
        var sut = new HostTeamService(_repository);

        var added = await sut.AddAsync("T1", "u1", AccessLevel.Administrator, ["Editor"], inviteKey: "code-1");

        Assert.True(added);
        await _repository.Received(1).AcceptInvitationAsMemberAsync("T1", "code-1", "u1", AccessLevel.Administrator,
            Arg.Is<string[]>(x => x.SequenceEqual(new[] { "Editor" })));
        await _repository.DidNotReceiveWithAnyArgs().AddMemberUnlessPresentAsync(default, default);
    }

    [Fact]
    public async Task ARefusedWrite_IsReportedAsRefused()
    {
        var sut = new HostTeamService(_repository);

        Assert.False(await sut.AddAsync("T1", "u1", AccessLevel.User, [], inviteKey: null));
        Assert.False(await sut.AddAsync("T1", "u1", AccessLevel.User, [], inviteKey: "code-1"));
    }
}
