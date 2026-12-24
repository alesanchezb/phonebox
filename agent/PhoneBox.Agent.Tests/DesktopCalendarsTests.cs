using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Tmds.DBus.Protocol;
using Xunit;

/// <summary>The calendars of a Linux desktop's accounts, read from Evolution Data Server (a fake one here).</summary>
public sealed class DesktopCalendarsTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "phonebox-desktop-calendars-" + Guid.NewGuid().ToString("N"));
    public DesktopCalendarsTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    // ---------------------------------------------------------------- a calendar service that answers from memory

    private sealed class FakeBus : IDesktopCalendarBus
    {
        /// <summary>What the service names at each question; the last answer repeats.</summary>
        public required List<(string Uid, string Data)[]> Sources { get; init; }
        public Func<string, CancellationToken, Task<string[]>> Events { get; init; } = (_, _) => Task.FromResult(Array.Empty<string>());
        public int Asked, Closed;
        public readonly List<string> Opened = [];
        public readonly List<string> Queries = [];

        public Task<IReadOnlyList<(string Uid, string Data)>> SourcesAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<(string, string)>>(Sources[Math.Min(Asked++, Sources.Count - 1)]);

        public async Task<IReadOnlyList<string>> EventsAsync(string uid, IReadOnlyList<string> queries, CancellationToken ct)
        {
            lock (Opened) { Opened.Add(uid); Queries.AddRange(queries); }
            return await Events(uid, ct);
        }

        public void Dispose() => Closed++;
    }

    private static DesktopCalendars Reader(FakeBus bus, TimeSpan? limit = null) =>
        new(_ => Task.FromResult<IDesktopCalendarBus>(bus), limit) { AskAgainAfter = TimeSpan.FromMilliseconds(1) };

    private static (string, string) Calendar(string uid, string name, string parent = "account", string extra = "", string calendar = "Color=#9FE1E7") =>
        (uid, $"\n[Data Source]\nDisplayName={name}\nDisplayName[es]=Otro nombre\nEnabled=true\nParent={parent}\n{extra}\n[Calendar]\nBackendName=caldav\n{calendar}\nSelected=true\n");

    private static readonly (string, string) Account = ("account", "[Data Source]\nDisplayName=me@example.test\nEnabled=true\n\n[Collection]\nBackendName=google\n");
    private static readonly DateTime From = new(2026, 12, 22, 0, 0, 0, DateTimeKind.Utc);

    private static string Event(string uid, string title, string start) =>
        $"BEGIN:VEVENT\r\nUID:{uid}\r\nDTSTART:{start}\r\nDURATION:PT1H\r\nSUMMARY:{title}\r\nEND:VEVENT\r\n";

    // ---------------------------------------------------------------- the addresses and the list

    [Fact]
    public void OnlyDesktopCalendarAddressesNameACalendar()
    {
        Assert.Equal("abc-1", DesktopCalendarSource.IdOf("desktop-calendar:abc-1"));
        Assert.Equal("abc-1", DesktopCalendarSource.IdOf("  DESKTOP-CALENDAR: abc-1 "));
        Assert.Null(DesktopCalendarSource.IdOf("desktop-calendar:"));
        Assert.Null(DesktopCalendarSource.IdOf("desktop-calendar:a\nb"));
        Assert.Null(DesktopCalendarSource.IdOf("desktop-calendar:" + new string('x', 201)));
        Assert.Null(DesktopCalendarSource.IdOf("https://example.com/desktop-calendar:x.ics"));
        Assert.Null(DesktopCalendarSource.IdOf(null));
    }

    [Fact]
    public async Task TheListHasTheEnabledCalendarsWithTheirAccountAndColour()
    {
        var bus = new FakeBus
        {
            Sources = [[
                Account,
                Calendar("work", "Work \\\\ team\\s"),
                Calendar("family", "Family", calendar: "Color=tomato"),
                Calendar("local", "Personal", parent: "local-stub"),
                ("off", "[Data Source]\nDisplayName=Off\nEnabled=false\n[Calendar]\nBackendName=local\n"),
                Calendar("hidden", "Hidden", calendar: "Enabled=false"),
                ("tasks", "[Data Source]\nDisplayName=Tasks\nEnabled=true\n[Task List]\nBackendName=local\n"),
                ("book", "[Data Source]\nDisplayName=Contacts\nEnabled=true\n[Address Book]\nBackendName=local\n"),
            ]],
        };
        var list = await Reader(bus).ListAsync(CancellationToken.None);
        Assert.Equal((DesktopCalendarSource.Allowed, null), (list.State, list.Why));
        Assert.Equal(
        [
            new("local", "Personal", "", "#9fe1e7"),
            new("family", "Family", "me@example.test", null), // a colour name is not one the settings page takes
            new("work", @"Work \ team", "me@example.test", "#9fe1e7"),
        ], list.Calendars);
        Assert.Empty(bus.Opened); // listing opens no calendar
        Assert.Equal(1, bus.Closed);
    }

    [Fact]
    public async Task AServiceThatIsStillStartingIsAskedAgain()
    {
        // after a login the first answer has the local calendars only; those of the accounts follow
        var local = Calendar("local", "Personal", parent: "local-stub");
        (string, string)[] all = [local, Account, Calendar("work", "Work")];
        var listing = new FakeBus { Sources = [[local], all] };
        Assert.Equal(["local", "work"], (await Reader(listing).ListAsync(CancellationToken.None)).Calendars.Select(c => c.Id));

        var reading = new FakeBus { Sources = [[local], [local], all], Events = (_, _) => Task.FromResult(new[] { Event("a", "Standup", "20261223T150000Z") }) };
        var read = await Reader(reading).ReadAsync(["work"], From, From.AddDays(15), CancellationToken.None);
        Assert.NotNull(read["work"].Text);
        Assert.Equal(3, reading.Asked); // and no more once it names the calendar
    }

    [Fact]
    public async Task ADesktopWithoutTheServiceSaysWhatToInstall()
    {
        var reader = new DesktopCalendars(_ => throw new DBusErrorReplyException("org.freedesktop.DBus.Error.ServiceUnknown", "The name me@example.test was not provided"));
        var list = await reader.ListAsync(CancellationToken.None);
        Assert.Equal(DesktopCalendarSource.Unavailable, list.State);
        Assert.Contains("Evolution Data Server is not installed", list.Why);
        Assert.DoesNotContain("example.test", list.Why); // the service's own text can name the account
        Assert.Equal(DesktopCalendarSource.Unavailable, DesktopCalendarSource.NotHere.State);
    }

    // ---------------------------------------------------------------- reading

    [Fact]
    public async Task OneCalendarThatFailsOrIsLateDoesNotTakeTheOthersWithIt()
    {
        var bus = new FakeBus
        {
            Sources = [[Account, Calendar("work", "Work"), Calendar("broken", "Broken"), Calendar("slow", "Slow")]],
            Events = async (uid, ct) =>
            {
                if (uid == "broken") throw new DBusErrorReplyException("org.gnome.evolution.dataserver.Calendar.Error", "password of me@example.test refused");
                if (uid == "slow") await Task.Delay(Timeout.Infinite, ct);
                return [Event("a", "Standup", "20261223T150000Z")];
            },
        };
        var read = await Reader(bus, TimeSpan.FromMilliseconds(400)).ReadAsync(["work", "broken", "slow", "gone", "work"], From, From.AddDays(15), CancellationToken.None);
        Assert.Equal(4, read.Count);
        Assert.Equal("Standup", Assert.Single(Ics.Parse(read["work"].Text!, From, From.AddDays(15))).Title);
        Assert.Contains("could not read it", read["broken"].Error);
        Assert.DoesNotContain("example.test", read["broken"].Error);
        Assert.Contains("in time", read["slow"].Error);
        Assert.Contains("not on this computer any more", read["gone"].Error);
        Assert.DoesNotContain("gone", bus.Opened); // never asked for a calendar the service does not name
        Assert.Equal(1, bus.Closed);
        Assert.Equal(["(occur-in-time-range? (make-time \"20261222T000000Z\") (make-time \"20270106T000000Z\"))", "(has-recurrences? #t)"], bus.Queries.Distinct());
    }

    private CalendarMonitor Monitor(IDesktopCalendars? desktop) =>
        new(new ConfigStore(Path.Combine(_dir, "config.json")), NullLogger<CalendarMonitor>.Instance, null, desktop);

    private static string At(double hoursFromNow) => DateTime.UtcNow.AddHours(hoursFromNow).ToString("yyyyMMdd'T'HHmmss'Z'");

    [Fact]
    public async Task TheMonitorShowsTheirEventsUnderTheNameAndColourOfTheSettingsAndKeepsTheLastGoodOnes()
    {
        string? error = null;
        var connections = 0;
        var bus = new FakeBus
        {
            Sources = [[Account, Calendar("work", "me@example.test"), Calendar("family", "Family")]],
            Events = (uid, _) => error is null
                ? Task.FromResult(new[] { uid == "work" ? Event("a", "Standup", At(2)) : Event("b", "Dinner", At(5)) })
                : throw new DBusErrorReplyException(error, ""),
        };
        using var monitor = Monitor(new DesktopCalendars(_ => { connections++; return Task.FromResult<IDesktopCalendarBus>(bus); }));
        List<CalendarSource> sources = [new() { Name = "Work", Url = "desktop-calendar:work", Color = "#123456" }, new() { Url = "Desktop-Calendar:family" }];
        await monitor.Refresh(sources, CancellationToken.None);
        var snap = monitor.Snapshot();
        Assert.Equal([("Standup", "Work", "#123456"), ("Dinner", "Calendar", "#60a5fa")], snap.Events.Select(e => (e.Title, e.Calendar, e.Color)));
        Assert.Empty(snap.Errors);
        Assert.Equal(1, connections); // both over one connection

        error = "org.gnome.evolution.dataserver.Calendar.Error";
        await monitor.Refresh(sources, CancellationToken.None);
        snap = monitor.Snapshot();
        Assert.Equal(["Standup", "Dinner"], snap.Events.Select(e => e.Title));
        Assert.Equal(["Work: this computer's calendar service could not read it", "Calendar: this computer's calendar service could not read it"], snap.Errors);
    }

    [Fact]
    public async Task OtherSystemsAndBrokenAddressesReportAnErrorAndAreNeverFetched()
    {
        using var elsewhere = Monitor(null);
        await elsewhere.Refresh([new() { Name = "Work", Url = "desktop-calendar:work" }], CancellationToken.None);
        Assert.Equal(["Work: only on Linux"], elsewhere.Snapshot().Errors);

        var bus = new FakeBus { Sources = [[Account, Calendar("work", "Work")]] };
        using var here = Monitor(Reader(bus));
        await here.Refresh([new() { Name = "Bad", Url = "desktop-calendar:" }, new() { Name = "Work", Url = "desktop-calendar:work" }], CancellationToken.None);
        Assert.Equal(["Bad: not a calendar of this computer"], here.Snapshot().Errors);
        Assert.Equal(["work"], bus.Opened);
    }

    [Fact]
    public void TheListIsNotOfferedOverWifi()
    {
        // a calendar's name can be its account's address: the phone gets only what the settings say
        Assert.False(Lan.AllowedOverLan("/api/calendars/desktop"));
        Assert.True(Lan.AllowedOverLan("/api/calendar"));
    }
}
