using System.Text.Json;
using Microsoft.Extensions.Logging;
using PhoneBox.Agent;
using Xunit;

namespace PhoneBox.Agent.Tests;

/// <summary>
/// Joining an event's meeting from an Agenda or Next up widget (the phone names the event, the agent opens the link it read),
/// and the events of a month for a Calendar widget.
/// </summary>
public sealed class CalendarMeetingTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "phonebox-calendar-meeting-" + Guid.NewGuid().ToString("N"));
    private readonly List<Uri> _opened = [];
    private readonly ListLogger<CalendarMonitor> _log = new();
    public CalendarMeetingTests() => Directory.CreateDirectory(_dir);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private const string Meet = "https://meet.google.com/abc-defg-hij";
    private static string At(double hours) => DateTime.UtcNow.AddHours(hours).ToString("yyyyMMdd'T'HHmmss'Z'");
    private static string Event(string uid, string title, double startsInHours, string more = "") =>
        $"BEGIN:VEVENT\r\nUID:{uid}\r\nDTSTART:{At(startsInHours)}\r\nDURATION:PT1H\r\nSUMMARY:{title}\r\n{more}END:VEVENT\r\n";

    private static object Widget(string id, string type, object? options = null) => new { id, type, x = 0, y = 0, w = 4, h = 4, options = options ?? new { } };

    private AgentConfig _config = new();
    private ConfigStore Store(bool pageEnabled, params object[] widgets)
    {
        var path = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, JsonSerializer.Serialize(new
        {
            pages = new object[] { new { id = "home", title = "Home", widgets = Array.Empty<object>() }, new { id = "day", title = "Day", enabled = pageEnabled, widgets } },
        }));
        var store = new ConfigStore(path);
        _config = store.Get();
        return store;
    }

    private CalendarMonitor Monitor(string ics, params object[] widgets) => Monitor(ics, true, widgets);
    private CalendarMonitor Monitor(string ics, bool pageEnabled, params object[] widgets) =>
        new(Store(pageEnabled, widgets), _log) { Opener = _opened.Add, Handler = Feed(ics) };

    private static FeedHttpTests.Fake Feed(string ics) =>
        new(_ => new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new StringContent("BEGIN:VCALENDAR\r\n" + ics + "END:VCALENDAR\r\n") });

    private static readonly List<CalendarSource> Sources = [new() { Name = "Work", Url = "https://calendar.example/secret.ics" }];
    private static readonly object Join = new { join = true };

    // ---------------------------------------------------------------- join

    [Fact]
    public async Task ThePhoneGetsTheServiceAndAnIdNeverTheLink()
    {
        using var monitor = Monitor(
            Event("me@example.test", "Standup", 2, $"X-GOOGLE-CONFERENCE:{Meet}\r\nDESCRIPTION:Or https://zoom.us/j/1\r\n")
            + Event("b", "Lunch", 3, "LOCATION:Noodle bar\r\n"),
            Widget("a", "agenda", Join));
        await monitor.Refresh(Sources, CancellationToken.None);
        var json = JsonSerializer.Serialize(monitor.ForPhone(_config), new JsonSerializerOptions(JsonSerializerDefaults.Web));
        foreach (var secret in new[] { "meet.google.com", "zoom.us", "example.test", "calendar.example", "uid", "meeting", "source" }) Assert.DoesNotContain(secret, json);
        var events = JsonDocument.Parse(json).RootElement.GetProperty("events").EnumerateArray().ToList();
        Assert.Equal("Google Meet", events[0].GetProperty("join").GetString()); // the field made for it before the description
        Assert.Equal(16, events[0].GetProperty("id").GetString()!.Length);
        Assert.False(events[1].TryGetProperty("join", out _));
        Assert.False(events[1].TryGetProperty("id", out _));
    }

    [Theory]
    [InlineData("agenda", null, true)]   // the option is off
    [InlineData("nextup", true, false)]  // its page is off
    [InlineData("calendar", true, true)] // not a widget that joins
    public async Task WithoutAWidgetThatOffersItNothingIsAddedAndNothingOpens(string type, bool? join, bool pageEnabled)
    {
        using var monitor = Monitor(Event("a", "Standup", 2, $"LOCATION:{Meet}\r\n"), pageEnabled, Widget("w", type, new { join }));
        await monitor.Refresh(Sources, CancellationToken.None);
        Assert.All(monitor.ForPhone(_config).Events, e => Assert.Equal((null, null), (e.Id, e.Join)));
        var id = monitor.Snapshot().Events.Select(e => CalendarEvent.SourceOf($"{e.Source}\n{e.Uid}\n{e.Start}")).Single();
        Assert.Contains("is off", monitor.JoinMeeting(id, null, "day/w"));
        Assert.Empty(_opened);
    }

    [Fact]
    public async Task ATapOpensTheLinkOfThatOccurrenceForThatWidgetOnly()
    {
        using var monitor = Monitor(
            $"BEGIN:VEVENT\r\nUID:daily\r\nDTSTART:{At(-47)}\r\nDURATION:PT1H\r\nRRULE:FREQ=DAILY\r\nSUMMARY:Standup\r\nDESCRIPTION:Join: {Meet}\\n\\nBring notes\r\nEND:VEVENT\r\n"
            + Event("z", "Review", 5, "URL:https://us02web.zoom.us/j/99?pwd=x\r\n"),
            Widget("on", "nextup", Join), Widget("off", "agenda"),
            Widget("s", "stack", new { widgets = new object[] { new { id = "card", type = "agenda", options = Join } } }));
        await monitor.Refresh(Sources, CancellationToken.None);
        var events = monitor.ForPhone(_config).Events.Where(e => e.Join is not null).ToList();
        Assert.Equal(events.Count, events.Select(e => e.Id).Distinct().Count()); // each occurrence has its own
        var review = events.Single(e => e.Title == "Review");
        Assert.Equal("Zoom", review.Join);

        Assert.Contains("is off", monitor.JoinMeeting(review.Id, null, "day/off")); // another widget's option does not count
        Assert.Contains("is off", monitor.JoinMeeting(review.Id, null, "on"));
        Assert.Contains("is off", monitor.JoinMeeting(review.Id, null, null));
        Assert.Contains("no longer", monitor.JoinMeeting("0123456789ABCDEF", null, "day/on"));
        Assert.Contains("no longer", monitor.JoinMeeting(null, null, "day/on"));
        Assert.Empty(_opened);

        Assert.Null(monitor.JoinMeeting(review.Id, null, "day/on"));
        Assert.Null(monitor.JoinMeeting(events.First(e => e.Title == "Standup").Id, null, "day/s:card")); // a card of a stack
        Assert.Equal(["https://us02web.zoom.us/j/99?pwd=x", Meet], _opened.Select(u => u.OriginalString));
        Assert.All(_log.Lines, l => { Assert.DoesNotContain("zoom.us", l); Assert.DoesNotContain("Review", l); });
    }

    [Fact]
    public async Task ABrowserThatDoesNotStartIsReported()
    {
        using var monitor = new CalendarMonitor(Store(true, Widget("a", "agenda", Join)), _log) { Opener = _ => throw new InvalidOperationException(Meet), Handler = Feed(Event("a", "Standup", 1, $"LOCATION:{Meet}\r\n")) };
        await monitor.Refresh(Sources, CancellationToken.None);
        Assert.Equal("Could not open it on the computer", monitor.JoinMeeting(monitor.ForPhone(_config).Events.Single().Id, null, "day/a"));
        Assert.All(_log.Lines, l => Assert.DoesNotContain(Meet, l));
    }

    [Fact]
    public void ThePhoneMayAskForBothOverWifi()
    {
        Assert.True(Lan.AllowedOverLan("/api/calendar/join"));
        Assert.True(Lan.AllowedOverLan("/api/calendar/month"));
    }

    // ---------------------------------------------------------------- a month

    private static long Ms(DateTime utc) => new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToUnixTimeMilliseconds();
    private static DateTime FirstOf(int monthsFromNow) { var t = DateTime.UtcNow.Date; return new DateTime(t.Year, t.Month, 1).AddMonths(monthsFromNow); }

    [Fact]
    public async Task AMonthHasItsEventsWhileACalendarWidgetShowsThemAndTheAgendaKeepsItsTwoWeeks()
    {
        var inThreeMonths = FirstOf(3).AddDays(9);
        var ics = Event("soon", "Standup", 2)
            + $"BEGIN:VEVENT\r\nUID:b\r\nDTSTART;VALUE=DATE:{inThreeMonths:yyyyMMdd}\r\nSUMMARY:Birthday\r\nEND:VEVENT\r\n"
            + $"BEGIN:VEVENT\r\nUID:c\r\nDTSTART:{inThreeMonths.AddMonths(1):yyyyMMdd}T100000Z\r\nDURATION:PT1H\r\nSUMMARY:Dentist\r\nEND:VEVENT\r\n";
        using var monitor = Monitor(ics, Widget("c", "calendar", new { events = true }));
        await monitor.Refresh(Sources, CancellationToken.None);
        Assert.Equal(["Standup"], monitor.Snapshot().Events.Select(e => e.Title));
        var month = monitor.Month(_config, Ms(FirstOf(3)), Ms(FirstOf(4)));
        Assert.Equal("ok", month.State);
        Assert.Equal(["Birthday"], month.Events.Select(e => e.Title));
        // eight weeks from the first day of the grid, as the panel asks: from last month to a year ahead
        string StateOf(int months, int daysBefore = 6) => monitor.Month(_config, Ms(FirstOf(months).AddDays(-daysBefore)), Ms(FirstOf(months).AddDays(56 - daysBefore))).State;
        Assert.All(Enumerable.Range(-1, 14), m => { Assert.Equal("ok", StateOf(m)); Assert.Equal("ok", StateOf(m, 0)); });
        Assert.Equal("outside", StateOf(-2));
        Assert.Equal("outside", StateOf(14));
        // never the whole year in one answer, and nothing for times that are no range
        var year = monitor.Month(_config, Ms(FirstOf(2)), Ms(FirstOf(13)));
        Assert.Equal(["Birthday"], year.Events.Select(e => e.Title));
        foreach (var (from, to) in new[] { (5L, 5L), (long.MaxValue, long.MaxValue), (long.MinValue, long.MaxValue), (Ms(FirstOf(1)), long.MaxValue), (Ms(FirstOf(1)), Ms(FirstOf(0))) })
            Assert.Equal(("outside", 0), (monitor.Month(_config, from, to).State, monitor.Month(_config, from, to).Events.Count));
    }

    [Fact]
    public async Task ACalendarThatCannotBeReadIsSaidWithTheMonth()
    {
        using var monitor = new CalendarMonitor(Store(true, Widget("c", "calendar", new { events = true })), _log)
            { Handler = new FeedHttpTests.Fake(_ => new HttpResponseMessage(System.Net.HttpStatusCode.NotFound)) };
        Assert.Equal("reading", monitor.Month(_config, Ms(FirstOf(0)), Ms(FirstOf(1))).State); // before the first reading
        await monitor.Refresh(Sources, CancellationToken.None);
        var month = monitor.Month(_config, Ms(FirstOf(0)), Ms(FirstOf(1)));
        Assert.Equal("ok", month.State);
        Assert.StartsWith("Work: ", Assert.Single(month.Errors));
        Assert.DoesNotContain("secret", month.Errors[0]);
    }

    [Fact]
    public async Task WithoutSuchAWidgetNoMonthIsReadOrSent()
    {
        using var monitor = Monitor(Event("soon", "Standup", 2), Widget("c", "calendar"), Widget("a", "agenda"));
        await monitor.Refresh(Sources, CancellationToken.None);
        var month = monitor.Month(_config, Ms(DateTime.UtcNow.Date), Ms(DateTime.UtcNow.Date.AddDays(7)));
        Assert.Equal(("off", 0), (month.State, month.Events.Count));
        Assert.Single(monitor.Snapshot().Events);
    }
}
