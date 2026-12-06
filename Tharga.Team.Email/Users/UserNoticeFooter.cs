using System.Net;
using Microsoft.Extensions.Options;

namespace Tharga.Team.Email.Users;

/// <summary>The footer a notice mail carries when its category offers none, so its recipient can still turn the notice off: for one notice a link that turns it off, also as the <c>List-Unsubscribe</c> address; for the daily summary, why it came and where the notices are chosen.</summary>
/// <remarks>
/// The daily summary gets no <c>List-Unsubscribe</c> address: one address cannot name several notices, and one click must not
/// turn several off. Its links sit under each notice in the body instead. A required notice gets no way out, nor does a
/// summary of required notices alone.
/// </remarks>
internal sealed class UserNoticeFooter(UserNoticeRegistry notices, UserNoticeUnsubscribeToken tokens, IOptions<UserMailOptions> mailOptions, IOptions<UserNoticeOptions> noticeOptions, UserMailText text)
{
    /// <summary>The footer for a mail to <paramref name="userKey"/> about <paramref name="noticeKeys"/>, or null when there is nothing the user can turn off.</summary>
    public async Task<UserMailFooterContent> ForAsync(string userKey, IReadOnlyList<string> noticeKeys)
    {
        if (string.IsNullOrWhiteSpace(userKey) || noticeKeys is not { Count: > 0 }) return null;

        UserNoticeType[] known = [.. noticeKeys.Select(notices.Find).Where(x => x != null)];
        if (known.Length == 0 || known.All(x => x.Required)) return null;

        var settings = await SettingsLinkAsync();

        if (noticeKeys.Count > 1) return Content(await text.GetAsync(UserNoticeTexts.DigestReasonKey, UserNoticeTexts.DigestReason), [settings], null);

        var notice = known[0];
        var url = UserMailFooter.Link(mailOptions.Value, tokens.Create(userKey, notice.Key));
        var reason = await text.FormatAsync(UserNoticeTexts.FooterReasonKey, UserNoticeTexts.FooterReason, await text.GetAsync(notice.NameKey, notice.Name));
        var turnOff = (await text.GetAsync(UserNoticeTexts.TurnOffKey, UserNoticeTexts.TurnOff), url);

        return Content(reason, [turnOff, settings], url);
    }

    /// <summary>Where a user chooses their notices: the notices' own path, else the mail settings' path, else null.</summary>
    public static string SettingsPath(UserNoticeOptions notices, UserMailOptions mail)
    {
        var path = string.IsNullOrWhiteSpace(notices?.PreferencesPath) ? mail?.PreferencesPath : notices.PreferencesPath;

        return string.IsNullOrWhiteSpace(path) ? null : path.Trim();
    }

    private async Task<(string Text, string Url)?> SettingsLinkAsync()
    {
        var path = SettingsPath(noticeOptions?.Value, mailOptions.Value);
        if (path == null) return null;

        var url = path.StartsWith('/') ? $"{mailOptions.Value.BaseUrl?.TrimEnd('/')}{path}" : path;

        return (await text.GetAsync(UserNoticeTexts.SettingsKey, UserNoticeTexts.Settings), url);
    }

    private static UserMailFooterContent Content(string reason, IEnumerable<(string Text, string Url)?> links, string unsubscribeUrl)
    {
        (string Text, string Url)[] present = [.. links.Where(x => x != null).Select(x => x.Value)];

        var plain = string.Join("\n", [reason, .. present.Select(x => $"{x.Text}: {x.Url}")]);
        var anchors = string.Join(" · ", present.Select(x => $"<a href=\"{WebUtility.HtmlEncode(x.Url)}\">{WebUtility.HtmlEncode(x.Text)}</a>"));
        var html = present.Length == 0 ? $"<p>{WebUtility.HtmlEncode(reason)}</p>" : $"<p>{WebUtility.HtmlEncode(reason)} {anchors}</p>";

        return new UserMailFooterContent(plain, html, unsubscribeUrl);
    }
}
