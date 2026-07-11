using System.Text;
using BreakSystem.Web.Services;
using FluentAssertions;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class TotpServiceTests
{
    // Semilla de los vectores de prueba oficiales (RFC 6238, Apéndice B) para HMAC-SHA1.
    private static readonly byte[] RfcSeed = Encoding.ASCII.GetBytes("12345678901234567890");

    [Theory]
    [InlineData(59L, "94287082")]
    [InlineData(1111111109L, "07081804")]
    [InlineData(1111111111L, "14050471")]
    [InlineData(1234567890L, "89005924")]
    [InlineData(2000000000L, "69279037")]
    [InlineData(20000000000L, "65353130")]
    public void ComputeCode_MatchesRfc6238TestVectors(long unixTime, string expected)
    {
        var counter = unixTime / 30;
        var code = TotpService.ComputeCode(RfcSeed, counter, digits: 8);
        code.Should().Be(expected);
    }

    [Fact]
    public void Base32_RoundTrip_PreservesBytes()
    {
        var original = new byte[] { 1, 2, 3, 4, 5, 200, 255, 0, 42, 17 };
        var encoded = TotpService.Base32Encode(original);
        var decoded = TotpService.Base32Decode(encoded);
        decoded.Should().Equal(original);
    }

    [Fact]
    public void GenerateSecret_ProducesDecodableBase32()
    {
        var sut = new TotpService();
        var secret = sut.GenerateSecret();

        secret.Should().NotBeNullOrWhiteSpace();
        var act = () => TotpService.Base32Decode(secret);
        act.Should().NotThrow();
        TotpService.Base32Decode(secret).Should().HaveCount(20); // 160 bits
    }

    [Fact]
    public void Verify_CurrentCode_Succeeds()
    {
        var sut = new TotpService();
        var secret = sut.GenerateSecret();
        var key = TotpService.Base32Decode(secret);
        var counter = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30;
        var code = TotpService.ComputeCode(key, counter);

        sut.Verify(secret, code).Should().BeTrue();
    }

    [Fact]
    public void Verify_WrongCode_Fails()
    {
        var sut = new TotpService();
        var secret = sut.GenerateSecret();

        sut.Verify(secret, "000000").Should().BeFalse();
        sut.Verify(secret, "12345").Should().BeFalse();   // longitud incorrecta
        sut.Verify(secret, null).Should().BeFalse();
        sut.Verify(null, "123456").Should().BeFalse();
    }

    [Fact]
    public void BuildOtpAuthUri_ContainsIssuerAndSecret()
    {
        var sut = new TotpService();
        var uri = sut.BuildOtpAuthUri("ABCDEFGHIJKLMNOP", "user@local");

        uri.Should().StartWith("otpauth://totp/");
        uri.Should().Contain("secret=ABCDEFGHIJKLMNOP");
        uri.Should().Contain("issuer=BreakSystem");
        uri.Should().Contain("digits=6");
        uri.Should().Contain("period=30");
    }
}
