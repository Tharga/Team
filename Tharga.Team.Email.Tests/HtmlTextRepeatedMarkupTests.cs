namespace Tharga.Team.Email.Tests;

/// <summary>
/// The text of a mail is read from its HTML however often the same markup is repeated in it. A parser that recurses for each
/// one runs out of stack, which no caller can catch: a failure here ends the test run.
/// </summary>
public class HtmlTextRepeatedMarkupTests
{
    [Theory]
    [InlineData("</>")]
    [InlineData("<pre>")]
    [InlineData("<div>")]
    public void MarkupRepeatedManyTimes_IsRead(string markup)
    {
        var html = $"<p>Before</p>{string.Concat(Enumerable.Repeat(markup, 20_000))}After";

        var text = HtmlText.ToPlainText(html);

        Assert.StartsWith("Before", text, StringComparison.Ordinal);
        Assert.EndsWith("After", text, StringComparison.Ordinal);
    }
}
