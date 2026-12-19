using System.Diagnostics;
using System.Globalization;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PhoneBox.Agent;

/// <summary>
/// niri, the scrollable-tiling Wayland compositor, through its IPC socket (<c>$NIRI_SOCKET</c>: one JSON request per
/// line, one JSON reply per line). Wayland has no desktop-wide "window in front" or workspace query, so on niri these
/// came back empty: "an app is in front" rules never held and the Virtual desktops widget did nothing. Now the event
/// stream is watched while something asks (a rule, or a phone showing the widget) and stopped once nothing has for
/// <see cref="IdleMs"/>; each event updates <see cref="NiriState"/>. Only app ids leave this class, never window titles.
/// </summary>
internal static class Niri
{
    /// <summary>How long after the last ask the event stream stays open.</summary>
    internal const long IdleMs = 30_000;
    /// <summary>How soon a stream that could not start or ended (niri restarted) is tried again.</summary>
    internal const long RetryMs = 10_000;

    private static readonly NiriState State = new();
    private static readonly ChangeWatch Watch = new(StartStream, State.Apply, IdleMs, RetryMs, started: State.Reset);

    static Niri() => AppDomain.CurrentDomain.ProcessExit += (_, _) => Watch.Dispose();

    /// <summary>Whether this is a niri session the agent can reach (its socket is found).</summary>
    public static bool Applies => SocketPath(Environment.GetEnvironmentVariable, Directory.GetFiles) is not null;

    /// <summary>The app id of the focused window (<c>firefox</c>, <c>Alacritty</c>), or null.</summary>
    public static string? FrontApp() => Ready() ? State.FrontApp : null;

    /// <summary>
    /// niri's workspaces, every output's, with the apps open on each; empty off niri. With <paramref name="previews"/>
    /// each also names its latest picture (<see cref="DeckDesktop.Preview"/>), and asking keeps the pictures taken;
    /// without, none is taken and the ones kept are dropped.
    /// </summary>
    public static IReadOnlyList<DeckDesktop> Desktops(bool previews = false)
    {
        if (!previews) StopPreviews();
        if (!Ready()) return [];
        var desks = State.Desktops();
        if (!previews) return desks;
        WantPreviews();
        return desks.Select(d => d with { Preview = Shots.Stamp(d.Id) }).ToArray();
    }

    /// <summary>The latest picture of this workspace (a small JPEG), while pictures are wanted; else null.</summary>
    public static byte[]? Preview(long id) => Shots.Jpeg(id);

    // ---- pictures of the workspaces ----
    // niri draws only the workspace each screen shows, so a workspace's picture is that screen the last time it showed
    // the workspace: taken once the screen has been still for NiriPreviews.SettleMs after one of niri's events changed
    // it (a workspace or window switch, a window opened, closed, moved or resized), never on a timer. grim reads the
    // screen through wlr-screencopy (it leaves the clipboard alone, which niri's own screenshot actions would not,
    // and it honours niri's block-out-from "screen-capture" window rules). The pictures stay in memory only.

    /// <summary>The width a picture is taken at, in pixels.</summary>
    internal const int PreviewWidth = 480;
    /// <summary>A picture larger than this is not kept.</summary>
    internal const int PreviewMaxBytes = 256 * 1024;

    private static readonly NiriPreviews Shots = new(State, Grim, () => Environment.TickCount64);
    private static readonly Lock PreviewGate = new();
    private static Timer? _previewTimer;
    private static long _previewsWantedAt;
    private static int _previewTicking;
    private static (long At, Dictionary<string, int> Widths)? _outputWidths;

    private static void WantPreviews()
    {
        lock (PreviewGate)
        {
            _previewsWantedAt = Environment.TickCount64;
            _previewTimer ??= new Timer(_ => PreviewTick(), null, 0, 500);
        }
    }

    private static void StopPreviews()
    {
        lock (PreviewGate)
        {
            if (_previewTimer is null) return;
            _previewTimer.Dispose();
            _previewTimer = null;
        }
        Shots.Clear();
    }

    private static void PreviewTick()
    {
        if (Interlocked.Exchange(ref _previewTicking, 1) == 1) return;
        try
        {
            long wanted;
            lock (PreviewGate) wanted = _previewsWantedAt;
            if (Environment.TickCount64 - wanted > IdleMs) StopPreviews();
            else Shots.Tick();
        }
        catch { }
        finally { Volatile.Write(ref _previewTicking, 0); }
    }

