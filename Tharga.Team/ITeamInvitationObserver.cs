namespace Tharga.Team;

/// <summary>
/// Someone has just been invited to a team.
/// </summary>
/// <param name="TeamKey">The team they were invited to.</param>
/// <param name="TeamName">That team's display name.</param>
/// <param name="EMail">The address the invitation was sent to.</param>
/// <remarks>
/// Carries no invitation code. The code is all it takes to join, so it stays out of anything an observer might log
/// or forward.
/// </remarks>
public sealed record TeamMemberInvited(string TeamKey, string TeamName, string EMail);

/// <summary>
/// Told each time someone is invited to a team, so the host can let the invitee know without waiting for the mail:
/// put it in its own notification feed, or refresh a <c>PendingInvitationsBadge</c> in a circuit the invitee has open.
/// </summary>
/// <remarks>
/// <b>Called for every invitation, whoever it is for.</b> The address may or may not belong to one of the host's
/// users; look it up in your own user store to decide whom to tell. Inviting an address that already has an
/// outstanding invitation renews that invitation, and is reported the same way.
/// <para>
/// <b>Called by <see cref="TeamManagementService{TMember}"/>, after the invitation has been stored.</b> That is the
/// service every component and controller injects, so an invitation made on the team page reaches an observer
/// exactly as one made anywhere else. A host that injects the inner <c>ITeamService</c> directly bypasses it.
/// </para>
/// <para>
/// <b>An observer that throws never undoes the invitation.</b> It is logged, and the invitation stands.
/// </para>
/// <para>
/// Register one with <c>services.TryAddEnumerable(ServiceDescriptor.Scoped&lt;ITeamInvitationObserver, MyObserver&gt;())</c>.
/// </para>
/// </remarks>
public interface ITeamInvitationObserver
{
    /// <summary>Someone was invited, as <paramref name="invited"/> describes.</summary>
    Task InvitedAsync(TeamMemberInvited invited, CancellationToken cancellationToken = default);
}
