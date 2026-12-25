using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using Tharga.MongoDB;

namespace Tharga.Team.MongoDB.Tests;

/// <summary>What a mail sent as a team needs is kept by the MongoDB outbox and returned from a claim (Tharga/Team#674); the frame is left out of pages, and a sensitive mail's is kept with its text.</summary>
/// <remarks>The teams, people and addresses are made up.</remarks>
public class UserMailTeamSendingStoreTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);
    private const string Frame = "<html><body>{{content}}</body></html>";

    private readonly IUserMailCollection _mail = Substitute.For<IUserMailCollection>();

    private MongoUserMailOutbox Outbox => new(_mail, Substitute.For<IUserMailBatchCollection>());

    private static UserMail Mail(bool sensitive = false) => new()
    {
        RecipientUserKey = "user-1",
        Category = "documents",
        Subject = "Your documents",
        Body = "Attached.",
        TeamKey = "team-a",
        SendAsTeam = true,
        TemplateHtml = Frame,
        SensitiveBody = sensitive
    };

    [Fact]
    public void TheOutbox_DeclaresItKeepsWhatATeamsMailNeeds() => Assert.True(((IUserMailOutbox)Outbox).KeepsTeamSending);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhatIsStored_IsReadBackByAClaim(bool sensitive)
    {
        var stored = BsonSerializer.Deserialize<UserMailEntity>(MongoUserMailOutbox.ToEntity(Mail(sensitive), Now).ToBsonDocument());

        var claimed = MongoUserMailOutbox.ToItem(stored, withSensitiveContent: true);

        Assert.True(claimed.Mail.SendAsTeam);
        Assert.Equal(Frame, claimed.Mail.TemplateHtml);
    }

    [Fact]
    public void ASensitiveMailsFrame_IsStoredWithItsText_AndReadByNothingButAClaim()
    {
        var entity = MongoUserMailOutbox.ToEntity(Mail(sensitive: true), Now);
        var document = entity.ToBsonDocument();

        Assert.False(document.Contains("TemplateHtml"));
        Assert.Equal(Frame, document["SensitiveContent"]["TemplateHtml"].AsString);
        Assert.Null(MongoUserMailOutbox.ToItem(entity).Mail.TemplateHtml);
    }

    [Fact]
    public void OtherMail_IsStoredAsBefore()
    {
        var document = MongoUserMailOutbox.ToEntity(Mail() with { SendAsTeam = false, TemplateHtml = null }, Now).ToBsonDocument();

        Assert.False(document.Contains("SendAsTeam"));
        Assert.False(document.Contains("TemplateHtml"));
    }

    [Fact]
    public async Task APage_LeavesOutTheFrame()
    {
        Options<UserMailEntity> options = null;
        _mail.GetManyAsync(Arg.Any<FilterDefinition<UserMailEntity>>(), Arg.Do<Options<UserMailEntity>>(x => options = x), Arg.Any<CancellationToken>())
            .Returns(new Result<UserMailEntity, ObjectId> { Items = [] });

        await Outbox.ListForRecipientAsync("user-1", null, null, 20, TestContext.Current.CancellationToken);

        var projection = options.Projection.Render(new RenderArgs<UserMailEntity>(BsonSerializer.LookupSerializer<UserMailEntity>(), BsonSerializer.SerializerRegistry));
        Assert.Contains("TemplateHtml", projection.Names);
    }
}
