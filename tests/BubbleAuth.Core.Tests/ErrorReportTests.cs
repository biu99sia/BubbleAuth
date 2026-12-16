using BubbleAuth.Core.Security;

namespace BubbleAuth.Core.Tests;

public class ErrorReportTests
{
    [Fact]
    public void KeepsExceptionChainAndFramesWithoutIncludingUserInput()
    {
        string seed = new('A', 32);
        void Fail() => throw new FormatException($"otpauth://totp/demo?secret={seed}");
        var inner = Assert.Throws<FormatException>(Fail);
        var outer = new InvalidOperationException(
            $"otpauth-migration://offline?data=payload\nSECRET=short\n{seed.ToLowerInvariant()}", inner);

        string report = ErrorReport.Format(outer);
        Assert.Contains($"System.InvalidOperationException (0x{outer.HResult:X8})", report);
        Assert.Contains($"System.FormatException (0x{inner.HResult:X8})", report);
        Assert.Contains(nameof(KeepsExceptionChainAndFramesWithoutIncludingUserInput), report);
        foreach (string value in new[] { "otpauth", "payload", "secret=", "short", seed })
            Assert.DoesNotContain(value, report, StringComparison.OrdinalIgnoreCase);
    }
}
