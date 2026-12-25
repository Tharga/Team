using Microsoft.Extensions.Logging;
using MimeKit;
using Tharga.Team.Email.Users;

namespace Tharga.Team.Email.Mailbox;

/// <summary>Finds the server and the sender for mail that a team sends as itself.</summary>
/// <remarks>
/// Settings that cannot be used are a reason to try again and never a reason to use the application's server: only a team
/// without an SMTP server of its own sends through that.
/// </remarks>
internal sealed class TeamMailSending(ITeamMailServerProvider provider, Func<MailOptions, IMailClient> connect, ILogger<TeamMailSending> logger = null)
{
    internal const string SettingsUnreadableReason = "The team's mail server settings could not be read.";
    internal const string NoAddressReason = "The team's mail server settings have no address to send from.";

    /// <summary>The team's own sender, under <paramref name="fromName"/> or the team's name; null when the team has no SMTP server of its own.</summary>
    public async Task<TeamMailSender> FindAsync(string teamKey, string fromName, CancellationToken cancellationToken)
    {
        MailOptions mail;
        try
        {
            mail = (await provider.GetAsync(teamKey, cancellationToken))?.Mail;
        }
        catch (Exception e) when (e is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger?.LogWarning(e, "The mail server settings of team {TeamKey} could not be read.", teamKey);
            return new TeamMailSender { Error = SettingsUnreadableReason };
        }

        if (mail?.Smtp?.IsConfigured != true) return null;

        var address = UserMailDispatcher.AddressOf(mail.FromAddress);
        if (address == null) return new TeamMailSender { Error = NoAddressReason };

        var name = UserMailQueue.CleanName(fromName) ?? UserMailQueue.CleanName(mail.FromName);

        return new TeamMailSender
        {
            Client = connect(mail),
            From = name == null ? address : new MailboxAddress(name, address).ToString()
        };
    }
}

/// <summary>What a team's mail is sent with, or why it cannot be sent for now.</summary>
internal sealed record TeamMailSender
{
    /// <summary>The team's own server; null when there is an <see cref="Error"/>.</summary>
    public IMailClient Client { get; init; }

    /// <summary>The sender, name and address; null when there is an <see cref="Error"/>.</summary>
    public string From { get; init; }

    /// <summary>Why the mail cannot be sent for now, or null.</summary>
    public string Error { get; init; }
}
