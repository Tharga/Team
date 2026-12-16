using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Tharga.Team.Service.Audit;
using static Tharga.Team.Service.Tests.BackgroundMemberFixture;

namespace Tharga.Team.Service.Tests;

/// <summary>
/// Background work running as a member (Tharga/Team#655): the checked services allow and refuse what they would for that member in a request, it stops with their access, and it
/// never reaches a request, a circuit, another member's work or work that outlives it.
/// </summary>
public sealed class BackgroundMemberScopeTests : IDisposable
{
    private readonly BackgroundMemberFixture _fixture = new();

    public void Dispose() => _fixture.Dispose();

    private Task AsAnna(Func<Task> work) => _fixture.Members.RunAsAsync(Alpha, Anna, work);

    private static Task<UnauthorizedAccessException> Refused(Func<Task> call) => Assert.ThrowsAsync<UnauthorizedAccessException>(call);

    // ---- What the member may do ----

    [Fact]
    public async Task OutsideTheScope_ACheckedCallIsRefused_AsBefore()
    {
        await Refused(() => _fixture.Batches.ReadAsync(Alpha));
    }

    [Fact]
    public async Task InsideTheScope_ACheckedCallIsAllowed_AndRefusedAgainAfterwards()
    {
        string read = null;
        await AsAnna(async () => read = await _fixture.Batches.ReadAsync(Alpha));

        Assert.Equal("read " + Alpha, read);
        await Refused(() => _fixture.Batches.ReadAsync(Alpha));
    }

    [Fact]
    public async Task ASynchronousCheckedCall_IsAllowedToo()
    {
        string read = null;
        await AsAnna(() =>
        {
            read = _fixture.Batches.ReadNow(Alpha);
            return Task.CompletedTask;
        });

        Assert.Equal("read " + Alpha, read);
    }

    [Theory]
    [InlineData(AccessLevel.Viewer, true, false, false)]
    [InlineData(AccessLevel.User, true, true, false)]
    [InlineData(AccessLevel.Administrator, true, true, true)]
    [InlineData(AccessLevel.Owner, true, true, true)]
    public async Task TheMembersAccessLevel_DecidesWhatIsAllowed(AccessLevel level, bool read, bool write, bool extra)
    {
        _fixture.GivenMember(Alpha, Anna, level);

        await AsAnna(async () =>
        {
            Assert.Equal(read, await Allowed(() => _fixture.Batches.ReadAsync(Alpha)));
            Assert.Equal(write, await Allowed(() => _fixture.Batches.WriteAsync(Alpha)));
            Assert.Equal(extra, await Allowed(() => _fixture.Batches.ExtraAsync(Alpha)));
        });
    }

    [Fact]
    public async Task AScopeOverride_CountsAsItDoesForTheMember()
    {
        _fixture.GivenMember(Alpha, Anna, AccessLevel.Viewer, overrides: [Extra]);

        await AsAnna(() => _fixture.Batches.ExtraAsync(Alpha));
    }

    [Fact]
    public async Task ATenantRole_CountsAsItDoesForTheMember()
    {
        var roles = Substitute.For<ITenantRoleService>();
        roles.GetEffectiveScopesAsync(Alpha, AccessLevel.User, Arg.Any<IEnumerable<string>>(), Arg.Any<IEnumerable<string>>()).Returns([Read, Extra]);
        using var fixture = new BackgroundMemberFixture(s => s.AddSingleton(roles));

        await fixture.Members.RunAsAsync(Alpha, Anna, () => fixture.Batches.ExtraAsync(Alpha));
    }

    [Fact]
    public async Task AnAccessLevelCheck_IsAnsweredFromTheMembership()
    {
        await AsAnna(() => Refused(() => _fixture.Administration.ConfigureAsync()));

        _fixture.GivenMember(Alpha, Anna, AccessLevel.Administrator);
        await AsAnna(() => _fixture.Administration.ConfigureAsync());
    }

