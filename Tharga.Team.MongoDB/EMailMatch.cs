using System.Text.RegularExpressions;
using MongoDB.Bson;

namespace Tharga.Team.MongoDB;

/// <summary>How a stored address is matched against one a caller gives.</summary>
internal static class EMailMatch
{
    /// <summary>
    /// The whole address, ignoring case and surrounding spaces. A pattern rather than an equality, because addresses
    /// are stored as they were typed or as the sign-in provider spelled them.
    /// </summary>
    public static BsonRegularExpression Pattern(string email)
        => new($@"^\s*{Regex.Escape(email)}\s*$", "i");
}
