using System.Security.Claims;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// A host's member type is its own, so a copy without the invitation's code has to work for every way of declaring one, and
/// where it cannot, the code must still not get out.
/// </summary>
public class InvitationCodesTests
{
    private const string Code = "the-code";

    public abstract class MemberBase
    {
        public string Key => "invited";
        public string Name => "Kim";
        public DateTime? LastSeen => null;
        public MembershipState? State => MembershipState.Invited;
        public AccessLevel? AccessLevel => Tharga.Team.AccessLevel.Viewer;
        public string[] TenantRoles => [];
        public string[] ScopeOverrides => [];
    }

    private sealed record PositionalRecord(string Key, Invitation Invitation) : ITeamMember
    {
        public string Name => "Kim";
        public DateTime? LastSeen => null;
        public MembershipState? State => MembershipState.Invited;
        public AccessLevel? AccessLevel => Tharga.Team.AccessLevel.Viewer;
        public string[] TenantRoles => [];
        public string[] ScopeOverrides => [];
    }

    private sealed class WithSetter : MemberBase, ITeamMember
    {
        public Invitation Invitation { get; set; }
    }

    private class WithPrivateSetter(Invitation invitation) : MemberBase, ITeamMember
    {
        public Invitation Invitation { get; private set; } = invitation;
    }

    private sealed class Inheriting(Invitation invitation) : WithPrivateSetter(invitation);

    private sealed class GetOnly(Invitation invitation) : MemberBase, ITeamMember
    {
        public Invitation Invitation { get; } = invitation;
    }

    private sealed class Explicit(Invitation invitation) : MemberBase, ITeamMember
    {
        Invitation ITeamMember.Invitation { get; } = invitation;
    }

    private sealed class Computed(string code) : MemberBase, ITeamMember
    {
        public Invitation Invitation => InvitationWith(code);
    }

    private sealed class IgnoringItsSetter : MemberBase, ITeamMember
    {
        public Invitation Invitation { get => InvitationWith(Code); set { } }
    }

    public sealed class EqualByKey : MemberBase, ITeamMember
    {
        public Invitation Invitation { get; init; }
        public override bool Equals(object obj) => obj is EqualByKey other && other.Key == Key;
        public override int GetHashCode() => Key.GetHashCode();
    }

    private sealed class TeamOfEquals : ITeam<EqualByKey>
    {
        public string Key => "T1";
        public string Name => "Acme";
        public string Icon => null;
        public EqualByKey[] Members { get; init; } = [];
    }

    /// <summary>A copy without the code equals the row it was made from here, which must not be read as "nothing was left out".</summary>
    [Fact]
    public async Task MembersThatAreEqualByKey_StillLoseTheirCode()
    {
        var inner = Substitute.For<ITeamService>();
        inner.GetTeamAsync<EqualByKey>("T1").Returns(new TeamOfEquals { Members = [new EqualByKey { Invitation = InvitationWith(Code) }] });

        var team = await new TeamManagementService<EqualByKey>(inner).GetTeamAsync<EqualByKey>("T1");

        Assert.Null(Assert.Single(team.Members).Invitation.InviteKey);
    }

    private static Invitation InvitationWith(string code) => new() { EMail = "kim@acme.test", InviteKey = code, InviteTime = DateTime.UtcNow };

    private static ITeamMember Create(string shape) => shape switch
    {
        nameof(PositionalRecord) => new PositionalRecord("invited", InvitationWith(Code)),
        nameof(WithSetter) => new WithSetter { Invitation = InvitationWith(Code) },
        nameof(WithPrivateSetter) => new WithPrivateSetter(InvitationWith(Code)),
        nameof(Inheriting) => new Inheriting(InvitationWith(Code)),
        nameof(GetOnly) => new GetOnly(InvitationWith(Code)),
        nameof(Explicit) => new Explicit(InvitationWith(Code)),
        nameof(Computed) => new Computed(Code),
        nameof(IgnoringItsSetter) => new IgnoringItsSetter(),
        _ => throw new ArgumentOutOfRangeException(nameof(shape), shape, null)
    };

    [Theory]
    [InlineData(nameof(PositionalRecord))]
    [InlineData(nameof(WithSetter))]
    [InlineData(nameof(WithPrivateSetter))]
    [InlineData(nameof(Inheriting))]
    [InlineData(nameof(GetOnly))]
    [InlineData(nameof(Explicit))]
    public void TheCopy_HasEverythingButTheCode(string shape)
    {
        var member = Create(shape);

        var copy = InvitationCodes.Without(member);

        Assert.IsType(member.GetType(), copy);
        Assert.Null(copy.Invitation.InviteKey);
        Assert.Equal(member.Invitation.EMail, copy.Invitation.EMail);
        Assert.Equal(member.Invitation.InviteTime, copy.Invitation.InviteTime);
        Assert.Equal(member.Key, copy.Key);
        Assert.Equal(Code, member.Invitation.InviteKey);
    }

    [Theory]
    [InlineData(nameof(Computed))]
    [InlineData(nameof(IgnoringItsSetter))]
    public void AMemberThatKeepsItsCode_IsNoCopy(string shape) => Assert.Null(InvitationCodes.Without(Create(shape)));

    [Fact]
    public async Task ARowThatCannotLoseItsCode_IsLeftOut_AndLogged()
    {
        var inner = Substitute.For<ITeamService>();
        inner.GetMembersAsync("T1").Returns(_ => new[] { Create(nameof(Computed)), Create(nameof(WithSetter)) }.ToAsyncEnumerable());
        inner.GetTeamMemberAsync("T1", "invited").Returns(_ => Create(nameof(Computed)));
        var log = new RecordingLogger();
        var sut = new TeamManagementService<WithSetter>(inner, null, null, null, null, Options.Create(new ConsentOptions()), logger: log);

        Assert.IsType<WithSetter>(Assert.Single(await sut.GetMembersAsync("T1").ToArrayAsync()));
        Assert.Null(await sut.GetTeamMemberAsync("T1", "invited"));

        Assert.All(log.Entries, x => Assert.Equal(LogLevel.Warning, x.Level));
        Assert.All(log.Entries, x => Assert.Contains(nameof(Computed), x.Text));
        Assert.All(log.Entries, x => Assert.DoesNotContain(Code, x.Text));
        Assert.Equal(2, log.Entries.Count);
    }

    private sealed class RecordingLogger : ILogger<TeamManagementService<WithSetter>>
    {
        public List<(LogLevel Level, string Text)> Entries { get; } = [];

        public IDisposable BeginScope<TState>(TState state) => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception exception, Func<TState, Exception, string> formatter)
            => Entries.Add((logLevel, formatter(state, exception)));
    }

    /// <summary>A host can update one package before the ones that use its internals, so the types that moved are still found where they were.</summary>
    [Theory]
    [InlineData("Tharga.Team.Service.GrantCeiling")]
    [InlineData("Tharga.Team.Service.TeamScopePolicy")]
    public void TheMovedRules_AreStillFoundThroughTheirOldAssembly(string name)
    {
        var type = typeof(TeamAuthorizer).Assembly.GetType(name);

        Assert.Equal(typeof(ITeamMember).Assembly, type?.Assembly);
    }
}
