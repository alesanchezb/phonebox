using System.Globalization;

namespace PhoneBox.Agent;

/// <summary>
/// Linux: how long the user has not touched the keyboard or mouse, for <see cref="Idle.Seconds"/>. Before this, only
/// xprintidle was asked, so on Wayland the time was always 0 ("at the PC") and <i>Only when I am away</i> never sent a
/// prompt to the phone, nor did an <c>idle</c> rule ever fire. Now:
/// <list type="bullet">
/// <item>X11 (no Wayland display): xprintidle, as before.</item>
/// <item>GNOME on Wayland: Mutter's IdleMonitor over the session bus.</item>
/// <item>Other Wayland compositors (niri, Sway, Hyprland, KDE and every one with the ext-idle-notify protocol): there is
/// no call that answers the idle time, so <c>swayidle</c> watches it and prints a line once the user has been idle for
/// <see cref="WatchAfterSeconds"/> and another when they come back. It runs from the session's start (see
/// <see cref="Prime"/>), since a watch started late cannot know how long the user was already away.</item>
/// <item>Any session: a session that logind reports locked counts as away (at least <see cref="Idle.AwaySeconds"/>), and
/// logind's idle hint (set by GNOME, KDE, or swayidle's <c>idlehint</c>) counts too.</item>
/// </list>
/// When none of these knows, it reports 0, "at the PC", as before.
/// </summary>
internal static class LinuxIdle
{
    /// <summary>The idle time after which swayidle reports; less idle than this reads as 0.</summary>
    internal const int WatchAfterSeconds = 10;

    private static readonly IdleLines Lines = new();
    private static readonly ChangeWatch Watch = new(StartSwayidle, line => Lines.Line(line, Environment.TickCount64),
        // kept for a day without being asked: it is what makes the idle time right when something asks next
        idleMs: (long)TimeSpan.FromDays(1).TotalMilliseconds, retryMs: 60_000, started: Lines.Reset);

    private static readonly Lock Gate = new();
    private static long _readAt = long.MinValue / 2, _mutterRetryAt = long.MinValue / 2, _sessionAt = long.MinValue / 2;
    private static double _seconds;
    private static string? _session; // the user's graphical logind session, looked up again each minute

    static LinuxIdle() => AppDomain.CurrentDomain.ProcessExit += (_, _) => Watch.Dispose();

    /// <summary>The idle time in seconds, read at most once a second (each read can run two small tools).</summary>
    public static double Seconds()
    {
        var now = Environment.TickCount64;
        lock (Gate)
            if (now - _readAt < 1000) return _seconds;
        var seconds = Read(now);
        lock (Gate) { _readAt = now; _seconds = seconds; }
        return seconds;
    }

    /// <summary>Starts the Wayland watch once the desktop session is known, so the idle time counts from then on.</summary>
    public static void Prime() => _ = Task.Run(Seconds);

    private static double Read(long now)
    {
        double? input = null;
        if (Wayland(Environment.GetEnvironmentVariable)) input = Mutter(now) ?? (Watch.Ask() ? Lines.Seconds(now) : null);
        else if (Environment.GetEnvironmentVariable("DISPLAY") is { Length: > 0 }) input = Xprintidle();
        return Combine(input, Logind(now), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000);
    }

    /// <summary>
    /// The idle time from what the input watch and logind say: the longer of the two, and at least
    /// <see cref="Idle.AwaySeconds"/> while the session is locked (no one at the PC types past a lock screen).
    /// </summary>
    internal static double Combine(double? input, LogindState? session, long nowUnixMicros)
    {
        var idle = input ?? 0;
        if (session is not { } s) return idle;
        if (s.IdleSinceMicros is > 0 and var since && nowUnixMicros > since) idle = Math.Max(idle, (nowUnixMicros - since) / 1e6);
        return s.Locked ? Math.Max(idle, Idle.AwaySeconds) : idle;
    }

    /// <summary>Whether the session is Wayland: an X11 DISPLAY there is XWayland, whose idle time misses native apps.</summary>
    internal static bool Wayland(Func<string, string?> env) =>
        env("WAYLAND_DISPLAY") is { Length: > 0 } || string.Equals(env("XDG_SESSION_TYPE"), "wayland", StringComparison.OrdinalIgnoreCase);

