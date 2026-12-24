using System.Globalization;
using System.Text;
using Tmds.DBus.Protocol;

namespace PhoneBox.Agent;

/// <summary>
/// Linux: the calendars of this desktop, read from Evolution Data Server (EDS), the service behind GNOME Calendar and
/// Evolution. It holds the calendars of every account added in GNOME Online Accounts or Evolution and syncs them itself, so
/// PhoneBox needs no address, password or token of its own; it only reads. EDS closes a calendar as soon as the program
/// that opened it leaves the bus, which rules out one <c>busctl</c> per call (as the other D-Bus features use): one
/// connection opens and reads the calendars and is then closed, so nothing stays running between two readings. Opening
/// a calendar makes EDS sync it, and its first answer waits for that sync.
/// </summary>
internal sealed class DesktopCalendars(Func<CancellationToken, Task<IDesktopCalendarBus>> connect, TimeSpan? limit = null) : IDesktopCalendars
{
    /// <summary>How long one calendar may take, its sync included; the monitor keeps the last events of one that is late.</summary>
    internal static readonly TimeSpan DefaultLimit = TimeSpan.FromSeconds(25);

    /// <summary>How often, and how soon each time, EDS is asked again for calendars it did not name yet.</summary>
    private const int AskAgainTimes = 10;
    internal TimeSpan AskAgainAfter { get; init; } = TimeSpan.FromMilliseconds(500);

    /// <summary>The desktop's calendars through its session bus.</summary>
    public static DesktopCalendars Create() => new(DesktopCalendarBus.ConnectAsync);

    public async Task<DesktopCalendarList> ListAsync(CancellationToken ct)
    {
        using var deadline = Deadline(ct);
        try
        {
            using var bus = await connect(deadline.Token);
            return new(DesktopCalendarSource.Allowed, null, await LoadedAsync(bus, null, deadline.Token));
        }
        catch (Exception e) when (!ct.IsCancellationRequested) { return new(DesktopCalendarSource.Unavailable, Why(e), []); }
    }

    public async Task<IReadOnlyDictionary<string, DesktopCalendarText>> ReadAsync(IReadOnlyCollection<string> ids, DateTime fromUtc, DateTime toUtc, CancellationToken ct)
    {
        var wanted = ids.Distinct(StringComparer.Ordinal).ToList();
        IReadOnlyDictionary<string, DesktopCalendarText> All(string error) => wanted.ToDictionary(id => id, _ => new DesktopCalendarText(null, error), StringComparer.Ordinal);
        if (wanted.Count == 0) return All("");
        using var deadline = Deadline(ct);
        try
        {
            using var bus = await connect(deadline.Token);
            var known = (await LoadedAsync(bus, wanted, deadline.Token)).Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
            // together: each waits for its own server, and a slow one must not use up the time of the rest
            var read = await Task.WhenAll(wanted.Select(async id =>
            {
                if (!known.Contains(id)) return (id, new DesktopCalendarText(null, "not on this computer any more"));
                try { return (id, new DesktopCalendarText(string.Join('\n', await bus.EventsAsync(id, Queries(fromUtc, toUtc), deadline.Token)), null)); }
                catch (Exception e) when (!ct.IsCancellationRequested) { return (id, new DesktopCalendarText(null, Why(e))); }
            }));
            return read.ToDictionary(r => r.id, r => r.Item2, StringComparer.Ordinal);
        }
        catch (Exception e) when (!ct.IsCancellationRequested) { return All(Why(e)); }
    }

    /// <summary>
    /// The calendars once EDS has loaded them. It answers while it is still starting (the first question after a login starts
    /// it), and the calendars of the online accounts follow a moment later: without a second look, theirs would count as
    /// removed until the next refresh. So it is asked again until it names every one of <paramref name="wanted"/> or, for
    /// the settings page's list (null), until two answers are alike.
    /// </summary>
    private async Task<List<DesktopCalendarInfo>> LoadedAsync(IDesktopCalendarBus bus, IReadOnlyCollection<string>? wanted, CancellationToken ct)
    {
        var found = Calendars(await bus.SourcesAsync(ct));
        for (var i = 0; i < AskAgainTimes && wanted?.All(id => found.Any(c => c.Id == id)) != true; i++)
        {
            await Task.Delay(AskAgainAfter, ct);
            var next = Calendars(await bus.SourcesAsync(ct));
            var settled = wanted is null && next.SequenceEqual(found);
            found = next;
            if (settled) break;
        }
        return found;
    }

    private CancellationTokenSource Deadline(CancellationToken ct)
    {
        var source = CancellationTokenSource.CreateLinkedTokenSource(ct);
        source.CancelAfter(limit ?? DefaultLimit);
        return source;
    }