    [Fact]
    public async Task AnotherTeam_IsRefused_AlsoOneTheMemberBelongsTo()
    {
        _fixture.GivenMember(Beta, Anna, AccessLevel.Owner);

        await AsAnna(() => Refused(() => _fixture.Batches.ReadAsync(Beta)));
    }

    [Fact]
    public async Task ASystemService_IsRefused_EvenForAnOwner()
    {
        _fixture.GivenMember(Alpha, Anna, AccessLevel.Owner);

        await AsAnna(() => Refused(() => _fixture.Oversight.ReadAllAsync()));
    }

    // ---- Who may not be acted for ----

    public static TheoryData<string> Refusals => ["gone", "invited", "suspended", "no-level", "disabled", "deleted"];

    private static void Withdraw(BackgroundMemberFixture fixture, string how)
    {
        switch (how)
        {
            case "gone": fixture.GivenNoMember(Alpha, Anna); break;
            case "invited": fixture.GivenMember(Alpha, Anna, state: MembershipState.Invited); break;
            case "suspended": fixture.GivenMember(Alpha, Anna, suspendedAt: DateTime.UtcNow); break;
            case "no-level": fixture.GivenMember(Alpha, Anna, level: null); break;
            case "disabled": fixture.GivenUser(Anna, disabledAt: DateTime.UtcNow); break;
            case "deleted": fixture.Users.GetUserByKeyAsync(Anna).Returns((IUser)null); break;
        }
    }

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task SomebodyWhoCannotAct_IsRefused_BeforeTheWorkStarts(string how)
    {
        Withdraw(_fixture, how);
        var started = false;

        var e = await Refused(() => AsAnna(() =>
        {
            started = true;
            return Task.CompletedTask;
        }));

        Assert.False(started);
        Assert.Contains(Alpha, e.Message);
        Assert.Contains(Anna, e.Message);
    }

    [Theory]
    [MemberData(nameof(Refusals))]
    public async Task SomebodyWhoLosesTheirAccessMeanwhile_IsRefused_OnceWhatIsKnownIsTenSecondsOld(string how)
    {
        await AsAnna(async () =>
        {
            await _fixture.Batches.ReadAsync(Alpha);

            Withdraw(_fixture, how);
            _fixture.Time.Advance(TimeSpan.FromSeconds(10));

            await Refused(() => _fixture.Batches.ReadAsync(Alpha));
        });
    }

    [Fact]
    public async Task ADowngrade_TakesEffectMeanwhile()
    {
        await AsAnna(async () =>
        {
            await _fixture.Batches.WriteAsync(Alpha);

            _fixture.GivenMember(Alpha, Anna, AccessLevel.Viewer);
            _fixture.Time.Advance(TimeSpan.FromSeconds(10));

            await _fixture.Batches.ReadAsync(Alpha);
            await Refused(() => _fixture.Batches.WriteAsync(Alpha));
        });
    }

    [Fact]
    public async Task TheMembershipIsReadOnce_WhileWhatIsKnownIsFresh()
    {
        await AsAnna(async () =>
        {
            for (var i = 0; i < 20; i++) await _fixture.Batches.ReadAsync(Alpha);
        });

        await _fixture.Teams.Received(1).GetTeamMemberAsync(Alpha, Anna);
    }

    [Fact]
    public async Task AStoreThatCannotAnswer_IsNeverTakenForAYes()
    {
        await AsAnna(async () =>
        {
            _fixture.Teams.GetTeamMemberAsync(Alpha, Anna).Returns(Task.FromException<ITeamMember>(new TimeoutException("store down")));
            _fixture.Time.Advance(TimeSpan.FromSeconds(10));

            await Assert.ThrowsAsync<TimeoutException>(() => _fixture.Batches.ReadAsync(Alpha));

            _fixture.GivenMember(Alpha, Anna);
            await _fixture.Batches.ReadAsync(Alpha);
        });
    }

