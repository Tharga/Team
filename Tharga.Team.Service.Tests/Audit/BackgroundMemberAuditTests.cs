using Microsoft.Extensions.DependencyInjection;
using Tharga.Team.Service.Audit;
using static Tharga.Team.Service.Tests.BackgroundMemberFixture;

namespace Tharga.Team.Service.Tests.Audit;

/// <summary>What background work does as a member is recorded as done for that member, in the background, by every writer alike (Tharga/Team#655).</summary>
public sealed class BackgroundMemberAuditTests : IDisposable
{
    private readonly BackgroundMemberFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private static void AssertIsAnna(AuditEntry entry)
    {
        Assert.Equal("Name of anna", entry.CallerIdentity);
        Assert.Equal(AuditCallerType.User, entry.CallerType);
        Assert.Equal(AuditCallerSource.Background, entry.CallerSource);
        Assert.Equal(Alpha, entry.TeamKey);
        Assert.Null(entry.CallerKeyId);
    }

    [Fact]
    public async Task AScopeCheck_NamesTheMember()
    {
        await _fixture.Members.RunAsAsync(Alpha, Anna, () => _fixture.Batches.ReadAsync(Alpha));

        var entry = Assert.Single(_fixture.Audit.Entries);
        AssertIsAnna(entry);
        Assert.Equal(AuditScopeResult.Allowed, entry.ScopeResult);
        Assert.Equal(nameof(AccessLevel.User), entry.AccessLevel);
    }

    [Fact]
    public async Task AnAccessLevelCheck_NamesTheMember()
    {
        _fixture.GivenMember(Alpha, Anna, AccessLevel.Administrator);

        await _fixture.Members.RunAsAsync(Alpha, Anna, () => _fixture.Administration.ConfigureAsync());

        AssertIsAnna(Assert.Single(_fixture.Audit.Entries));
    }

    [Fact]
    public async Task AnEntryTheHostBuilds_NamesTheMember_BeforeAnyCheckedCall()
    {
        AuditEntry entry = null;
        await _fixture.Members.RunAsAsync(Alpha, Anna, () =>
        {
            entry = new AuditEntryFactory(_fixture.Http).Create("batch", "continue");
            return Task.CompletedTask;
        });

        AssertIsAnna(entry);
        Assert.Equal("anna-sub", entry.CallerUserIdentity);
        Assert.Equal(nameof(AccessLevel.User), entry.AccessLevel);
    }

    [Fact]
    public async Task TheSubject_IsRecorded_AlsoWhereTheHostReadsItFromAnotherClaim()
    {
        using var fixture = new BackgroundMemberFixture(s => s.AddSingleton(new UserIdentityResolver([DirectoryClaimTypes.ObjectId])));

        AuditEntry entry = null;
        await fixture.Members.RunAsAsync(Alpha, Anna, () =>
        {
            entry = new AuditEntryFactory(fixture.Http).Create("batch", "continue");
            return Task.CompletedTask;
        });

        Assert.Equal("anna-sub", entry.CallerUserIdentity);
    }

    [Fact]
    public async Task ARefusalAfterTheAccessWasLost_StillNamesTheMemberAndTheTeam()
    {
        await _fixture.Members.RunAsAsync(Alpha, Anna, async () =>
        {
            _fixture.GivenNoMember(Alpha, Anna);
            _fixture.Time.Advance(TimeSpan.FromSeconds(10));
            await Assert.ThrowsAsync<UnauthorizedAccessException>(() => _fixture.Batches.ReadAsync(Alpha));
        });

        var entry = Assert.Single(_fixture.Audit.Entries);
        AssertIsAnna(entry);
        Assert.Equal(AuditEventType.ScopeDenial, entry.EventType);
        Assert.Null(entry.AccessLevel);
    }

    [Fact]
    public async Task ADeclaredActorsCorrelationId_GroupsTheEntries_AndTheCallerIsStillTheMember()
    {
        var id = Guid.NewGuid();
        AuditEntry own = null;

        using (new AuditContextAccessor().Push(new AuditActor("report-worker", CorrelationId: id, TeamKey: Beta)))
        {
            await _fixture.Members.RunAsAsync(Alpha, Anna, async () =>
            {
                own = new AuditEntryFactory(_fixture.Http).Create("batch", "continue");
                await _fixture.Batches.ReadAsync(Alpha);
            });
        }

        Assert.All([own, Assert.Single(_fixture.Audit.Entries)], entry =>
        {
            AssertIsAnna(entry);
            Assert.Equal(id, entry.CorrelationId);
        });
    }

    [Fact]
    public async Task AfterTheWork_AnEntryNamesNobody()
    {
        await _fixture.Members.RunAsAsync(Alpha, Anna, () => Task.CompletedTask);

        var entry = new AuditEntryFactory(_fixture.Http).Create("batch", "continue");

        Assert.Null(entry.CallerIdentity);
        Assert.Equal(AuditCallerType.Unknown, entry.CallerType);
    }
}
