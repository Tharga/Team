using Microsoft.Extensions.Logging;

namespace Tharga.Team.Email.Mailbox;

/// <summary>Keeps what a read of a mailbox fetched, and says how far the mailbox has been read when that is done.</summary>
internal static class FetchedMail
{
    /// <summary>Keeps the mails in order and stops just before the first that cannot be kept, so it is read again next time.</summary>
    public static async Task<(SupportMailPosition Reached, int Kept)> KeepAsync(MailFetchResult result, SupportMailPosition from, Func<InboundMail, Task<bool>> keep, ILogger logger)
    {
        var kept = 0;

        foreach (var mail in result.Mails)
        {
            try
            {
                if (await keep(mail)) kept++;
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger?.LogError(e, "A received mail could not be kept; the mailbox will be read again from it.");

                return (new SupportMailPosition(result.Position.UidValidity, mail.Uid == 0 ? from.LastUid : mail.Uid - 1), kept);
            }
        }

        return (new SupportMailPosition(result.Position.UidValidity, result.Position.LastUid), kept);
    }
}
