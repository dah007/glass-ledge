using GlassLedge.Core.Services;

namespace GlassLedge.Tests;

public sealed class RestartCoordinatorTests
{
    [Fact]
    public void BuildRestartArgs_ProducesAParsablePidArgument()
    {
        var args = RestartCoordinator.BuildRestartArgs(1234);

        Assert.True(RestartCoordinator.TryParseWaitPid(args, out var pid));
        Assert.Equal(1234, pid);
    }

    [Fact]
    public void TryParseWaitPid_ReturnsFalseForUnrelatedArgs()
    {
        Assert.False(RestartCoordinator.TryParseWaitPid(["--something-else"], out _));
    }

    [Fact]
    public void TryParseWaitPid_ReturnsFalseForEmptyArgs()
    {
        Assert.False(RestartCoordinator.TryParseWaitPid([], out _));
    }

    [Fact]
    public void TryParseWaitPid_ReturnsFalseForANonNumericPid()
    {
        Assert.False(RestartCoordinator.TryParseWaitPid(["--restart-wait=notanumber"], out _));
    }
}
