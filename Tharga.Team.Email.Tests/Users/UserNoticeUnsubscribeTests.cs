using Tharga.Team.Email.Users;
using Tharga.Team.Service.Audit;

namespace Tharga.Team.Email.Tests.Users;

/// <summary>A notice's unsubscribe link turns that one notice off for that one user, with no sign-in, through the same rules as a choice made in the settings, audited as an unsubscribe; a required or unknown notice is never turned off this way.</summary>
public class UserNoticeUnsubscribeTests
{
    private static readonly UserNoticeType Agreement = new()
    {
        Key = "terms.changed",
        Name = "The terms of use change",
        Category = UserMailCategories.AccountKey,
        Audience = UserNoticeAudience.AtLeast(AccessLevel.Administrator),
        Required = true,
        Deliveries = [UserNoticeDelivery.AtOnce],
        Subject = "{subject}: the terms of use change"
    };

    private readonly UserNoticeFixture _fixture = new(o =>
    {
        o.Add(UserNoticeFixture.Assigned);
        o.Add(UserNoticeFixture.Opened);
        o.Add(Agreement);
    });

    private async Task<UserNoticeChoice> ChoiceAsync(string userKey, UserNoticeType notice)
        => (await _fixture.Preferences(userKey).GetChoicesAsync(userKey)).Single(x => x.Notice.Key == notice.Key);

    [Fact]
    public async Task ALink_TurnsItsNoticeOff_ForItsUser_KeepingTheDelivery()
    {
        var link = await _fixture.Unsubscribe.UnsubscribeAsync(_fixture.Tokens.Create("cia", UserNoticeFixture.Opened.Key), default);

        Assert.Equal(("cia", UserNoticeFixture.Opened.Key), (link.UserKey, link.Notice.Key));
        var choice = await ChoiceAsync("cia", UserNoticeFixture.Opened);
        Assert.False(choice.Enabled);
        Assert.Equal(UserNoticeDelivery.Digest, choice.Delivery);
    }

    [Fact]
    public async Task ALink_LeavesOtherNoticesAndOtherUsersAlone()
    {
        await _fixture.Unsubscribe.UnsubscribeAsync(_fixture.Tokens.Create("cia", UserNoticeFixture.Opened.Key), default);

        Assert.True((await ChoiceAsync("cia", UserNoticeFixture.Assigned)).Enabled);
        Assert.True((await ChoiceAsync("bo", UserNoticeFixture.Opened)).Enabled);
    }

    [Fact]
    public async Task ALink_IsAuditedAsAnUnsubscribe_AndUsingItAgainChangesNothing()
    {
        var token = _fixture.Tokens.Create("cia", UserNoticeFixture.Opened.Key);

        await _fixture.Unsubscribe.UnsubscribeAsync(token, default);
        Assert.NotNull(await _fixture.Unsubscribe.UnsubscribeAsync(token, default));

        var entry = Assert.Single(_fixture.Mail.Audit.Entries);
        Assert.Equal(AuditEventType.DataChange, entry.EventType);
        Assert.Equal(UserNoticeAudit.Feature, entry.Feature);
        Assert.Equal(UserNoticeAudit.UnsubscribeAction, entry.Action);
        Assert.True(entry.Success);
        Assert.Equal("cia", entry.Metadata[UserNoticeAudit.UserKey]);
        Assert.Equal(UserNoticeFixture.Opened.Key, entry.Metadata[UserNoticeAudit.Notice]);
        Assert.Equal("False", entry.Metadata[UserNoticeAudit.Enabled]);
    }

    [Fact]
    public async Task ALinkThatTurnsOffWhatTheTeamDefaultAlreadyTurnedOff_StoresNothing()
    {
        _fixture.Store.TeamDefaults[(UserNoticeFixture.Alpha, UserNoticeFixture.Opened.Key)] = new UserNoticeSetting { Enabled = false };

        Assert.NotNull(await _fixture.Unsubscribe.UnsubscribeAsync(_fixture.Tokens.Create("cia", UserNoticeFixture.Opened.Key), default));

        Assert.Empty(_fixture.Store.Choices);
        Assert.Empty(_fixture.Mail.Audit.Entries);
    }

    [Fact]
    public async Task ReadingALink_ChangesNothing()
    {
        var link = _fixture.Unsubscribe.Read(_fixture.Tokens.Create("cia", UserNoticeFixture.Opened.Key));

        Assert.Equal(UserNoticeFixture.Opened.Key, link.Notice.Key);
        Assert.Empty(_fixture.Store.Choices);
        Assert.True((await ChoiceAsync("cia", UserNoticeFixture.Opened)).Enabled);
    }

    [Fact]
    public async Task ARequiredNoticesLink_IsRefused_AndNothingChanges()
    {
        var token = _fixture.Tokens.Create("anna", Agreement.Key);

        Assert.Null(_fixture.Unsubscribe.Read(token));
        Assert.Null(await _fixture.Unsubscribe.UnsubscribeAsync(token, default));
        Assert.Empty(_fixture.Store.Choices);
        Assert.Empty(_fixture.Mail.Audit.Entries);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-token")]
    public async Task SomethingThatIsNoLink_IsRefused(string token)
    {
        Assert.Null(_fixture.Unsubscribe.Read(token));
        Assert.Null(await _fixture.Unsubscribe.UnsubscribeAsync(token, default));
    }

    [Fact]
    public async Task ALinkToANoticeNoLongerInTheCatalogue_IsRefused()
    {
        var token = _fixture.Tokens.Create("cia", "notice.removed");

        Assert.Null(_fixture.Unsubscribe.Read(token));
        Assert.Null(await _fixture.Unsubscribe.UnsubscribeAsync(token, default));
    }

    [Fact]
    public async Task ACategorysLink_IsNotANoticesLink()
    {
        var token = _fixture.Mail.Tokens.Create("cia", UserNoticeFixture.Work);

        Assert.Null(_fixture.Unsubscribe.Read(token));
        Assert.Null(await _fixture.Unsubscribe.UnsubscribeAsync(token, default));
    }
}
