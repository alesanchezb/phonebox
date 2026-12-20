using PhoneBox.Agent;
using Xunit;

public sealed class PcBatteryTests
{
    [Theory]
    [InlineData(1, 9, 64, uint.MaxValue, "charging", null)]
    [InlineData(1, 1, 100, uint.MaxValue, "plugged", null)]
    [InlineData(0, 2, 17, 5400u, "battery", 5400u)]
    [InlineData(0, 4, 0, 0u, "battery", 0u)]
    [InlineData(255, 255, 64, uint.MaxValue, null, null)]
    public void ReadsWindowsChargeStatusAndOptionalLifetime(byte ac, byte flags, byte percent, uint life,
        string? status, uint? remaining) =>
        Assert.Equal(new PcBatteryReading(percent, status, remaining), SystemMonitor.ParseWindowsPcBattery(ac, flags, percent, life));

    [Theory]
    [InlineData(128, 100)]
    [InlineData(255, 255)]
    [InlineData(0, 101)]
    public void MissingBatteryOrInvalidPercentageIsNotZeroCharge(byte flags, byte percent) =>
        Assert.Null(SystemMonitor.ParseWindowsPcBattery(1, flags, percent, uint.MaxValue));

    [Theory]
    [InlineData("stat", "pcbattery", true, true)]
    [InlineData("gauge", "pcbattery", true, true)]
    [InlineData("chart", "pcbattery", true, true)]
    [InlineData("chart", "cpu", true, false)]
    [InlineData("stat", "pcbattery", false, false)]
    [InlineData("note", "pcbattery", true, false)]
    public void OnlyTheSupportedWidgetsOnEnabledPagesRequestTheBattery(string type, string metric, bool enabled, bool wanted)
    {
        var widget = new WidgetConfig { Type = type };
        if (type == "chart") widget.Set("metrics", new[] { "cpu", metric });
        else widget.Set("metric", metric);
        var cfg = new AgentConfig { Pages = [new PageConfig { Enabled = enabled, Widgets = [widget] }] };
        Assert.Equal(wanted, SystemMonitor.PcBatteryWanted(cfg));
    }

    private static Dictionary<string, string> Supply(params string[] pairs) =>
        pairs.Select(p => p.Split('=', 2)).ToDictionary(kv => kv[0], kv => kv[1]);

    private static readonly Dictionary<string, string> Mains = Supply("type=Mains", "online=1");
    private static readonly Dictionary<string, string> Unplugged = Supply("type=Mains", "online=0");

    private static PcBatteryReading? Linux(params Dictionary<string, string>[] supplies) => SystemMonitor.ParseLinuxPcBattery(supplies);

    [Fact]
    public void ALaptopHeldAtItsChargeThresholdIsPluggedIn()
    {
        // a Lenovo with conservation mode: "Not charging" at 83 % on the charger, no draw
        var battery = Supply("type=Battery", "present=1", "status=Not charging", "capacity=83",
            "energy_now=29680000", "energy_full=35630000", "power_now=0");
        Assert.Equal(new PcBatteryReading(83, "plugged", null), Linux(battery, Mains));
    }

    [Fact]
    public void OnBatteryTheTimeLeftComesFromTheDraw()
    {
        var battery = Supply("type=Battery", "status=Discharging", "energy_now=20000000", "energy_full=40000000", "power_now=10000000");
        Assert.Equal(new PcBatteryReading(50, "battery", 7200u), Linux(battery, Unplugged));
        // a driver without energy values: charge over current, whatever the current's sign
        var charge = Supply("type=Battery", "status=Discharging", "charge_now=3000000", "charge_full=4000000", "current_now=-1500000");
        Assert.Equal(new PcBatteryReading(75, "battery", 7200u), Linux(charge));
        // a draw too small to measure says nothing about the time left
        var idle = Supply("type=Battery", "status=Discharging", "energy_now=20000000", "energy_full=40000000", "power_now=1000");
        Assert.Equal(new PcBatteryReading(50, "battery", null), Linux(idle, Unplugged));
    }

    [Fact]
    public void ChargingShowsNoTimeLeft()
    {
        var battery = Supply("type=Battery", "status=Charging", "energy_now=30000000", "energy_full=40000000", "power_now=20000000");
        Assert.Equal(new PcBatteryReading(75, "charging", null), Linux(battery, Mains));
        // a USB-C charger with no Mains supply still says Charging through the battery
        Assert.Equal("charging", Linux(battery)?.Status);
    }

    [Fact]
    public void TwoBatteriesCountByTheirSize()
    {
        var small = Supply("type=Battery", "status=Discharging", "energy_now=10000000", "energy_full=20000000", "power_now=5000000");
        var large = Supply("type=Battery", "status=Unknown", "energy_now=40000000", "energy_full=40000000", "power_now=0");
        Assert.Equal(new PcBatteryReading(83, "battery", 36000u), Linux(small, large, Unplugged));
        // without energy or charge values, the capacities' mean
        Assert.Equal(60, Linux(Supply("type=Battery", "capacity=40"), Supply("type=Battery", "capacity=80"))?.Percent);
    }

    [Fact]
    public void PeripheralAndAbsentBatteriesAreNotTheComputers()
    {
        var mouse = Supply("type=Battery", "scope=Device", "status=Discharging", "capacity=12");
        var empty = Supply("type=Battery", "present=0", "capacity=0");
        Assert.Null(Linux(mouse, empty, Mains));
        var laptop = Supply("type=Battery", "scope=System", "status=Full", "capacity=100");
        // no Mains supply: a full battery is on the charger
        Assert.Equal(new PcBatteryReading(100, "plugged", null), Linux(mouse, laptop));
        Assert.Null(Linux(Supply("type=Battery", "status=Discharging")));            // no level at all
    }

    [Fact]
    public void SuppliesAreReadThroughTheirLinksAndMissingValuesAreLeftOut()
    {
        if (OperatingSystem.IsWindows()) return; // a symbolic link needs Developer Mode there, and sysfs is Linux's
        var root = Directory.CreateTempSubdirectory("pb-power-");
        try
        {
            var devices = root.CreateSubdirectory("devices");
            var classDir = root.CreateSubdirectory("class");
            var bat = devices.CreateSubdirectory("BAT0");
            File.WriteAllText(Path.Combine(bat.FullName, "type"), "Battery\n");
            File.WriteAllText(Path.Combine(bat.FullName, "status"), "Discharging\n");
            File.WriteAllText(Path.Combine(bat.FullName, "capacity"), "41\n");
            var ac = devices.CreateSubdirectory("AC");
            File.WriteAllText(Path.Combine(ac.FullName, "type"), "Mains\n");
            File.WriteAllText(Path.Combine(ac.FullName, "online"), "0\n");
            // sysfs lists each supply as a link to its device's folder
            File.CreateSymbolicLink(Path.Combine(classDir.FullName, "BAT0"), bat.FullName);
            File.CreateSymbolicLink(Path.Combine(classDir.FullName, "AC"), ac.FullName);

            var supplies = SystemMonitor.LinuxPowerSupplies(classDir.FullName);
            Assert.Equal(2, supplies.Count);
            Assert.Equal("Mains", supplies[0]["type"]);                                // in name order: AC, BAT0
            Assert.False(supplies[1].ContainsKey("energy_now"));
            Assert.Equal(new PcBatteryReading(41, "battery", null), SystemMonitor.ParseLinuxPcBattery(supplies));
            Assert.Empty(SystemMonitor.LinuxPowerSupplies(Path.Combine(root.FullName, "missing")));
        }
        finally { root.Delete(recursive: true); }
    }
}
