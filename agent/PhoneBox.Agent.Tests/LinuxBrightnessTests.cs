using PhoneBox.Agent;
using Xunit;

/// <summary>Brightness on Linux outside KDE Plasma: a laptop panel's backlight (sysfs, set through logind) and external
/// monitors over DDC/CI (ddcutil), as the deck lists them.</summary>
public sealed class LinuxBrightnessTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"phonebox-backlight-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    /// <summary>A backlight device as the kernel lays it out: its levels, and "device" pointing at its connector or not.</summary>
    private void Device(string name, int brightness, int max, string? connector = null, string enabled = "enabled")
    {
        var dir = Path.Combine(_root, "class", name);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "brightness"), $"{brightness}\n");
        File.WriteAllText(Path.Combine(dir, "max_brightness"), $"{max}\n");
        var target = Path.Combine(_root, "devices", connector ?? "LNXVIDEO:00");
        Directory.CreateDirectory(target);
        if (connector is not null) File.WriteAllText(Path.Combine(target, "enabled"), enabled + "\n");
        Directory.CreateSymbolicLink(Path.Combine(dir, "device"), target);
    }

    private (LinuxBacklight Backend, List<string> Calls) Backlight()
    {
        var calls = new List<string>();
        return (new LinuxBacklight(Path.Combine(_root, "class"), args => { calls.Add(string.Join(' ', args)); return ""; }), calls);
    }

    [Fact]
    public void ALaptopPanelIsListedByItsConnectorWithItsLevelInPercent()
    {
        Device("intel_backlight", 24000, 96000, "card1-eDP-1");
        Assert.Equal([new DeckMonitor("backlight:intel_backlight", "eDP-1 (built-in)", 25, 0, 0, 0)], Backlight().Backend.List());
    }

    // a closed lid, or the output turned off in the compositor (niri: eDP-1 "Disabled")
    [Fact]
    public void APanelWhoseOutputIsOffIsLeftOut()
    {
        Device("intel_backlight", 96000, 96000, "card1-eDP-1", enabled: "disabled");
        var (backend, calls) = Backlight();
        Assert.Empty(backend.List());
        Assert.False(backend.Set("backlight:intel_backlight", 50));
        Assert.Empty(calls);
    }

    [Fact]
    public void TheSamePanelOfferedTwiceKeepsTheOneTiedToItsConnector()
    {
        Device("acpi_video0", 5, 10);
        Device("intel_backlight", 48000, 96000, "card1-eDP-1");
        Assert.Equal("backlight:intel_backlight", Assert.Single(Backlight().Backend.List()).Id);
    }

    [Fact]
    public void APanelWithoutAConnectorIsStillListedWhenItIsTheOnlyOne()
    {
        Device("acpi_video0", 5, 10);
        Assert.Equal([new DeckMonitor("backlight:acpi_video0", "Built-in display", 50, 0, 0, 0)], Backlight().Backend.List());
    }

    [Fact]
    public void ASetGoesThroughLogindOnTheUsersSession()
    {
        Device("intel_backlight", 96000, 96000, "card1-eDP-1");
        var (backend, calls) = Backlight();
        Assert.True(backend.Set("backlight:intel_backlight", 40));
        Assert.Equal(["call org.freedesktop.login1 /org/freedesktop/login1/session/auto org.freedesktop.login1.Session SetBrightness ssu backlight intel_backlight 38400"], calls);

        // 0 % keeps one step of light: some panels switch the light off altogether at 0
        Assert.True(backend.Set("backlight:intel_backlight", 0));
        Assert.EndsWith(" intel_backlight 1", calls[^1]);
    }

    [Theory]
    [InlineData("backlight:amdgpu_bl0")]     // not on this computer
    [InlineData("backlight:../../intel_backlight")]
    [InlineData("kde:display0")]
    [InlineData("intel_backlight")]
    public void OnlyAListedPanelIsSet(string id)
    {
        Device("intel_backlight", 96000, 96000, "card1-eDP-1");
        var (backend, calls) = Backlight();
        Assert.False(backend.Set(id, 50));
        Assert.False(backend.Set("backlight:intel_backlight", 101));
        Assert.Empty(calls);
    }

    // ---- DDC/CI through ddcutil, as 2.x prints it: the laptop panel answers no DDC/CI and comes as an invalid display

    private const string Detect = """
        Invalid display
           I2C bus:             /dev/i2c-4
           DRM connector:       card1-eDP-1
           Monitor:             AUO:AU Optronics 0x4A99:

        Display 1
           I2C bus:             /dev/i2c-7
           DRM connector:       card1-DP-1
           Monitor:             BNQ:BenQ GW2791:PAR0059301Q

        Display 2
           I2C bus:             /dev/i2c-9
           DRM connector:       card1-HDMI-A-1
           Monitor:             XMI:Mi Monitor:

        """;

    private sealed class FakeDdc
    {
        public readonly List<string> Calls = [];
        public string? DetectOutput = Detect;
        public long Now = 1_000_000;
        public readonly Dictionary<string, string> Levels = new() { ["7"] = "VCP 10 C 70 100", ["9"] = "VCP 10 C 30 255" };

        public LinuxDdc Ddc() => new((_, args) =>
        {
            var line = string.Join(' ', args);
            Calls.Add(line);
            if (line == "detect --terse") return DetectOutput;
            if (args is ["--bus", var bus, "getvcp", "10", "--brief"]) return Levels.GetValueOrDefault(bus);
            if (args is ["--bus", _, "setvcp", "10", _]) return "";
            return null;
        }, () => Now);
    }

    [Fact]
    public void MonitorsThatAnswerDdcAreListedWithTheirLevelInPercent()
    {
        var fake = new FakeDdc();
        Assert.Equal(
        [
            new DeckMonitor("ddc:7", "BenQ GW2791", 70, 0, 0, 0),
            new DeckMonitor("ddc:9", "Mi Monitor", 12, 0, 0, 0),
        ], fake.Ddc().List(brightness: true));
    }

    // the deck asks with brightness off while no phone shows the brightness widget: no DDC/CI traffic at all
    [Fact]
    public void WithoutTheWidgetNothingTalksToTheMonitors()
    {
        var fake = new FakeDdc();
        var ddc = fake.Ddc();
        Assert.Empty(ddc.List(brightness: false));
        Assert.Empty(fake.Calls);

        ddc.List(brightness: true);
        fake.Calls.Clear();
        Assert.Equal([new DeckMonitor("ddc:7", "BenQ GW2791", null, 0, 0, 0), new DeckMonitor("ddc:9", "Mi Monitor", null, 0, 0, 0)],
            ddc.List(brightness: false));
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public void MonitorsAreFoundAtMostOnceAMinute()
    {
        var fake = new FakeDdc();
        var ddc = fake.Ddc();
        ddc.List(true);
        fake.Now += LinuxDdc.DetectEveryMs - 1;
        ddc.List(true);
        Assert.Single(fake.Calls, c => c == "detect --terse");
        fake.Now += 1;
        ddc.List(true);
        Assert.Equal(2, fake.Calls.Count(c => c == "detect --terse"));
    }

    [Fact]
    public void AFailedDetectKeepsTheMonitorsFoundLast()
    {
        var fake = new FakeDdc();
        var ddc = fake.Ddc();
        ddc.List(true);
        fake.DetectOutput = null;
        fake.Now += LinuxDdc.DetectEveryMs;
        Assert.Equal(2, ddc.List(true).Count);
    }

    [Fact]
    public void ASetUsesTheMonitorsOwnRangeAndReadsItOnce()
    {
        var fake = new FakeDdc();
        var ddc = fake.Ddc();
        ddc.List(true);
        fake.Calls.Clear();
        Assert.True(ddc.Set("ddc:9", 50));
        Assert.True(ddc.Set("ddc:7", 50));
        Assert.Equal(["--bus 9 setvcp 10 128", "--bus 7 setvcp 10 50"], fake.Calls);
    }

    [Theory]
    [InlineData("ddc:4")]   // the laptop panel: no DDC/CI
    [InlineData("ddc:12")]  // never found
    [InlineData("ddc:7 ")]
    [InlineData("ddc:-7")]
    [InlineData("backlight:intel_backlight")]
    public void OnlyAMonitorDdcutilFoundIsSet(string id)
    {
        var fake = new FakeDdc();
        var ddc = fake.Ddc();
        ddc.List(true);
        fake.Calls.Clear();
        Assert.False(ddc.Set(id, 50));
        Assert.False(ddc.Set("ddc:7", -1));
        Assert.Empty(fake.Calls);
    }

    [Fact]
    public void TwoMonitorsOfTheSameModelAreToldApartByTheirConnector()
    {
        var two = LinuxDdc.ParseDetect("""
            Display 1
               I2C bus:  /dev/i2c-3
               DRM_connector:           card0-DP-1
               Monitor:             DEL:DELL U2415:CFV9N7A9AN2L
            Display 2
               I2C bus:  /dev/i2c-5
               DRM_connector:           card0-DP-2
               Monitor:             DEL:DELL U2415:XYZ
            """);
        Assert.Equal([new LinuxDdc.Display(3, "DELL U2415 (DP-1)"), new LinuxDdc.Display(5, "DELL U2415 (DP-2)")], two);
    }

    [Theory]
    [InlineData("VCP 10 C 70 100", 70, 100)]
    [InlineData("VCP 10 c 0 255\n", 0, 255)]
    public void ALevelIsReadFromTheBriefAnswer(string output, int current, int max) =>
        Assert.Equal((current, max), LinuxDdc.ParseLevel(output));

    [Theory]
    [InlineData(null)]
    [InlineData("VCP 10 ERR")]
    [InlineData("VCP 10 C 5 0")]
    [InlineData("VCP 12 C 50 100")]
    public void AnUnexpectedLevelIsNone(string? output) => Assert.Null(LinuxDdc.ParseLevel(output));
}
