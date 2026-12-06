using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace Tharga.Team.Email.Users;

/// <summary>The credential a notice's unsubscribe link carries: one user and one notice, protected by Data Protection under a purpose of its own.</summary>
/// <remarks>
/// <b>Its own purpose keeps the kinds apart.</b> A category's or a contact's token cannot be unprotected as a notice's,
/// nor a notice's as theirs, so no link can turn off anything but what it was made for. Like the category token it does
/// not expire and carries <see cref="UserMailOptions.UnsubscribeTokenVersion"/>, so raising that invalidates every link of
/// every kind already sent.
/// </remarks>
internal sealed class UserNoticeUnsubscribeToken(IDataProtectionProvider provider, IOptions<UserMailOptions> options)
{
    internal const string Purpose = "Tharga.Team.UserNotice.Unsubscribe";

    private readonly IDataProtector _protector = provider.CreateProtector(Purpose);
    private readonly int _version = options.Value.UnsubscribeTokenVersion;

    /// <summary>A token for one user and one notice.</summary>
    public string Create(string userKey, string noticeKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(noticeKey);

        return _protector.Protect(JsonSerializer.Serialize(new Payload(_version, userKey, noticeKey)));
    }

    /// <summary>The user and notice the token names, or false when it was not made here, was altered, or is of another version.</summary>
    public bool TryRead(string token, out string userKey, out string noticeKey)
    {
        userKey = null;
        noticeKey = null;

        if (string.IsNullOrWhiteSpace(token)) return false;

        Payload payload;
        try
        {
            payload = JsonSerializer.Deserialize<Payload>(_protector.Unprotect(token.Trim()));
        }
        catch (Exception e) when (e is CryptographicException or JsonException or FormatException)
        {
            return false;
        }

        if (payload == null || payload.Version != _version || string.IsNullOrWhiteSpace(payload.UserKey) || string.IsNullOrWhiteSpace(payload.NoticeKey)) return false;

        userKey = payload.UserKey;
        noticeKey = payload.NoticeKey;
        return true;
    }

    private sealed record Payload(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("u")] string UserKey,
        [property: JsonPropertyName("n")] string NoticeKey);
}