    /// <summary>One screen as a small JPEG on grim's standard output; null when grim is missing or fails.</summary>
    private static byte[]? Grim(string output)
    {
        if (output.StartsWith('-')) return null; // a name from niri, never an option for grim
        var scale = OutputWidth(output) is { } width ? Math.Clamp(PreviewWidth / (double)width, 0.05, 1) : 0.25;
        var psi = new ProcessStartInfo("grim") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach (var a in new[] { "-o", output, "-s", scale.ToString("0.###", CultureInfo.InvariantCulture), "-t", "jpeg", "-q", "60", "-" })
            psi.ArgumentList.Add(a);
        try
        {
            using var p = Process.Start(psi);
            if (p is null) return null;
            using var picture = new MemoryStream();
            var copy = p.StandardOutput.BaseStream.CopyToAsync(picture);
            _ = p.StandardError.ReadToEndAsync();
            if (!copy.Wait(3000) || !p.WaitForExit(1000))
            {
                try { p.Kill(); } catch { }
                return null;
            }
            return p.ExitCode == 0 && picture.Length is > 0 and <= PreviewMaxBytes ? picture.ToArray() : null;
        }
        catch { return null; }
    }

    /// <summary>The logical width of an output (from niri's "Outputs", read at most once a minute).</summary>
    private static int? OutputWidth(string output)
    {
        var now = Environment.TickCount64;
        if (_outputWidths is not { } known || now - known.At > 60_000)
            _outputWidths = known = (now, OutputWidths(Request("\"Outputs\"")));
        return known.Widths.TryGetValue(output, out var w) && w > 0 ? w : null;
    }

    /// <summary>Each enabled output's logical width from niri's answer to "Outputs" (an output that is off has none).</summary>
    internal static Dictionary<string, int> OutputWidths(string? reply)
    {
        var widths = new Dictionary<string, int>(StringComparer.Ordinal);
        try
        {
            if (reply is null || JsonNode.Parse(reply)?["Ok"]?["Outputs"] is not JsonObject outputs) return widths;
            foreach (var (name, o) in outputs)
                if (o?["logical"]?["width"] is JsonValue v && v.TryGetValue<int>(out var w) && w > 0) widths[name] = w;
        }
        catch (JsonException) { }
        return widths;
    }

    /// <summary>Focuses the workspace with this id (on whichever output it is), if niri still has it.</summary>
    public static bool FocusWorkspace(long id) =>
        State.HasWorkspace(id) && Handled(Request("""{"Action":{"FocusWorkspace":{"reference":{"Id":""" + id.ToString(CultureInfo.InvariantCulture) + "}}}}"));

    /// <summary>The workspace above (-1) or below (1) on the focused output, as niri's own keys move.</summary>
    public static bool StepWorkspace(int step) =>
        step is -1 or 1 && Handled(Request(step < 0 ? """{"Action":{"FocusWorkspaceUp":{}}}""" : """{"Action":{"FocusWorkspaceDown":{}}}"""));

    /// <summary>Asks for the stream (starting it when none runs) and waits briefly for niri's first full report.</summary>
    private static bool Ready()
    {
        if (!Watch.Ask()) return false;
        return State.WaitLoaded(TimeSpan.FromMilliseconds(300));
    }

    /// <summary>
    /// The socket: <c>$NIRI_SOCKET</c> when it still exists, else the newest <c>niri.*.sock</c> in the runtime folder
    /// (niri restarted and named a new one, which the agent's environment doesn't know). Null when there is none.
    /// </summary>
    internal static string? SocketPath(Func<string, string?> env, Func<string, string, string[]> files)
    {
        if (env("NIRI_SOCKET") is { Length: > 0 } named && File.Exists(named)) return named;
        var runtime = env("XDG_RUNTIME_DIR") is { Length: > 0 } r ? r : $"/run/user/{Sh.Uid}";
        try
        {
            return files(runtime, "niri.*.sock").OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();
        }
        catch { return null; }
    }

