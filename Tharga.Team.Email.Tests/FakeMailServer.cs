using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;

namespace Tharga.Team.Email.Tests;

/// <summary>A mail server on this machine that speaks as much IMAP or SMTP as signing in and opening a folder takes, and keeps every line it was sent.</summary>
internal sealed class FakeMailServer : IAsyncDisposable
{
    public const string UserName = "registry@example.org";
    public const string Password = "app-password-123";

    private const string DataCommand = "DATA";

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly List<string> _received = [];
    private readonly string _greeting;
    private readonly Func<string, string[]> _answer;
    private readonly Task _running;
    private int _connections;

    private FakeMailServer(string greeting, Func<string, string[]> answer)
    {
        _greeting = greeting;
        _answer = answer;
        _listener.Start();
        _running = RunAsync();
    }

    /// <summary>Whether the server answers a goodbye and closes the connection, as servers do.</summary>
    public bool AnswersGoodbye { get; init; } = true;

    /// <summary>Awaited before a line is answered, for a server that is slow at something.</summary>
    public Func<string, CancellationToken, Task> BeforeAnswering { get; init; } = (_, _) => Task.CompletedTask;

    /// <summary>What the server encrypts with from the first byte; null for a server without TLS.</summary>
    public X509Certificate2 Certificate { get; init; }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public int Connections => Volatile.Read(ref _connections);

    public string[] Received
    {
        get
        {
            lock (_received) return [.. _received];
        }
    }

    /// <summary>An IMAP server holding <paramref name="mails"/> mails in each of <paramref name="folders"/>.</summary>
    public static FakeMailServer Imap(string capabilities = "IMAP4rev1 SASL-IR AUTH=PLAIN", int mails = 3, bool answersGoodbye = true, X509Certificate2 certificate = null)
    {
        string[] folders = ["INBOX", "Archive"];

        return new FakeMailServer($"* OK [CAPABILITY {capabilities}] ready", line =>
        {
            var parts = line.Split(' ', 3);
            var tag = parts[0];
            var command = parts.Length > 1 ? parts[1].ToUpperInvariant() : string.Empty;
            var argument = parts.Length > 2 ? parts[2] : string.Empty;

            return command switch
            {
                "CAPABILITY" => [$"* CAPABILITY {capabilities}", $"{tag} OK done"],
                "AUTHENTICATE" => [Accepts(argument.Split(' ')[^1]) ? $"{tag} OK signed in" : $"{tag} NO [AUTHENTICATIONFAILED] Invalid credentials"],
                "LOGIN" => [argument.Contains(Password, StringComparison.Ordinal) ? $"{tag} OK signed in" : $"{tag} NO Invalid credentials"],
                "LIST" => [.. Listed(argument, folders), $"{tag} OK done"],
                "EXAMINE" or "SELECT" => folders.Contains(argument.Trim('"'))
                    ? [$"* {mails} EXISTS", "* 0 RECENT", "* FLAGS (\\Seen)", "* OK [UIDVALIDITY 1] valid", $"{tag} OK [READ-ONLY] done"]
                    : [$"{tag} NO no such folder"],
                "LOGOUT" => ["* BYE", $"{tag} OK done"],
                _ => [$"{tag} BAD unknown"]
            };
        }) { AnswersGoodbye = answersGoodbye, Certificate = certificate };
    }

    /// <summary>An IMAP server whose INBOX holds <paramref name="mails"/>, which the test may add to and take from.</summary>
    public static FakeMailServer Mailbox(IReadOnlyCollection<FakeMail> mails, uint uidValidity = 1, Func<string, CancellationToken, Task> beforeAnswering = null)
        => new("* OK [CAPABILITY IMAP4rev1 SASL-IR AUTH=PLAIN] ready", line =>
        {
            var parts = line.Split(' ', 3);
            var tag = parts[0];
            var command = parts[1].ToUpperInvariant();
            var argument = parts.Length > 2 ? parts[2] : string.Empty;

            return command switch
            {
                "AUTHENTICATE" => [Accepts(argument.Split(' ')[^1]) ? $"{tag} OK signed in" : $"{tag} NO [AUTHENTICATIONFAILED] Invalid credentials"],
                "CAPABILITY" => ["* CAPABILITY IMAP4rev1 SASL-IR AUTH=PLAIN", $"{tag} OK done"],
                "LIST" => [.. Listed(argument, ["INBOX"]), $"{tag} OK done"],
                "EXAMINE" => [$"* {mails.Count} EXISTS", "* 0 RECENT", "* FLAGS (\\Seen)", $"* OK [UIDVALIDITY {uidValidity}] valid", $"* OK [UIDNEXT {mails.Select(x => x.Uid).DefaultIfEmpty(0u).Max() + 1}] next", $"{tag} OK [READ-ONLY] done"],
                "UID" when argument.StartsWith("SEARCH", StringComparison.Ordinal) => [.. FakeMail.Searched(mails, argument), $"{tag} OK done"],
                "UID" => [.. FakeMail.Fetched(mails, argument), $"{tag} OK done"],
                "LOGOUT" => ["* BYE", $"{tag} OK done"],
                _ => [$"{tag} BAD unknown"]
            };
        }) { BeforeAnswering = beforeAnswering ?? ((_, _) => Task.CompletedTask) };

