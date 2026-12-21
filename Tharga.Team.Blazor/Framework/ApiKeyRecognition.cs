namespace Tharga.Team.Blazor.Framework;

/// <summary>
/// What the two key lists show so a person can tell keys apart once their values are hidden: the end of a key's value, and whose personal key it is
/// (Tharga/Team#662, #667).
/// </summary>
internal static class ApiKeyRecognition
{
    internal const string Hidden = "**********";
    private const string Ellipsis = "…";

    /// <summary>
    /// The key as the list shows it while its value is hidden: the end of its value, from its hint or, for a key from before hints, from the value itself
    /// while that is still stored. A key with neither is masked as before.
    /// </summary>
    internal static string Masked(IApiKey key)
    {
        var hint = key.KeyHint ?? ApiKeyHint.Of(key.ApiKey);
        return hint == null ? Hidden : Ellipsis + hint;
    }

    /// <summary>
    /// The name of a personal key's owner, or null when it is not known. A personal key made through the toolkit's services is made by its owner, whose name
    /// is the key's <see cref="IApiKey.CreatedBy"/>. A team key also records the member who made it, so one made for someone else through the
    /// administration service names nobody. A system key records no member; the toolkit makes a personal system key only for whoever asks for it.
    /// </summary>
    internal static string OwnerName(IApiKey key)
    {
        if (string.IsNullOrEmpty(key.OwnerMemberKey) || string.IsNullOrWhiteSpace(key.CreatedBy)) return null;
        if (key.TeamKey == null) return key.CreatedBy;
        return key.CreatedByMemberKey == key.OwnerMemberKey ? key.CreatedBy : null;
    }

    /// <summary>The tooltip of a key's Personal badge: whose key it is, when that is known.</summary>
    internal static string PersonalBadgeTitle(TextSet text, string ownerName)
        => ownerName == null ? text[ApiKeyViewText.PersonalBadgeHelp] : text.Format(ApiKeyViewText.PersonalBadgeHelpOwner, ownerName);
}