    /// <summary>A store that asks who the caller is while the membership is read must get an answer rather than wait for the one being made.</summary>
    [Fact]
    public async Task AStoreThatAsksForTheCallerWhileTheMembershipIsRead_DoesNotHang()
    {
        ClaimsPrincipal seen = new();
        _fixture.Teams.GetTeamMemberAsync(Alpha, Anna).Returns(async _ =>
        {
            seen = await BackgroundMember.GetPrincipalAsync();
            return (ITeamMember)new Member { Key = Anna, AccessLevel = AccessLevel.User, State = MembershipState.Member };
        });

        await AsAnna(async () =>
        {
            _fixture.Time.Advance(TimeSpan.FromSeconds(10));
            await _fixture.Batches.ReadAsync(Alpha);
        }).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.Null(seen);
    }

    // ---- Where it reaches ----

    [Fact]
    public async Task ItFlowsThroughAwaits_AndParallelWork_AndAnotherServiceScope()
    {
        await AsAnna(async () =>
        {
            await Task.Yield();
            await Task.WhenAll(Enumerable.Range(0, 25).Select(_ => Task.Run(() => _fixture.Batches.ReadAsync(Alpha))));

            using var scope = _fixture.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<IBatchService>().ReadAsync(Alpha);
        });
    }

    [Fact]
    public async Task TwoPiecesOfWorkSideBySide_DoNotSeeEachOther()
    {
        _fixture.GivenMember(Alpha, Bo, AccessLevel.Viewer);
        var bothRunning = new Barrier(2);

        async Task Run(string userKey, bool maySeeWrite)
        {
            await Task.Yield();
            await _fixture.Members.RunAsAsync(Alpha, userKey, async () =>
            {
                bothRunning.SignalAndWait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
                Assert.Equal(maySeeWrite, await Allowed(() => _fixture.Batches.WriteAsync(Alpha)));
            });
        }

        await Task.WhenAll(Task.Run(() => Run(Anna, true), TestContext.Current.CancellationToken), Task.Run(() => Run(Bo, false), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task WorkStartedInside_AndStillRunningAfterwards_HasNoCaller()
    {
        var ended = new TaskCompletionSource();
        Task left = null;

        await AsAnna(() =>
        {
            left = Task.Run(async () =>
            {
                await ended.Task;
                await _fixture.Batches.ReadAsync(Alpha);
            });
            return Task.CompletedTask;
        });
        ended.SetResult();

        await Refused(() => left);
    }

    [Fact]
    public async Task WorkThatFails_EndsTheScope_AndKeepsItsOwnException()
    {
        await Assert.ThrowsAsync<FormatException>(() => AsAnna(() => throw new FormatException()));

        await Refused(() => _fixture.Batches.ReadAsync(Alpha));
    }

    [Fact]
    public async Task TheSameMemberAndTeam_MayBeNested_AndTheOuterWorkGoesOn()
    {
        await AsAnna(async () =>
        {
            await AsAnna(() => _fixture.Batches.ReadAsync(Alpha));
            await _fixture.Batches.ReadAsync(Alpha);
        });
    }

    [Theory]
    [InlineData(Alpha, Bo)]
    [InlineData(Beta, Anna)]
    public async Task AnotherMemberOrTeamInside_Throws_AndTheOuterWorkGoesOn(string teamKey, string userKey)
    {
        _fixture.GivenMember(Beta, Anna);

        await AsAnna(async () =>
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() => _fixture.Members.RunAsAsync(teamKey, userKey, () => Task.CompletedTask));
            await _fixture.Batches.ReadAsync(Alpha);
        });
    }

    // ---- Never in a request or a circuit ----

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InARequest_ItThrows_SignedInOrNot(bool signedIn)
    {
        _fixture.Http.HttpContext = new DefaultHttpContext { User = signedIn ? Person("carl") : new ClaimsPrincipal(new ClaimsIdentity()) };

        await Assert.ThrowsAsync<InvalidOperationException>(() => AsAnna(() => Task.CompletedTask));
    }

    [Fact]
    public async Task InACircuitsActivity_ItThrows()
    {
        var circuit = new AuditCircuitCaller.Holder();
        circuit.Update(Person("carl"), null);

        using (AuditCircuitCaller.Use(circuit))
            await Assert.ThrowsAsync<InvalidOperationException>(() => AsAnna(() => Task.CompletedTask));
    }

    /// <summary>A request that starts on a flow carrying the member, as an in-process call to the host itself does, is still that request's own caller.</summary>
    [Fact]
    public async Task ARequestInsideTheScope_IsItsOwnCaller_AlsoWhenNobodyIsSignedIn()
    {
        await AsAnna(async () =>
        {
            _fixture.Http.HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity()) };
            await Refused(() => _fixture.Batches.ReadAsync(Alpha));

            _fixture.Http.HttpContext = null;
            await _fixture.Batches.ReadAsync(Alpha);
        });
    }

    [Theory]
    [InlineData(null, Anna)]
    [InlineData(" ", Anna)]
    [InlineData(Alpha, null)]
    [InlineData(Alpha, "")]
    public async Task WithoutATeamOrAMember_ItThrows(string teamKey, string userKey)
    {
        await Assert.ThrowsAnyAsync<ArgumentException>(() => _fixture.Members.RunAsAsync(teamKey, userKey, () => Task.CompletedTask));
    }

    // ---- The caller as the services read it ----

    [Fact]
    public async Task TheAuthorizer_SeesTheMember_AsItSeesOneSignedIn()
    {
        var authorizer = new TeamAuthorizer(_fixture.Services.GetRequiredService<ITeamPrincipalAccessor>());

        await AsAnna(async () =>
        {
            Assert.True(await authorizer.IsAuthenticatedAsync());
            Assert.True(await authorizer.IsMemberOfAsync(Alpha));
            Assert.True(await authorizer.HasDirectTeamScopeAsync(Read, Alpha));
            Assert.Equal("anna-sub", await authorizer.GetSubjectAsync());
            Assert.Equal("anna@example.com", await authorizer.GetEmailAsync());
            Assert.Equal("Name of anna", await authorizer.GetDisplayNameAsync());
        });
    }

    /// <summary>A service that lets anybody act on what is their own asks only for a subject, so somebody who lost their access must have none.</summary>
    [Fact]
    public async Task SomebodyWhoLostTheirAccess_IsNotSignedIn_AndHasNoSubject()
    {
        var authorizer = new TeamAuthorizer(_fixture.Services.GetRequiredService<ITeamPrincipalAccessor>());

        await AsAnna(async () =>
        {
            Withdraw(_fixture, "disabled");
            _fixture.Time.Advance(TimeSpan.FromSeconds(10));

            Assert.False(await authorizer.IsAuthenticatedAsync());
            Assert.Null(await authorizer.GetSubjectAsync());
            Assert.Null(await authorizer.GetEmailAsync());
        });
    }

    [Fact]
    public async Task TheSubject_IsWrittenAsTheClaimTheHostReadsItFrom()
    {
        var resolver = new UserIdentityResolver([DirectoryClaimTypes.ObjectId]);
        using var fixture = new BackgroundMemberFixture(s => s.AddSingleton(resolver));
        var authorizer = new TeamAuthorizer(fixture.Services.GetRequiredService<ITeamPrincipalAccessor>(), resolver);

        await fixture.Members.RunAsAsync(Alpha, Anna, async () => Assert.Equal("anna-sub", await authorizer.GetSubjectAsync()));
    }

    private static ClaimsPrincipal Person(string name) => new(new ClaimsIdentity([new Claim(ClaimTypes.Name, name)], "Cookies"));

    private static async Task<bool> Allowed(Func<Task> call)
    {
        try
        {
            await call();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
