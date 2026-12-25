using System.Diagnostics;
using Tharga.Team.Email;
using Tharga.Team.Email.Mailbox;

namespace Tharga.Team.Sample.Framework;

/// <summary>
/// The mail servers teams have of their own, to read, to send or both, one configuration section per team: <c>TeamMailServers:{teamKey}</c>.
/// </summary>
/// <remarks>
/// Configuration is enough for a sample, and is read again when user secrets change, so a mailbox can be connected without a
/// restart. A real host keeps the settings per team in its database, with the password encrypted and the time the team
/// connected the mailbox as <see cref="TeamMailServer.ReadSince"/>.
/// </remarks>
public class SampleTeamMailServers(IConfiguration configuration) : ITeamMailServerProvider
{
    public const string SectionName = "TeamMailServers";

    private static readonly DateTime DayBeforeStart = Process.GetCurrentProcess().StartTime.ToUniversalTime().AddDays(-1);

    public Task<IReadOnlyList<string>> ListReadingTeamsAsync(CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<string>>([.. configuration.GetSection(SectionName).GetChildren().Where(IsConnected).Select(x => x.Key)]);

    public Task<TeamMailServer> GetAsync(string teamKey, CancellationToken cancellationToken)
    {
        var section = configuration.GetSection(SectionName).GetSection(teamKey);
        if (!IsConnected(section) && string.IsNullOrWhiteSpace(section["Smtp:Host"])) return Task.FromResult<TeamMailServer>(null);

        var mail = new MailOptions();
        section.Bind(mail);

        return Task.FromResult(new TeamMailServer
        {
            Mail = mail,
            ReadSince = section.GetValue<DateTimeOffset?>(nameof(TeamMailServer.ReadSince))?.UtcDateTime ?? DayBeforeStart
        });
    }

    private static bool IsConnected(IConfigurationSection section) => !string.IsNullOrWhiteSpace(section["Imap:Host"]);
}
