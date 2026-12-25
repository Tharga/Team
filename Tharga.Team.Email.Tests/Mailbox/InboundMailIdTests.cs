using Tharga.Team.Email.Mailbox;

namespace Tharga.Team.Email.Tests.Mailbox;

public class InboundMailIdTests
{
    private const string MessageId = "<m1@example.org>";
    private const string DeliveredTo = "registry@example.org";

    /// <summary>Pinned: another value would take every mail a catch-all has already kept in again.</summary>
    [Fact]
    public void TheIdOfAMailInTheCatchAll_IsWhatItAlwaysWas()
    {
        Assert.Equal("a8450ca651d29e63c5879d4661360d77", InboundMailId.For(MessageId, DeliveredTo, [1, 2, 3]));
        Assert.Equal("19c6197e2140b9d034fb20b9ac7bb753", InboundMailId.For(null, DeliveredTo, [1, 2, 3]));
    }

    [Theory]
    [InlineData(MessageId)]
    [InlineData(null)]
    public void OneMailInTwoTeamsOwnMailboxes_IsTwoMails_AndAnotherThanInTheCatchAll(string messageId)
    {
        string[] ids =
        [
            InboundMailId.For(messageId, DeliveredTo, [1]),
            InboundMailId.ForTeam("team-a", messageId, DeliveredTo, [1]),
            InboundMailId.ForTeam("team-b", messageId, DeliveredTo, [1])
        ];

        Assert.Equal(3, ids.Distinct().Count());
        Assert.Equal(ids[1], InboundMailId.ForTeam("team-a", messageId, DeliveredTo, [1]));
    }
}
