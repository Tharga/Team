using MimeKit;

namespace Tharga.Team.Email.Users;

/// <summary>Who mail to users is from and where its replies go: what the mail itself names, then its category, then the configured sender, each value on its own.</summary>
/// <remarks>One rule for sending a mail and for previewing it, so a preview shows the sender the mail goes out with.</remarks>
internal static class UserMailCategorySender
{
    /// <summary>The sender as a recipient sees it, name and address; null while there is no sending address.</summary>
    public static string Display(UserMailOptions options, UserMailCategory category, string name = null)
    {
        var address = First(category?.FromAddress, UserMailDispatcher.AddressOf(options?.Mail?.FromAddress));
        if (address == null) return null;

        var shown = First(name, category?.FromName, options?.Mail?.FromName);

        return shown == null ? address : new MailboxAddress(shown, address).ToString();
    }

    /// <summary>The sender to name on a mail, or null when neither it nor its category has one, which sends it as the configured sender.</summary>
    public static string Override(UserMailOptions options, UserMailCategory category, string name)
        => First(name, category?.FromName, category?.FromAddress) == null ? null : Display(options, category, name);

    /// <summary>Where replies go, or null for the sending address.</summary>
    public static string ReplyTo(UserMailOptions options, UserMailCategory category, string replyTo = null) => First(replyTo, category?.ReplyTo, options?.ReplyTo);

    private static string First(params string[] values) => values.FirstOrDefault(x => !string.IsNullOrWhiteSpace(x))?.Trim();
}
