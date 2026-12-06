using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute.ExceptionExtensions;
using Tharga.Team.Service.Audit;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// Assigning and revoking system roles (Tharga/Team#607): only the roles the host defined, only to a user that exists, and never a role that
/// grants the caller more than they hold, which <c>users:manage</c> alone does not settle.
/// </summary>
public class SystemRoleAssignmentServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 6, 12, 0, 0, DateTimeKind.Utc);

    private readonly InMemorySystemRoleAssignmentStore _store = new();
    private readonly IUserService _users = Substitute.For<IUserService>();
    private readonly ITeamPrincipalAccessor _principal = Substitute.For<ITeamPrincipalAccessor>();
    private readonly ITeamEntryNotifier _notifier = Substitute.For<ITeamEntryNotifier>();
    private readonly SystemRoleRegistry _roles = new();
    private readonly ConsentOptions _consent = new() { Roles = ["Developer"] };

    public SystemRoleAssignmentServiceTests()
    {
        _roles.Map("Developer", SystemUserScopes.Manage, "audit:read", SystemTeamScopes.Read);
        _roles.Map("Support", "audit:read");
        _roles.Map("Observer");

        _users.GetUserByKeyAsync("user-1").Returns(new User("user-1"));
        _users.GetCurrentUserAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<bool>()).Returns(new User("admin"));
    }

    private SystemRoleAssignmentService Service(ISystemRoleRegistry roles = null, bool noRegistry = false)
        => new(_store, _users, _principal, new FixedTime(Now), noRegistry ? null : roles ?? _roles, Options.Create(_consent), _notifier);

    private void Caller(string[] scopes, params string[] roles)
    {
        var identity = new ClaimsIdentity("test");
        foreach (var scope in scopes) identity.AddClaim(new Claim(TeamClaimTypes.SystemScope, scope));
        foreach (var role in roles) identity.AddClaim(new Claim(ClaimTypes.Role, role));
        _principal.GetCurrentAsync().Returns(new ValueTask<ClaimsPrincipal>(new ClaimsPrincipal(identity)));
    }

    private static readonly string[] DeveloperScopes = [SystemUserScopes.Manage, "audit:read", SystemTeamScopes.Read];

    [Fact]
    public async Task AssigningADefinedRole_StoresIt_WithWhoAndWhen()
    {
        Caller(DeveloperScopes, "Developer");

        Assert.True(await Service().AssignAsync("user-1", "Developer"));

        var stored = Assert.Single(await _store.GetAllAsync());
        Assert.Equal(("user-1", "Developer", Now, "admin"), (stored.UserKey, stored.RoleName, stored.AssignedAt, stored.AssignedBy));
    }

    [Fact]
    public async Task ARoleAlreadyHeld_IsNotAssignedAgain_AndNobodyIsTold()
    {
        Caller(DeveloperScopes, "Developer");
        await Service().AssignAsync("user-1", "Support");
        _notifier.ClearReceivedCalls();

        Assert.False(await Service().AssignAsync("user-1", "Support"));

        Assert.Single(await _store.GetAllAsync());
        _notifier.DidNotReceiveWithAnyArgs().Notify(default);
    }

    [Fact]
    public async Task ARoleName_IsStoredAsTheHostDefinedIt()
    {
        Caller(DeveloperScopes, "Developer");

        await Service().AssignAsync("user-1", "support");

        Assert.Equal(["Support"], await _store.GetRolesAsync("user-1"));
    }

    [Fact]
    public async Task ARoleTheHostDidNotDefine_IsRefused()
    {
        Caller(DeveloperScopes, "Developer");

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Service().AssignAsync("user-1", "Owner"));

        Assert.Contains("Owner", ex.Message);
        Assert.Empty(await _store.GetAllAsync());
    }

    [Fact]
    public async Task WithNoRolesDefined_NothingCanBeAssigned()
    {
        Caller(DeveloperScopes, "Developer");

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service(noRegistry: true).AssignAsync("user-1", "Developer"));
        Assert.Empty(await Service(noRegistry: true).GetAssignableRolesAsync());
    }

    [Fact]
    public async Task AUserThatDoesNotExist_IsRefused()
    {
        Caller(DeveloperScopes, "Developer");
        _users.GetUserByKeyAsync("user-gone").Returns((IUser)null);

        await Assert.ThrowsAsync<InvalidOperationException>(() => Service().AssignAsync("user-gone", "Support"));

        Assert.Empty(await _store.GetAllAsync());
    }

    /// <summary>The escalation this guards: a user manager holding few scopes would otherwise give anyone, themselves included, a role holding all of them.</summary>
    [Fact]
    public async Task ARoleGrantingWhatTheCallerLacks_IsRefused_AndNamesWhat()
    {
        Caller([SystemUserScopes.Manage]);

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service().AssignAsync("user-1", "Support"));

        Assert.Contains("audit:read", ex.Message);
        Assert.Empty(await _store.GetAllAsync());
        _notifier.DidNotReceiveWithAnyArgs().Notify(default);
    }

    /// <summary>The system-key ceiling lets <c>apikeys:system:oversee</c> grant any scope; that scope is about keys, and says nothing about roles.</summary>
    [Fact]
    public async Task OverseeingSystemKeys_IsNoExemption()
    {
        Caller([SystemUserScopes.Manage, SystemApiKeyScopes.Oversee]);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service().AssignAsync("user-1", "Support"));
    }

    /// <summary>
    /// Teams consent to roles by name, so a consent role reaches into every team that consented to it, which no scope says. Holding another
    /// consent role is not enough: the teams that consented to one did not consent to the other.
    /// </summary>
    [Fact]
    public async Task ARoleTeamsConsentTo_NeedsTheCallerToHoldThatRole()
    {
        _consent.Roles = ["Developer", "Support"];
        Caller(DeveloperScopes, "Support");

        var ex = await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service().AssignAsync("user-1", "Developer"));
        Assert.Contains("Developer", ex.Message);

        Caller(DeveloperScopes, "Developer");
        Assert.True(await Service().AssignAsync("user-1", "Developer"));
    }

    [Fact]
    public async Task ARoleGrantingNothing_CanBeAssignedByAnyUserManager()
    {
        Caller([SystemUserScopes.Manage]);

        Assert.True(await Service().AssignAsync("user-1", "Observer"));
    }

    [Fact]
    public async Task Revoking_RemovesTheAssignment_AndSaysWhetherThereWasOne()
    {
        Caller(DeveloperScopes, "Developer");
        await Service().AssignAsync("user-1", "Support");

        Assert.True(await Service().RevokeAsync("user-1", "Support"));
        Assert.False(await Service().RevokeAsync("user-1", "Support"));

        Assert.Empty(await _store.GetAllAsync());
    }

    /// <summary>Taking a role away from somebody who holds more than the caller is not the caller's to do, as with a system key (Tharga/Team#522).</summary>
    [Fact]
    public async Task Revoking_NeedsWhatAssigningNeeds()
    {
        Caller(DeveloperScopes, "Developer");
        await Service().AssignAsync("user-1", "Support");

        Caller([SystemUserScopes.Manage]);
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => Service().RevokeAsync("user-1", "Support"));

        Assert.Single(await _store.GetAllAsync());
    }

    /// <summary>A role the host stopped defining grants nothing any more, so taking it away gives nothing to check, and tidies the list.</summary>
    [Fact]
    public async Task ARoleNoLongerDefined_CanStillBeRevoked()
    {
        await _store.AddAsync(new SystemRoleAssignment { UserKey = "user-1", RoleName = "Retired", AssignedAt = Now });
        Caller([SystemUserScopes.Manage]);

        Assert.True(await Service().RevokeAsync("user-1", "Retired"));
    }

    [Fact]
    public async Task AChange_IsAnnouncedForThatPerson_SoTheirCircuitsCatchUpAtOnce()
    {
        Caller(DeveloperScopes, "Developer");

        await Service().AssignAsync("user-1", "Support");
        _notifier.Received(1).Notify(Arg.Is<TeamEntryInvalidatedEventArgs>(x => x.UserKey == "user-1" && x.TeamKey == null && !x.FromRemote));

        _notifier.ClearReceivedCalls();
        await Service().RevokeAsync("user-1", "Support");
        _notifier.Received(1).Notify(Arg.Is<TeamEntryInvalidatedEventArgs>(x => x.UserKey == "user-1"));

        _notifier.ClearReceivedCalls();
        await Service().RevokeAsync("user-1", "Support");
        _notifier.DidNotReceiveWithAnyArgs().Notify(default);
    }

    [Fact]
    public async Task TheAssignableRoles_SayWhatEachGrants_AndWhatTheCallerLacks()
    {
        Caller([SystemUserScopes.Manage, "audit:read"]);

        var roles = (await Service().GetAssignableRolesAsync()).ToDictionary(x => x.Name);

        Assert.Equal(["Developer", "Observer", "Support"], roles.Keys.Order());

        var developer = roles["Developer"];
        Assert.True(developer.Consent);
        Assert.Equal([SystemTeamScopes.Read], developer.MissingScopes);
        Assert.True(developer.MissingConsentRole);
        Assert.False(developer.CanAssign);

        Assert.True(roles["Support"].CanAssign);
        Assert.Equal(["audit:read"], roles["Support"].Scopes);
        Assert.True(roles["Observer"].CanAssign);
    }

    [Fact]
    public async Task EveryAssignment_IsListed()
    {
        await _store.AddAsync(new SystemRoleAssignment { UserKey = "user-1", RoleName = "Support", AssignedAt = Now });
        await _store.AddAsync(new SystemRoleAssignment { UserKey = "user-2", RoleName = "Observer", AssignedAt = Now });

        Assert.Equal(2, (await Service().GetAssignmentsAsync()).Count);
    }

    // ---- Audit ----

    [Fact]
    public async Task AnAssignment_IsAuditedWithTheUserAndTheRole()
    {
        var (logger, backend) = FakeAuditLoggerFactory.Create();
        var inner = Substitute.For<ISystemRoleAssignmentService>();
        inner.AssignAsync("user-1", "Support", Arg.Any<CancellationToken>()).Returns(true);
        var sut = new AuditingSystemRoleAssignmentServiceDecorator(inner, logger, Substitute.For<IHttpContextAccessor>());

        await sut.AssignAsync("user-1", "Support");

        var entry = Assert.Single(backend.Entries);
        Assert.Equal(("systemrole", "assign", true), (entry.Feature, entry.Action, entry.Success));
        Assert.Equal("user-1", entry.Metadata[AuditMetadataKeys.UserKey]);
        Assert.Equal("Support", entry.Metadata[AuditMetadataKeys.SystemRoleName]);
        Assert.Equal("True", entry.Metadata[AuditMetadataKeys.SystemRoleChanged]);
        Assert.Equal((AuditTargetKinds.User, "user-1"), (entry.TargetKind, entry.TargetKey));
    }

    [Fact]
    public async Task ARefusedRevoke_IsAuditedToo()
    {
        var (logger, backend) = FakeAuditLoggerFactory.Create();
        var inner = Substitute.For<ISystemRoleAssignmentService>();
        inner.RevokeAsync("user-1", "Support", Arg.Any<CancellationToken>()).ThrowsAsync(new UnauthorizedAccessException("not yours"));
        var sut = new AuditingSystemRoleAssignmentServiceDecorator(inner, logger, Substitute.For<IHttpContextAccessor>());

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => sut.RevokeAsync("user-1", "Support"));

        var entry = Assert.Single(backend.Entries);
        Assert.Equal(("revoke", false), (entry.Action, entry.Success));
        Assert.Contains("not yours", entry.ErrorMessage);
        Assert.Equal("Support", entry.Metadata[AuditMetadataKeys.SystemRoleName]);
    }

    [Fact]
    public async Task Reads_AreNotAudited()
    {
        var (logger, backend) = FakeAuditLoggerFactory.Create();
        var sut = new AuditingSystemRoleAssignmentServiceDecorator(Substitute.For<ISystemRoleAssignmentService>(), logger, Substitute.For<IHttpContextAccessor>());

        await sut.GetAssignmentsAsync();
        await sut.GetAssignableRolesAsync();

        Assert.Empty(backend.Entries);
    }

    // ---- Registration ----

    [Fact]
    public async Task Registered_ItNeedsTheSystemUsersManageGrant()
    {
        var services = new ServiceCollection();
        services.AddSingleton<ISystemRoleAssignmentStore>(_store);
        services.AddSingleton(_users);
        services.AddSingleton<ISystemRoleRegistry>(_roles);
        services.AddScoped(_ => _principal);
        services.AddThargaSystemRoleAssignments();
        await using var provider = services.BuildServiceProvider();

        Caller([], "Developer");
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => provider.CreateScope().ServiceProvider.GetRequiredService<ISystemRoleAssignmentService>().GetAssignmentsAsync());

        Caller(DeveloperScopes, "Developer");
        Assert.True(await provider.CreateScope().ServiceProvider.GetRequiredService<ISystemRoleAssignmentService>().AssignAsync("user-1", "Support"));
    }

    // ---- Deleting a user ----

    [Fact]
    public async Task DeletingAUser_RemovesTheRolesTheyWereAssigned()
    {
        await _store.AddAsync(new SystemRoleAssignment { UserKey = "user-1", RoleName = "Support", AssignedAt = Now });
        await _store.AddAsync(new SystemRoleAssignment { UserKey = "user-2", RoleName = "Support", AssignedAt = Now });

        await new UserManagementService(_users, Substitute.For<ITeamService>(), systemRoles: _store).DeleteUserAsync("user-1");

        Assert.Equal(["user-2"], (await _store.GetAllAsync()).Select(x => x.UserKey));
    }

    private sealed record User(string Key) : IUser
    {
        public string Identity => $"sub-{Key}";
        public string EMail => null;
    }

    private sealed class FixedTime(DateTime now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(now);
    }
}