    private static Socket? Connect()
    {
        if (SocketPath(Environment.GetEnvironmentVariable, Directory.GetFiles) is not { } path) return null;
        var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            socket.Connect(new UnixDomainSocketEndPoint(path));
            return socket;
        }
        catch
        {
            socket.Dispose();
            return null;
        }
    }

    /// <summary>One request on a connection of its own: niri's reply line, or null.</summary>
    private static string? Request(string json)
    {
        try
        {
            using var socket = Connect();
            if (socket is null) return null;
            socket.ReceiveTimeout = socket.SendTimeout = 2000;
            using var stream = new NetworkStream(socket, ownsSocket: false);
            stream.Write(Encoding.UTF8.GetBytes(json + "\n"));
            using var reader = new StreamReader(stream, Encoding.UTF8);
            return reader.ReadLine();
        }
        catch { return null; }
    }

    /// <summary>Whether niri answered <c>{"Ok":"Handled"}</c>.</summary>
    internal static bool Handled(string? reply)
    {
        try { return reply is not null && JsonNode.Parse(reply) is JsonObject o && o["Ok"]?.GetValue<string>() == "Handled"; }
        catch { return false; }
    }

    private static IDisposable? StartStream(Action<string> line, Action ended)
    {
        var socket = Connect();
        if (socket is null) return null;
        try
        {
            var stream = new NetworkStream(socket, ownsSocket: true);
            stream.Write("\"EventStream\"\n"u8);
            var reader = new StreamReader(stream, Encoding.UTF8);
            new Thread(() =>
            {
                try { while (reader.ReadLine() is { } l) line(l); }
                catch { }
                finally { try { reader.Dispose(); } catch { } ended(); }
            }) { IsBackground = true, Name = "PhoneBox niri events" }.Start();
            // closing the socket ends the reader's ReadLine, so the thread ends with it
            return new Closer(socket);
        }
        catch
        {
            socket.Dispose();
            return null;
        }
    }

    private sealed class Closer(Socket socket) : IDisposable
    {
        public void Dispose()
        {
            try { socket.Shutdown(SocketShutdown.Both); } catch { }
            socket.Dispose();
        }
    }
}

/// <summary>
/// niri's workspaces and windows as its event stream tells them: a full list first (<c>WorkspacesChanged</c>,
/// <c>WindowsChanged</c>), then each change. Mirrors <c>EventStreamState</c> of niri's own IPC crate.
/// </summary>
internal sealed class NiriState
{
    /// <summary>Apps shown per workspace at most.</summary>
    internal const int MaxApps = 6;

    private readonly Lock _lock = new();
    private readonly Dictionary<long, Workspace> _workspaces = [];
    private readonly Dictionary<long, Window> _windows = [];
    private long? _focusedWindow;
    private bool _haveWorkspaces, _haveWindows;
    // per output, a count raised by every event that may change what it shows (NiriPreviews takes a picture after one)
    private readonly Dictionary<string, long> _outputVersions = new(StringComparer.Ordinal);
    private readonly ManualResetEventSlim _loaded = new(false);

    private sealed record Workspace(long Id, int Index, string? Name, string? Output, bool Active, bool Focused, bool Urgent);
    private sealed record Window(long Id, string? AppId, long? WorkspaceId);

    /// <summary>A new stream starts from nothing: the last one's state may be stale.</summary>
    public void Reset()
    {
        lock (_lock)
        {
            _workspaces.Clear(); _windows.Clear(); _focusedWindow = null; _outputVersions.Clear();
            _haveWorkspaces = _haveWindows = false;
            _loaded.Reset();
        }
    }

    public bool WaitLoaded(TimeSpan timeout) => _loaded.Wait(timeout);

    public string? FrontApp
    {
        get { lock (_lock) return _focusedWindow is { } id && _windows.TryGetValue(id, out var w) && w.AppId is { Length: > 0 } app ? app : null; }
    }

    public bool HasWorkspace(long id) { lock (_lock) return _workspaces.ContainsKey(id); }

    /// <summary>What each output shows now: its active workspace and the count of changes it has seen.</summary>
    public IReadOnlyList<(string Output, long Workspace, long Version)> Shown()
    {
        lock (_lock)
        {
            return _workspaces.Values.Where(w => w.Active && w.Output is not null)
                .Select(w => (w.Output!, w.Id, _outputVersions.GetValueOrDefault(w.Output!)))
                .ToArray();
        }
    }

    private void Changed(string? output)
    {
        if (output is not null) _outputVersions[output] = _outputVersions.GetValueOrDefault(output) + 1;
    }

    private void ChangedWorkspace(long? id)
    {
        if (id is { } w && _workspaces.TryGetValue(w, out var ws)) Changed(ws.Output);
    }

    private void ChangedWindow(long? id)
    {
        if (id is { } w && _windows.TryGetValue(w, out var window)) ChangedWorkspace(window.WorkspaceId);
    }

    private void ChangedAll()
    {
        foreach (var output in _workspaces.Values.Select(w => w.Output).Distinct()) Changed(output);
    }

