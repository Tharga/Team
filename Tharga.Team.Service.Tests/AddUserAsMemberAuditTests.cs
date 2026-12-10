using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Tharga.Team.Service.Audit;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// What <c>AddUserAsMemberAsync</c> writes to the audit log: one entry per call, the operator as the actor and the user
/// added as the target (Tharga/Team#645).
/// </summary>
/// <remarks>
/// <b>A refusal is recorded too.</b> An operator reaching into a team they are not in is exactly what a takeover looks
/// like on the way in, so an attempt that was turned away is worth an entry as much as one that succeeded.
/// </remarks>
public class AddUserAsMemberAuditTests
{
    private const string TeamKey = "team-1";
    private const string UserKey = "user-9";

    private sealed class RecordingAuditLogger : IAuditLogger
    {
        public readonly List<AuditEntry> Entries = [];
        public void Log(AuditEntry entry) => Entries.Add(entry);
        public Task<AuditQueryResult> QueryAsync(AuditQuery query) => Task.FromResult(new AuditQueryResult());
    }

    private static (AuditingTeamServiceDecorator sut, ITeamService inner, RecordingAuditLogger recorder) Build(AddMemberResult result)
    {
        var inner = Substitute.For<ITeamService>();
        inner.AddUserAsMemberAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<AccessLevel>(), Arg.Any<string[]>()).Returns(result);
        var recorder = new RecordingAuditLogger();
        var composite = new CompositeAuditLogger([recorder], Options.Create(new AuditOptions()));
        return (new AuditingTeamServiceDecorator(inner, composite, new HttpContextAccessor()), inner, recorder);
    }

    [Fact]
    public async Task AnAdd_WritesOneSuccessfulEntry_NamingTheUserLevelAndRoles()
    {
        var (sut, _, recorder) = Build(new AddMemberResult(AddMemberOutcome.Added));

        await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User, ["Editor", "Reviewer"]);

        var entry = Assert.Single(recorder.Entries);
        Assert.True(entry.Success);
        Assert.Equal("add-member", entry.Action);
        Assert.Equal(TeamKey, entry.TeamKey);
        Assert.Equal(UserKey, entry.Metadata[AuditMetadataKeys.MemberKey]);
        Assert.Equal(nameof(AccessLevel.User), entry.Metadata[AuditMetadataKeys.MemberAccessLevelNew]);
        Assert.Equal("Editor, Reviewer", entry.Metadata[AuditMetadataKeys.MemberTenantRoles]);
        Assert.False(entry.Metadata.ContainsKey(AuditMetadataKeys.MemberFromInvitation));
    }

    [Fact]
    public async Task TheUserAdded_IsTheEntrysTarget()
    {
        var (sut, _, recorder) = Build(new AddMemberResult(AddMemberOutcome.Added));

        await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        var entry = Assert.Single(recorder.Entries);
        Assert.Equal(AuditTargetKinds.User, entry.TargetKind);
        Assert.Equal(UserKey, entry.TargetKey);
    }

    /// <summary>The invitation it replaced stops working, which a reader of the log needs to know.</summary>
    [Fact]
    public async Task AnAddMadeFromAnInvitation_SaysSo()
    {
        var (sut, _, recorder) = Build(new AddMemberResult(AddMemberOutcome.Added, FromInvitation: true));

        await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.Equal("true", Assert.Single(recorder.Entries).Metadata[AuditMetadataKeys.MemberFromInvitation]);
    }

    [Theory]
    [InlineData(AddMemberOutcome.TeamNotFound)]
    [InlineData(AddMemberOutcome.UserNotFound)]
    [InlineData(AddMemberOutcome.UserDisabled)]
    [InlineData(AddMemberOutcome.AlreadyMember)]
    [InlineData(AddMemberOutcome.OwnerNotAllowed)]
    public async Task ARefusal_WritesOneFailedEntry_NamingTheOutcome(AddMemberOutcome outcome)
    {
        var (sut, _, recorder) = Build(new AddMemberResult(outcome));

        var result = await sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User);

        Assert.Equal(outcome, result.Outcome);
        var entry = Assert.Single(recorder.Entries);
        Assert.False(entry.Success);
        Assert.Equal(outcome.ToString(), entry.ErrorMessage);
        Assert.Equal(UserKey, entry.Metadata[AuditMetadataKeys.MemberKey]);
    }

    [Fact]
    public async Task AnException_WritesOneFailedEntry_AndRethrows()
    {
        var (sut, inner, recorder) = Build(new AddMemberResult(AddMemberOutcome.Added));
        inner.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User, Arg.Any<string[]>())
            .Returns<Task<AddMemberResult>>(_ => throw new UnauthorizedAccessException("refused"));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.AddUserAsMemberAsync(TeamKey, UserKey, AccessLevel.User));

        var entry = Assert.Single(recorder.Entries);
        Assert.False(entry.Success);
        Assert.Equal("refused", entry.ErrorMessage);
    }
}
