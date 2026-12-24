using System.Security.Cryptography;
using System.Text;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Search;

namespace PhoneBox.Agent;

/// <summary>
/// An unread message as a Mail widget that lists messages gets it: who sent it (the address only for a sender without a
/// name), its subject, when it arrived and whether it can be opened in the computer's browser. Never its text.
/// </summary>
public sealed record MailMessageView(string Id, string Account, string From, string Subject, long At, bool Web);

/// <summary>An unread message as the agent keeps it, in memory only.</summary>
internal sealed record MailMessage(string Id, string Account, string Folder, uint Validity, uint Uid, string Name, string Address, string Subject, long At, string? MessageId)
{
    public string From => Name.Length > 0 ? Name : Address;
    /// <summary>The same for a message that is in two of the account's folders (Gmail's labels are folders).</summary>
    public string Same => MessageId ?? Id;
}

/// <summary>
/// What the agent knows of an account's unread messages between two counts, in memory only: the newest ones, and those that
/// arrived since it started to look. Nothing is kept while no widget lists them and no "new mail" rule watches the account.
/// </summary>
internal sealed class MailInbox
{
    private readonly object _gate = new();
    private readonly Dictionary<string, List<MailMessage>> _unread = [];
    // per folder, the last message that was there: a later one is new
    private readonly Dictionary<string, (uint Validity, uint Last)> _last = [];
    private readonly List<(MailMessage Message, long Since)> _new = [];
    private bool _wanted;

    /// <summary>Whether senders and subjects are read at all. Turned off, what was read is forgotten.</summary>
    public bool Wanted
    {
        get { lock (_gate) return _wanted; }
        set
        {
            lock (_gate)
            {
                _wanted = value;
                if (value) return;
                _unread.Clear();
                _last.Clear();
                _new.Clear();
            }
        }
    }

    /// <summary>The server has Gmail's extensions, so a message can be opened by its Message-ID.</summary>
    public volatile bool Gmail;

    public List<MailMessage> Unread() { lock (_gate) return Once(_unread.Values.SelectMany(l => l), m => m); }
    public List<(MailMessage Message, long Since)> New() { lock (_gate) return Once(_new, n => n.Message); }

    /// <summary>
    /// A message that is in two folders, once. Two messages of one folder are two, whatever they say: the sender writes the
    /// Message-ID, and some programs give every message the same.
    /// </summary>
    private static List<T> Once<T>(IEnumerable<T> all, Func<T, MailMessage> of) =>
        all.GroupBy(x => of(x).Same).SelectMany(same => same.GroupBy(x => of(x).Folder).First()).ToList();

    public MailMessage? Known(string folder, uint validity, uint uid) { lock (_gate) return _unread.GetValueOrDefault(folder)?.FirstOrDefault(m => m.Uid == uid && m.Validity == validity); }

    /// <summary>
    /// One reading of a folder: its newest unread messages, every unread one's number and the last one the folder has. The
    /// first reading only says where new mail starts, as does one after the server numbered the folder anew.
    /// </summary>
    public void Read(string folder, uint validity, IReadOnlyList<MailMessage> newest, IReadOnlySet<uint> unread, uint last, long now)
    {
        lock (_gate)
        {
            if (!_wanted) return; // turned off while it was being read
            _unread[folder] = [.. newest];
            // one that was read or deleted since is not new any more, and neither is one of ten minutes ago
            _new.RemoveAll(n => now - n.Since >= MailMonitor.NewForMs || n.Message.Folder == folder && (n.Message.Validity != validity || !unread.Contains(n.Message.Uid)));
            var before = _last.TryGetValue(folder, out var was) && was.Validity == validity ? was.Last : (uint?)null;
            if (before is { } b) _new.AddRange(newest.Where(m => m.Uid > b).Select(m => (m, now)));
            _last[folder] = (validity, Math.Max(before ?? 0, last));
        }
    }

    /// <summary>A message was marked read from the phone. Returns the folders it was unread in.</summary>
    public List<string> Remove(MailMessage message)
    {
        bool It(MailMessage m) => m.Id == message.Id || m.Folder != message.Folder && m.Same == message.Same;
        lock (_gate)
        {
            _new.RemoveAll(n => It(n.Message));
            return _unread.Where(f => f.Value.RemoveAll(It) > 0).Select(f => f.Key).ToList();
        }
    }
}

