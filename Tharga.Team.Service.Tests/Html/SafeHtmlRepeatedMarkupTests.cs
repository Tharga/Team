using Tharga.Team.Service.Html;

namespace Tharga.Team.Service.Tests.Html;

/// <summary>
/// HTML with the same markup over and over is read like any other. A parser that recurses for each one runs out of stack,
/// which no caller can catch: a failure here ends the test run.
/// </summary>
public class SafeHtmlRepeatedMarkupTests
{
    [Theory]
    [InlineData("</>")]
    [InlineData("<pre>")]
    [InlineData("<div>")]
    [InlineData("<!-- --!-->")]
    public void MarkupRepeatedManyTimes_IsSanitized(string markup)
    {
        var html = $"<p>Before</p>{string.Concat(Enumerable.Repeat(markup, 20_000))}After";

        var sanitized = SafeHtml.Sanitize(html);

        Assert.StartsWith("<p>Before</p>", sanitized, StringComparison.Ordinal);
        Assert.Contains("After", sanitized, StringComparison.Ordinal);
    }

    [Fact]
    public void ACommentWithManyEndingsInIt_IsSanitized()
    {
        var html = $"<p>Before</p><!--{string.Concat(Enumerable.Repeat("--!", 20_000))}-->After";

        Assert.Equal("<p>Before</p>After", SafeHtml.Sanitize(html));
    }
}
