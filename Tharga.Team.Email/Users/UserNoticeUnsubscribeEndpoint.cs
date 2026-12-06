using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Tharga.Team.Email.Users;

/// <summary>The unsubscribe page for a notice's link: it asks on GET and turns the one notice off on POST, from the page's button or a mail provider's one-click request.</summary>
/// <remarks>Answered at the same path as a category's link, which hands a token it does not recognise on to here. The page names the notice and nothing else of the user's, and links to where they choose their notices.</remarks>
internal static class UserNoticeUnsubscribeEndpoint
{
    public static async Task GetAsync(HttpContext context, UserNoticeUnsubscribeLink link, UserMailText text, UserMailOptions options)
    {
        var name = await NameAsync(text, link.Notice);

        await UserMailUnsubscribeEndpoint.WriteAsync(context, StatusCodes.Status200OK, new UserMailUnsubscribePage
        {
            Title = await text.GetAsync(UserMailTexts.PageTitleKey, UserMailTexts.PageTitle),
            Heading = await text.FormatAsync(UserNoticeTexts.PageQuestionKey, UserNoticeTexts.PageQuestion, name),
            Lines =
            [
                new UserMailUnsubscribeLine("scope", await text.FormatAsync(UserNoticeTexts.PageOnlyThisKey, UserNoticeTexts.PageOnlyThis, UserMailUnsubscribeEndpoint.ProductOf(options))),
                new UserMailUnsubscribeLine("description", string.IsNullOrWhiteSpace(link.Notice.Description) ? null : await text.GetAsync(link.Notice.DescriptionKey, link.Notice.Description))
            ],
            Button = await text.FormatAsync(UserNoticeTexts.PageStopKey, UserNoticeTexts.PageStop, name),
            Settings = await SettingsAsync(context.RequestServices, text, options),
            Css = options.PageCss
        });
    }

    /// <summary>The answer once <see cref="UserNoticeUnsubscribe.UnsubscribeAsync"/> has turned the notice off.</summary>
    public static async Task PostAsync(HttpContext context, UserNoticeUnsubscribeLink link, UserMailText text, UserMailOptions options)
        => await UserMailUnsubscribeEndpoint.WriteAsync(context, StatusCodes.Status200OK, new UserMailUnsubscribePage
        {
            Title = await text.GetAsync(UserMailTexts.PageTitleKey, UserMailTexts.PageTitle),
            Heading = await text.FormatAsync(UserNoticeTexts.PageDoneKey, UserNoticeTexts.PageDone, await NameAsync(text, link.Notice)),
            Lines = [new UserMailUnsubscribeLine("turn-back-on", await text.GetAsync(UserNoticeTexts.PageTurnBackOnKey, UserNoticeTexts.PageTurnBackOn))],
            Settings = await SettingsAsync(context.RequestServices, text, options),
            Css = options.PageCss
        });

    private static Task<string> NameAsync(UserMailText text, UserNoticeType notice) => text.GetAsync(notice.NameKey, notice.Name);

    private static async Task<UserMailUnsubscribeAnchor> SettingsAsync(IServiceProvider services, UserMailText text, UserMailOptions options)
    {
        var path = UserNoticeFooter.SettingsPath(services.GetService<IOptions<UserNoticeOptions>>()?.Value, options);

        return path == null ? null : new UserMailUnsubscribeAnchor(await text.GetAsync(UserNoticeTexts.SettingsKey, UserNoticeTexts.Settings), path);
    }
}