    public IReadOnlyList<DeckDesktop> Desktops()
    {
        lock (_lock)
        {
            return _workspaces.Values
                .OrderBy(w => w.Output, StringComparer.Ordinal).ThenBy(w => w.Index)
                .Select(w => new DeckDesktop(w.Id, w.Index, w.Name, w.Output, w.Active, w.Focused, w.Urgent,
                    _windows.Values.Where(x => x.WorkspaceId == w.Id).OrderBy(x => x.Id)
                        .Select(x => ShortApp(x.AppId)).OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxApps).ToArray()))
                .ToArray();
        }
    }

    /// <summary>An app id without its reverse-domain prefix: <c>org.gnome.Nautilus</c> → <c>Nautilus</c>.</summary>
    internal static string? ShortApp(string? appId)
    {
        if (appId is not { Length: > 0 }) return null;
        var dot = appId.LastIndexOf('.');
        return dot >= 0 && dot < appId.Length - 1 && appId.Count(c => c == '.') >= 2 ? appId[(dot + 1)..] : appId;
    }

    /// <summary>Applies one line of the event stream; anything else (the stream's first reply, an event this doesn't
    /// use, a line it can't read) changes nothing.</summary>
    public void Apply(string line)
    {
        JsonObject? root;
        try { root = JsonNode.Parse(line) as JsonObject; }
        catch (JsonException) { return; }
        if (root is null || root.Count != 1) return;
        var (name, body) = root.First();
        if (body is not JsonObject e) return;
        lock (_lock)
        {
            switch (name)
            {
                case "WorkspacesChanged" when e["workspaces"] is JsonArray all:
                    _workspaces.Clear();
                    foreach (var w in all.OfType<JsonObject>().Select(ReadWorkspace).OfType<Workspace>()) _workspaces[w.Id] = w;
                    _haveWorkspaces = true;
                    ChangedAll();
                    break;
                case "WorkspaceActivated" when Long(e["id"]) is { } id && _workspaces.TryGetValue(id, out var activated):
                {
                    var focused = e["focused"]?.GetValueKind() == JsonValueKind.True;
                    foreach (var w in _workspaces.Values.ToArray())
                    {
                        var sameOutput = w.Output == activated.Output;
                        _workspaces[w.Id] = w with
                        {
                            Active = w.Id == id || (!sameOutput && w.Active),
                            Focused = focused ? w.Id == id : w.Focused,
                        };
                    }
                    Changed(activated.Output);
                    break;
                }
                case "WorkspaceUrgencyChanged" when Long(e["id"]) is { } id && _workspaces.TryGetValue(id, out var urgent):
                    _workspaces[id] = urgent with { Urgent = e["urgent"]?.GetValueKind() == JsonValueKind.True };
                    break;
                case "WindowsChanged" when e["windows"] is JsonArray all:
                    _windows.Clear();
                    _focusedWindow = null;
                    foreach (var o in all.OfType<JsonObject>())
                    {
                        if (ReadWindow(o) is not { } w) continue;
                        _windows[w.Id] = w;
                        if (o["is_focused"]?.GetValueKind() == JsonValueKind.True) _focusedWindow = w.Id;
                    }
                    _haveWindows = true;
                    ChangedAll();
                    break;
                case "WindowOpenedOrChanged" when e["window"] is JsonObject o && ReadWindow(o) is { } changed:
                    ChangedWindow(changed.Id); // where it was, if it moved
                    _windows[changed.Id] = changed;
                    ChangedWorkspace(changed.WorkspaceId);
                    if (o["is_focused"]?.GetValueKind() == JsonValueKind.True) _focusedWindow = changed.Id;
                    break;
                case "WindowClosed" when Long(e["id"]) is { } id:
                    ChangedWindow(id);
                    _windows.Remove(id);
                    if (_focusedWindow == id) _focusedWindow = null;
                    break;
                case "WindowFocusChanged":
                    ChangedWindow(_focusedWindow);
                    _focusedWindow = Long(e["id"]);
                    ChangedWindow(_focusedWindow);
                    break;
                case "WorkspaceActiveWindowChanged":
                    ChangedWorkspace(Long(e["workspace_id"]));
                    break;
                case "WindowLayoutsChanged" when e["changes"] is JsonArray changes:
                    foreach (var change in changes.OfType<JsonArray>()) ChangedWindow(change.Count > 0 ? Long(change[0]) : null);
                    break;
            }
            if (_haveWorkspaces && _haveWindows) _loaded.Set();
        }
    }

    private static Workspace? ReadWorkspace(JsonObject o) => Long(o["id"]) is { } id
        ? new Workspace(id, (int)(Long(o["idx"]) ?? 0), Text(o["name"]), Text(o["output"]),
            o["is_active"]?.GetValueKind() == JsonValueKind.True, o["is_focused"]?.GetValueKind() == JsonValueKind.True,
            o["is_urgent"]?.GetValueKind() == JsonValueKind.True)
        : null;

    private static Window? ReadWindow(JsonObject o) =>
        Long(o["id"]) is { } id ? new Window(id, Text(o["app_id"]), Long(o["workspace_id"])) : null;

    private static long? Long(JsonNode? n) =>
        n is JsonValue v && v.GetValueKind() == JsonValueKind.Number && v.TryGetValue<long>(out var l) ? l : null;

    private static string? Text(JsonNode? n) =>
        n is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : null;
}

