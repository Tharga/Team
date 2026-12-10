using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Server;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Tharga.Team;
using Tharga.Team.Blazor.Framework;
using Tharga.Team.Service;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The startup half of the direct add (Tharga/Team#645): a host whose team service derives <see cref="TeamServiceBase"/>
/// without the write behind it is told so at boot, once a system role maps <see cref="SystemTeamScopes.AddMember"/>.
/// </summary>
/// <remarks>
/// <b>A role mapping, not the scope's registration, is what counts.</b> The toolkit registers the scope itself, so
/// counting its registration would report every such host at every start, with nothing it could do but implement a
/// feature it may never use. The silent cases are the ones that must not regress: under
/// <c>ThrowOnIncompleteTeamService</c> a false positive stops a working host from booting.
/// </remarks>
public class AddMemberCompletenessCheckTests
{
    private const string Seam = "AddAcceptedTeamMemberAsync";

    private static ServiceCollection Host<TTeamService>(Action<ServiceCollection> grant = null)
        where TTeamService : TeamServiceBase
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped<AuthenticationStateProvider, ServerAuthenticationStateProvider>();
        services.AddScoped<IHostEnvironmentAuthenticationStateProvider>(
            sp => (ServerAuthenticationStateProvider)sp.GetRequiredService<AuthenticationStateProvider>());
        services.AddThargaTeamBlazor(o =>
        {
            o.RegisterTeamService<TTeamService, StubUserService, StubMember>();
            o.ThrowOnIncompleteTeamService = true;
        });
        grant?.Invoke(services);
        return services;
    }

    private static Task StartCheckAsync(IServiceCollection services)
    {
        var provider = services.BuildServiceProvider();
        var check = provider.GetServices<IHostedService>().Single(s => s.GetType().Name == "TeamServiceCompletenessCheck");
        return check.StartAsync(CancellationToken.None);
    }

    private sealed class StubTeamServiceWithDirectAdd : StubTeamService
    {
        protected override Task<bool> AddAcceptedTeamMemberAsync(string teamKey, string userKey, AccessLevel accessLevel, string[] tenantRoles, string inviteKey)
            => Task.FromResult(true);
    }

    /// <summary>The scope is registered by the toolkit itself; that alone is not a reason to report anything.</summary>
    [Fact]
    public async Task NoRoleMapsTheScope_Starts()
    {
        await StartCheckAsync(Host<StubTeamService>());
    }

    [Fact]
    public async Task ASystemRoleMapsTheScope_FailsStartup_NamingTheMemberAndScope()
    {
        var services = Host<StubTeamService>(s => s.AddThargaSystemRoles(r => r.Map("Support", SystemTeamScopes.AddMember, SystemUserScopes.Manage)));

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => StartCheckAsync(services));
        Assert.Contains(nameof(StubTeamService), ex.Message);
        Assert.Contains(Seam, ex.Message);
        Assert.Contains(SystemTeamScopes.AddMember, ex.Message);
    }

    [Fact]
    public async Task ASystemRoleMapsTheScope_AndTheStoreHasTheWrite_Starts()
    {
        await StartCheckAsync(Host<StubTeamServiceWithDirectAdd>(s => s.AddThargaSystemRoles(r => r.Map("Support", SystemTeamScopes.AddMember))));
    }

    [Fact]
    public async Task ARoleMapsOnlyOtherSystemScopes_Starts()
    {
        await StartCheckAsync(Host<StubTeamService>(s => s.AddThargaSystemRoles(r => r.Map("Owners", SystemTeamScopes.SetOwner, SystemUserScopes.Manage))));
    }
}
