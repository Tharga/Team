using System.Security.Claims;

namespace Tharga.Team;

/// <summary>The identity of background work running as a member (Tharga/Team#655).</summary>
/// <remarks>
/// <b>A type rather than a claim</b>, so nothing a sign-in carries can pass for one: it decides that an audit entry says <c>Background</c> and that
/// resolving the user records no activity.
/// </remarks>
internal sealed class BackgroundMemberIdentity : ClaimsIdentity
{
    internal const string Scheme = "Tharga.BackgroundMember";

    private BackgroundMemberIdentity(IEnumerable<Claim> claims, string scheme, string teamKey, string subject, IUser user, string refusal)
        : base(claims, scheme)
    {
        TeamKey = teamKey;
        Subject = subject;
        User = user;
        Refusal = refusal;
    }

    private BackgroundMemberIdentity(BackgroundMemberIdentity other)
        : base(other)
    {
        TeamKey = other.TeamKey;
        Subject = other.Subject;
        User = other.User;
        Refusal = other.Refusal;
    }

    /// <summary>The team the work runs in, also when the member may no longer act there.</summary>
    public string TeamKey { get; }

    /// <summary>The member's authentication subject, for the audit log.</summary>
    public string Subject { get; }

    /// <summary>The member's user record; null once they may not act.</summary>
    public IUser User { get; }

    /// <summary>Why they may not act, or null when they may.</summary>
    public string Refusal { get; }

    /// <summary>A member who may act, with the claims their membership gives them.</summary>
    public static BackgroundMemberIdentity Allowed(string teamKey, IUser user, IEnumerable<Claim> claims)
        => new(claims, Scheme, teamKey, user.Identity, user, null);

    /// <summary>
    /// A member who may not act. Not authenticated and holding nothing, so every check refuses it, but still named, so the refusal in the audit log
    /// says whose work it was.
    /// </summary>
    public static BackgroundMemberIdentity Refused(string teamKey, string name, string subject, string refusal)
        => new(string.IsNullOrWhiteSpace(name) ? [] : [new Claim(ClaimTypes.Name, name)], null, teamKey, subject, null, refusal);

    /// <summary>The background member <paramref name="principal"/> is, or null for any other caller.</summary>
    public static BackgroundMemberIdentity Of(ClaimsPrincipal principal) => principal?.Identities.OfType<BackgroundMemberIdentity>().FirstOrDefault();

    /// <inheritdoc />
    public override ClaimsIdentity Clone() => new BackgroundMemberIdentity(this);
}
