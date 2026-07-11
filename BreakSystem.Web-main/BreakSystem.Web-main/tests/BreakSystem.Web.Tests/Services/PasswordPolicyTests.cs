using BreakSystem.Web.Services;
using FluentAssertions;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class PasswordPolicyTests
{
    [Theory]
    [InlineData("Abcdef1g")]
    [InlineData("Str0ngPassword")]
    [InlineData("P4ssw0rd!")]
    public void Validate_StrongPasswords_AreValid(string password)
    {
        PasswordPolicy.IsValid(password).Should().BeTrue();
        PasswordPolicy.Validate(password).Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short1A")]      // < 8
    [InlineData("alllower1")]    // sin mayúscula
    [InlineData("ALLUPPER1")]    // sin minúscula
    [InlineData("NoDigitsHere")] // sin número
    public void Validate_WeakPasswords_AreInvalid(string? password)
    {
        PasswordPolicy.IsValid(password).Should().BeFalse();
        PasswordPolicy.Validate(password).Should().NotBeEmpty();
    }

    [Fact]
    public void Validate_TooLong_IsInvalid()
    {
        var password = "Aa1" + new string('x', PasswordPolicy.MaxLength);
        PasswordPolicy.IsValid(password).Should().BeFalse();
    }
}
