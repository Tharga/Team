using System.Net.Sockets;
using Microsoft.Extensions.Options;

namespace Tharga.Team.Email.Tests;

/// <summary>What a test of a mail server's settings says, and that a server a team named never sees a password in the clear.</summary>
public class MailConnectionTestTests
{
    private static MailClient Client(MailOptions options, GuardedMailConnector connector = null) => new(Options.Create(options), health: new MailReadHealth(), connector: connector);

    private static MailOptions Reading(FakeMailServer server, string password = FakeMailServer.Password)
    {
        var options = new MailOptions { Timeout = TimeSpan.FromSeconds(5) };
        server.Configure(options.Imap, password);

        return options;
    }

    private static MailOptions Sending(FakeMailServer server, string password = FakeMailServer.Password)
    {
        var options = new MailOptions { Timeout = TimeSpan.FromSeconds(5), FromAddress = FakeMailServer.UserName };
        server.Configure(options.Smtp, password);

        return options;
    }

    private static readonly GuardedMailConnector Anywhere = new(async (host, port, cancellationToken) =>
    {
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        await socket.ConnectAsync(host, port, cancellationToken);
        return socket;
    });

    [Fact]
    public async Task AMailboxThatOpens_SaysHowManyMailsItHolds_AndWhichFoldersExist()
    {
        await using var server = FakeMailServer.Imap(mails: 7);

        var result = await Client(Reading(server)).TestReadAsync(true, CancellationToken.None);

        Assert.True(result.Success, $"{result.Kind}: {result.Error}");
        Assert.Null(result.Error);
        Assert.Equal(7, result.MailCount);
        Assert.Equal(["Archive", "INBOX"], result.Folders);
    }

    [Fact]
    public async Task AMailboxThatOpened_HasWorked_AlsoWhenTheGoodbyeIsNotAnswered()
    {
        await using var server = FakeMailServer.Imap(mails: 7, answersGoodbye: false);
        var options = Reading(server);
        options.Timeout = TimeSpan.FromSeconds(1);

        var result = await Client(options).TestReadAsync(true, CancellationToken.None);

        Assert.Equal((MailConnectionKind.Ok, 7), (result.Kind, result.MailCount));
    }

    [Fact]
    public async Task AMailTheServerTook_IsSent_AlsoWhenTheGoodbyeIsNotAnswered()
    {
        await using var server = FakeMailServer.Smtp(false, "AUTH PLAIN");
        var options = Sending(server);
        options.Timeout = TimeSpan.FromSeconds(1);

        var result = await Client(options).SendAsync(new OutboundMail("anna@example.org", "Hej", "Hej"));

        Assert.True(result.Success, result.Error);
        Assert.Contains(server.Received, x => x == "DATA");
    }

