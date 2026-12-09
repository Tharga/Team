namespace Tharga.Team;

/// <summary>
/// What an invite code resolves to. Everything an invitation screen needs, and nothing more.
/// </summary>
/// <param name="TeamKey">The team the invitation is for.</param>
/// <param name="TeamName">Its display name.</param>
/// <param name="EMail">The address the invitation was sent to.</param>
/// <param name="AlreadyMember">
/// True when the caller is already an accepted member of this team, so the screen can say so instead of
/// offering to join twice.
/// </param>
public sealed record TeamInvitation(string TeamKey, string TeamName, string EMail, bool AlreadyMember)
{
    /// <summary>
    /// Whether the invitation can still be accepted.
    /// </summary>
    /// <remarks>
    /// <b>An init-only property rather than a fifth positional parameter</b>, so a host that constructs or
    /// deconstructs this record keeps compiling.
    /// <para>
    /// <b>Reporting expiry discloses nothing.</b> The caller reached this by presenting a code that resolved,
    /// so they already hold a real invitation and are being shown the team's name beside it. Telling them it
    /// expired is the difference between "ask for a new link" and retrying a code that will never work. A code
    /// that is malformed or unknown still resolves to <c>null</c>, indistinguishably, because that answer
    /// would be given to someone who guessed.
    /// </para>
    /// </remarks>
    public InvitationStatus Status { get; init; } = InvitationStatus.Open;

    /// <summary>
    /// The code to hand back when accepting or declining.
    /// </summary>
    /// <remarks>
    /// <b>Here so the acceptance screen never has to decode the link itself.</b> It used to unpack the
    /// base64 payload a second time to find the code, which made the link format something two places knew
    /// about — and the second place would have broken the moment the format changed. Resolving already
    /// produces the code, so handing it back costs nothing.
    /// <para>
    /// Discloses nothing: the caller presented this code to get here.
    /// </para>
    /// </remarks>
    public string InviteKey { get; init; }
}

/// <summary>Whether an invitation is still acceptable.</summary>
public enum InvitationStatus
{
    /// <summary>Acceptable now.</summary>
    Open,

    /// <summary>
    /// Real, but its time has passed. Accepting is refused; the invitation can be extended, which keeps the
    /// same code so an already-mailed link starts working again.
    /// </summary>
    Expired
}

/// <summary>
/// Resolves an invite code to the invitation it names — <b>the interface an invitation screen should
/// inject</b>.
/// </summary>
/// <remarks>
/// <b>Authorized by the code, not by a scope</b>, which is why this is its own interface rather than a
/// member of a <c>[RequireScope]</c> one. An invitee is not yet a member and holds nothing for the team
/// they are being invited to; requiring a scope would make an invitation impossible to accept. The rule
/// is that a first-level call is <i>checked</i>, not that it is checked by a scope.
/// <para>
/// It replaces the pattern it supersedes: reading an arbitrary team by naming its key and matching the
/// code against the roster in memory. That returned the whole team — every member, access level and
/// membership state — to someone who had only been sent a link, and it is why the invitation screen was
/// the one read that could not simply move onto the gated path.
/// </para>
/// <para>
/// Returns null for a code that is malformed, unknown, or no longer outstanding. The three are
/// deliberately indistinguishable to the caller: telling an unauthenticated visitor which of them
/// applies would confirm whether a team exists.
/// </para>
/// </remarks>
public interface ITeamInvitationService
{
    /// <summary>The invitation this code names, or null.</summary>
    Task<TeamInvitation> GetInvitationAsync(string inviteCode);

    /// <summary>
    /// The invitations sent to the signed-in user's verified address, so they can be answered without the link.
    /// </summary>
    /// <remarks>
    /// <b>Authorized by the address, and only when the host has said which address it trusts</b>
    /// (<see cref="InvitationOptions.VerifiedEMail"/>). Empty when that is not set, when nobody is signed in, or
    /// when it returns no address for the caller.
    /// <para>
    /// Each invitation carries what <see cref="GetInvitationAsync"/> returns for its code, never the team's
    /// members, and is answered the same way: <c>ITeamManagementService.SetInvitationResponseAsync</c> with its
    /// <see cref="TeamInvitation.TeamKey"/> and <see cref="TeamInvitation.InviteKey"/>. An expired one is included
    /// with <see cref="InvitationStatus.Expired"/>; a team the caller has already joined is left out.
    /// </para>
    /// </remarks>
    Task<TeamInvitation[]> GetInvitationsForCurrentUserAsync();
}
