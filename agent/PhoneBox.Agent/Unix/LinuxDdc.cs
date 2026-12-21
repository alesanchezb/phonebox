using System.Globalization;
using System.Text.RegularExpressions;

namespace PhoneBox.Agent;

/// <summary>
/// External monitors' brightness on Linux outside KDE Plasma (whose PowerDevil already does this): DDC/CI through
/// <c>ddcutil</c>, VCP feature 0x10. It needs ddcutil and access to the monitors' I2C buses: the <c>i2c-dev</c> module,
/// and ddcutil's own udev rule, which gives the logged-in user access. Finding the monitors takes ddcutil a second or
/// two, so it is done at most once a minute, and only while a phone shows the brightness widget (the deck asks with
/// brightness on only then): otherwise the monitors found last are listed without a level and nothing talks to them.
/// Without ddcutil nothing is listed.
/// </summary>
internal sealed partial class LinuxDdc(Func<int, IReadOnlyList<string>, string?> ddcutil, Func<long>? now = null)
{
    /// <summary>The ids handed to the phone: "ddc:" and the monitor's I2C bus number.</summary>
    internal const string Prefix = "ddc:";
    internal const long DetectEveryMs = 60_000;

    private readonly Func<long> _now = now ?? (() => Environment.TickCount64);
    private readonly Lock _gate = new();
    private List<Display> _displays = [];
    private long? _detectedAt;
    // each monitor's brightness range, once read: a slider drag sends a set after a set, and each would read it again
    private readonly Dictionary<int, int> _max = [];

    /// <summary>The backend on Linux, or null. ddcutil is looked for at each detect, so one installed later is used
    /// without restarting the agent.</summary>
    public static LinuxDdc? TryCreate() =>
        OperatingSystem.IsLinux() ? new((timeoutMs, args) => Sh.RunWithTimeout(timeoutMs, "ddcutil", [.. args])) : null;

    /// <summary>The monitors that answer DDC/CI; with <paramref name="brightness"/> each one's level, read from it.</summary>
    public IReadOnlyList<DeckMonitor> List(bool brightness)
    {
        var displays = Displays(detect: brightness);
        return displays.Select(d => new DeckMonitor(Prefix + d.Bus.ToString(CultureInfo.InvariantCulture), d.Name,
            brightness && Level(d.Bus) is { } level ? KdeBrightness.Percent(level.Current, level.Max) : null, 0, 0, 0)).ToArray();
    }

    /// <summary>Sets a monitor found by <see cref="List"/> to <paramref name="percent"/> of its brightness range.</summary>
    public bool Set(string id, int percent)
    {
        if (percent is < 0 or > 100 || !id.StartsWith(Prefix, StringComparison.Ordinal)
            || !int.TryParse(id[Prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var bus)) return false;
        // only a bus ddcutil found: the id comes from the phone
        if (!Displays(detect: false).Any(d => d.Bus == bus)) return false;
        int? known;
        lock (_gate) known = _max.TryGetValue(bus, out var m) ? m : null;
        if ((known ?? Level(bus)?.Max) is not { } max) return false;
        var value = (int)Math.Round(max * percent / 100d);
        return ddcutil(5_000, ["--bus", Bus(bus), "setvcp", "10", value.ToString(CultureInfo.InvariantCulture)]) is not null;
    }

    private List<Display> Displays(bool detect)
    {
        lock (_gate)
        {
            if (!detect || (_detectedAt is { } at && _now() - at < DetectEveryMs)) return _displays;
            _detectedAt = _now();
        }
        // outside the lock: a detect takes seconds, and a brightness set meanwhile uses the monitors found last.
        // A detect that fails (ddcutil missing, a bus that hung) keeps them too.
        if (ddcutil(15_000, ["detect", "--terse"]) is not { } output) lock (_gate) return _displays;
        var found = ParseDetect(output);
        lock (_gate) return _displays = found;
    }

    private (int Current, int Max)? Level(int bus)
    {
        var level = ParseLevel(ddcutil(5_000, ["--bus", Bus(bus), "getvcp", "10", "--brief"]));
        if (level is { } l) lock (_gate) _max[bus] = l.Max;
        return level;
    }

    private static string Bus(int bus) => bus.ToString(CultureInfo.InvariantCulture);

    internal sealed record Display(int Bus, string Name);

    /// <summary>
    /// The monitors in <c>ddcutil detect --terse</c>: one block per display, "Display 1" then indented "I2C bus:",
    /// "DRM connector:" and "Monitor: MFG:Model:Serial" lines. "Invalid display" blocks (a panel without DDC/CI, a
    /// monitor that did not answer) are left out. Two monitors of the same model are told apart by their connector.
    /// </summary>
    internal static List<Display> ParseDetect(string output)
    {
        var found = new List<(int Bus, string Model, string? Connector)>();
        int? bus = null; string? model = null, connector = null; var valid = false;
        void Flush()
        {
            if (valid && bus is { } b) found.Add((b, model ?? "", connector));
            bus = null; model = null; connector = null; valid = false;
        }
        foreach (var raw in output.Split('\n'))
        {
            var line = raw.TrimEnd();
            if (line.Length == 0) continue;
            if (!char.IsWhiteSpace(line[0]))
            {
                Flush();
                valid = DisplayHeader().IsMatch(line);
                continue;
            }
            var (key, value) = line.Trim().Split(':', 2) is [var k, var v] ? (k.Trim(), v.Trim()) : ("", "");
            if (key == "I2C bus" && BusPath().Match(value) is { Success: true } m)
                bus = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            else if (key is "DRM connector" or "DRM_connector" && ConnectorName().Match(value) is { Success: true } c)
                connector = c.Groups[1].Value;
            else if (key == "Monitor")
            {
                // MFG:Model:Serial; the model is what people know a monitor by
                var parts = value.Split(':');
                model = parts.Length > 1 && parts[1].Trim().Length > 0 ? parts[1].Trim() : parts[0].Trim();
            }
        }
        Flush();
        return found.Select(d =>
        {
            var name = d.Model.Length > 0 ? d.Model : d.Connector ?? $"Monitor on bus {d.Bus}";
            if (d.Model.Length > 0 && d.Connector is not null && found.Count(o => o.Model == d.Model) > 1) name += $" ({d.Connector})";
            return new Display(d.Bus, name.Length > 80 ? name[..80] : name);
        }).ToList();
    }

    /// <summary>A continuous feature from <c>getvcp --brief</c>: "VCP 10 C 70 100" is 70 of 100.</summary>
    internal static (int Current, int Max)? ParseLevel(string? output)
    {
        if (output is null) return null;
        var m = BriefLevel().Match(output);
        if (!m.Success) return null;
        var current = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        var max = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
        return max > 0 ? (current, max) : null;
    }

    [GeneratedRegex(@"^Display \d+$")]
    private static partial Regex DisplayHeader();

    [GeneratedRegex(@"^/dev/i2c-(\d{1,4})$")]
    private static partial Regex BusPath();

    [GeneratedRegex(@"^card\d+-(\S+)$")]
    private static partial Regex ConnectorName();

    [GeneratedRegex(@"^VCP\s+10\s+C\s+(\d{1,5})\s+(\d{1,5})\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex BriefLevel();
}