    private static double? Xprintidle() =>
        double.TryParse(Sh.Run("xprintidle")?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var ms) ? ms / 1000 : null;

    /// <summary>GNOME's idle time; null off GNOME, which is then not asked again for ten minutes.</summary>
    private static double? Mutter(long now)
    {
        lock (Gate)
            if (now < _mutterRetryAt) return null;
        var seconds = ParseMutter(Sh.Run("busctl", "--user", "call", "org.gnome.Mutter.IdleMonitor",
            "/org/gnome/Mutter/IdleMonitor/Core", "org.gnome.Mutter.IdleMonitor", "GetIdletime"));
        if (seconds is null) lock (Gate) _mutterRetryAt = now + (long)TimeSpan.FromMinutes(10).TotalMilliseconds;
        return seconds;
    }

    /// <summary>busctl's reply to GetIdletime (<c>t 12345</c>, milliseconds) in seconds, or null.</summary>
    internal static double? ParseMutter(string? reply)
    {
        var parts = (reply ?? "").Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts is ["t", var ms] && ulong.TryParse(ms, NumberStyles.None, CultureInfo.InvariantCulture, out var v) ? v / 1000.0 : null;
    }

    private static LogindState? Logind(long now)
    {
        string? session;
        lock (Gate) session = now - _sessionAt < 60_000 ? _session : null;
        if (session is null)
        {
            // the agent runs as a systemd user service, outside the session: ask for the user's graphical one
            session = Sh.Run("loginctl", "show-user", Sh.Uid.ToString(CultureInfo.InvariantCulture), "--property=Display", "--value")?.Trim();
            if (session is not { Length: > 0 }) return null;
            lock (Gate) { _session = session; _sessionAt = now; }
        }
        return ParseLogind(Sh.Run("loginctl", "show-session", session,
            "--property=LockedHint", "--property=IdleHint", "--property=IdleSinceHint"));
    }

    /// <summary>
    /// <c>loginctl show-session</c>'s KEY=VALUE lines: whether the session is locked, and since when (Unix microseconds)
    /// it is idle when its idle hint is set. Null when it said nothing usable.
    /// </summary>
    internal static LogindState? ParseLogind(string? shown)
    {
        bool? locked = null, idle = null;
        long since = 0;
        foreach (var raw in (shown ?? "").Split('\n'))
        {
            var line = raw.Trim();
            var eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var value = line[(eq + 1)..];
            switch (line[..eq])
            {
                case "LockedHint": locked = value == "yes"; break;
                case "IdleHint": idle = value == "yes"; break;
                case "IdleSinceHint": long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out since); break;
            }
        }
        if (locked is null && idle is null) return null;
        return new LogindState(locked == true, idle == true && since > 0 ? since : null);
    }

    private static IDisposable? StartSwayidle(Action<string> line, Action ended) =>
        Sh.Which("swayidle") is { } tool
            // the two commands are fixed text: swayidle runs them through sh, and they only print a word
            ? DesktopNotifications.WatchLines(tool,
                ["timeout", WatchAfterSeconds.ToString(CultureInfo.InvariantCulture), "echo idle", "resume", "echo active"],
                line, ended, "PhoneBox idle watch")
            : null;
}

/// <summary>What logind says about the session: locked, and since when it is idle (Unix microseconds) if it says so.</summary>
internal readonly record struct LogindState(bool Locked, long? IdleSinceMicros);

/// <summary>
/// The idle time from swayidle's lines: <c>idle</c> once the user has been idle for
/// <see cref="LinuxIdle.WatchAfterSeconds"/>, <c>active</c> when they are back.
/// </summary>
internal sealed class IdleLines
{
    private readonly Lock _lock = new();
    private long? _idleSince; // TickCount64 ms when the user stopped, or null while they are at the PC

    public void Line(string line, long nowMs)
    {
        lock (_lock)
            switch (line.Trim())
            {
                case "idle": _idleSince ??= nowMs - LinuxIdle.WatchAfterSeconds * 1000L; break;
                case "active": _idleSince = null; break;
            }
    }

    /// <summary>A new watch knows nothing yet: what the last one said may be stale.</summary>
    public void Reset() { lock (_lock) _idleSince = null; }

    public double Seconds(long nowMs)
    {
        lock (_lock) return _idleSince is { } since ? Math.Max(0, nowMs - since) / 1000.0 : 0;
    }
}
