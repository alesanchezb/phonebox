using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using PhoneBox.Agent;
using Xunit;
using Item = MailMonitorTests.FakeImap.Item;

/// <summary>
/// The unread messages themselves: only recent or Primary mail counted, a widget's list of senders and subjects, opening one
/// in the browser, marking one as read, and the "new mail" rule. Everything here is off unless a widget or a rule asks.
/// </summary>
public sealed class MailMessagesTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "pb-mailmsg-" + Guid.NewGuid().ToString("N"));
    private readonly MailMonitorTests.FakeImap _imap = new();
    private readonly ListLogger<MailMonitor> _log = new();
    private readonly List<Uri> _opened = [];

    public MailMessagesTests()
    {
        Directory.CreateDirectory(_dir);
        _imap.Mail["INBOX"] = [Mail(101, "Ana Ruiz <ana@example.test>", "Factura de diciembre 🧾", 30, "a+1/x@example.test"), Mail(103, "noreply@shop.example", "Sale!", 90, null, primary: false), Mail(104, "Luis <luis@example.test>", "Lunch?", 5, "l@example.test")];
    }

    public void Dispose() { _imap.Dispose(); try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private static Item Mail(uint uid, string from, string subject, double minutesAgo, string? id = null, bool primary = true) =>
        new(uid, from, subject, DateTimeOffset.UtcNow.AddMinutes(-minutesAgo), id, primary);
    private void Arrives(Item item) { lock (_imap.Mail["INBOX"]) _imap.Mail["INBOX"].Add(item); }
    private List<string> Commands(string verb) => _imap.Commands.Where(c => (c + " ").Contains($" {verb} ", StringComparison.OrdinalIgnoreCase)).ToList();

    private static object Widget(string id, object options) => new { id, type = "mail", x = 0, y = 0, w = 4, h = 3, options };
    private static object Rule(string when, string? match = null, string? text = null) => new { id = "r", name = "Mail", enabled = true, when, match, then = "notify", text };

    private ConfigStore Store(object[] widgets, object[]? rules = null, int days = 0, bool primary = false, string? folders = null, int? port = null)
    {
        var path = Path.Combine(_dir, Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, Json(widgets, rules, days, primary, folders, port));
        return new ConfigStore(path);
    }
    private string Json(object[] widgets, object[]? rules, int days = 0, bool primary = false, string? folders = null, int? port = null) => JsonSerializer.Serialize(new
    {
        mail = new { enabled = true, everySec = 60, accounts = new[] { new { name = "Work", host = "127.0.0.1", port = port ?? _imap.Port, username = MailMonitorTests.User, password = MailMonitorTests.Password, folders, days, primary } } },
        pages = new object[] { new { id = "home", title = "Home", widgets = Array.Empty<object>() }, new { id = "p", title = "P", widgets } },
        rules = rules ?? [],
    });

    private async Task<MailMonitor> Run(ConfigStore store)
    {
        var monitor = new MailMonitor(store, _log) { ConfigCheck = TimeSpan.FromMilliseconds(50), CheckEvery = TimeSpan.FromMilliseconds(100), CertificateCheck = _imap.TrustOnlyMe, Opener = _opened.Add };
        await monitor.StartAsync(CancellationToken.None);
        await Until(() => monitor.Snapshot()[0].State is "ok" or "error");
        return monitor;
    }

    private static async Task Until(Func<bool> done, int ms = 10_000)
    {
        for (var until = DateTime.UtcNow.AddMilliseconds(ms); !done(); await Task.Delay(20)) Assert.True(DateTime.UtcNow < until, "timed out");
    }

    // ---------------------------------------------------------------- which mail counts

    [Theory]
    [InlineData(false, 0, 3)]
    [InlineData(true, 0, 2)]
    [InlineData(true, 7, 1)]
    public async Task OnlyRecentOrPrimaryMailCanCountReadOnly(bool primary, int days, int expected)
    {
        _imap.Gmail = true;
        _imap.Mail["INBOX"][0] = _imap.Mail["INBOX"][0] with { At = DateTimeOffset.UtcNow.AddDays(-9) };
        _imap.Unseen["INBOX"] = 3;
        using var monitor = await Run(Store([Widget("m", new { })], days: days, primary: primary));
        Assert.Equal(expected, monitor.Snapshot()[0].Unread);
        Assert.Equal([new MailFolderCount("INBOX", expected)], monitor.Snapshot()[0].Folders);
        if (primary || days > 0) Assert.NotEmpty(Commands("EXAMINE"));
        else Assert.Empty(Commands("EXAMINE")); // no filter: STATUS alone, as before
        Assert.Empty(Commands("SELECT"));
        Assert.Empty(Commands("FETCH")); // no sender or subject is read for a count
        if (days > 0) Assert.Contains($"SINCE {DateTime.Today.AddDays(-7).ToString("d-MMM-yyyy", System.Globalization.CultureInfo.InvariantCulture)}", Commands("SEARCH")[0]);
    }

    [Fact]
    public async Task APrimaryTabIsGmailsAloneAndAnotherServerCountsEverything()
    {
        using var monitor = await Run(Store([Widget("m", new { })], primary: true));
        Assert.Equal(("ok", 3), (monitor.Snapshot()[0].State, monitor.Snapshot()[0].Unread));
        Assert.All(_imap.Commands, c => Assert.DoesNotContain("X-GM-RAW", c));
    }

    [Fact]
    public void TheFiltersAreKeptWithinBounds()
    {
        static MailAccount N(int days) => MailConfig.Normalized(new MailAccount { Host = "imap.example", Username = "u", Days = days, Primary = true })!;
        Assert.Equal((0, 30, MailConfig.MaxDays, true), (N(-3).Days, N(30).Days, N(99_999).Days, N(1).Primary));
        // a change of either counts again at once
        Assert.Equal(3, new[] { N(0), N(1), new MailAccount { Host = "imap.example", Port = 993, Username = "u" } }.Select(a => MailMonitor.Signature(a, new MailConfig())).Distinct().Count());
    }

    // ---------------------------------------------------------------- the widget's list

    [Fact]
    public async Task AWidgetThatListsMessagesGetsTheNewestSendersAndSubjects()
    {
        var store = Store([Widget("m", new { messages = true }), Widget("plain", new { }), Widget("other", new { messages = true, accounts = "Home" })]);
        using var monitor = await Run(store);
        var messages = monitor.Messages(store.Get(), null, "p/m")!;
        Assert.Equal([("Luis", "Lunch?"), ("Ana Ruiz", "Factura de diciembre 🧾"), ("noreply@shop.example", "Sale!")], messages.Select(m => (m.From, m.Subject)));
        Assert.All(messages, m => Assert.Equal(("Work", 16, false), (m.Account, m.Id.Length, m.Web)));
        Assert.InRange(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() - messages[0].At, 4 * 60_000, 6 * 60_000);
        var json = JsonSerializer.Serialize(messages);
        foreach (var secret in new[] { "ana@example.test", "luis@", MailMonitorTests.User, MailMonitorTests.Password, "127.0.0.1", "a+1" }) Assert.DoesNotContain(secret, json);
        // another widget's option does not count, nor one that lists other accounts, nor none at all
        Assert.Null(monitor.Messages(store.Get(), null, "p/plain"));
        Assert.Empty(monitor.Messages(store.Get(), null, "p/other")!);
        Assert.Null(monitor.Messages(store.Get(), null, null));
        Assert.Null(monitor.Messages(store.Get(), null, "home/m"));

        // read-only, the envelope alone, and each one once however often the account is counted
        var counts = _imap.Logins;
        await Until(() => _imap.Logins > counts + 2);
        Assert.Empty(Commands("SELECT"));
        Assert.Empty(Commands("STORE"));
        var fetch = Assert.Single(Commands("FETCH"));
        Assert.DoesNotContain("BODY", fetch);
        Assert.DoesNotContain("RFC822", fetch);
        Assert.All(_imap.Mail["INBOX"], m => Assert.False(m.Seen));
        Assert.All(_log.Lines, l => { Assert.DoesNotContain("Ana", l); Assert.DoesNotContain("Lunch", l); });
    }

    [Fact]
    public async Task TurningTheListOffForgetsWhatWasRead()
    {
        var store = Store([Widget("m", new { messages = true })]);
        using var monitor = await Run(store);
        Assert.Equal(3, monitor.Messages(store.Get(), null, "p/m")!.Count);
        await Save(store, monitor, Json([Widget("m", new { })], null));
        var fetched = Commands("FETCH").Count;
        await Save(store, monitor, Json([Widget("m", new { messages = true })], null));
        await Until(() => monitor.Messages(store.Get(), null, "p/m")!.Count == 3);
        Assert.Equal(fetched + 1, Commands("FETCH").Count); // read anew: nothing had been kept
    }

    private int _saves;
    private async Task Save(ConfigStore store, MailMonitor monitor, string json)
    {
        File.WriteAllText(store.Path, json);
        File.SetLastWriteTimeUtc(store.Path, DateTime.UtcNow.AddSeconds(5 * ++_saves)); // a new stamp, so the store reads it again
        var logins = _imap.Logins;
        await Until(() => _imap.Logins > logins + 2);
    }

    [Fact]
    public async Task OnlyTheNewestAreReadAndAMessageInTwoFoldersIsListedOnce()
    {
        _imap.Mail["INBOX"] = Enumerable.Range(1, 60).Select(n => Mail((uint)n, "a@example.test", "n" + n, 100 - n, $"m{n}@example.test")).ToList();
        _imap.Unseen["Important"] = 0;
        _imap.Mail["Important"] = [Mail(9, "a@example.test", "n60", 40, "m60@example.test")];
        var store = Store([Widget("m", new { messages = true })], folders: "INBOX, Important");
        using var monitor = await Run(store);
        var messages = monitor.Messages(store.Get(), null, "p/m")!;
        Assert.Equal(Enumerable.Range(0, MailMonitor.MaxMessages).Select(n => "n" + (60 - n)), messages.Select(m => m.Subject));
        Assert.Equal(61, monitor.Snapshot()[0].Unread);
    }

    [Fact]
    public async Task TwoMessagesOfAFolderAreTwoEvenWithTheSameMessageId()
    {
        // the sender writes the Message-ID: one that repeats it must not hide another message
        _imap.Mail["INBOX"] = [Mail(1, "a@example.test", "first", 9, "same@example.test"), Mail(2, "b@example.test", "second", 8, "same@example.test")];
        var store = Store([Widget("m", new { messages = true, markRead = true })], [Rule("mail-new")]);
        using var monitor = await Run(store);
        Assert.Equal(["second", "first"], monitor.Messages(store.Get(), null, "p/m")!.Select(m => m.Subject));
        Arrives(Mail(3, "c@example.test", "third", 1, "same@example.test"));
        Arrives(Mail(4, "d@example.test", "fourth", 0, "same@example.test"));
        await Until(() => monitor.New([]).Count == 2);
        Assert.Null(await monitor.MarkReadAsync(monitor.Messages(store.Get(), null, "p/m")![0].Id, null, "p/m", CancellationToken.None));
        Assert.Equal(["third", "second", "first"], monitor.Messages(store.Get(), null, "p/m")!.Select(m => m.Subject));
        Assert.Equal("third", Assert.Single(monitor.New([])).Subject);
        Assert.Equal(3, monitor.Snapshot()[0].Unread);
    }

    [Theory]
    [InlineData("a\r\nb\tc   d", "a b c d")]
    [InlineData("\u202egnp.exe\u202c \u200bhi\ufeff", "gnp.exe hi")] // text that turns itself around, or hides
    [InlineData("👨‍👩‍👧 family", "👨‍👩‍👧 family")]
    [InlineData(null, "")]
    public void ASendersTextIsOneVisibleLine(string? text, string expected) => Assert.Equal(expected, MailMonitor.Line(text));

    [Fact]
    public void AVeryLongSubjectIsCutBetweenCharacters()
    {
        var cut = MailMonitor.Line(new string('x', 199) + "🧾" + new string('y', 50));
        Assert.Equal(new string('x', 199) + "…", cut);
    }

    // ---------------------------------------------------------------- open and mark as read

    [Fact]
    public async Task ATapOpensTheMessageInGmailByItsMessageId()
    {
        _imap.Gmail = true;
        var store = Store([Widget("m", new { messages = true, open = true }), Widget("list", new { messages = true }), Widget("half", new { open = true })]);
        using var monitor = await Run(store);
        var messages = monitor.Messages(store.Get(), null, "p/m")!;
        Assert.Equal([true, true, false], messages.Select(m => m.Web)); // the last has no Message-ID to find it by
        Assert.Contains("is off", monitor.Open(messages[1].Id, null, "p/list"));
        Assert.Contains("is off", monitor.Open(messages[1].Id, null, "p/half"));
        Assert.Contains("no longer", monitor.Open("0123456789ABCDEF", null, "p/m"));
        Assert.Contains("Only Gmail", monitor.Open(messages[2].Id, null, "p/m"));
        Assert.Empty(_opened);
        Assert.Null(monitor.Open(messages[1].Id, null, "p/m"));
        Assert.Equal("https://mail.google.com/mail/?authuser=me%40example.test#search/rfc822msgid%3Aa%2B1%2Fx%40example.test", Assert.Single(_opened).AbsoluteUri);
    }

    [Fact]
    public async Task AMessageOfAnotherServerHasNoPageToOpen()
    {
        var store = Store([Widget("m", new { messages = true, open = true })]);
        using var monitor = await Run(store);
        var first = monitor.Messages(store.Get(), null, "p/m")![0];
        Assert.False(first.Web);
        Assert.Contains("Only Gmail", monitor.Open(first.Id, null, "p/m"));
        Assert.Empty(_opened);
    }

    [Fact]
    public async Task AMessageIsMarkedReadOnlyForAWidgetThatMay()
    {
        var store = Store([Widget("m", new { messages = true, markRead = true }), Widget("list", new { messages = true })]);
        using var monitor = await Run(store);
        var luis = monitor.Messages(store.Get(), null, "p/m")![0];
        Assert.Contains("is off", await monitor.MarkReadAsync(luis.Id, null, "p/list", CancellationToken.None));
        Assert.Contains("no longer", await monitor.MarkReadAsync("nope", null, "p/m", CancellationToken.None));
        Assert.Empty(Commands("SELECT"));

        Assert.Null(await monitor.MarkReadAsync(luis.Id, null, "p/m", CancellationToken.None));
        Assert.Equal([104u], _imap.Mail["INBOX"].Where(m => m.Seen).Select(m => m.Uid));
        Assert.Contains("+FLAGS.SILENT (\\Seen)", Assert.Single(Commands("STORE")));
        // gone from the list and the count at once, not at the next count
        Assert.DoesNotContain(monitor.Messages(store.Get(), null, "p/m")!, m => m.Id == luis.Id);
        Assert.Equal(2, monitor.Snapshot()[0].Unread);
        Assert.Contains("no longer", await monitor.MarkReadAsync(luis.Id, null, "p/m", CancellationToken.None));
    }

    [Fact]
    public async Task AFolderNumberedAnewIsNotMarkedByAnOldNumber()
    {
        var store = Store([Widget("m", new { messages = true, markRead = true })]);
        using var monitor = new MailMonitor(store, _log) { ConfigCheck = TimeSpan.FromMilliseconds(50), CertificateCheck = _imap.TrustOnlyMe }; // counted once
        await monitor.StartAsync(CancellationToken.None);
        await Until(() => monitor.Snapshot()[0].State == "ok");
        _imap.Validity = 8;
        Assert.Contains("no longer", await monitor.MarkReadAsync(monitor.Messages(store.Get(), null, "p/m")![0].Id, null, "p/m", CancellationToken.None));
        Assert.Empty(Commands("STORE"));
    }

    // ---------------------------------------------------------------- the rule

    [Fact]
    public async Task OnlyWhatArrivesAfterTheFirstCountIsNew()
    {
        var store = Store([], [Rule("mail-new")]);
        using var monitor = await Run(store);
        Assert.Empty(monitor.New([])); // three unread ones were there already
        Arrives(Mail(105, "Ana Ruiz <ana@example.test>", "Second", 0, "s@example.test"));
        await Until(() => monitor.New([]).Count == 1);
        Assert.Equal("Second", monitor.New([])[0].Subject);
        // by a sender's name or address, or by the account
        foreach (var word in new[] { "ana", "RUIZ", "@example.test", "work" }) Assert.Single(monitor.New([word]));
        Assert.Empty(monitor.New(["luis"]));
        // read somewhere else: not new any more
        _imap.Mail["INBOX"][^1].Seen = true;
        await Until(() => monitor.New([]).Count == 0);
        // the server numbered the folder anew: everything has a new number, and nothing is new
        _imap.Validity = 8;
        var logins = _imap.Logins;
        await Until(() => _imap.Logins > logins + 2);
        Assert.Empty(monitor.New([]));
    }

    [Fact]
    public async Task ARuleKeepsItsNewMailWhileTheServerIsAway()
    {
        var store = Store([], [Rule("mail-new")]);
        using var monitor = await Run(store);
        Arrives(Mail(105, "Ana Ruiz <ana@example.test>", "Second", 0));
        await Until(() => monitor.New([]).Count == 1);
        _imap.Mail.Remove("INBOX", out var mail); // the folder cannot be opened for a while
        await Until(() => monitor.Snapshot()[0].State == "error");
        Assert.Single(monitor.New([])); // else the rule would end, and tell the same message again
        Arrival(mail!);
        Assert.Single(monitor.New([]));
    }
    private void Arrival(List<Item> mail) => _imap.Mail["INBOX"] = mail;

    [Fact]
    public async Task ARuleActsOnceForEachNewMessageAndOnlyItsNotificationNamesASender()
    {
        var store = Store([], [
            new { id = "who", name = "New mail", enabled = true, when = "mail-new", then = "notify", text = "{from}: {subject} ({detail})" },
            new { id = "count", name = "Count", enabled = true, when = "mail-new", then = "notify" },
            new { id = "ana", name = "Ana", enabled = true, when = "mail-new", match = "ana@example.test", then = "notify", text = "{subject}" },
            new { id = "value", name = "Value", enabled = true, when = "mail-new", then = "push", key = "mail", pushValue = "{detail} {from}" },
        ]);
        using var monitor = await Run(store);
        using var push = new PushStore(NullLogger<PushStore>.Instance, Path.Combine(_dir, "push.json"));
        var log = new ListLogger<RuleEngine>();
        var rules = new RuleEngine(store, push, new SessionMonitor(NullLogger<SessionMonitor>.Instance), new MediaMonitor(NullLogger<MediaMonitor>.Instance),
            new SystemMonitor(NullLogger<SystemMonitor>.Instance), new PrivacyMonitor(NullLogger<PrivacyMonitor>.Instance), new CalendarMonitor(store, NullLogger<CalendarMonitor>.Instance),
            new ObsMonitor(store, NullLogger<ObsMonitor>.Instance), new QuotaMonitor(NullLogger<QuotaMonitor>.Instance), new GitHubMonitor(NullLogger<GitHubMonitor>.Instance),
            new BatteryMonitor(NullLogger<BatteryMonitor>.Instance), new PingMonitor(), new AudioControl(), log, mail: monitor);
        List<string?> Pass()
        {
            var seq = push.Seq;
            rules.Evaluate();
            return push.Since(seq).Where(e => e.Kind == "notify").Select(e => e.Data!.Value.GetProperty("text").GetString()).ToList();
        }

        Assert.Empty(Pass()); // what was unread before is not news
        Arrives(Mail(105, "Ana Ruiz <ana@example.test>", "Is {from} filled in?", 0, "s@example.test"));
        await Until(() => monitor.New([]).Count == 1);
        Assert.Equal(["Ana Ruiz: Is {from} filled in? (Work: 1 new message)", "Work: 1 new message", "Is {from} filled in?"], Pass());
        Assert.Empty(Pass()); // once for each message, though the rule stays active

        Arrives(Mail(106, "Luis <luis@example.test>", "Lunch", -2));
        Arrives(Mail(107, "shop@example.test", "Offer", -1));
        await Until(() => monitor.New([]).Count == 3);
        Assert.Equal(["Luis, shop@example.test: Lunch · Offer (Work: 2 new messages)", "Work: 2 new messages"], Pass());

        // the count alone in what is logged and in a pushed value, which is kept in a file
        Assert.Contains(log.Lines, l => l.Contains("rule who fired again (Work: 2 new messages)"));
        Assert.Equal("Work: 2 new messages {from}", push.Snapshot()["mail"].Data.GetString());
        Assert.All(log.Lines.Concat(_log.Lines), l => Assert.DoesNotMatch("Ana Ruiz|Luis|Lunch|Offer|example", l));

        rules.Test(store.Get().Rules[0]); // the Test button has no message to name
        Assert.Equal("test: test (test)", push.Since(0).Last(e => e.Kind == "notify").Data!.Value.GetProperty("text").GetString());
    }

    [Fact]
    public void TheAccountsInUseAndWhetherTheirMessagesAreRead()
    {
        static Dictionary<string, bool> Uses(object[] widgets, object[] rules)
        {
            var c = JsonSerializer.Deserialize<AgentConfig>(JsonSerializer.Serialize(new
            {
                mail = new { enabled = true, accounts = new[] { new { name = "Work", host = "h", username = "u" }, new { name = "Home", host = "h", username = "v" } } },
                pages = new object[] { new { id = "p", title = "P", widgets } }, rules,
            }), ConfigStore.ReadOpts)!;
            return MailMonitor.Uses(c);
        }
        Assert.Empty(Uses([], []));
        Assert.Equal(new() { ["Work"] = false, ["Home"] = false }, Uses([Widget("m", new { })], []));
        Assert.Equal(new() { ["Work"] = false, ["Home"] = true }, Uses([Widget("m", new { }), Widget("n", new { messages = true, accounts = "home" })], []));
        Assert.Equal(new() { ["Work"] = true }, Uses([], [Rule("mail-new", "work")]));
        Assert.Equal(new() { ["Work"] = true, ["Home"] = true }, Uses([], [Rule("mail-new", "work|ana@example.test")])); // a sender writes to any account
        Assert.Equal(new() { ["Work"] = true, ["Home"] = true }, Uses([], [Rule("mail-new")]));
        Assert.Equal(new() { ["Home"] = false }, Uses([], [Rule("mail-unread", "home")]));
    }
}
