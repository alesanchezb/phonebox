using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace PhoneBox.Agent;

public sealed record PcBatteryReading(int Percent, string? Status, uint? SecondsRemaining);

public sealed partial class SystemMonitor
{
    // Read once per sample, and only while an enabled page shows the metric.
    private PcBatteryReading? PcBatteryIfShown() =>
        config is not null && PcBatteryWanted(config.Get()) ? ReadPcBattery() : null;

    private static PcBatteryReading? ReadPcBattery() =>
        OperatingSystem.IsWindows() ? ReadWindowsPcBattery()
        : OperatingSystem.IsLinux() ? ParseLinuxPcBattery(LinuxPowerSupplies(LinuxPowerSupplyRoot))
        : null;

    internal static bool PcBatteryWanted(AgentConfig cfg) => cfg.Widgets(enabledPagesOnly: true).Any(w => w.Type switch
    {
        "stat" or "gauge" => w.Str("metric") == "pcbattery",
        "chart" => w.Opt("metrics") is { ValueKind: JsonValueKind.Array } series
            && series.EnumerateArray().Any(v => v.ValueKind == JsonValueKind.String && v.GetString() == "pcbattery"),
        _ => false,
    });

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemPowerStatus
    {
        public byte AcLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

    private static PcBatteryReading? ReadWindowsPcBattery() =>
        GetSystemPowerStatus(out var status)
            ? ParseWindowsPcBattery(status.AcLineStatus, status.BatteryFlag, status.BatteryLifePercent, status.BatteryLifeTime)
            : null;

    internal static PcBatteryReading? ParseWindowsPcBattery(byte acLine, byte flags, byte percent, uint lifeSeconds)
    {
        // 255 means unknown, not that every flag bit is set.
        if (percent > 100 || (flags != 255 && (flags & 128) != 0)) return null;
        var status = flags != 255 && (flags & 8) != 0 ? "charging"
            : acLine == 1 ? "plugged" : acLine == 0 ? "battery" : null;
        return new PcBatteryReading(percent, status, lifeSeconds == uint.MaxValue ? null : lifeSeconds);
    }

    internal const string LinuxPowerSupplyRoot = "/sys/class/power_supply";

    /// <summary>The attributes of a power supply the Linux reading uses (each one a file of its folder).</summary>
    private static readonly string[] LinuxPowerAttributes =
        ["type", "scope", "present", "online", "status", "capacity", "energy_now", "energy_full", "charge_now", "charge_full",
         "power_now", "current_now"];

    /// <summary>
    /// The power supplies under <paramref name="root"/> (each entry a link to its device's folder), with the attributes the
    /// reading uses; an attribute the driver lacks, or one it cannot read now, is left out.
    /// </summary>
    internal static List<Dictionary<string, string>> LinuxPowerSupplies(string root)
    {
        var supplies = new List<Dictionary<string, string>>();
        IEnumerable<string> entries;
        try { entries = Directory.EnumerateFileSystemEntries(root).Order(StringComparer.Ordinal).ToList(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return supplies; }
        foreach (var dir in entries)
        {
            var supply = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var name in LinuxPowerAttributes)
            {
                // a battery's driver may refuse one value (ENODATA) while it reads the others
                try { supply[name] = File.ReadAllText(Path.Combine(dir, name)).Trim(); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
            supplies.Add(supply);
        }
        return supplies;
    }

    /// <summary>
    /// The computer's battery from Linux power supplies: its own batteries (a mouse's or a headset's says
    /// <c>scope=Device</c>), the charge summed by energy (else by charge, else the capacities' mean) so two batteries count
    /// by their size, charging when one charges, plugged in while the charger is online (or the batteries say Full or Not
    /// charging, as a charge threshold leaves them), on battery otherwise, and the time left only on battery, as on
    /// Windows. Null without a battery.
    /// </summary>
    internal static PcBatteryReading? ParseLinuxPcBattery(IReadOnlyList<IReadOnlyDictionary<string, string>> supplies)
    {
        var batteries = supplies.Where(s => Is(s, "type", "Battery") && !Is(s, "scope", "Device") && !Is(s, "present", "0")).ToList();
        if (batteries.Count == 0) return null;
        var percent = Ratio(batteries, "energy_now", "energy_full") ?? Ratio(batteries, "charge_now", "charge_full")
            ?? (batteries.Select(b => Number(b, "capacity")).ToList() is var caps && caps.All(c => c is not null)
                ? caps.Average(c => c!.Value) : (double?)null);
        if (percent is not { } p || double.IsNaN(p)) return null;
        var statuses = batteries.Select(b => b.GetValueOrDefault("status")).ToList();
        var mains = supplies.Where(s => Is(s, "type", "Mains")).ToList();
        bool? onMains = mains.Count == 0 ? null : mains.Any(s => Is(s, "online", "1"));
        var status = statuses.Contains("Charging") ? "charging"
            : onMains == true ? "plugged"
            : onMains == false || statuses.Contains("Discharging") ? "battery"
            : statuses.All(s => s is "Full" or "Not charging") ? "plugged"
            : null;
        var left = status == "battery" ? Hours(batteries, "energy_now", "power_now") ?? Hours(batteries, "charge_now", "current_now") : null;
        return new PcBatteryReading((int)Math.Round(Math.Clamp(p, 0, 100)), status,
            left is { } h && h > 0 && h <= MaxHoursLeft ? (uint)Math.Round(h * 3600) : null);
    }

    /// <summary>A longer estimate comes from a draw too small to measure, not from a battery that lasts that long.</summary>
    private const double MaxHoursLeft = 100;

    private static bool Is(IReadOnlyDictionary<string, string> s, string key, string value) =>
        s.TryGetValue(key, out var v) && v == value;

    private static long? Number(IReadOnlyDictionary<string, string> s, string key) =>
        s.TryGetValue(key, out var v) && long.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : null;

    /// <summary>The batteries' summed <paramref name="now"/> over their summed <paramref name="full"/>, in percent, when every
    /// battery has both.</summary>
    private static double? Ratio(List<IReadOnlyDictionary<string, string>> batteries, string now, string full)
    {
        long sumNow = 0, sumFull = 0;
        foreach (var b in batteries)
        {
            if (Number(b, now) is not { } n || Number(b, full) is not { } f) return null;
            sumNow += n; sumFull += f;
        }
        return sumFull > 0 ? 100.0 * sumNow / sumFull : null;
    }

    /// <summary>Hours until empty: the stored energy (µWh) over the draw (µW), or the charge (µAh) over the current (µA).
    /// A driver may give the draw a sign while discharging.</summary>
    private static double? Hours(List<IReadOnlyDictionary<string, string>> batteries, string stored, string draw)
    {
        long sumStored = 0, sumDraw = 0;
        foreach (var b in batteries)
        {
            if (Number(b, stored) is not { } st || Number(b, draw) is not { } d) return null;
            sumStored += st; sumDraw += Math.Abs(d);
        }
        return sumDraw > 0 ? (double)sumStored / sumDraw : null;
    }
}
