using System.Text.Json;

namespace PhoneBox.Agent;

/// <summary>
/// The computer's power on Linux, through systemd: power-profiles-daemon's profiles as the power plans (tuned-ppd answers
/// on the same D-Bus names), and logind for sleep, restart, shut down and hibernate. Read with <c>busctl --json=short</c>
/// on the system bus, which every systemd desktop has; powerprofilesctl is not needed (it is a Python script that breaks
/// with its bindings). Only a profile the daemon lists and one of the four actions is ever passed on, never text from
/// the phone, and nothing runs through a shell.
/// </summary>
internal sealed class LinuxPower(Func<IReadOnlyList<string>, string?> busctl, Func<string, bool> systemctl, Action<Action>? later = null)
{
    // the name power-profiles-daemon has had since 0.20, then the one before it
    private static readonly (string Service, string Path)[] Daemons =
    [
        ("org.freedesktop.UPower.PowerProfiles", "/org/freedesktop/UPower/PowerProfiles"),
        ("net.hadess.PowerProfiles", "/net/hadess/PowerProfiles"),
    ];

    private const string Login = "org.freedesktop.login1";

    /// <summary>A moment later, so the phone hears that the action is on its way before the computer goes.</summary>
    private readonly Action<Action> _later = later ?? (act => _ = Task.Run(async () =>
    {
        await Task.Delay(1000);
        act();
    }));

    /// <summary>The backend on Linux with busctl, or null.</summary>
    public static LinuxPower? TryCreate() =>
        OperatingSystem.IsLinux() && Sh.Which("busctl") is not null
            ? new(args => Sh.Run("busctl", ["--system", "--json=short", .. args]),
                verb => Sh.RunWithTimeout(10_000, "systemctl", verb) is not null)
            : null;

    /// <summary>The power profiles, the active one marked; empty without power-profiles-daemon (or tuned-ppd).</summary>
    public IReadOnlyList<DeckItem> Plans()
    {
        if (Daemon() is not { } daemon) return [];
        var active = Text(busctl(["get-property", daemon.Service, daemon.Path, daemon.Service, "ActiveProfile"]));
        return daemon.Profiles.Select(p => new DeckItem(p, PlanName(p), "power-plan", p == active ? "Active" : "Available")).ToArray();
    }

    /// <summary>Makes a profile the daemon lists right now the active one.</summary>
    public bool SetPlan(string id) =>
        Daemon() is { } daemon && daemon.Profiles.Contains(id)
        && busctl(["set-property", daemon.Service, daemon.Path, daemon.Service, "ActiveProfile", "s", id]) is not null;

    /// <summary>
    /// Sleep, restart, shut down or hibernate, when logind says this user may do it without a password: "challenge"
    /// would wait for one nobody types, "na" is a computer that can't (hibernate without a swap big enough), and both
    /// answer false so the phone says so. The action itself runs a moment later.
    /// </summary>
    public bool Power(string action)
    {
        if (Verbs(action) is not { } verbs) return false;
        if (Text(busctl(["call", Login, "/org/freedesktop/login1", Login + ".Manager", verbs.Check])) != "yes") return false;
        _later(() => systemctl(verbs.Verb));
        return true;
    }

    /// <summary>logind's check and systemctl's verb for each action the power controls offer.</summary>
    internal static (string Check, string Verb)? Verbs(string action) => action switch
    {
        "sleep" => ("CanSuspend", "suspend"),
        "restart" => ("CanReboot", "reboot"),
        "shutdown" => ("CanPowerOff", "poweroff"),
        "hibernate" => ("CanHibernate", "hibernate"),
        _ => null,
    };

    /// <summary>The daemon's names in the words of a power plan; a profile it adds later keeps its own name.</summary>
    internal static string PlanName(string profile) => profile switch
    {
        "power-saver" => "Power saver",
        "balanced" => "Balanced",
        "performance" => "Performance",
        _ => profile,
    };

    private (string Service, string Path, List<string> Profiles)? Daemon()
    {
        foreach (var (service, path) in Daemons)
            if (ParseProfiles(busctl(["get-property", service, path, service, "Profiles"])) is { Count: > 0 } profiles)
                return (service, path, profiles);
        return null;
    }

    /// <summary>The profile names in <c>Profiles</c>' answer: {"type":"aa{sv}","data":[{"Profile":{"type":"s","data":"balanced"},…},…]}.</summary>
    internal static List<string> ParseProfiles(string? json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json ?? "");
            if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array) return [];
            var names = new List<string>();
            foreach (var entry in data.EnumerateArray())
                if (entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty("Profile", out var profile)
                    && profile.ValueKind == JsonValueKind.Object && profile.TryGetProperty("data", out var name)
                    && name.ValueKind == JsonValueKind.String && name.GetString() is { Length: > 0 and <= 64 } n
                    && n.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_') && !names.Contains(n))
                    names.Add(n);
            return names;
        }
        catch (JsonException) { return []; }
    }

    /// <summary>
    /// One string from busctl: a property's {"type":"s","data":"balanced"}, or a method's {"type":"s","data":["yes"]}.
    /// </summary>
    internal static string? Text(string? json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json ?? "");
            if (!doc.RootElement.TryGetProperty("data", out var data)) return null;
            if (data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0) data = data[0];
            return data.ValueKind == JsonValueKind.String ? data.GetString() : null;
        }
        catch (JsonException) { return null; }
    }
}
