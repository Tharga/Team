using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Tharga.Team.Service.Audit;

namespace Tharga.Team.Service;

/// <inheritdoc />
internal sealed class BackgroundMemberScope(
    MemberStanding standing,
    IHttpContextAccessor httpContextAccessor = null,
    UserIdentityResolver identityResolver = null,
    TimeProvider timeProvider = null,
    ILogger<BackgroundMemberScope> logger = null) : IBackgroundMemberScope
{
    private readonly UserIdentityResolver _identityResolver = identityResolver ?? UserIdentityResolver.Default;

    public async Task RunAsAsync(string teamKey, string userKey, Func<Task> work)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(teamKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(userKey);
        ArgumentNullException.ThrowIfNull(work);

        if (httpContextAccessor?.HttpContext != null || AuditCircuitCaller.Current != null)
            throw new InvalidOperationException(
                "Work cannot run as a member here, because a request or a Blazor circuit already is the caller. Hand it to a hosted service and start it there.");

        if (BackgroundMember.Current is { } outer)
        {
            if (!outer.IsFor(teamKey, userKey))
                throw new InvalidOperationException("Work already runs as a member here, and cannot run as another one, or in another team, inside it. Run one after the other.");

            await work();
            return;
        }

        var reader = new Reader(this, teamKey, userKey);
        var holder = new BackgroundMember.Holder(teamKey, userKey, reader.ReadAsync, timeProvider ?? TimeProvider.System);

        var refusal = BackgroundMemberIdentity.Of(await holder.GetPrincipalAsync())?.Refusal;
        if (refusal != null) throw new UnauthorizedAccessException(refusal);

        using (BackgroundMember.Use(holder))
        {
            try
            {
                await work();
            }
            finally
            {
                holder.End();
            }
        }
    }

    /// <summary>Reads what the member holds, and remembers who they were so a refusal later on still names them.</summary>
    private sealed class Reader(BackgroundMemberScope scope, string teamKey, string userKey)
    {
        private IUser _lastUser;
        private bool _reported;

        public async Task<ClaimsPrincipal> ReadAsync()
        {
            using var access = TeamAccess.Unchecked("Background member scope: reading the membership that decides what the work may do.");

            var result = await scope.ReadStandingAsync(teamKey, userKey);
            if (result.Refusal == MemberRefusal.None)
            {
                _lastUser = result.User;
                return new ClaimsPrincipal(BackgroundMemberIdentity.Allowed(teamKey, result.User, scope.ClaimsOf(teamKey, result)));
            }

            var refusal = $"Work cannot run as user '{userKey}' in team '{teamKey}': {Why(result.Refusal)}";
            if (_lastUser != null && !_reported)
            {
                _reported = true;
                scope.Report(refusal);
            }

            return new ClaimsPrincipal(BackgroundMemberIdentity.Refused(teamKey, scope.NameOf(_lastUser), _lastUser?.Identity, refusal));
        }
    }

    private Task<MemberStandingResult> ReadStandingAsync(string teamKey, string userKey) => standing.ResolveAsync(teamKey, userKey);

    private void Report(string refusal) => logger?.LogWarning("A member lost their access while work was running as them, so it is refused from now on. {Refusal}", refusal);

    private string NameOf(IUser user) => string.IsNullOrWhiteSpace(user?.Name) ? user?.EMail : user.Name;

    /// <summary>Who the member is, written as the claims their own sign-in would be read from, and what their membership gives them.</summary>
    private IEnumerable<Claim> ClaimsOf(string teamKey, MemberStandingResult result)
    {
        if (!string.IsNullOrWhiteSpace(result.User.Identity)) yield return new Claim(_identityResolver.SubjectClaimType, result.User.Identity);
        if (NameOf(result.User) is { } name) yield return new Claim(ClaimTypes.Name, name);
        if (!string.IsNullOrWhiteSpace(result.User.EMail)) yield return new Claim(ClaimTypes.Email, result.User.EMail);

        foreach (var claim in TeamGrantClaims.Of(teamKey, result.Grant)) yield return claim;
    }

    private static string Why(MemberRefusal refusal) => refusal switch
    {
        MemberRefusal.NotAMember => "they are not a member of the team.",
        MemberRefusal.Suspended => "they are suspended from the team.",
        MemberRefusal.UserMissing => "there is no such user.",
        MemberRefusal.UserDisabled => "the user is disabled.",
        _ => "they hold no access to the team."
    };
}

/// <summary>Registers <see cref="IBackgroundMemberScope"/> beside the checked services it is for, so a host has it without asking.</summary>
internal static class BackgroundMemberScopeRegistration
{
    /// <remarks>
    /// The undecorated user service is read when the host registered it, as a personal API key's owner is: the membership is read before there is a
    /// caller, so the gated one would demand <c>users:manage</c> of nobody.
    /// </remarks>
    internal static IServiceCollection AddBackgroundMemberScope(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.TryAddScoped<IBackgroundMemberScope>(sp => new BackgroundMemberScope(
            new MemberStanding(
                sp.GetRequiredService<ITeamService>(),
                sp.GetKeyedService<IUserService>(UserServiceKeys.Inner) ?? sp.GetRequiredService<IUserService>(),
                sp.GetService<IScopeRegistry>(),
                sp.GetService<ITenantRoleService>()),
            sp.GetService<IHttpContextAccessor>(),
            sp.GetService<UserIdentityResolver>(),
            sp.GetService<TimeProvider>(),
            sp.GetService<ILogger<BackgroundMemberScope>>()));

        return services;
    }
}
