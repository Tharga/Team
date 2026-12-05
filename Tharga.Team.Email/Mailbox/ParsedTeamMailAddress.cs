namespace Tharga.Team.Email.Mailbox;

/// <summary>
/// A team address read back: the key, and the item after <c>+</c> when there was one. <paramref name="ByTeamPrefix"/> when it was read as
/// <c>{teamprefix}-{key}</c> (Tharga/Team#563), which any hyphenated word matches, so an unknown key read that way is not taken as ours.
/// </summary>
internal sealed record ParsedTeamMailAddress(string Key, string ItemKey, bool ByTeamPrefix = false);