/// <summary>
/// The unread messages themselves: a widget's list of them, opening one in the computer's browser and marking one as read,
/// each an option of the Mail widget that is off by default, and what a "new mail" rule asks for.
/// </summary>
public sealed partial class MailMonitor
{
    public const string NewTrigger = "mail-new";
    /// <summary>How many of an account's newest unread messages the agent reads the sender and subject of, per folder.</summary>
    internal const int MaxMessages = 20;
    /// <summary>How long an unread message counts as new for the rules.</summary>
    internal const long NewForMs = 10 * 60_000;
    private const int MaxText = 200;
    /// <summary>
    /// What Gmail's Primary tab holds: the inbox without its other tabs. "category:primary" is no use here: over IMAP it finds
    /// nothing, where this finds exactly the messages that are in none of the four others.
    /// </summary>
    internal const string PrimaryTab = "-category:promotions -category:social -category:updates -category:forums";

    /// <summary>Test seam: opens a message's page on this computer.</summary>
    internal Action<Uri> Opener { get; init; } = FeedMonitor.OpenInBrowser;

    /// <summary>
    /// The unread messages a filter leaves in a folder. It is opened with EXAMINE, read-only, so the server itself refuses to
    /// change anything in it; senders and subjects come from the envelope, and no message is fetched.
    /// </summary>
    private static async Task<int> SearchAsync(ImapClient client, IMailFolder folder, string name, MailAccount a, MailInbox? inbox, CancellationToken ct)
    {
        await folder.OpenAsync(FolderAccess.ReadOnly, ct);
        SearchQuery query = SearchQuery.NotSeen;
        if (a.Days > 0) query = query.And(SearchQuery.DeliveredAfter(DateTime.Today.AddDays(-a.Days)));
        var gmail = client.Capabilities.HasFlag(ImapCapabilities.GMailExt1);
        if (a.Primary && gmail) query = query.And(SearchQuery.GMailRawSearch(PrimaryTab));
        var uids = await folder.SearchAsync(query, ct);
        if (inbox is not { Wanted: true }) return uids.Count;

        inbox.Gmail = gmail;
        var validity = folder.UidValidity;
        // the highest numbers arrived last; an envelope that was read before is not asked for again
        var newest = uids.OrderByDescending(u => u.Id).Take(MaxMessages).ToList();
        var known = newest.Select(u => inbox.Known(name, validity, u.Id)).OfType<MailMessage>().ToDictionary(m => m.Uid);
        var missing = newest.Where(u => !known.ContainsKey(u.Id)).OrderBy(u => u.Id).ToList(); // ascending: "101:104", not "104:101"
        if (missing.Count > 0)
            foreach (var s in await folder.FetchAsync(missing, MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope | MessageSummaryItems.InternalDate, ct))
                known[s.UniqueId.Id] = Message(a.Name ?? "", name, validity, s);
        var last = Math.Max(uids.Count > 0 ? uids.Max(u => u.Id) : 0, folder.UidNext is { Id: > 0 } next ? next.Id - 1 : 0);
        inbox.Read(name, validity, newest.Where(u => known.ContainsKey(u.Id)).Select(u => known[u.Id]).ToList(),
            uids.Select(u => u.Id).ToHashSet(), last, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        return uids.Count;
    }

    private static MailMessage Message(string account, string folder, uint validity, IMessageSummary s)
    {
        var from = s.Envelope?.From.Mailboxes.FirstOrDefault() ?? s.Envelope?.Sender.Mailboxes.FirstOrDefault();
        // the server's own time of arrival: the date in the message is whatever its sender wrote
        var at = s.InternalDate ?? s.Envelope?.Date ?? DateTimeOffset.UtcNow;
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{account}\n{folder}\n{validity}\n{s.UniqueId.Id}")))[..16];
        var messageId = s.Envelope?.MessageId is { Length: > 0 and <= 500 } m && !m.Any(ch => char.IsWhiteSpace(ch) || char.IsControl(ch)) ? m : null;
        return new(id, account, folder, validity, s.UniqueId.Id, Line(from?.Name), Line(from?.Address), Line(s.Envelope?.Subject), at.ToUnixTimeMilliseconds(), messageId);
    }

    /// <summary>
    /// One line of a sender's text: single spaces, no control character and none that is invisible or turns the text around
    /// it (the two joiners stay: emoji and some scripts need them), and not longer than a widget can show.
    /// </summary>
    internal static string Line(string? text)
    {
        var seen = (text ?? "").Where(ch => ch is '\u200c' or '\u200d' || char.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.Format)
            .Select(ch => char.IsControl(ch) || char.IsWhiteSpace(ch) ? ' ' : ch).ToArray();
        var t = string.Join(' ', new string(seen).Split(' ', StringSplitOptions.RemoveEmptyEntries));
        return t.Length <= MaxText ? t : t[..(char.IsHighSurrogate(t[MaxText - 1]) ? MaxText - 1 : MaxText)].TrimEnd() + "…";
    }

    // ---------------------------------------------------------------- the widget

    /// <summary>
    /// The Mail widget that asks ("pageId/widgetId", see <see cref="PanelWidgets.Find"/>), on an enabled page this phone shows,
    /// when it has this option on; else null. Another widget's option does not count.
    /// </summary>
    private static WidgetConfig? Allowed(AgentConfig c, string? deviceId, string? widget, string option) =>
        c.Mail.Enabled && PanelWidgets.Find(c, deviceId, widget, WidgetType) is { } w && w.Bool("messages") == true && w.Bool(option) == true ? w : null;

    /// <summary>The accounts a widget lists that were counted last with the settings they have now.</summary>
    private IEnumerable<(MailAccount Account, Link Link)> Counted(AgentConfig c, WidgetConfig? w)
    {
        var names = Split(w?.Str("accounts"), ',');
        foreach (var a in c.Mail.Enabled ? c.Mail.Accounts : [])
            if ((names.Length == 0 || names.Contains(a.Name!, StringComparer.OrdinalIgnoreCase))
                && _links.TryGetValue(a.Name!, out var link) && link.Signature == Signature(a, c.Mail) && link.Last?.State == Ok)
                yield return (a, link);
    }

    /// <summary>The newest unread messages for the widget that asks, newest first; null when it does not list messages.</summary>
    public IReadOnlyList<MailMessageView>? Messages(AgentConfig c, string? deviceId, string? widget) =>
        Allowed(c, deviceId, widget, "messages") is not { } w ? null
            : Counted(c, w).SelectMany(x => x.Link.Inbox.Unread().Select(m => new MailMessageView(m.Id, x.Account.Name!, m.From, m.Subject, m.At, Page(x.Account, x.Link, m) is not null)))
                .OrderByDescending(m => m.At).Take(2 * MaxMessages).ToList();

    private (MailAccount Account, Link Link, MailMessage Message)? Find(AgentConfig c, WidgetConfig w, string? id)
    {
        foreach (var (account, link) in Counted(c, w))
            if (link.Inbox.Unread().FirstOrDefault(m => m.Id == id) is { } message) return (account, link, message);
        return null;
    }

    private const string Gone = "That message is no longer unread";

    /// <summary>
    /// A message's page in Gmail, or null when it has none: a search for its Message-ID in the account it is in. A link by
    /// thread number would show the message itself, but only opens in a Gmail tab that is already loaded.
    /// </summary>
    private static Uri? Page(MailAccount a, Link link, MailMessage m) =>
        !link.Inbox.Gmail || m.MessageId is null ? null
            : new Uri("https://mail.google.com/mail/" + (a.Username!.Contains('@') ? "?authuser=" + Uri.EscapeDataString(a.Username) : "") + "#search/" + Uri.EscapeDataString("rfc822msgid:" + m.MessageId));

    /// <summary>Opens a message in this computer's browser. Returns an error message, or null when it worked.</summary>
    public string? Open(string? id, string? deviceId, string? widget)
    {
        var c = config.Get();
        if (Allowed(c, deviceId, widget, "open") is not { } w) return "Opening messages is off: turn it on in the widget's settings";
        if (Find(c, w, id) is not { } found) return Gone;
        if (Page(found.Account, found.Link, found.Message) is not { } page) return "Only Gmail's messages can be opened";
        try { Opener(page); }
        catch (Exception e) { log.LogWarning("mail: could not open a message: {Kind}", e.GetType().Name); return "Could not open it on the computer"; }
        return null;
    }

    /// <summary>
    /// Marks a message as read on the server. Its folder is opened for writing for this one flag, by the message's number in
    /// it. Returns an error message, or null when it worked.
    /// </summary>
    public async Task<string?> MarkReadAsync(string? id, string? deviceId, string? widget, CancellationToken ct)
    {
        var c = config.Get();
        if (Allowed(c, deviceId, widget, "markRead") is not { } w) return "Marking messages as read is off: turn it on in the widget's settings";
        if (Find(c, w, id) is not { } found) return Gone;
        var (a, link, message) = found;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(MarkLimit);
        try
        {
            await link.Session.WaitAsync(deadline.Token); // a count may be running: one session for each account
            try
            {
                using var client = Client(CertificateCheck);
                await SignInAsync(client, a, deadline.Token);
                var folder = await FolderAsync(client, message.Folder, deadline.Token);
                await folder.OpenAsync(FolderAccess.ReadWrite, deadline.Token);
                if (folder.UidValidity != message.Validity) return Gone; // numbered anew: the number is another message's now
                await folder.AddFlagsAsync(new UniqueId(message.Uid), MessageFlags.Seen, true, deadline.Token);
                var folders = link.Inbox.Remove(message);
                if (link.Last is { } last)
                    link.Last = last with
                    {
                        Unread = Math.Max(0, last.Unread - folders.Count),
                        Folders = last.Folders.Select(f => folders.Contains(f.Name) ? f with { Unread = Math.Max(0, f.Unread - 1) } : f).ToList(),
                    };
                try { await client.DisconnectAsync(true, deadline.Token); } catch (Exception e) when (e is not OutOfMemoryException) { }
                return null;
            }
            finally { link.Session.Release(); }
        }
        catch (Exception e) when (e is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            log.LogWarning("mail {Name}: could not mark a message as read: {Kind}", a.Name, deadline.IsCancellationRequested ? "timeout" : ErrorKind(e));
            return "Could not mark it as read";
        }
    }

    /// <summary>How long marking a message may take in all, the count it may have to wait for included.</summary>
    internal static readonly TimeSpan MarkLimit = TimeSpan.FromSeconds(20);

    // ---------------------------------------------------------------- the rules

    /// <summary>
    /// The unread messages that arrived in the last ten minutes, for the "new mail" rule, newest first. Its words are names of
    /// accounts, or parts of a sender's name or address (any letter case); without words, every account's.
    /// </summary>
    internal IReadOnlyList<MailMessage> New(IReadOnlyCollection<string> words)
    {
        // whether the last count worked does not matter: else a short failure would end the rule, and it would tell the same
        // messages again after it
        var cfg = config.Get().Mail;
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return (cfg.Enabled ? cfg.Accounts : []).Select(a => _links.TryGetValue(a.Name!, out var link) && link.Signature == Signature(a, cfg) ? link : null).OfType<Link>()
            .SelectMany(l => l.Inbox.New()).Where(n => now - n.Since < NewForMs).Select(n => n.Message)
            .Where(m => words.Count == 0 || words.Any(word => string.Equals(word, m.Account, StringComparison.OrdinalIgnoreCase)
                || m.Name.Contains(word, StringComparison.OrdinalIgnoreCase) || m.Address.Contains(word, StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(m => m.At).ToList();
    }

    /// <summary>
    /// The accounts in use, each with whether its senders and subjects are read too: only for a Mail widget that lists messages
    /// and for a "new mail" rule.
    /// </summary>
    internal static Dictionary<string, bool> Uses(AgentConfig c)
    {
        var uses = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        void Use(string[] names, bool messages)
        {
            foreach (var a in c.Mail.Accounts)
                if (names.Length == 0 || names.Contains(a.Name!, StringComparer.OrdinalIgnoreCase))
                    uses[a.Name!] = messages || uses.GetValueOrDefault(a.Name!);
        }
        foreach (var w in c.Widgets(enabledPagesOnly: true).Where(w => w.Type == WidgetType)) Use(Split(w.Str("accounts"), ','), w.Bool("messages") == true);
        foreach (var l in c.Rules.Where(r => r.Enabled).SelectMany(r => r.Leaves()))
        {
            var words = Split(l.Match, '|');
            if (l.When == RuleTrigger) Use(words, false);
            // a word that names no account is a sender, who can write to any of them
            else if (l.When == NewTrigger) Use(words.All(word => c.Mail.Accounts.Any(a => string.Equals(a.Name, word, StringComparison.OrdinalIgnoreCase))) ? words : [], true);
        }
        return uses;
    }
}
