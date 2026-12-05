using System.Text.RegularExpressions;

namespace Tharga.Team;

/// <summary>
/// The shape of a team's own mail address prefix, <c>{prefix}-{key}@domain</c> (Tharga/Team#563), checked the same wherever one is set.
/// </summary>
/// <remarks>
/// Lowercase letters, digits and hyphens, starting and ending with a letter or digit, so it reads as a word and the last hyphen of the local part is
/// always the one before the key, which is letters and digits only.
/// </remarks>
public static partial class TeamMailPrefix
{
    /// <summary>The longest prefix a team may have, whatever room the address leaves.</summary>
    public const int MaxLength = 32;

    /// <summary>The longest the local part of an address may be.</summary>
    private const int LocalPartLength = 64;

    /// <summary>What was typed, trimmed and lowercased; null when nothing was, which clears a team's prefix.</summary>
    public static string Normalize(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();

    /// <summary>Whether <paramref name="prefix"/>, as <see cref="Normalize"/> leaves it, has the shape of a prefix and is at most <paramref name="maxLength"/> long.</summary>
    public static bool IsValid(string prefix, int maxLength) => !string.IsNullOrEmpty(prefix) && prefix.Length <= maxLength && Shape().IsMatch(prefix);

    /// <summary>
    /// The longest prefix that leaves room in the local part for its hyphen, a key of <paramref name="keyLength"/> and the host's
    /// <paramref name="suffix"/>, and never more than <see cref="MaxLength"/>; 0 when none fits.
    /// </summary>
    public static int MaxLengthFor(int keyLength, string suffix) => Math.Clamp(LocalPartLength - 1 - keyLength - (suffix?.Length ?? 0), 0, MaxLength);

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$")]
    private static partial Regex Shape();
}
