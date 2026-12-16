using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Tharga.Team.Service.Audit;

namespace Tharga.Team.Service.Tests;

/// <summary>A host with checked services and no request, as a hosted service sees it: two teams, their members, and the registrations the toolkit makes.</summary>
internal sealed class BackgroundMemberFixture : IDisposable
{
    public const string Alpha = "team-alpha";
    public const string Beta = "team-beta";
    public const string Read = "batch:read";
    public const string Write = "batch:write";
    public const string Extra = "batch:extra";
    public const string Anna = "anna";
    public const string Bo = "bo";

    private readonly ServiceProvider _provider;

    public BackgroundMemberFixture(Action<IServiceCollection> configure = null)
    {
        Scopes.Register(Read, AccessLevel.Viewer);
        Scopes.Register(Write, AccessLevel.User);
        Scopes.Register(Extra, AccessLevel.Administrator);

        GivenMember(Alpha, Anna);
        GivenMember(Alpha, Bo);
        GivenUser(Anna);
        GivenUser(Bo);

        (var composite, Audit) = FakeAuditLoggerFactory.Create();

        var services = new ServiceCollection();
        services.AddSingleton(Teams);
        services.AddSingleton(Users);
        services.AddSingleton<IScopeRegistry>(Scopes);
        services.AddSingleton<TimeProvider>(Time);
        services.AddSingleton(composite);
        services.AddSingleton<IAuditLogger>(composite);
        services.AddTeamService<IBatchService, BatchService>();
        services.AddSystemService<IBatchOversight, BatchOversight>();
        services.AddScopedWithAccessLevel<IBatchAdministration, BatchAdministration>();
        configure?.Invoke(services);

        _provider = services.BuildServiceProvider();
        ServiceScope = _provider.CreateScope();
    }

    public ITeamService Teams { get; } = Substitute.For<ITeamService>();
    public IUserService Users { get; } = Substitute.For<IUserService>();
    public ScopeRegistry Scopes { get; } = new();
    public Clock Time { get; } = new();
    public FakeAuditBackend Audit { get; }
    public IServiceScope ServiceScope { get; }

    public IServiceProvider Services => ServiceScope.ServiceProvider;
    public IBackgroundMemberScope Members => Services.GetRequiredService<IBackgroundMemberScope>();
    public IBatchService Batches => Services.GetRequiredService<IBatchService>();
    public IBatchOversight Oversight => Services.GetRequiredService<IBatchOversight>();
    public IBatchAdministration Administration => Services.GetRequiredService<IBatchAdministration>();
    public IHttpContextAccessor Http => Services.GetRequiredService<IHttpContextAccessor>();

    public void GivenMember(string teamKey, string userKey, AccessLevel? level = AccessLevel.User, string[] overrides = null, DateTime? suspendedAt = null, MembershipState state = MembershipState.Member)
        => Teams.GetTeamMemberAsync(teamKey, userKey).Returns(new Member { Key = userKey, AccessLevel = level, ScopeOverrides = overrides ?? [], SuspendedAt = suspendedAt, State = state });

    public void GivenNoMember(string teamKey, string userKey) => Teams.GetTeamMemberAsync(teamKey, userKey).Returns((ITeamMember)null);

    public void GivenUser(string userKey, DateTime? disabledAt = null)
        => Users.GetUserByKeyAsync(userKey).Returns(new User { Key = userKey, Identity = $"{userKey}-sub", Name = $"Name of {userKey}", EMail = $"{userKey}@example.com", DisabledAt = disabledAt });

    public void Dispose()
    {
        ServiceScope.Dispose();
        _provider.Dispose();
    }

    internal sealed class Clock : TimeProvider
    {
        private DateTimeOffset _now = new(2026, 12, 16, 12, 0, 0, TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow() => _now;

        public void Advance(TimeSpan by) => _now += by;
    }

    internal sealed record Member : ITeamMember
    {
        public string Key { get; init; }
        public string Name { get; init; }
        public Invitation Invitation { get; init; }
        public DateTime? LastSeen { get; init; }
        public MembershipState? State { get; init; }
        public AccessLevel? AccessLevel { get; init; }
        public string[] TenantRoles { get; init; } = [];
        public string[] ScopeOverrides { get; init; } = [];
        public DateTime? SuspendedAt { get; init; }
    }

    internal sealed record User : IUser
    {
        public string Key { get; init; }
        public string Identity { get; init; }
        public string Name { get; init; }
        public string EMail { get; init; }
        public DateTime? DisabledAt { get; init; }
    }
}

public interface IBatchService
{
    [RequireScope(BackgroundMemberFixture.Read)]
    Task<string> ReadAsync(string teamKey);

    [RequireScope(BackgroundMemberFixture.Write)]
    Task WriteAsync(string teamKey);

    [RequireScope(BackgroundMemberFixture.Extra)]
    Task ExtraAsync(string teamKey);

    [RequireScope(BackgroundMemberFixture.Read)]
    string ReadNow(string teamKey);
}

public sealed class BatchService : IBatchService
{
    public Task<string> ReadAsync(string teamKey) => Task.FromResult("read " + teamKey);
    public Task WriteAsync(string teamKey) => Task.CompletedTask;
    public Task ExtraAsync(string teamKey) => Task.CompletedTask;
    public string ReadNow(string teamKey) => "read " + teamKey;
}

public interface IBatchOversight
{
    [RequireScope(BackgroundMemberFixture.Read)]
    Task ReadAllAsync();
}

public sealed class BatchOversight : IBatchOversight
{
    public Task ReadAllAsync() => Task.CompletedTask;
}

public interface IBatchAdministration
{
    [RequireAccessLevel(AccessLevel.Administrator)]
    Task ConfigureAsync();
}

public sealed class BatchAdministration : IBatchAdministration
{
    public Task ConfigureAsync() => Task.CompletedTask;
}
