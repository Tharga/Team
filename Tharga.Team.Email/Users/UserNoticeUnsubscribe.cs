namespace Tharga.Team.Email.Users;

/// <summary>Turns off one notice for one user on the authority of a notice mail's unsubscribe link, with no sign-in.</summary>
/// <remarks>
/// <b>The token is the check.</b> It names the user and the notice and cannot be altered, so it authorizes exactly that
/// one change. A required notice, or one no longer in the catalogue, is never turned off this way. The change goes
/// through the same defaults and stored deviation as a choice made in the settings, and is audited as an unsubscribe.
/// </remarks>
internal sealed class UserNoticeUnsubscribe(UserNoticeUnsubscribeToken tokens, UserNoticeRegistry notices, UserNoticePreferenceService preferences)
{
    /// <summary>The user and the notice the link would turn off, or null when the link is not valid.</summary>
    public UserNoticeUnsubscribeLink Read(string token)
    {
        if (!tokens.TryRead(token, out var userKey, out var noticeKey)) return null;

        var notice = notices.Find(noticeKey);

        return notice is { Required: false } ? new UserNoticeUnsubscribeLink(userKey, notice) : null;
    }

    /// <summary>Turns off the notice the link names and returns the link, or returns null when the link is not valid; turning off a notice already off changes nothing.</summary>
    public async Task<UserNoticeUnsubscribeLink> UnsubscribeAsync(string token, CancellationToken cancellationToken)
    {
        var link = Read(token);
        if (link == null) return null;

        await preferences.TurnOffAsync(link.UserKey, link.Notice, cancellationToken);

        return link;
    }
}

/// <summary>What a notice's unsubscribe link names: one user and one notice that can be turned off.</summary>
internal sealed record UserNoticeUnsubscribeLink(string UserKey, UserNoticeType Notice);
