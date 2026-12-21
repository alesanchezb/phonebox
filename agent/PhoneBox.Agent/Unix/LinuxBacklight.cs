using System.Globalization;
using System.Text.RegularExpressions;

namespace PhoneBox.Agent;

/// <summary>
/// A laptop panel's brightness on Linux outside KDE Plasma: the kernel's backlight devices in /sys/class/backlight, read
/// there and set through logind's <c>SetBrightness</c> on the user's session (<c>session/auto</c>, which for the agent's
/// systemd service is the user's display session). That needs no root and no <c>video</c> group, unlike writing the
/// file. A panel whose output is switched off (a closed lid, an output disabled in the compositor) is left out, and when
/// the kernel offers the same panel twice (a firmware device next to the GPU's own) only the one tied to a connector stays.
/// </summary>
internal sealed partial class LinuxBacklight(string root, Func<IReadOnlyList<string>, string?> busctl)
{
    /// <summary>The ids handed to the phone: "backlight:" and the kernel's device name ("intel_backlight").</summary>
    internal const string Prefix = "backlight:";

    /// <summary>The backend on Linux with backlight devices and busctl, or null.</summary>
    public static LinuxBacklight? TryCreate() =>
        OperatingSystem.IsLinux() && Directory.Exists("/sys/class/backlight") && Sh.Which("busctl") is not null
            ? new("/sys/class/backlight", args => Sh.Run("busctl", ["--system", .. args]))
            : null;

    /// <summary>Every panel that is on, with its level in percent.</summary>
    public IReadOnlyList<DeckMonitor> List() =>
        Panels().Select(p => new DeckMonitor(Prefix + p.Name, p.Label, KdeBrightness.Percent(p.Brightness, p.Max), 0, 0, 0)).ToArray();

    /// <summary>Sets a panel listed by <see cref="List"/> to <paramref name="percent"/> of its range.</summary>
    public bool Set(string id, int percent)
    {
        if (percent is < 0 or > 100 || !id.StartsWith(Prefix, StringComparison.Ordinal)) return false;
        var name = id[Prefix.Length..];
        // only a panel listed right now: the id comes from the phone
        if (Panels().FirstOrDefault(p => p.Name == name) is not { Max: > 0 } panel) return false;
        // at least one step: 0 switches some panels' light off altogether, which is not a brightness
        var level = Math.Max(1, (int)Math.Round(panel.Max * percent / 100d));
        return busctl(["call", "org.freedesktop.login1", "/org/freedesktop/login1/session/auto", "org.freedesktop.login1.Session",
            "SetBrightness", "ssu", "backlight", name, level.ToString(CultureInfo.InvariantCulture)]) is not null;
    }

    private List<Panel> Panels()
    {
        var found = new List<Panel>();
        try
        {
            if (!Directory.Exists(root)) return found;
            foreach (var dir in Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal))
                if (Read(dir) is { } panel) found.Add(panel);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
        return Choose(found);
    }

    /// <summary>The panels to show: those tied to a connector when there are any, every one otherwise.</summary>
    internal static List<Panel> Choose(List<Panel> panels) =>
        panels.Any(p => p.Connector is not null) ? panels.Where(p => p.Connector is not null).ToList() : panels;

    /// <summary>One backlight device, or null when it can't be read or its output is switched off.</summary>
    internal static Panel? Read(string dir)
    {
        var name = Path.GetFileName(dir);
        if (!SafeName().IsMatch(name)) return null;
        if (!int.TryParse(Sh.ReadFile(Path.Combine(dir, "brightness"))?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var brightness)
            || !int.TryParse(Sh.ReadFile(Path.Combine(dir, "max_brightness"))?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var max)
            || max <= 0) return null;
        // the GPU's own device sits under its connector ("card1-eDP-1"), which says whether that output is on
        string? connector = null;
        try
        {
            if (new DirectoryInfo(Path.Combine(dir, "device")).ResolveLinkTarget(returnFinalTarget: false) is { } target
                && Connector().Match(target.Name) is { Success: true } m)
                connector = m.Groups[1].Value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        if (connector is not null && Sh.ReadFile(Path.Combine(dir, "device", "enabled"))?.Trim() == "disabled") return null;
        return new Panel(name, connector is null ? "Built-in display" : $"{connector} (built-in)", brightness, max, connector);
    }

    internal sealed record Panel(string Name, string Label, int Brightness, int Max, string? Connector);

    [GeneratedRegex(@"^[A-Za-z0-9_.:\-]{1,64}$")]
    private static partial Regex SafeName();

    /// <summary>A DRM connector's directory name: "card1-eDP-1" is the connector "eDP-1".</summary>
    [GeneratedRegex(@"^card\d+-([A-Za-z]+(?:-[A-Za-z]+)*-\d+)$")]
    private static partial Regex Connector();
}
