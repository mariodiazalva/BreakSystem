using BreakSystem.Web.Services;
using FluentAssertions;
using Xunit;

namespace BreakSystem.Web.Tests.Services;

public class LoginAttemptTrackerTests
{
    [Fact]
    public void IsLockedOut_NewKey_ReturnsFalse()
    {
        var tracker = new LoginAttemptTracker();

        var locked = tracker.IsLockedOut("nobody@local|127.0.0.1", out var remaining);

        locked.Should().BeFalse();
        remaining.Should().Be(TimeSpan.Zero);
    }

    [Fact]
    public void RegisterFailure_BelowThreshold_DoesNotLock()
    {
        var tracker = new LoginAttemptTracker();
        var key = LoginAttemptTracker.BuildKey("user@local", "10.0.0.1");

        for (var i = 0; i < 4; i++)
        {
            tracker.RegisterFailure(key);
        }

        tracker.IsLockedOut(key, out _).Should().BeFalse();
    }

    [Fact]
    public void RegisterFailure_AtThreshold_LocksOut()
    {
        var tracker = new LoginAttemptTracker();
        var key = LoginAttemptTracker.BuildKey("user@local", "10.0.0.1");

        for (var i = 0; i < 5; i++)
        {
            tracker.RegisterFailure(key);
        }

        var locked = tracker.IsLockedOut(key, out var remaining);

        locked.Should().BeTrue();
        remaining.Should().BeGreaterThan(TimeSpan.Zero);
        remaining.Should().BeLessThanOrEqualTo(TimeSpan.FromMinutes(10));
    }

    [Fact]
    public void Reset_AfterLockout_ClearsState()
    {
        var tracker = new LoginAttemptTracker();
        var key = LoginAttemptTracker.BuildKey("user@local", "10.0.0.1");
        for (var i = 0; i < 5; i++) tracker.RegisterFailure(key);
        tracker.IsLockedOut(key, out _).Should().BeTrue();

        tracker.Reset(key);

        tracker.IsLockedOut(key, out _).Should().BeFalse();
    }

    [Theory]
    [InlineData("User@Local", "1.1.1.1", "user@local|1.1.1.1")]
    [InlineData("  ADMIN@x  ", null, "admin@x|?")]
    [InlineData(null, "2.2.2.2", "|2.2.2.2")]
    public void BuildKey_NormalizesEmailAndHandlesNullIp(string? email, string? ip, string expected)
    {
        LoginAttemptTracker.BuildKey(email, ip).Should().Be(expected);
    }

    [Fact]
    public void BuildKey_IsCaseInsensitiveForLockoutLookup()
    {
        var tracker = new LoginAttemptTracker();
        var lower = LoginAttemptTracker.BuildKey("mix@local", "9.9.9.9");
        for (var i = 0; i < 5; i++) tracker.RegisterFailure(lower);

        // El diccionario usa OrdinalIgnoreCase: una clave con distinta capitalización
        // del segmento IP/host debe resolver al mismo estado de bloqueo.
        tracker.IsLockedOut(lower.ToUpperInvariant(), out _).Should().BeTrue();
    }
}
