using MimeKit;
using Tharga.Team.Email.Users;

namespace Tharga.Team.Email.Tests.Users;

/// <summary>
/// A category may have a sender of its own (Tharga/Team#657): its address, name and reply address each come before the configured ones, each on its own, and a value the mail
/// itself names comes before the category's. The mail log and the preview say the same as the mail.
/// </summary>
public class UserMailCategorySenderTests
{
    private const string Claimant = "test";
    private const string Invoices = "invoices";
    private const string Receipts = "receipts";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static UserMailFixture Fixture(string address = null, string name = null, string replyTo = null, Action<UserMailOptions> configure = null)
        => new(o =>
        {
            o.AddCategory(new UserMailCategory { Key = Invoices, Name = "Invoices", FromAddress = address, FromName = name, ReplyTo = replyTo });
            o.AddCategory(new UserMailCategory { Key = Receipts, Name = "Receipts", Required = true, FromAddress = address, FromName = name, ReplyTo = replyTo });
            configure?.Invoke(o);
        });

    private static UserMail Mail(string category = Invoices) => new() { RecipientUserKey = UserMailFixture.UserKey, Category = category, Subject = "Your invoice", Body = "Attached." };

    /// <summary>Queues the mail, sends it, and builds the message as the SMTP client would send it.</summary>
    private static async Task<MimeMessage> SendAsync(UserMailFixture fixture, UserMail mail)
    {
        await fixture.Queue.QueueAsync(mail, Ct);
        Assert.Equal(UserMailStatus.Sent, await fixture.Dispatcher().SendNextAsync(Claimant, Ct));

        return MailMessageFactory.Create(Assert.Single(fixture.Mail.Sent), fixture.Options.Mail);
    }

    private static (string Name, string Address) From(MimeMessage message)
    {
        var from = Assert.Single(message.From.Mailboxes);
        return (from.Name, from.Address);
    }

    private static string ReplyTo(MimeMessage message) => Assert.Single(message.ReplyTo.Mailboxes).Address;

    [Fact]
    public async Task ACategoryWithItsOwnSender_SendsAsIt()
    {
        var message = await SendAsync(Fixture("invoices@example.com", "Example Invoices", "billing@example.com"), Mail());

        Assert.Equal(("Example Invoices", "invoices@example.com"), From(message));
        Assert.Equal("billing@example.com", ReplyTo(message));
    }

    [Fact]
    public async Task ACategoryWithoutOne_SendsAsTheConfiguredSender_AlsoBesideOneThatHasIt()
    {
        var fixture = Fixture("invoices@example.com", "Example Invoices", "billing@example.com");

        var message = await SendAsync(fixture, Mail(UserMailFixture.News));

        Assert.Null(Assert.Single(fixture.Mail.Sent).From);
        Assert.Equal(("Example", "hello@example.com"), From(message));
        Assert.Equal("support@example.com", ReplyTo(message));
    }

    [Theory]
    [InlineData("invoices@example.com", null, null, "Example", "invoices@example.com", "support@example.com")]
    [InlineData(null, "Example Invoices", null, "Example Invoices", "hello@example.com", "support@example.com")]
    [InlineData(null, null, "billing@example.com", "Example", "hello@example.com", "billing@example.com")]
    public async Task EachValue_FallsBackOnItsOwn(string address, string name, string replyTo, string expectedName, string expectedAddress, string expectedReplyTo)
    {
        var message = await SendAsync(Fixture(address, name, replyTo), Mail());

        Assert.Equal((expectedName, expectedAddress), From(message));
        Assert.Equal(expectedReplyTo, ReplyTo(message));
    }

    [Fact]
    public async Task WithNoNameAnywhere_TheAddressGoesAlone()
    {
        var message = await SendAsync(Fixture("invoices@example.com", configure: o => o.Mail.FromName = null), Mail());

        Assert.Equal("invoices@example.com", From(message).Address);
        Assert.True(string.IsNullOrEmpty(From(message).Name));
    }

    [Fact]
    public async Task WithNoReplyAddressAnywhere_TheMailNamesNone_SoRepliesGoToTheCategorysAddress()
    {
        var message = await SendAsync(Fixture("invoices@example.com", configure: o => o.ReplyTo = null), Mail());

        Assert.Empty(message.ReplyTo);
    }

    [Fact]
    public async Task WhatTheMailItselfNames_ComesBeforeTheCategorys_OnTheCategorysAddress()
    {
        var message = await SendAsync(Fixture("invoices@example.com", "Example Invoices", "billing@example.com"), Mail() with { FromName = "Anna Lind", ReplyTo = "anna@example.com" });

        Assert.Equal(("Anna Lind", "invoices@example.com"), From(message));
        Assert.Equal("anna@example.com", ReplyTo(message));
    }

