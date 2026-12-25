using System.Text.RegularExpressions;

namespace Tharga.Team.Service.Audit;

/// <summary>Text from outside, as it is written to a text log.</summary>
internal static partial class LogText
{
    /// <summary>
    /// The text on one line: a control character or line separator is shown as an escape, such as <c>\n</c>, so it can be
    /// read in the log but cannot start a line that looks like an entry of its own.
    /// </summary>
    public static string OnOneLine(string value) => value == null ? null : Unprintable().Replace(value, x => Shown(x.Value[0]));

    private static string Shown(char character) => character switch
    {
        '\n' => @"\n",
        '\r' => @"\r",
        '\t' => @"\t",
        _ => $@"\u{(int)character:X4}"
    };

    [GeneratedRegex(@"[\p{Cc}\u2028\u2029]")]
    private static partial Regex Unprintable();
}
