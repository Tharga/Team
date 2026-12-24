using System.Net;
using System.Net.Sockets;

namespace Tharga.Team.Email.Tests;

/// <summary>A server name a team typed reaches the public internet and nothing else.</summary>
public class PublicMailServerConnectorTests
{
    private readonly List<IPAddress> _opened = [];
    private int _resolved;

    private async Task<Socket> ConnectAsync(params string[] addresses)
        => await PublicMailServerConnector.ConnectAsync(
            "mail.example.org",
            993,
            (_, _) =>
            {
                _resolved++;
                return Task.FromResult(addresses.Select(IPAddress.Parse).ToArray());
            },
            (address, _, _) =>
            {
                _opened.Add(address);
                return address.ToString() == "8.8.4.4" ? throw new SocketException((int)SocketError.ConnectionRefused) : Task.FromResult(new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp));
            },
            CancellationToken.None);

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("100.63.255.255")]
    [InlineData("172.32.0.1")]
    [InlineData("192.169.0.1")]
    [InlineData("2a00:1450:4001:801::200e")]
    [InlineData("::ffff:8.8.8.8")]
    [InlineData("64:ff9b::808:808")]
    public void AnAddressOnTheInternet_IsPublic(string address) => Assert.True(PublicMailServerConnector.IsPublic(IPAddress.Parse(address)));

    [Theory]
    [InlineData("0.0.0.0")]
    [InlineData("10.1.2.3")]
    [InlineData("100.64.0.1")]
    [InlineData("127.0.0.1")]
    [InlineData("127.255.255.254")]
    [InlineData("169.254.169.254")]
    [InlineData("168.63.129.16")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.255")]
    [InlineData("192.168.1.1")]
    [InlineData("198.18.0.1")]
    [InlineData("224.0.0.1")]
    [InlineData("255.255.255.255")]
    [InlineData("::")]
    [InlineData("::1")]
    [InlineData("fe80::1")]
    [InlineData("fc00::1")]
    [InlineData("fd12:3456::1")]
    [InlineData("ff02::1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("::ffff:10.0.0.1")]
    [InlineData("::127.0.0.1")]
    [InlineData("64:ff9b::a00:1")]
    [InlineData("64:ff9b:1::a00:1")]
    [InlineData("2002:a00:1::")]
    [InlineData("2001:0:1::1")]
    [InlineData("2001:db8::1")]
    public void AnAddressThatIsNotOnTheInternet_IsNotPublic(string address) => Assert.False(PublicMailServerConnector.IsPublic(IPAddress.Parse(address)));

    [Fact]
    public async Task ANameWithNoPublicAddress_IsRefused_WithoutConnecting()
    {
        var refusal = await Assert.ThrowsAsync<MailConnectionException>(() => ConnectAsync("10.0.0.1", "::1"));

        Assert.Equal(MailConnectionKind.Unreachable, refusal.Kind);
        Assert.Empty(_opened);
    }

    [Fact]
    public async Task ANameWithBoth_IsConnectedToOnItsPublicAddressAlone()
    {
        using var socket = await ConnectAsync("10.0.0.1", "8.8.8.8", "127.0.0.1");

        Assert.Equal("8.8.8.8", Assert.Single(_opened).ToString());
    }

    [Fact]
    public async Task TheNameIsResolvedOnce_AndTheNextAddressIsTried_WhenOneDoesNotAnswer()
    {
        using var socket = await ConnectAsync("8.8.4.4", "8.8.8.8");

        Assert.Equal(1, _resolved);
        Assert.Equal(["8.8.4.4", "8.8.8.8"], _opened.Select(x => x.ToString()));
    }

    [Fact]
    public async Task WhenNoAddressAnswers_TheReasonIsKept()
    {
        var failure = await Assert.ThrowsAsync<SocketException>(() => ConnectAsync("8.8.4.4"));

        Assert.Equal(SocketError.ConnectionRefused, failure.SocketErrorCode);
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("localhost")]
    [InlineData("::1")]
    public async Task ThisMachine_IsRefused_HoweverItIsNamed(string host)
    {
        await using var server = FakeMailServer.Imap();

        var refusal = await Assert.ThrowsAsync<MailConnectionException>(() => PublicMailServerConnector.ConnectAsync(host, server.Port, CancellationToken.None));

        Assert.Equal(MailConnectionKind.Unreachable, refusal.Kind);
        Assert.Equal(0, server.Connections);
    }
}