    [Fact]
    public async Task TheLog_RecordsTheAddressAndReplyAddressTheMailWentWith()
    {
        var fixture = Fixture("invoices@example.com", "Example Invoices", "Example Billing <billing@example.com>");
        await SendAsync(fixture, Mail());

        var delivery = await fixture.Queue.GetAsync(fixture.Outbox.Single.Id, Ct);

        Assert.Equal("invoices@example.com", delivery.FromAddress);
        Assert.Equal("billing@example.com", delivery.ReplyTo);
    }

    [Fact]
    public async Task AMailToAnAddressAlone_IsSentAsItsCategorysSender()
    {
        var mail = new UserMail { RecipientAddress = "new@example.org", Category = Receipts, Subject = "Your receipt", Body = "Thanks." };

        Assert.Equal(("Example Invoices", "invoices@example.com"), From(await SendAsync(Fixture("invoices@example.com", "Example Invoices"), mail)));
    }

    [Fact]
    public async Task ANoticeMail_IsSentAsItsCategorysSender()
    {
        Assert.Equal(("Example Invoices", "invoices@example.com"), From(await SendAsync(Fixture("invoices@example.com", "Example Invoices"), Mail() with { Kind = UserMailKind.Notice })));
    }

    [Fact]
    public async Task EveryMailOfABatch_IsSentAsItsCategorysSender()
    {
        var fixture = Fixture("invoices@example.com", "Example Invoices", "billing@example.com");
        fixture.Recipients.Add(new UserMailRecipient { Key = "user-2", EMail = "bo@example.org", Name = "Bo" });

        await fixture.Queue.QueueBatchAsync(new UserMailBatch { RecipientUserKeys = [UserMailFixture.UserKey, "user-2"], Category = Invoices, Subject = "Invoices", Body = "Attached." }, Ct);
        Assert.Equal(2, await fixture.Dispatcher().RunAsync(Claimant, Ct));

        Assert.All(fixture.Mail.Sent.Select(x => MailMessageFactory.Create(x, fixture.Options.Mail)), x =>
        {
            Assert.Equal(("Example Invoices", "invoices@example.com"), From(x));
            Assert.Equal("billing@example.com", ReplyTo(x));
        });
    }

    [Fact]
    public async Task ACategorysSender_LeavesTheUnsubscribeLinkAndFooterAsTheyWere()
    {
        var with = await SendAsync(Fixture("invoices@example.com", "Example Invoices", "billing@example.com"), Mail());
        var without = await SendAsync(Fixture(), Mail());

        foreach (var message in new[] { with, without })
        {
            Assert.StartsWith("<https://app.example.com/mail/unsubscribe?", message.Headers[MailMessageFactory.ListUnsubscribeHeader]);
            Assert.Equal(MailMessageFactory.OneClickValue, message.Headers[MailMessageFactory.ListUnsubscribePostHeader]);
            Assert.Contains("https://app.example.com/mail/unsubscribe?", message.TextBody);
        }
    }

    [Fact]
    public async Task ASenderTheServerRefuses_FailsTheMailWithItsReason_AndNothingGoesFromAnotherAddress()
    {
        var fixture = Fixture("invoices@example.com", configure: o => o.MaxAttempts = 1);
        fixture.Mail.Respond = _ => MailSendResult.SenderNotAccepted("5.7.60 Client does not have permissions to send as this sender");

        await fixture.Queue.QueueAsync(Mail(), Ct);
        Assert.Equal(UserMailStatus.Failed, await fixture.Dispatcher().SendNextAsync(Claimant, Ct));

        Assert.Contains("invoices@example.com", Assert.Single(fixture.Mail.Sent).From);
        Assert.Contains("5.7.60", fixture.Outbox.Single.Reason);
    }

    [Theory]
    [InlineData("invoices@example.com", "Example Invoices", "billing@example.com")]
    [InlineData("invoices@example.com", null, null)]
    [InlineData(null, "Example Invoices", null)]
    [InlineData(null, null, "billing@example.com")]
    [InlineData(null, null, null)]
    public async Task ThePreview_ShowsTheSenderAndReplyAddressTheMailIsSentWith(string address, string name, string replyTo)
    {
        var fixture = new UserMessageFixture(o => o.AddCategory(new UserMailCategory { Key = Invoices, Name = "Invoices", FromAddress = address, FromName = name, ReplyTo = replyTo }));
        fixture.Options.StaffMessageCategories = [Invoices];
        var message = UserMessageFixture.Message(new UserMessageRecipients { UserKeys = ["anna"] }, Invoices);

        var preview = await fixture.Service.PreviewMailAsync(message, Ct);
        var sent = await SendAsync(fixture.Mail, Mail() with { RecipientUserKey = "anna" });

        Assert.Equal(Assert.Single(sent.From.Mailboxes).ToString(), preview.From);
        Assert.Equal(ReplyTo(sent), preview.ReplyTo);
    }
}