    /// <summary>
    /// What to ask a calendar for: the events that touch the window and, whatever their first date, every recurring one with
    /// its moved occurrences, which <see cref="Ics"/> expands. Two queries, as EDS answers only the first part of an
    /// "or" of the two.
    /// </summary>
    internal static IReadOnlyList<string> Queries(DateTime fromUtc, DateTime toUtc)
    {
        static string Time(DateTime t) => $"(make-time \"{t.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture)}\")";
        return [$"(occur-in-time-range? {Time(fromUtc)} {Time(toUtc)})", "(has-recurrences? #t)"];
    }

    /// <summary>The enabled calendars among EDS's sources (address books, task lists and accounts are sources too), by account and name.</summary>
    internal static List<DesktopCalendarInfo> Calendars(IReadOnlyList<(string Uid, string Data)> sources)
    {
        var all = new Dictionary<string, Dictionary<string, Dictionary<string, string>>>(StringComparer.Ordinal);
        foreach (var (uid, data) in sources) all[uid] = KeyFile(data);
        var list = new List<DesktopCalendarInfo>();
        foreach (var (uid, file) in all)
        {
            if (!file.TryGetValue("Calendar", out var calendar) || !file.TryGetValue("Data Source", out var source)) continue;
            if (IsOff(source) || IsOff(calendar) || DesktopCalendarSource.IdOf(DesktopCalendarSource.Scheme + uid) != uid) continue;
            var title = source.GetValueOrDefault("DisplayName", "").Trim();
            // the account is the parent source; EDS's own "stub" parents group the calendars that have none
            var account = source.GetValueOrDefault("Parent", "") is { Length: > 0 } parent && !parent.EndsWith("-stub", StringComparison.Ordinal)
                && all.GetValueOrDefault(parent)?.GetValueOrDefault("Data Source")?.GetValueOrDefault("DisplayName") is { } name ? name.Trim() : "";
            list.Add(new(uid, title.Length > 0 ? title : "Calendar", account, Color(calendar.GetValueOrDefault("Color"))));
        }
        return list.OrderBy(c => c.Account, StringComparer.OrdinalIgnoreCase).ThenBy(c => c.Title, StringComparer.OrdinalIgnoreCase).ToList();

        static bool IsOff(Dictionary<string, string> section) => section.TryGetValue("Enabled", out var on) && on.Trim() == "false";
    }

    /// <summary>"#rrggbb", as the settings page's colour field takes it; null for a colour name or anything else.</summary>
    private static string? Color(string? text) =>
        text?.Trim() is { Length: 7 } c && c[0] == '#' && c.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") < 0 ? c.ToLowerInvariant() : null;

    /// <summary>A GLib key file (what EDS stores a source as): its sections, and in each the plain keys ("Key[es]" translations are left out).</summary>
    internal static Dictionary<string, Dictionary<string, string>> KeyFile(string text)
    {
        var file = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        Dictionary<string, string>? section = null;
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim('\r', ' ', '\t');
            if (line.Length == 0 || line[0] == '#') continue;
            if (line[0] == '[' && line[^1] == ']') { file[line[1..^1]] = section = new(StringComparer.Ordinal); continue; }
            var eq = line.IndexOf('=');
            if (section is null || eq <= 0 || line[..eq].Contains('[')) continue;
            section[line[..eq].TrimEnd()] = Unescape(line[(eq + 1)..].TrimStart());
        }
        return file;
    }

    private static string Unescape(string value)
    {
        if (!value.Contains('\\')) return value;
        var text = new StringBuilder(value.Length);
        for (var i = 0; i < value.Length; i++)
        {
            if (value[i] != '\\' || i + 1 == value.Length) { text.Append(value[i]); continue; }
            text.Append(value[++i] switch { 's' => ' ', 'n' => '\n', 't' => '\t', 'r' => '\r', var other => other });
        }
        return text.ToString();
    }

    /// <summary>Why a reading failed, for the settings page and the log. EDS's own texts are left out: they can name the account or the server.</summary>
    internal static string Why(Exception e) => e switch
    {
        OperationCanceledException or TimeoutException => "this computer's calendar service did not answer in time",
        DBusErrorReplyException { ErrorName: "org.freedesktop.DBus.Error.ServiceUnknown" or "org.freedesktop.DBus.Error.NameHasNoOwner" } =>
            "Evolution Data Server is not installed: install it (evolution-data-server) and add your account in GNOME Online Accounts or Evolution",
        DBusErrorReplyException => "this computer's calendar service could not read it",
        DBusExceptionBase => "the desktop's session bus could not be reached",
        _ => "this computer's calendars could not be read",
    };
}

