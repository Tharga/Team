namespace Tharga.Team.Email;

/// <summary>What came of connecting to a mail server, as something a host can translate for the person who typed the settings.</summary>
public enum MailConnectionKind
{
    /// <summary>It worked.</summary>
    Ok,

    /// <summary>No server has that name.</summary>
    HostNotFound,

    /// <summary>The server did not answer, or the host does not allow connecting to it.</summary>
    Unreachable,

    /// <summary>No encrypted connection could be made: the server offers none, or its certificate is not accepted.</summary>
    TlsFailed,

    /// <summary>The server refused the user name or password.</summary>
    SignInRefused,

    /// <summary>The mailbox has no folder of that name.</summary>
    FolderNotFound,

    /// <summary>The server does not take a user name and password here.</summary>
    SignInNotOffered,

    /// <summary>Anything else; the server's message says what.</summary>
    Failed
}
