namespace Tharga.Team;

/// <summary>
/// Where an outstanding invitation is: the team holding it and its code.
/// </summary>
/// <param name="TeamKey">The team the invitation is for.</param>
/// <param name="InviteKey">The invitation's code.</param>
public sealed record TeamInvitationKey(string TeamKey, string InviteKey);
