using BreakSystem.Web.Services;
using FluentAssertions;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class CaptchaServiceTests
{
    private readonly CaptchaService _sut = new();
    private const string Charset = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    [Fact]
    public void Generate_ProducesFiveCharacterCode()
    {
        var result = _sut.Generate();
        result.Code.Should().HaveLength(5);
    }

    [Fact]
    public void Generate_CodeUsesUnambiguousCharsetOnly()
    {
        var result = _sut.Generate();

        // Charset deliberado: sin I, O, 0, 1, L para evitar confusión visual.
        result.Code.Should().MatchRegex("^[A-HJ-NP-Z2-9]{5}$");
        result.Code.ToCharArray().Should().OnlyContain(c => Charset.Contains(c));
    }

    [Fact]
    public void Generate_ProducesValidSvgWrapper()
    {
        var result = _sut.Generate();
        result.Svg.Should().StartWith("<svg");
        result.Svg.Should().EndWith("</svg>");
        result.Svg.Should().Contain("<text");
    }

    [Fact]
    public void Generate_ConsecutiveCodes_AreNotAlwaysEqual()
    {
        // Con RNG criptográfico, 20 generaciones de un código de 5 chars
        // prácticamente nunca son todas idénticas.
        var codes = Enumerable.Range(0, 20).Select(_ => _sut.Generate().Code).ToHashSet();
        codes.Count.Should().BeGreaterThan(1);
    }
}