    [Fact]
    public async Task TheHostsOwnServer_ThatNeverAnswers_IsGivenUpAfterTheTimeout()
    {
        await using var server = FakeMailServer.Silent();
        var options = Reading(server);
        options.Imap.UseSsl = true;
        options.Timeout = TimeSpan.FromMilliseconds(500);

        var fetched = await Client(options).FetchAsync(MailFetchPosition.Start, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.NotNull(fetched.Error);
    }

    [Fact]
    public async Task TheFolder_IsOpenedReadOnly()
    {
        await using var server = FakeMailServer.Imap();

        await Client(Reading(server)).TestReadAsync(true, CancellationToken.None);

        Assert.Contains(server.Received, x => x.Contains(" EXAMINE ", StringComparison.Ordinal));
        Assert.DoesNotContain(server.Received, x => x.Contains(" SELECT ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AWrongPassword_IsASignInRefused_ForReadingAndSending()
    {
        await using var imap = FakeMailServer.Imap();
        await using var smtp = FakeMailServer.Smtp("AUTH PLAIN");

        var read = await Client(Reading(imap, "wrong")).TestReadAsync(true, CancellationToken.None);
        var send = await Client(Sending(smtp, "wrong")).TestSendAsync(CancellationToken.None);

        Assert.Equal((MailConnectionKind.SignInRefused, MailConnectionKind.SignInRefused), (read.Kind, send.Kind));
        Assert.False(read.Success);
        Assert.Null(read.MailCount);
        Assert.Empty(read.Folders);
    }

    [Fact]
    public async Task AMissingFolder_IsSaid_WithTheFoldersThatExist()
    {
        await using var server = FakeMailServer.Imap();
        var options = Reading(server);
        options.Folder = "Inkorg";

        var result = await Client(options).TestReadAsync(true, CancellationToken.None);

        Assert.Equal(MailConnectionKind.FolderNotFound, result.Kind);
        Assert.Equal(["Archive", "INBOX"], result.Folders);
    }

    [Fact]
    public async Task AServerThatTakesNoPassword_IsSignInNotOffered()
    {
        await using var imap = FakeMailServer.Imap("IMAP4rev1 SASL-IR LOGINDISABLED AUTH=XOAUTH2");
        await using var smtp = FakeMailServer.Smtp("SIZE 1000");

        var read = await Client(Reading(imap)).TestReadAsync(true, CancellationToken.None);
        var send = await Client(Sending(smtp)).TestSendAsync(CancellationToken.None);

        Assert.Equal((MailConnectionKind.SignInNotOffered, MailConnectionKind.SignInNotOffered), (read.Kind, send.Kind));
    }

    [Fact]
    public async Task AWrongPassword_WhereOnlyPlainLoginIsOff_IsStillRefused()
    {
        await using var server = FakeMailServer.Imap("IMAP4rev1 SASL-IR LOGINDISABLED AUTH=PLAIN");

        var result = await Client(Reading(server, "wrong")).TestReadAsync(true, CancellationToken.None);

        Assert.Equal(MailConnectionKind.SignInRefused, result.Kind);
    }

    [Fact]
    public async Task TestingSending_SignsIn_AndSendsNothing()
    {
        await using var server = FakeMailServer.Smtp("AUTH PLAIN");

        var result = await Client(Sending(server)).TestSendAsync(CancellationToken.None);

        Assert.Equal(MailConnectionKind.Ok, result.Kind);
        Assert.Contains(server.Received, x => x.StartsWith("AUTH", StringComparison.Ordinal));
        Assert.DoesNotContain(server.Received, x => x.StartsWith("MAIL", StringComparison.Ordinal) || x.StartsWith("DATA", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AServerThatDoesNotListen_IsUnreachable()
    {
        var options = new MailOptions { Timeout = TimeSpan.FromSeconds(5) };
        options.Imap.Host = "127.0.0.1";
        options.Imap.Port = 1;

        Assert.Equal(MailConnectionKind.Unreachable, (await Client(options).TestReadAsync(true, CancellationToken.None)).Kind);
    }

    [Fact]
    public async Task WithNoServerNamed_TheTestFails_WithoutConnecting()
    {
        var read = await Client(new MailOptions()).TestReadAsync(true, CancellationToken.None);
        var send = await Client(new MailOptions()).TestSendAsync(CancellationToken.None);

        Assert.Equal((MailConnectionKind.Failed, MailConnectionKind.Failed), (read.Kind, send.Kind));
        Assert.NotNull(read.Error);
        Assert.NotNull(send.Error);
    }

    [Fact]
    public async Task ATeamsServerWithoutTls_IsRefused_BeforeThePasswordIsSent()
    {
        await using var imap = FakeMailServer.Imap();
        await using var smtp = FakeMailServer.Smtp("AUTH PLAIN");

        var read = await Client(Reading(imap), Anywhere).TestReadAsync(true, CancellationToken.None);
        var send = await Client(Sending(smtp), Anywhere).TestSendAsync(CancellationToken.None);

        Assert.Equal((MailConnectionKind.TlsFailed, MailConnectionKind.TlsFailed), (read.Kind, send.Kind));
        Assert.Equal((1, 1), (imap.Connections, smtp.Connections));
        Assert.DoesNotContain(imap.Received, x => x.Contains("AUTHENTICATE", StringComparison.Ordinal) || x.Contains("LOGIN", StringComparison.Ordinal));
        Assert.DoesNotContain(smtp.Received, x => x.StartsWith("AUTH", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ATeamsServerWithoutTls_IsNeitherReadNorSentThrough()
    {
        await using var imap = FakeMailServer.Imap();
        await using var smtp = FakeMailServer.Smtp("AUTH PLAIN");
        var position = new MailFetchPosition(7, 42);

        var fetched = await Client(Reading(imap), Anywhere).FetchAsync(position, CancellationToken.None);
        var sent = await Client(Sending(smtp), Anywhere).SendAsync(new OutboundMail("anna@example.org", "Hej", "Hej"));

        Assert.Equal(position, fetched.Position);
        Assert.NotNull(fetched.Error);
        Assert.False(sent.Success);
        Assert.DoesNotContain(imap.Received, x => x.Contains("AUTHENTICATE", StringComparison.Ordinal) || x.Contains("LOGIN", StringComparison.Ordinal));
        Assert.DoesNotContain(smtp.Received, x => x.StartsWith("AUTH", StringComparison.Ordinal) || x.StartsWith("MAIL", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AServerThatDoesNotSpeakTls_WhereItMust_IsTlsFailed()
    {
        await using var server = FakeMailServer.Imap();
        var options = Reading(server);
        options.Imap.UseSsl = true;

        Assert.Equal(MailConnectionKind.TlsFailed, (await Client(options, Anywhere).TestReadAsync(true, CancellationToken.None)).Kind);
    }

    [Fact]
    public async Task ACertificateNobodyVouchesFor_IsTlsFailed_BeforeThePasswordIsSent()
    {
        using var certificate = FakeMailServer.SelfSigned();
        await using var server = FakeMailServer.Imap(certificate: certificate);
        var options = Reading(server);
        options.Imap.UseSsl = true;

        var result = await Client(options, Anywhere).TestReadAsync(true, CancellationToken.None);

        Assert.Equal(MailConnectionKind.TlsFailed, result.Kind);
        Assert.Equal(1, server.Connections);
        Assert.Empty(server.Received);
    }

    [Fact]
    public async Task ARefusedAddress_IsNeverConnectedTo_AndReadsAsUnreachable()
    {
        await using var imap = FakeMailServer.Imap();
        await using var smtp = FakeMailServer.Smtp("AUTH PLAIN");
        var refusing = new GuardedMailConnector((_, _, _) => throw new InvalidOperationException("10.0.0.1 is on the inside"));

        var read = await Client(Reading(imap), refusing).TestReadAsync(true, CancellationToken.None);
        var send = await Client(Sending(smtp), refusing).TestSendAsync(CancellationToken.None);
        var fetched = await Client(Reading(imap), refusing).FetchAsync(MailFetchPosition.Start, CancellationToken.None);
        var sent = await Client(Sending(smtp), refusing).SendAsync(new OutboundMail("anna@example.org", "Hej", "Hej"));

        Assert.Equal((MailConnectionKind.Unreachable, MailConnectionKind.Unreachable), (read.Kind, send.Kind));
        Assert.All([read.Error, send.Error, fetched.Error, sent.Error], x => Assert.DoesNotContain("inside", x));
        Assert.Equal((0, 0), (imap.Connections, smtp.Connections));
    }

    [Fact]
    public async Task AConnectorThatGivesNoSocket_IsARefusal()
    {
        await using var server = FakeMailServer.Imap();

        var result = await Client(Reading(server), new GuardedMailConnector((_, _, _) => Task.FromResult<Socket>(null))).TestReadAsync(true, CancellationToken.None);

        Assert.Equal(MailConnectionKind.Unreachable, result.Kind);
    }

    [Fact]
    public async Task AConnectorThatTakesTooLong_IsUnreachable_WithinTheTimeout()
    {
        var options = new MailOptions { Timeout = TimeSpan.FromMilliseconds(200) };
        options.Imap.Host = "mail.example.org";
        var stuck = new GuardedMailConnector(async (_, _, cancellationToken) =>
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return null;
        });

        Assert.Equal(MailConnectionKind.Unreachable, (await Client(options, stuck).TestReadAsync(true, CancellationToken.None)).Kind);
    }

    [Theory]
    [InlineData(true, null, true, 993)]
    [InlineData(true, null, false, 143)]
    [InlineData(false, null, true, 465)]
    [InlineData(false, null, false, 587)]
    [InlineData(true, 1993, true, 1993)]
    public async Task TheConnector_IsAskedForThePortTheServerUses(bool imap, int? port, bool useSsl, int expected)
    {
        var asked = new List<(string Host, int Port)>();
        var connector = new GuardedMailConnector((host, x, _) =>
        {
            asked.Add((host, x));
            throw new InvalidOperationException();
        });
        var options = new MailOptions();
        var server = imap ? options.Imap : options.Smtp;
        server.Host = " mail.example.org ";
        server.Port = port;
        server.UseSsl = useSsl;

        if (imap) await Client(options, connector).TestReadAsync(true, CancellationToken.None);
        else await Client(options, connector).TestSendAsync(CancellationToken.None);

        Assert.Equal(("mail.example.org", expected), Assert.Single(asked));
    }

    [Theory]
    [InlineData(143, true, "StartTls")]
    [InlineData(143, false, "StartTls")]
    [InlineData(587, false, "StartTls")]
    [InlineData(25, true, "StartTls")]
    [InlineData(993, false, "SslOnConnect")]
    [InlineData(465, false, "SslOnConnect")]
    [InlineData(2525, true, "SslOnConnect")]
    [InlineData(2525, false, "StartTls")]
    [InlineData(null, true, "SslOnConnect")]
    [InlineData(null, false, "StartTls")]
    public void ATeamsServer_IsAlwaysReachedOverTls(int? port, bool useSsl, string expected)
    {
        Assert.Equal(expected, MailClient.RequiredSecurityOf(new MailServerOptions { Host = "mail.example.org", Port = port, UseSsl = useSsl }).ToString());
    }

    [Theory]
    [InlineData(SocketError.HostNotFound, MailConnectionKind.HostNotFound)]
    [InlineData(SocketError.NoData, MailConnectionKind.HostNotFound)]
    [InlineData(SocketError.ConnectionRefused, MailConnectionKind.Unreachable)]
    [InlineData(SocketError.TimedOut, MailConnectionKind.Unreachable)]
    public void ASocketFailure_IsSaid_AlsoWhenItIsWrapped(SocketError error, MailConnectionKind expected)
    {
        Assert.Equal(expected, MailConnectionFailure.KindOf(new SocketException((int)error)));
        Assert.Equal(expected, MailConnectionFailure.KindOf(new InvalidOperationException("outer", new SocketException((int)error))));
    }

    [Fact]
    public void AnythingElse_IsFailed()
    {
        Assert.Equal(MailConnectionKind.Failed, MailConnectionFailure.KindOf(new InvalidOperationException("x")));
    }
}
