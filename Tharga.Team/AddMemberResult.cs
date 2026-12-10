namespace Tharga.Team;

/// <summary>
/// What <see cref="ITeamManagementService.AddUserAsMemberAsync"/> did, or why it changed nothing.
/// </summary>
public enum AddMemberOutcome
{
    /// <summary>The user is now a member of the team.</summary>
    Added,

    /// <summary>No live team has that key: it does not exist, or it is deleted.</summary>
    TeamNotFound,

    /// <summary>No user has that key.</summary>
    UserNotFound,

    /// <summary>The user is disabled, so membership would grant nothing they could use.</summary>
    UserDisabled,

    /// <summary>The user is already a member of the team, suspended or not. Their level and roles are unchanged.</summary>
    AlreadyMember,

    /// <summary>
    /// <see cref="AccessLevel.Owner"/> was asked for. Ownership is chosen among existing members with
    /// <see cref="ITeamManagementService.SetOwnerAsync"/>, which needs its own grant.
    /// </summary>
    OwnerNotAllowed
}

/// <summary>
/// What adding a user to a team directly did.
/// </summary>
/// <param name="Outcome">Whether the user was added, and if not, why.</param>
/// <param name="FromInvitation">
/// True when the person already had an invitation on the team, open or declined, and that invitation became the
/// membership. Its link no longer works. False for every refusal.
/// </param>
/// <remarks>
/// <b>A refusal is a result, not an exception</b>, because each one is an answer an operator acts on: pick another team,
/// enable the user first, or see that there was nothing to do. A missing grant still throws
/// <see cref="UnauthorizedAccessException"/>, as every gate does.
/// </remarks>
public sealed record AddMemberResult(AddMemberOutcome Outcome, bool FromInvitation = false)
{
    /// <summary>Whether the user is now a member because of this call.</summary>
    public bool Added => Outcome == AddMemberOutcome.Added;
}