/// <summary>
/// The pictures of niri's workspaces: on each <see cref="Tick"/>, every screen whose view changed and has been still for
/// <see cref="SettleMs"/> since is captured once, as the picture of the workspace it shows. A capture during which the
/// screen moved on is dropped (it may show the next workspace) and taken again once the screen is still. A screen that
/// never stays still on one workspace (a terminal whose title shows a spinner changes about once a second) is captured
/// anyway once it has waited <see cref="MaxWaitMs"/>, so at most that often.
/// </summary>
internal sealed class NiriPreviews(NiriState state, Func<string, byte[]?> capture, Func<long> now)
{
    /// <summary>How long a screen must stay unchanged before its picture is taken.</summary>
    internal const long SettleMs = 1500;

    /// <summary>How long a screen that keeps changing on the same workspace waits before it is captured all the same.</summary>
    internal const long MaxWaitMs = 10_000;

    private readonly Lock _lock = new();
    private readonly Dictionary<long, (byte[] Jpeg, long Stamp)> _shots = [];
    private readonly Dictionary<string, (long Version, long Since)> _seen = new(StringComparer.Ordinal);
    private readonly Dictionary<string, long> _taken = new(StringComparer.Ordinal);
    // since when a screen has shown this workspace with a change not captured yet
    private readonly Dictionary<string, (long Workspace, long Since)> _waiting = new(StringComparer.Ordinal);
    private long _stamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); // not reused after a restart: a phone's cached picture never passes for a new one

    public void Tick()
    {
        var t = now();
        foreach (var (output, workspace, version) in state.Shown())
        {
            bool overdue;
            lock (_lock)
            {
                if (_taken.TryGetValue(output, out var taken) && taken == version)
                {
                    _waiting.Remove(output);
                    continue;
                }
                if (!_waiting.TryGetValue(output, out var waiting) || waiting.Workspace != workspace)
                    _waiting[output] = waiting = (workspace, t);
                overdue = t - waiting.Since >= MaxWaitMs;
                if (!_seen.TryGetValue(output, out var seen) || seen.Version != version)
                {
                    _seen[output] = (version, t);
                    if (!overdue) continue;
                }
                else if (t - seen.Since < SettleMs && !overdue) continue;
            }
            var jpeg = capture(output);
            // the screen moved on while it was captured: the picture may show the next workspace. An overdue one keeps
            // changing on its own, so only a switch to another workspace drops its picture
            if (!state.Shown().Any(x => x.Output == output && x.Workspace == workspace && (x.Version == version || overdue))) continue;
            lock (_lock)
            {
                // a failed capture is not retried until the screen changes again
                _taken[output] = version;
                _waiting.Remove(output);
                if (jpeg is { Length: > 0 }) _shots[workspace] = (jpeg, ++_stamp);
            }
        }
        lock (_lock)
            foreach (var gone in _shots.Keys.Where(id => !state.HasWorkspace(id)).ToArray()) _shots.Remove(gone);
    }

    public long? Stamp(long workspace) { lock (_lock) return _shots.TryGetValue(workspace, out var s) ? s.Stamp : null; }

    public byte[]? Jpeg(long workspace) { lock (_lock) return _shots.TryGetValue(workspace, out var s) ? s.Jpeg : null; }

    /// <summary>Drops every picture, and what was seen, so the next ask starts again from the screens as they are.</summary>
    public void Clear()
    {
        lock (_lock) { _shots.Clear(); _seen.Clear(); _taken.Clear(); _waiting.Clear(); }
    }
}
