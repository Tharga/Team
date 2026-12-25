using System.ComponentModel;

namespace Tharga.Team.Email.Mailbox;

/// <summary>
/// Which teams have a mail server of their own, and how to sign in to it. <b>Internal:</b> the host implements it, and it hands
/// out credentials without checking anybody, so no component, controller or MCP provider injects it.
/// </summary>
/// <remarks>
/// The host keeps the settings and the password; nothing here is stored. Both methods are asked on every poll, so a mailbox
/// that is connected, changed or disconnected is picked up without a restart.
/// </remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
public interface ITeamMailServerProvider
{
    /// <summary>The teams whose own mailbox is to be read now.</summary>
    Task<IReadOnlyList<string>> ListReadingTeamsAsync(CancellationToken cancellationToken);

    /// <summary>One team's servers and credentials; null when the team has none of its own.</summary>
    Task<TeamMailServer> GetAsync(string teamKey, CancellationToken cancellationToken);
}