    /// <summary>An SMTP server that knows everybody but unknown@; <paramref name="extensions"/> is what it answers EHLO with.</summary>
    public static FakeMailServer Smtp(params string[] extensions) => Smtp(true, extensions);

    public static FakeMailServer Smtp(bool answersGoodbye, params string[] extensions) => new("220 ready", SmtpAnswers(extensions)) { AnswersGoodbye = answersGoodbye };

    /// <summary>An SMTP server that takes <paramref name="delay"/> over every answer.</summary>
    public static FakeMailServer Slow(TimeSpan delay, params string[] extensions) => new("220 ready", SmtpAnswers(extensions)) { BeforeAnswering = (_, cancellationToken) => Task.Delay(delay, cancellationToken) };

    private static Func<string, string[]> SmtpAnswers(string[] extensions) => line =>
    {
        var command = line.Split(' ')[0].ToUpperInvariant();

        return command switch
        {
            "EHLO" => [.. new[] { "fake" }.Concat(extensions).Select((x, i) => i == extensions.Length ? $"250 {x}" : $"250-{x}")],
            "AUTH" => [Accepts(line.Split(' ')[^1]) ? "235 signed in" : "535 5.7.8 Username and password not accepted"],
            "RCPT" when line.Contains("unknown@", StringComparison.Ordinal) => ["550 5.1.1 no such user"],
            "MAIL" or "RCPT" => ["250 fine"],
            DataCommand => ["354 go on"],
            "QUIT" => ["221 bye"],
            _ => ["502 unknown"]
        };
    };

    /// <summary>A server that takes the connection and never says a word.</summary>
    public static FakeMailServer Silent() => new(null, _ => []);

    /// <summary>A certificate for this machine that nobody vouches for.</summary>
    public static X509Certificate2 SelfSigned()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=127.0.0.1", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));

        return X509CertificateLoader.LoadPkcs12(certificate.Export(X509ContentType.Pfx), null);
    }

    public MailServerOptions Configure(MailServerOptions server, string password = Password)
    {
        server.Host = "127.0.0.1";
        server.Port = Port;
        server.UseSsl = false;
        server.UserName = UserName;
        server.Password = password;

        return server;
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        await _running;
        _listener.Stop();
        _stop.Dispose();
    }

    private static bool Accepts(string plain)
    {
        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(plain)).EndsWith($"\0{UserName}\0{Password}", StringComparison.Ordinal);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    private static IEnumerable<string> Listed(string argument, string[] folders)
    {
        var pattern = argument.Split(' ')[^1].Trim('"');
        if (pattern.Length == 0) return ["* LIST (\\Noselect) \"/\" \"\""];

        return folders.Where(x => pattern is "*" or "%" || x == pattern).Select(x => $"* LIST () \"/\" \"{x}\"");
    }

    private async Task RunAsync()
    {
        var clients = new List<Task>();
        try
        {
            while (true)
            {
                var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                Interlocked.Increment(ref _connections);
                clients.Add(ServeAsync(client));
            }
        }
        catch (Exception e) when (e is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            await Task.WhenAll(clients);
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        try
        {
            using (client)
            {
                await using var stream = await SecureAsync(client.GetStream());
                using var reader = new StreamReader(stream, Encoding.Latin1);
                await using var writer = new StreamWriter(stream, Encoding.Latin1) { NewLine = "\r\n", AutoFlush = true };

                if (_greeting != null) await writer.WriteLineAsync(_greeting);

                while (await reader.ReadLineAsync(_stop.Token) is { } line)
                {
                    lock (_received) _received.Add(line);
                    var goodbye = line == "QUIT" || line.EndsWith(" LOGOUT", StringComparison.Ordinal);
                    if (goodbye && !AnswersGoodbye) continue;

                    await BeforeAnswering(line, _stop.Token);
                    foreach (var answer in _answer(line)) await writer.WriteLineAsync(answer);
                    if (goodbye) return;
                    if (line != DataCommand) continue;

                    while (await reader.ReadLineAsync(_stop.Token) is { } content && content != ".") { }
                    await writer.WriteLineAsync("250 taken");
                }
            }
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or ObjectDisposedException or AuthenticationException)
        {
        }
    }

    private async Task<Stream> SecureAsync(NetworkStream stream)
    {
        if (Certificate == null) return stream;

        var secure = new SslStream(stream);
        await secure.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = Certificate }, _stop.Token);

        return secure;
    }
}
