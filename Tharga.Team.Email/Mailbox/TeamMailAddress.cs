using System.Text.RegularExpressions;

namespace Tharga.Team.Email.Mailbox;

/// <summary>
/// Builds a team's address, <c>{prefix}{key}{suffix}[+{itemKey}]@{domain}</c>, and reads one back, in the configured format or an accepted earlier one.
/// A team's own prefix takes the place of the host's as <c>{teamprefix}-</c> (Tharga/Team#563).
/// </summary>
internal static partial class TeamMailAddress
{
    public static string For(string key, TeamMailboxOptions options, string teamPrefix = null) => $"{PrefixOf(options, teamPrefix)}{key}{options.Suffix}@{DomainOf(options)}";

    public static string ForItem(string key, string itemKey, TeamMailboxOptions options, string teamPrefix = null)
    {
        if (string.IsNullOrEmpty(itemKey) || itemKey.Any(c => c is '+' or '@' || char.IsWhiteSpace(c))) throw new ArgumentException($"'{itemKey}' cannot be part of an address.", nameof(itemKey));

        return $"{PrefixOf(options, teamPrefix)}{key}{options.Suffix}+{itemKey}@{DomainOf(options)}";
    }

    private static string PrefixOf(TeamMailboxOptions options, string teamPrefix) => teamPrefix == null ? options.Prefix : $"{teamPrefix}-";

    /// <summary>
    /// The key and item of an address on the team domain, in the configured format first, then each accepted one, then (when the host allows team prefixes)
    /// as <c>{teamprefix}-{key}{suffix}</c> whatever the prefix; null for any other address.
    /// </summary>
    public static ParsedTeamMailAddress Parse(string address, TeamMailboxOptions options)
    {
        if (string.IsNullOrWhiteSpace(address) || string.IsNullOrWhiteSpace(options.Domain)) return null;

        var parts = address.Trim().Trim('<', '>').ToLowerInvariant().Split('@');
        if (parts.Length != 2 || parts[1] != options.Domain.ToLowerInvariant()) return null;

        var plus = parts[0].IndexOf('+');
        var local = plus < 0 ? parts[0] : parts[0][..plus];
        var itemKey = plus < 0 ? null : parts[0][(plus + 1)..];
        if (itemKey == string.Empty) return null;

        // The key is letters and digits only, so no prefix or suffix with a hyphen in it can be mistaken for part of one.
        return ReadKey(local, itemKey, options.Prefix, options.Suffix)
               ?? (options.AcceptedFormats ?? []).Select(x => x == null ? null : ReadKey(local, itemKey, x.Prefix, x.Suffix)).FirstOrDefault(x => x != null)
               ?? (options.AllowTeamPrefix ? ReadTeamPrefixed(local, itemKey, options) : null);
    }

    // The key is letters and digits only, so the last hyphen before the suffix is the one after a team's prefix, whatever the prefix was: routing goes by
    // the key, and a team that changed its prefix strands no address.
    private static ParsedTeamMailAddress ReadTeamPrefixed(string local, string itemKey, TeamMailboxOptions options)
    {
        var suffixes = new[] { options.Suffix }
            .Concat((options.AcceptedFormats ?? []).Where(x => x != null).Select(x => x.Suffix))
            .Select(x => (x ?? string.Empty).ToLowerInvariant())
            .Distinct();

        foreach (var suffix in suffixes)
        {
            if (!local.EndsWith(suffix, StringComparison.Ordinal)) continue;

            var stem = local[..^suffix.Length];
            var hyphen = stem.LastIndexOf('-');
            if (hyphen <= 0) continue;

            var key = stem[(hyphen + 1)..];
            if (KeyPattern().IsMatch(key) && TeamMailPrefix.IsValid(stem[..hyphen], int.MaxValue)) return new ParsedTeamMailAddress(key, itemKey, ByTeamPrefix: true);
        }

        return null;
    }

    private static ParsedTeamMailAddress ReadKey(string local, string itemKey, string prefix, string suffix)
    {
        prefix = (prefix ?? string.Empty).ToLowerInvariant();
        suffix = (suffix ?? string.Empty).ToLowerInvariant();

        if (local.Length < prefix.Length + suffix.Length) return null;
        if (!local.StartsWith(prefix, StringComparison.Ordinal) || !local.EndsWith(suffix, StringComparison.Ordinal)) return null;

        var key = local[prefix.Length..^suffix.Length];
        return KeyPattern().IsMatch(key) ? new ParsedTeamMailAddress(key, itemKey) : null;
    }

    private static string DomainOf(TeamMailboxOptions options) =>
        string.IsNullOrWhiteSpace(options.Domain) ? throw new InvalidOperationException("No domain is configured for team mail addresses.") : options.Domain.ToLowerInvariant();

    [GeneratedRegex("^[a-z0-9]+$")]
    private static partial Regex KeyPattern();
}
