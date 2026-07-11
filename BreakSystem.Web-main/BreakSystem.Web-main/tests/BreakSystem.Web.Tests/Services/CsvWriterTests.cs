using System.Text;
using BreakSystem.Web.Services.Reportes;
using FluentAssertions;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class CsvWriterTests
{
    private static IReadOnlyList<string?> Row(params string?[] cells) => cells;

    [Fact]
    public void ToCsv_WritesHeaderAndRowsWithCrlf()
    {
        var csv = CsvWriter.ToCsv(new[]
        {
            Row("A", "B"),
            Row("1", "2"),
        });

        csv.Should().Be("A,B\r\n1,2\r\n");
    }

    [Fact]
    public void ToCsv_QuotesFieldsWithCommas()
    {
        var csv = CsvWriter.ToCsv(new[] { Row("hello, world", "x") });

        csv.Should().Be("\"hello, world\",x\r\n");
    }

    [Fact]
    public void ToCsv_EscapesEmbeddedQuotesByDoubling()
    {
        var csv = CsvWriter.ToCsv(new[] { Row("say \"hi\"") });

        csv.Should().Be("\"say \"\"hi\"\"\"\r\n");
    }

    [Fact]
    public void ToCsv_QuotesFieldsWithNewlines()
    {
        var csv = CsvWriter.ToCsv(new[] { Row("line1\nline2") });

        csv.Should().Be("\"line1\nline2\"\r\n");
    }

    [Fact]
    public void ToCsv_NullFieldBecomesEmpty()
    {
        var csv = CsvWriter.ToCsv(new[] { Row(null, "x") });

        csv.Should().Be(",x\r\n");
    }

    [Fact]
    public void ToCsvBytes_StartsWithUtf8Bom()
    {
        var bytes = CsvWriter.ToCsvBytes(new[] { Row("á") });

        bytes.Take(3).Should().Equal(Encoding.UTF8.GetPreamble());
    }
}
