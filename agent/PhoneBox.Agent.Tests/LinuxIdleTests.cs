using PhoneBox.Agent;
using Xunit;

/// <summary>The idle time on Linux, which was always 0 on Wayland (Only when I am away never sent a prompt).</summary>
public sealed class LinuxIdleTests
{
    private const long Now = 1_800_000_000_000_000; // Unix microseconds

    [Fact]
    public void SwayidleLinesGiveTheTimeSinceTheUserStopped()
    {
        var lines = new IdleLines();
        Assert.Equal(0, lines.Seconds(1_000));
        // swayidle prints "idle" once the user has been idle for WatchAfterSeconds: they stopped that long before
        lines.Line("idle", 100_000);
        Assert.Equal(LinuxIdle.WatchAfterSeconds + 50, lines.Seconds(150_000));
        // a second "idle" (another timeout) does not move the start
        lines.Line("idle", 120_000);
        Assert.Equal(LinuxIdle.WatchAfterSeconds + 50, lines.Seconds(150_000));
        lines.Line("active\n", 160_000);
        Assert.Equal(0, lines.Seconds(170_000));
    }

    [Fact]
    public void ANewWatchForgetsWhatTheLastOneSaid()
    {
        var lines = new IdleLines();
        lines.Line("idle", 100_000);
        lines.Reset();
        Assert.Equal(0, lines.Seconds(500_000));
        lines.Line("something else", 500_000);
        Assert.Equal(0, lines.Seconds(600_000));
    }

    [Fact]
    public void MutterRepliesInMilliseconds()
    {
        Assert.Equal(12.345, LinuxIdle.ParseMutter("t 12345\n"));
        Assert.Null(LinuxIdle.ParseMutter(null)); // not GNOME: busctl failed
        Assert.Null(LinuxIdle.ParseMutter("u 12"));
        Assert.Null(LinuxIdle.ParseMutter("t -1"));
    }

    // loginctl show-session on niri without swayidle's idlehint: nothing sets the hints
    [Fact]
    public void LogindHintsAreRead()
    {
        Assert.Equal(new LogindState(false, null), LinuxIdle.ParseLogind("IdleHint=no\nIdleSinceHint=0\nLockedHint=no\n"));
        Assert.Equal(new LogindState(true, null), LinuxIdle.ParseLogind("IdleHint=no\nIdleSinceHint=0\nLockedHint=yes"));
        Assert.Equal(new LogindState(false, Now - 300_000_000),
            LinuxIdle.ParseLogind($"IdleHint=yes\nIdleSinceHint={Now - 300_000_000}\nLockedHint=no"));
        // an idle hint without a time says nothing about how long
        Assert.Equal(new LogindState(false, null), LinuxIdle.ParseLogind("IdleHint=yes\nIdleSinceHint=0\nLockedHint=no"));
        Assert.Null(LinuxIdle.ParseLogind(null));
        Assert.Null(LinuxIdle.ParseLogind("Failed to get session"));
    }

    [Fact]
    public void ALockedSessionCountsAsAway()
    {
        Assert.Equal(0, LinuxIdle.Combine(null, null, Now)); // nothing knows: at the PC, as before
        Assert.Equal(Idle.AwaySeconds, LinuxIdle.Combine(3, new LogindState(true, null), Now));
        Assert.Equal(600, LinuxIdle.Combine(600, new LogindState(true, null), Now)); // a longer input idle time is kept
        Assert.Equal(3, LinuxIdle.Combine(3, new LogindState(false, null), Now));
    }

    [Fact]
    public void LogindsIdleHintCountsWhenItIsTheLonger()
    {
        var idleFiveMinutes = new LogindState(false, Now - 300_000_000);
        Assert.Equal(300, LinuxIdle.Combine(0, idleFiveMinutes, Now));
        Assert.Equal(400, LinuxIdle.Combine(400, idleFiveMinutes, Now));
        Assert.Equal(0, LinuxIdle.Combine(0, new LogindState(false, Now + 5_000_000), Now)); // a hint from the future
    }

    [Fact]
    public void AnX11DisplayInsideWaylandIsNotTakenForX11()
    {
        // niri with xwayland-satellite, or any XWayland: DISPLAY is set too, but xprintidle would only see X11 apps
        var niri = new Dictionary<string, string> { ["WAYLAND_DISPLAY"] = "wayland-1", ["DISPLAY"] = ":1" };
        Assert.True(LinuxIdle.Wayland(k => niri.GetValueOrDefault(k)));
        Assert.True(LinuxIdle.Wayland(k => k == "XDG_SESSION_TYPE" ? "wayland" : null));
        var x11 = new Dictionary<string, string> { ["DISPLAY"] = ":0", ["XDG_SESSION_TYPE"] = "x11" };
        Assert.False(LinuxIdle.Wayland(k => x11.GetValueOrDefault(k)));
    }
}
