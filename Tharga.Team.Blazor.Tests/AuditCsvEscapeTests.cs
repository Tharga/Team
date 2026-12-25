using Tharga.Team.Blazor.Features.Audit;

namespace Tharga.Team.Blazor.Tests;

/// <summary>One entry is one row in the CSV export: a value holding a line break is quoted, so it cannot start a row of its own.</summary>
public class AuditCsvEscapeTests
{
    [Theory]
    [InlineData("Acme\nLtd")]
    [InlineData("Acme\rLtd")]
    [InlineData("Acme\r\nLtd")]
    [InlineData("Acme, Ltd")]
    public void AValueThatCouldEndAFieldOrARow_IsQuoted(string value)
    {
        Assert.Equal($"\"{value}\"", AuditLogView.Escape(value));
    }

    [Fact]
    public void AQuote_IsDoubled()
    {
        Assert.Equal("\"Acme \"\"Ltd\"\"\"", AuditLogView.Escape("Acme \"Ltd\""));
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData("", "")]
    [InlineData("Åsa Öberg", "Åsa Öberg")]
    public void OrdinaryText_IsLeftAsItIs(string value, string expected)
    {
        Assert.Equal(expected, AuditLogView.Escape(value));
    }
}