/// <summary>An <see cref="ISystemRoleAssignmentStore"/> in memory, unique on user and role as the MongoDB one is.</summary>
internal sealed class InMemorySystemRoleAssignmentStore : ISystemRoleAssignmentStore
{
    private readonly List<SystemRoleAssignment> _assignments = [];

    public Task<IReadOnlyList<string>> GetRolesAsync(string userKey, CancellationToken cancellationToken = default)
    {
        lock (_assignments) return Task.FromResult<IReadOnlyList<string>>([.. _assignments.Where(x => x.UserKey == userKey).Select(x => x.RoleName)]);
    }

    public Task<IReadOnlyList<SystemRoleAssignment>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        lock (_assignments) return Task.FromResult<IReadOnlyList<SystemRoleAssignment>>([.. _assignments]);
    }

    public Task<bool> AddAsync(SystemRoleAssignment assignment, CancellationToken cancellationToken = default)
    {
        lock (_assignments)
        {
            if (_assignments.Any(x => x.UserKey == assignment.UserKey && x.RoleName == assignment.RoleName)) return Task.FromResult(false);
            _assignments.Add(assignment);
            return Task.FromResult(true);
        }
    }

    public Task<bool> RemoveAsync(string userKey, string roleName, CancellationToken cancellationToken = default)
    {
        lock (_assignments) return Task.FromResult(_assignments.RemoveAll(x => x.UserKey == userKey && x.RoleName == roleName) > 0);
    }

    public Task RemoveForUserAsync(string userKey, CancellationToken cancellationToken = default)
    {
        lock (_assignments) _assignments.RemoveAll(x => x.UserKey == userKey);
        return Task.CompletedTask;
    }
}
