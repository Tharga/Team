using System.Net;

namespace Tharga.Team.Sample.Framework;

/// <summary>Writes mail as a team. A checked service of the host's own, since the mail queue checks nobody and is never injected into a page.</summary>
public interface ISampleTeamLetterService
{
    /// <summary>The mail as it would be sent.</summary>
    [RequireScope(MailboxScopes.Manage)]
    Task<MailPreview> PreviewAsync(string teamKey, string subject, string body);

    /// <summary>Sends the mail to the signed-in user, in one attempt.</summary>
    [RequireScope(MailboxScopes.Manage)]
    Task<UserMailDelivery> SendToMeAsync(string teamKey, string subject, string body);
}

public sealed class SampleTeamLetterService(IUserMailQueue queue, IUserService users, ITeamService teams) : ISampleTeamLetterService
{
    public async Task<MailPreview> PreviewAsync(string teamKey, string subject, string body) => await queue.PreviewAsync(await LetterAsync(teamKey, subject, body));

    public async Task<UserMailDelivery> SendToMeAsync(string teamKey, string subject, string body)
    {
        var me = await users.GetCurrentUserAsync();

        return await queue.SendNowAsync(await LetterAsync(teamKey, subject, body) with { RecipientUserKey = me.Key, SentByUserKey = me.Key });
    }

    private async Task<UserMail> LetterAsync(string teamKey, string subject, string body)
    {
        var team = await teams.GetTeamByKeyAsync(teamKey);

        return new UserMail
        {
            Category = UserMailCategories.ServiceKey,
            Subject = subject,
            Body = body,
            TeamKey = teamKey,
            SendAsTeam = true,
            TemplateHtml = Frame(team.Name)
        };
    }

    private static string Frame(string teamName) => $$$"""
        <!doctype html>
        <html>
        <head><meta charset="utf-8"><title>{{subject}}</title></head>
        <body style="margin:0;padding:24px;background:#eef6f1;font-family:Georgia,serif;color:#1f2937;">
        <div style="max-width:640px;margin:0 auto;background:#ffffff;border-top:6px solid #2f7d5b;padding:24px;">
        <div style="font-weight:600;font-size:20px;margin-bottom:16px;">{{{WebUtility.HtmlEncode(teamName)}}}</div>
        {{content}}
        <div style="margin-top:24px;font-size:12px;color:#6b7280;">{{footer}}</div>
        </div>
        </body>
        </html>
        """;
}
