namespace Tharga.Team.Email;

/// <summary>A connection that failed for a reason its exception type alone does not tell, such as a server with no TLS to offer.</summary>
internal sealed class MailConnectionException(MailConnectionKind kind, string message, Exception innerException = null) : Exception(message, innerException)
{
    public const string UnreachableMessage = "The server could not be reached.";

    public MailConnectionKind Kind { get; } = kind;
}
