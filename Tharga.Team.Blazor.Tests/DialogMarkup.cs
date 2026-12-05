using System.Reflection;
using System.Text.RegularExpressions;
using Tharga.Team.Blazor.Framework;

namespace Tharga.Team.Blazor.Tests;

/// <summary>
/// The source scanning the dialog guards share (<see cref="DialogButtonOrderTests"/>, <see cref="DialogLabelTests"/>): the button rows of the
/// <c>.razor</c> sources, the <c>DialogService.Confirm</c> calls, and the text keys a label is made of.
/// </summary>
/// <remarks>
/// <b>A row is a horizontal <c>RadzenStack</c> and only the buttons directly in it</b>, with nested stacks taken out and checked as rows of their own.
/// The stacks are paired by depth: a non-greedy match would end at the first nested <c>&lt;/RadzenStack&gt;</c> and skip exactly the dialogs whose
/// footer sits inside an outer stack, which is most of them.
/// </remarks>
internal static class DialogMarkup
{
    internal sealed record Row(string File, int Line, string Markup, IReadOnlyList<string> Buttons)
    {
        public int CancelIndex => Buttons.Select((b, i) => (b, i)).FirstOrDefault(x => IsCancel(x.b), (null, -1)).Item2;

        /// <summary>The button just left of the cancel, which the convention makes the confirming one; null when cancel is first or absent.</summary>
        public string ConfirmingButton => CancelIndex > 0 ? Buttons[CancelIndex - 1] : null;

        public override string ToString() => $"{File}:{Line}";
    }

    internal sealed record ConfirmCall(string File, int Line, string Arguments)
    {
        public override string ToString() => $"{File}:{Line}";
    }

    private static readonly Regex StackStart = new(@"<RadzenStack\b", RegexOptions.Compiled);
    private static readonly Regex StackEnd = new(@"</RadzenStack>", RegexOptions.Compiled);

    // A button tag runs to its first "/>": lambdas in its attributes hold ">" but never "/>".
    private static readonly Regex AnyButton = new(@"<(RadzenButton|CancelButton)\b.*?/>", RegexOptions.Singleline | RegexOptions.Compiled);

    private static readonly Regex KeyCancel = new(@"\bText=""@[^""]*\.\w*Cancel\]""", RegexOptions.Compiled);
    private static readonly Regex TextAttribute = new(@"\bText=""([^""]*)""", RegexOptions.Compiled);
    private static readonly Regex KeyReference = new(@"\b([A-Z]\w*Text)\.([A-Z]\w*)\b", RegexOptions.Compiled);
    private static readonly Regex ConfirmStart = new(@"\bDialogService\.Confirm\(", RegexOptions.Compiled);

    internal static bool IsCancel(string buttonTag)
        => buttonTag.Contains("<CancelButton", StringComparison.Ordinal)
           || buttonTag.Contains("Text=\"Cancel\"", StringComparison.Ordinal)
           || buttonTag.Contains("title=\"Cancel\"", StringComparison.Ordinal)
           || KeyCancel.IsMatch(buttonTag);

    /// <summary>
    /// A row that closes a dialog: one in a <c>…Dialog.razor</c> component, or one whose cancel closes the dialog it is rendered in (a dialog
    /// built inline with <c>DialogService.OpenAsync(title, ds =&gt; …)</c>). A page's toolbar with a cancel in it is not one.
    /// </summary>
    internal static bool IsDialogFooter(Row row)
    {
        if (row.CancelIndex < 0) return false;
        if (Path.GetFileName(row.File).EndsWith("Dialog.razor", StringComparison.Ordinal)) return true;

        var cancel = row.Buttons[row.CancelIndex];
        return cancel.Contains("ds.Close(", StringComparison.Ordinal) || cancel.Contains("DialogService.Close(", StringComparison.Ordinal);
    }

