using MailKit;

namespace Tharga.Team.Email;

/// <summary>Counts what a server really sends, and stops a mail that turns out larger than <paramref name="maxMailBytes"/> whatever the server said it was.</summary>
internal sealed class MailReadSize(long maxMailBytes) : ITransferProgress
{
    private long _before;
    private long _mail;

    public long Bytes => _before + _mail;

    /// <summary>Starts counting another mail.</summary>
    public MailReadSize NextMail()
    {
        _before += _mail;
        _mail = 0;

        return this;
    }

    public void Report(long bytesTransferred, long totalSize) => Report(bytesTransferred);

    public void Report(long bytesTransferred)
    {
        _mail = bytesTransferred;
        if (bytesTransferred > maxMailBytes) throw new MailConnectionException(MailConnectionKind.Failed, $"The server sent more than {maxMailBytes} bytes for one mail.");
    }
}
