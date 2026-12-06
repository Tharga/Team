using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using Tharga.Team.Email.Users;

namespace Tharga.Team.Email.Tests.Users;

/// <summary>A notice's unsubscribe link carries one user and one notice and nothing else, and never stands in for a category's or a contact's link, nor they for it.</summary>
public class UserNoticeUnsubscribeTokenTests
{
    private readonly IDataProtectionProvider _provider = new EphemeralDataProtectionProvider();

    private UserNoticeUnsubscribeToken Tokens(int version = 1)
        => new(_provider, Options.Create(new UserMailOptions { UnsubscribeTokenVersion = version }));

    private UserMailUnsubscribeToken MailTokens()
        => new(_provider, Options.Create(new UserMailOptions()));

    [Fact]
    public void AToken_RoundTrips_ToTheUserAndNoticeItWasMadeFor()
    {
        var tokens = Tokens();

        Assert.True(tokens.TryRead(tokens.Create("user-1", "case.request"), out var user, out var notice));
        Assert.Equal(("user-1", "case.request"), (user, notice));
    }

    [Fact]
    public void AToken_IsSafeInAnAddress_AndNamesNobodyInTheClear()
    {
        var token = Tokens().Create("user-1", "case.request");

        Assert.Equal(token, Uri.EscapeDataString(token));
        Assert.DoesNotContain("user-1", token);
        Assert.DoesNotContain("case.request", token);
    }

    [Fact]
    public void ATamperedToken_IsRefused()
    {
        var tokens = Tokens();
        var token = tokens.Create("user-1", "case.request");
        var tampered = token[..10] + (token[10] == 'A' ? 'B' : 'A') + token[11..];

        Assert.False(tokens.TryRead(tampered, out _, out _));
        Assert.False(tokens.TryRead(token[..^4], out _, out _));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-token")]
    public void SomethingThatIsNoToken_IsRefused(string token)
    {
        Assert.False(Tokens().TryRead(token, out var user, out var notice));
        Assert.Null(user);
        Assert.Null(notice);
    }

    [Fact]
    public void ATokenFromAnotherKeyRing_IsRefused()
    {
        var foreign = new UserNoticeUnsubscribeToken(new EphemeralDataProtectionProvider(), Options.Create(new UserMailOptions())).Create("user-1", "case.request");

        Assert.False(Tokens().TryRead(foreign, out _, out _));
    }

    [Fact]
    public void RaisingTheVersion_InvalidatesEveryTokenAlreadySent()
    {
        var sent = Tokens(version: 1).Create("user-1", "case.request");

        Assert.False(Tokens(version: 2).TryRead(sent, out _, out _));
        Assert.True(Tokens(version: 1).TryRead(sent, out _, out _));
    }

    [Fact]
    public void ACategorysOrAContactsToken_IsNeverReadAsANotices()
    {
        var tokens = Tokens();

        Assert.False(tokens.TryRead(MailTokens().Create("user-1", "case.request"), out _, out _));
        Assert.False(tokens.TryRead(MailTokens().CreateForAddress("kim@customer.example", "case.request"), out _, out _));
    }

    [Fact]
    public void ANoticesToken_IsNeverReadAsACategorysOrAContacts()
    {
        var token = Tokens().Create("user-1", "case.request");

        Assert.False(MailTokens().TryRead(token, out _, out _));
        Assert.False(MailTokens().TryReadAddress(token, out _, out _));
    }

    [Fact]
    public void ACategoryPayloadUnderTheNoticePurpose_IsRefused()
    {
        var shaped = _provider.CreateProtector(UserNoticeUnsubscribeToken.Purpose).Protect("""{"v":1,"u":"user-1","c":"news"}""");

        Assert.False(Tokens().TryRead(shaped, out _, out _));
    }

    [Fact]
    public void AToken_NeedsAUserAndANotice()
    {
        Assert.ThrowsAny<ArgumentException>(() => Tokens().Create(" ", "case.request"));
        Assert.ThrowsAny<ArgumentException>(() => Tokens().Create("user-1", ""));
    }
}