    internal static DirectoryInfo RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !dir.GetDirectories("Tharga.Team.Blazor").Any()) dir = dir.Parent;
        return dir;
    }

    internal static IReadOnlyList<string> SourceFiles(params string[] patterns)
    {
        var root = RepoRoot();
        Assert.NotNull(root);

        var files = new List<string>();
        foreach (var project in new[] { "Tharga.Team.Blazor", "Tharga.Team.Sample" })
        {
            var dir = Path.Combine(root.FullName, project);
            if (!Directory.Exists(dir)) continue;

            foreach (var pattern in patterns)
            foreach (var file in Directory.EnumerateFiles(dir, pattern, SearchOption.AllDirectories))
            {
                if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")) continue;
                if (file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}")) continue;
                files.Add(Path.GetRelativePath(root.FullName, file));
            }
        }

        return files.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    }

    internal static string Read(string relativePath) => File.ReadAllText(Path.Combine(RepoRoot().FullName, relativePath));

    /// <summary>Every horizontal row with at least two buttons in <paramref name="markup"/>.</summary>
    internal static IEnumerable<Row> Rows(string file, string markup)
    {
        var pairs = new List<(int OpenStart, int OpenEnd, int CloseStart, int CloseEnd, bool Horizontal)>();
        var open = new Stack<(int Start, int End, bool Horizontal)>();

        var tokens = StackStart.Matches(markup).Select(m => (Index: m.Index, Close: false))
            .Concat(StackEnd.Matches(markup).Select(m => (Index: m.Index, Close: true)))
            .OrderBy(t => t.Index);

        foreach (var (index, close) in tokens)
        {
            if (close)
            {
                if (open.Count == 0) continue;
                var o = open.Pop();
                pairs.Add((o.Start, o.End, index, index + "</RadzenStack>".Length, o.Horizontal));
                continue;
            }

            var end = TagEnd(markup, index, out var selfClosing);
            if (end < 0 || selfClosing) continue;
            open.Push((index, end, markup[index..end].Contains("Orientation.Horizontal", StringComparison.Ordinal)));
        }

        foreach (var pair in pairs.Where(p => p.Horizontal).OrderBy(p => p.OpenStart))
        {
            // Only the row's own buttons: the stacks nested in it are rows of their own.
            var nested = pairs.Where(p => p.OpenStart > pair.OpenStart && p.CloseEnd < pair.CloseEnd).ToArray();
            var own = new System.Text.StringBuilder();
            for (var i = pair.OpenEnd; i < pair.CloseStart; i++)
            {
                var inside = nested.FirstOrDefault(p => i >= p.OpenStart && i < p.CloseEnd);
                if (inside != default) { i = inside.CloseEnd - 1; continue; }
                own.Append(markup[i]);
            }

            var buttons = AnyButton.Matches(own.ToString()).Select(m => m.Value).ToArray();
            if (buttons.Length < 2) continue;

            var line = markup[..pair.OpenStart].Count(c => c == '\n') + 1;
            yield return new Row(file, line, markup[pair.OpenStart..pair.CloseEnd], buttons);
        }
    }

    /// <summary>Every <c>DialogService.Confirm(…)</c> call in <paramref name="source"/>, with its argument list.</summary>
    internal static IEnumerable<ConfirmCall> ConfirmCalls(string file, string source)
    {
        foreach (Match m in ConfirmStart.Matches(source))
        {
            var start = m.Index + m.Length;
            var end = ClosingParenthesis(source, start);
            if (end < 0) continue;

            var line = source[..m.Index].Count(c => c == '\n') + 1;
            yield return new ConfirmCall(file, line, source[start..end]);
        }
    }

    /// <summary>The number of arguments in an argument list, counting commas outside nested brackets and strings.</summary>
    internal static int ArgumentCount(string arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments)) return 0;

        var depth = 0;
        var count = 1;
        for (var i = 0; i < arguments.Length; i++)
        {
            var c = arguments[i];
            if (c == '"') { i = StringEnd(arguments, i); continue; }
            if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (c == ',' && depth == 0) count++;
        }

        return count;
    }

    /// <summary>The label expression of a button: the value of its <c>Text</c> attribute, or null when it has none.</summary>
    internal static string LabelOf(string buttonTag) => TextAttribute.Match(buttonTag) is { Success: true } m ? m.Groups[1].Value : null;

    /// <summary>The text keys an expression refers to, as <c>Catalogue.Member</c>.</summary>
    internal static string[] KeysIn(string expression)
        => expression == null ? [] : KeyReference.Matches(expression).Select(m => $"{m.Groups[1].Value}.{m.Groups[2].Value}").Distinct().ToArray();

    /// <summary>The <see cref="TextKey"/> a <c>Catalogue.Member</c> reference names, or null when there is no such key.</summary>
    internal static TextKey? Resolve(string reference)
    {
        var dot = reference.IndexOf('.');
        var catalogue = reference[..dot];
        var member = reference[(dot + 1)..];

        var type = typeof(TextKey).Assembly.GetTypes().FirstOrDefault(t => t.Name == catalogue);
        var field = type?.GetField(member, BindingFlags.Public | BindingFlags.Static);
        return field?.FieldType == typeof(TextKey) ? (TextKey)field.GetValue(null) : null;
    }

    private static int TagEnd(string markup, int start, out bool selfClosing)
    {
        selfClosing = false;
        var inQuotes = false;
        for (var i = start; i < markup.Length; i++)
        {
            var c = markup[i];
            if (c == '"') inQuotes = !inQuotes;
            else if (c == '>' && !inQuotes)
            {
                selfClosing = markup[i - 1] == '/';
                return i + 1;
            }
        }

        return -1;
    }

    private static int ClosingParenthesis(string source, int start)
    {
        var depth = 1;
        for (var i = start; i < source.Length; i++)
        {
            var c = source[i];
            if (c == '"') { i = StringEnd(source, i); continue; }
            if (c == '(') depth++;
            else if (c == ')' && --depth == 0) return i;
        }

        return -1;
    }

    private static int StringEnd(string source, int quote)
    {
        for (var i = quote + 1; i < source.Length; i++)
        {
            if (source[i] == '\\') { i++; continue; }
            if (source[i] == '"') return i;
        }

        return source.Length - 1;
    }
}
