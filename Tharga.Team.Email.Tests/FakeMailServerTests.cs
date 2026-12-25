using System.Net;
using System.Net.Sockets;

namespace Tharga.Team.Email.Tests;

public class FakeMailServerTests
{
    private const int Rounds = 500;

    [Fact]
    public async Task StoppingIt_JustAfterItTookAConnection_DoesNotThrow()
    {
        for (var i = 0; i < Rounds; i++)
        {
            await using var server = FakeMailServer.Imap();
            using var client = new TcpClient();
            await client.ConnectAsync(IPAddress.Loopback, server.Port);
        }
    }
}
