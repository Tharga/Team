namespace Tharga.Team;

/// <summary>
/// A team's member rows as they are served: one row per member key, the first (Tharga/Team#641).
/// </summary>
/// <remarks>
/// <b>A store can already hold one person twice</b>, from two adds that overlapped before the add checked itself. Served as
/// stored, the duplicate breaks every reader that keys members by key. The first row is kept because every positional
/// update changes the first matching element, so it is the row kept up to date; removing the member pulls every row with
/// the key. Rows without a key are all kept: they are not the same person, or not a person yet.
/// </remarks>
internal static class TeamMemberRows
{
    /// <summary>
    /// <paramref name="rows"/> with every row whose key an earlier row already has left out; the same array when there is
    /// nothing to leave out, and null for null.
    /// </summary>
    internal static T[] FirstPerKey<T>(T[] rows) where T : ITeamMember
    {
        if (rows == null) return null;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var kept = rows.Where(x => string.IsNullOrEmpty(x?.Key) || seen.Add(x.Key)).ToArray();

        return kept.Length == rows.Length ? rows : kept;
    }
}
