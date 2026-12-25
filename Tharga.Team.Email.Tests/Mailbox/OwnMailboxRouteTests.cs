using Tharga.Team.Email.Mailbox;

namespace Tharga.Team.Email.Tests.Mailbox;

public class OwnMailboxRouteTests
{
    private static MailOptions Mailbox(string userName = "registry@school.example", string from = null, params string[] sendAs)
    {
        var mail = new MailOptions { FromAddress = from, SendAs = [.. sendAs.Select(x => new MailSendAs { Address = x })] };
        mail.Imap.UserName = userName;

        return mail;
    }

    [Theory]
    [InlineData("registry@school.example")]
    [InlineData("somebody@else.example")]
    [InlineData("primarykey01-case@contoso.app")]
    public void EveryMail_IsTheTeams_WhateverAddressItWasSentTo(string deliveredTo)
    {
        var route = OwnMailboxRoute.Decide([deliveredTo], "team-a", Mailbox());

        Assert.Equal(new MailRouteDecision("team-a", null, deliveredTo, MailRouteReason.OwnMailbox, null), route);
    }

    [Fact]
    public void AnItemInTheMailboxsOwnAddress_IsRead_AlsoWhenTheDeliveryHeaderHasNone()
    {
        var route = OwnMailboxRoute.Decide(["registry@school.example", "Registry+Case42@school.example"], "team-a", Mailbox());

        Assert.Equal(("case42", "Registry+Case42@school.example"), (route.ItemKey, route.DeliveredTo));
    }

    [Theory]
    [InlineData("anna+news@school.example")]
    [InlineData("registry+case42@other.example")]
    [InlineData("+case42@school.example")]
    [InlineData("registry+@school.example")]
    public void SomebodyElsesTag_IsNotAnItem(string address)
        => Assert.Null(OwnMailboxRoute.Decide(["registry@school.example", address], "team-a", Mailbox()).ItemKey);

    [Fact]
    public void TheSendingAddressAndItsAliases_AreTheMailboxsOwnToo()
    {
        var mailbox = Mailbox("login-17", "office@school.example", "info@school.example");

        Assert.Equal("a", OwnMailboxRoute.Decide(["office+a@school.example"], "team-a", mailbox).ItemKey);
        Assert.Equal("b", OwnMailboxRoute.Decide(["info+b@school.example"], "team-a", mailbox).ItemKey);
    }

    [Fact]
    public void AMailboxWhoseOwnAddressHasATag_DoesNotReadItAsAnItem()
    {
        var route = OwnMailboxRoute.Decide(["school+registry@mail.example"], "team-a", Mailbox("school+registry@mail.example"));

        Assert.Null(route.ItemKey);
        Assert.Equal("school+registry@mail.example", route.DeliveredTo);
    }

    [Fact]
    public void AMailThatNamesNoRecipient_WasDeliveredToTheMailbox()
        => Assert.Equal("registry@school.example", OwnMailboxRoute.Decide([], "team-a", Mailbox()).DeliveredTo);
}