/// <summary>What the reader asks of Evolution Data Server, over one connection. A test answers in its place.</summary>
internal interface IDesktopCalendarBus : IDisposable
{
    /// <summary>Every source EDS knows (calendars, address books, accounts…): its id and its settings, a GLib key file.</summary>
    Task<IReadOnlyList<(string Uid, string Data)>> SourcesAsync(CancellationToken ct);

    /// <summary>The events of one calendar that match any of the queries, each once, as VEVENT texts.</summary>
    Task<IReadOnlyList<string>> EventsAsync(string uid, IReadOnlyList<string> queries, CancellationToken ct);
}

/// <summary>Evolution Data Server on the session bus. Its methods that change a calendar are never called.</summary>
internal sealed class DesktopCalendarBus : IDesktopCalendarBus
{
    private const string Sources = "org.gnome.evolution.dataserver.Sources5", SourceManager = "/org/gnome/evolution/dataserver/SourceManager",
        SourceInterface = "org.gnome.evolution.dataserver.Source",
        Calendars = "org.gnome.evolution.dataserver.Calendar8", CalendarFactory = "/org/gnome/evolution/dataserver/CalendarFactory",
        FactoryInterface = "org.gnome.evolution.dataserver.CalendarFactory", CalendarInterface = "org.gnome.evolution.dataserver.Calendar";

    private readonly DBusConnection _bus;
    private DesktopCalendarBus(DBusConnection bus) => _bus = bus;

    public static async Task<IDesktopCalendarBus> ConnectAsync(CancellationToken ct)
    {
        // a service started without the variable still finds the bus where systemd puts it
        var address = DBusAddress.Session ?? (Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } dir ? $"unix:path={dir}/bus" : null)
            ?? throw new DBusConnectFailedException("no session bus");
        var bus = new DBusConnection(address);
        try { await bus.ConnectAsync().AsTask().WaitAsync(ct); }
        catch { bus.Dispose(); throw; }
        return new DesktopCalendarBus(bus);
    }

    public async Task<IReadOnlyList<(string Uid, string Data)>> SourcesAsync(CancellationToken ct) =>
        await _bus.CallMethodAsync(Call(Sources, SourceManager, "org.freedesktop.DBus.ObjectManager", "GetManagedObjects"), static (Message m, object? _) =>
        {
            // a{oa{sa{sv}}}: each object, its interfaces, and their properties
            var found = new List<(string, string)>();
            var reader = m.GetBodyReader();
            var objects = reader.ReadDictionaryStart();
            while (reader.HasNext(objects))
            {
                reader.ReadObjectPathAsString();
                var interfaces = reader.ReadDictionaryStart();
                while (reader.HasNext(interfaces))
                {
                    var name = reader.ReadString();
                    var properties = reader.ReadDictionaryOfStringToVariantValue();
                    if (name == SourceInterface && Text(properties, "UID") is { } uid && Text(properties, "Data") is { } data) found.Add((uid, data));
                }
            }
            return found;
        }).WaitAsync(ct);

    private static string? Text(Dictionary<string, VariantValue> properties, string key) =>
        properties.TryGetValue(key, out var value) && value.Type == VariantValueType.String ? value.GetString() : null;

    public async Task<IReadOnlyList<string>> EventsAsync(string uid, IReadOnlyList<string> queries, CancellationToken ct)
    {
        // the answer names the object that stands for the calendar and the program that serves it; both live as long as this connection
        var (path, service) = await _bus.CallMethodAsync(Call(Calendars, CalendarFactory, FactoryInterface, "OpenCalendar", uid),
            static (Message m, object? _) => { var reader = m.GetBodyReader(); return (reader.ReadString(), reader.ReadString()); }).WaitAsync(ct);
        await _bus.CallMethodAsync(Call(service, path, CalendarInterface, "Open")).WaitAsync(ct);
        var events = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var query in queries)
            events.AddRange((await _bus.CallMethodAsync(Call(service, path, CalendarInterface, "GetObjectList", query),
                static (Message m, object? _) => { var reader = m.GetBodyReader(); return reader.ReadArrayOfString(); }).WaitAsync(ct)).Where(seen.Add));
        return events;
    }

    /// <summary>A method call with no argument or one string.</summary>
    private MessageBuffer Call(string service, string path, string iface, string method, string? argument = null)
    {
        using var writer = _bus.GetMessageWriter();
        writer.WriteMethodCallHeader(service, path, iface, method, argument is null ? null : "s");
        if (argument is not null) writer.WriteString(argument);
        return writer.CreateMessage();
    }

    public void Dispose() => _bus.Dispose();
}
